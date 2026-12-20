/**
 * DataExtractor — Exportadores XLSX/CSV en streaming (ELECTRON-002, defecto B5).
 *
 * XLSX: ExcelJS WorkbookWriter (streaming real): cada fila confirmada se
 *   vuelca al flujo del fichero y se libera; el libro NUNCA reside completo
 *   en memoria (antes se usaba el Workbook en memoria, cuyo row.commit()
 *   no libera nada, y los 240k registros de AnonTodoAD podían agotar la
 *   memoria del proceso principal).
 *
 * CSV: writer por líneas con backpressure; protección formula-injection
 *   (CWE-1236): cualquier celda textual que empiece por =, +, - o @ (o
 *   con tab/CR/LF u otros controles) se antepone una comilla simple ASCII
 *   ('), que Excel muestra como texto literal sin ejecutar la fórmula.
 *
 * Importes (B3 + FASE C ELECTRON-003): llegan ya como TEXTO decimal exacto
 *   (CONVERT estilo 2 del SQL). Política explícita: si el valor cabe en la
 *   precisión numérica de Excel (≤15 dígitos significativos, límite
 *   IEEE-754 double) se escribe como NÚMERO REAL de Excel (sumas, filtros
 *   y cálculos nativos); si la EXCEDE, se escribe como TEXTO EXACTO para
 *   conservar todos los dígitos — Excel no lo tratará como número, pero el
 *   importe no se redondea ni se pierde ni un dígito (limitación
 *   documentada, no un defecto oculto).
 */
import ExcelJS from 'exceljs';
import * as fs from 'node:fs';

export interface ExportColumn {
  name: string;
  sqlType: string;
  decimal?: string;
}

export interface RowSource {
  /** Flujo lazy de filas (bloques del temp ya materializado por sesión). */
  batches: AsyncIterable<Record<string, string | number | null>[]>;
  columns: ExportColumn[];
}

export interface ExportMeta {
  queryId: string;
  queryName: string;
  version: string;
  filters: Record<string, string | number | null>;
  totalRows: number;
}

function isDecimalCol(c: ExportColumn): boolean {
  return c.decimal === 'exact' || /decimal|numeric|money/i.test(c.sqlType);
}

/**
 * FASE C (ELECTRON-003) — Política de números en XLSX.
 *
 * Excel almacena números en IEEE-754 double: ~15 dígitos significativos
 * (9007199254740992 = 2^53 es el límite entero exacto). Un valor con MÁS
 * de 15 dígitos significativos NO puede guardarse como número sin perder
 * dígitos: se exporta como TEXTO EXACTO (sin numFmt, sin Number()) para
 * conservar el valor contable íntegro. Documentado: Excel no lo tratará
 * como celda numérica, pero no se corrompe el importe.
 *
 * Se usa Decimal.js para contar dígitos significativos SIN pasar por
 * float64 (String(v) ya es el texto exacto que llegó del CONVERT estilo 2).
 */
import Decimal from 'decimal.js';

/** Máximo de dígitos significativos representables con seguridad en Excel. */
export const EXCEL_MAX_SIGNIFICANT_DIGITS = 15;

/** ¿El texto decimal cabe en un número Excel sin perder dígitos? */
export function fitsExcelNumber(text: string): boolean {
  const t = text.trim();
  if (!/^-?\d+(\.\d+)?$/.test(t)) return false;   // no es decimal simple
  try {
    const d = new Decimal(t);
    // d.sd() = dígitos significativos (128.45 → 5; 12345678901234567.89 → 19).
    return d.sd() <= EXCEL_MAX_SIGNIFICANT_DIGITS
      && d.abs().lt(new Decimal('1e308'));       // rango double finito
  } catch {
    return false;
  }
}

/**
 * Convierte el texto decimal exacto a number SOLO si Excel puede
 * representarlo sin pérdida. Devuelve NaN si debe ir como texto exacto.
 */
export function toExcelNumber(text: string): number {
  return fitsExcelNumber(text) ? Number(text) : NaN;
}

/** Prefijo anti-fórmula si el texto puede ser interpretado como fórmula. */
export function neutralizeFormula(v: string): string {
  const first = v.charAt(0);
  if (first === '=' || first === '+' || first === '-' || first === '@'
      || first === '\t' || first === '\r' || first === '\n') {
    return "'" + v;
  }
  // caracteres de control internos: neutralizados (Excel reacciona a tab iniciales)
  if (/[\x00-\x08\x0B\x0C\x0E-\x1F]/.test(v)) {
    return "'" + v.replace(/[\x00-\x08\x0B\x0C\x0E-\x1F]/g, ' ');
  }
  return v;
}

/** CSV determinista RFC 4180, ; o , configurable, BOM UTF-8 para Excel-ES. */
export async function exportCsv(
  filePath: string,
  source: RowSource,
  meta: ExportMeta,
  delimiter: ';' | ',' = ';',
): Promise<number> {
  const out = fs.createWriteStream(filePath, { encoding: 'utf8' });
  out.write('\uFEFF');
  // FASE D (ELECTRON-003): el escape se hace según el DELIMITADOR REAL
  // seleccionado (antes solo se contemplaba ';' y un campo con ',' sin
  // comillas podía desplazar columnas al leer el CSV). Regla RFC 4180: si
  // el campo contiene delimitador, comilla doble, CR o LF → se envuelve en
  // comillas dobles escapando las comillas internas ("" duplicada).
  const esc = (v: string) => {
    const safe = neutralizeFormula(v);           // formula injection (B5)
    const needsQuote = safe.includes('"') || safe.includes(delimiter)
      || safe.includes('\r') || safe.includes('\n');
    return needsQuote ? '"' + safe.replace(/"/g, '""') + '"' : safe;
  };
  const metaLines = [
    `# Consulta: ${meta.queryName} (${meta.queryId} v${meta.version})`,
    `# Fecha de exportación: ${new Date().toISOString()}`,
    `# Filtros: ${Object.entries(meta.filters).filter(([, v]) => v !== null && v !== '').map(([k, v]) => `${k}=${v}`).join('; ') || '(ninguno)'}`,
    `# Filas: ${meta.totalRows}`,
  ].join('\r\n');
  out.write(metaLines + '\r\n' + source.columns.map((c) => esc(c.name)).join(delimiter) + '\r\n');

  let n = 0;
  for await (const batch of source.batches) {
    for (const row of batch) {
      const cells = source.columns.map((c) => {
        const v = row[c.name];
        if (v === null || v === undefined) return '';
        if (isDecimalCol(c)) {
          return String(v);          // texto decimal exacto, sin Number()
        }
        return esc(String(v));
      });      out.write(cells.join(delimiter) + '\r\n');
      n++;
      if (n % 5000 === 0 && out.writableNeedDrain) {
        await new Promise<void>((r) => out.once('drain', () => r()));
      }
    }
  }
  out.end();
  await new Promise<void>((r) => out.once('finish', () => r()));
  return n;
}

/**
 * XLSX con WorkbookWriter (streaming real de ExcelJS): hoja de metadatos +
 * hoja de datos por bloques confirmados; memoria O(1) respecto del total.
 */
export async function exportXlsx(
  filePath: string,
  source: RowSource,
  meta: ExportMeta,
): Promise<number> {
  const wb = new ExcelJS.stream.xlsx.WorkbookWriter({
    filename: filePath,
    useStyles: false,          // menos estado en memoria
    useSharedStrings: false,   // inline strings: streaming puro
  });
  wb.creator = 'DataExtractor';
  wb.created = new Date();

  const info = wb.addWorksheet('Metadatos');
  info.addRow(['Consulta', `${meta.queryName} (${meta.queryId})`]);
  info.addRow(['Versión del catálogo', meta.version]);
  info.addRow(['Fecha de exportación', new Date().toISOString()]);
  info.addRow(['Filtros aplicados', Object.entries(meta.filters)
    .filter(([, v]) => v !== null && v !== '')
    .map(([k, v]) => `${k}=${v}`).join('; ') || '(ninguno)']);
  info.addRow(['Filas exportadas', meta.totalRows]);
  info.getColumn(1).font = { bold: true };
  info.commit();   // vuelca y libera la hoja

  const ws = wb.addWorksheet('Datos', {
    views: [{ state: 'frozen', ySplit: 1 }],   // fija la cabecera al hacer scroll
  });
  ws.columns = source.columns.map((c) => ({
    header: c.name,
    key: c.name,
    width: Math.min(38, Math.max(12, c.name.length + 4)),
  }));
  ws.getRow(1).font = { bold: true };
  const decimales = source.columns.filter(isDecimalCol).map((c) => c.name);
  const esDecimal = new Set(decimales);
  const colIndexDecimal: Record<number, boolean> = {};
  source.columns.forEach((c, i) => { colIndexDecimal[i + 1] = esDecimal.has(c.name); });

  let n = 0;
  for await (const batch of source.batches) {
    for (const row of batch) {
      // FASE C: cada celda respeta el TIPO SQL real de su columna.
      const cells: Record<string, string | number | null> = {};
      for (const c of source.columns) {
        const v = row[c.name];
        if (v === null || v === undefined) { cells[c.name] = null; continue; }
        if (isDecimalCol(c)) {
          const text = String(v).trim();
          if (fitsExcelNumber(text)) {
            // Número real de Excel: sumas/filtros/cálculos nativos, con la
            // escala decimal conservada vía numFmt.
            cells[c.name] = Number(text);
          } else {
            // Alta precisión (>15 dígitos significativos): TEXTO EXACTO.
            // Excel NO lo tratará como número (documentado); el valor
            // contable viaja íntegro, sin redondeo engañoso.
            cells[c.name] = text;
          }
        } else if (typeof v === 'number') {
          cells[c.name] = v;              // enteros/floats SQL → número real
        } else {
          cells[c.name] = String(v);      // texto y fechas ISO → texto
        }
      }
      const added = ws.addRow(cells);
      added.eachCell({ includeEmpty: false }, (cell: ExcelJS.Cell, colNumber: number) => {
        if (colIndexDecimal[colNumber] && typeof cell.value === 'number') {
          // Escala decimal visible: hasta 15 decimales, sin separadores.
          cell.numFmt = '0.###############';
        }
      });
      added.commit();   // WorkbookWriter: vuelca la fila al stream y libera
      n++;
    }
    // ceder el event loop entre bloques (UI viva durante exportaciones largas)
    await new Promise((r) => setImmediate(r));
  }
  ws.commit();
  await wb.commit();   // finaliza el zip del xlsx
  return n;
}
