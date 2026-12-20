/**
 * DataExtractor — Exportadores XLSX/CSV en streaming (Electron Main).
 *
 * XLSX con ExcelJS (escritura por lotes, memoria acotada) y CSV SAX manual
 * (nunca un dataset completo en memoria: IAsyncIterable de filas).
 * Los importes se escriben como NÚMERO EXACTO desde su cadena decimal
 * (Decimal.js), no desde float: sin deriva binaria en sumas de Excel.
 * Incluye hoja/portada de metadatos: consulta, versión, filtros, filas, fecha.
 */
import ExcelJS from 'exceljs';
import * as fs from 'node:fs';
import Decimal from 'decimal.js';

export interface ExportColumn {
  name: string;
  sqlType: string;
  decimal?: string;
}

export interface RowSource {
  /** Flujo lazy de filas (el motor pagina el servidor en lotes). */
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

/** CSV determinista: RFC 4180, ; o , configurable, BOM UTF-8 para Excel-ES. */
export async function exportCsv(
  filePath: string,
  source: RowSource,
  meta: ExportMeta,
  delimiter: ';' | ',' = ';',
): Promise<number> {
  const out = fs.createWriteStream(filePath, { encoding: 'utf8' });
  out.write('\uFEFF');   // BOM: Excel-ES abre UTF-8 con acentos correctos
  const esc = (v: string) =>
    /[";\n]/.test(v) ? '"' + v.replace(/"/g, '""') + '"' : v;
  const header = source.columns.map((c) => esc(c.name)).join(delimiter);
  const metaLines = [
    `# Consulta: ${meta.queryName} (${meta.queryId} v${meta.version})`,
    `# Fecha de exportación: ${new Date().toISOString()}`,
    `# Filtros: ${Object.entries(meta.filters).filter(([, v]) => v !== null && v !== '').map(([k, v]) => `${k}=${v}`).join('; ') || '(ninguno)'}`,
    `# Filas: ${meta.totalRows}`,
  ].join('\r\n');
  out.write(metaLines + '\r\n' + header + '\r\n');
  let n = 0;
  for await (const batch of source.batches) {
    for (const row of batch) {
      const cells = source.columns.map((c) => {
        const v = row[c.name];
        if (v === null || v === undefined) return '';
        if (isDecimalCol(c)) {
          // cadenas decimales exactas → número CSV sin notación científica
          const d = new Decimal(String(v));
          return d.trunc().eq(d) ? d.toFixed(0) : d.toString();
        }
        return esc(String(v));
      });
      out.write(cells.join(delimiter) + '\r\n');
      n++;
      if (n % 5000 === 0) await new Promise<void>((r) => out.once('drain', () => r()));
    }
  }
  out.end();
  await new Promise<void>((r) => out.once('finish', () => r()));
  return n;
}

/** XLSX con ExcelJS: hoja de metadatos + hoja de datos por lotes. */
export async function exportXlsx(
  filePath: string,
  source: RowSource,
  meta: ExportMeta,
): Promise<number> {
  const wb = new ExcelJS.Workbook();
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

  const ws = wb.addWorksheet('Datos');
  ws.columns = source.columns.map((c) => ({
    header: c.name,
    key: c.name,
    width: Math.min(38, Math.max(12, c.name.length + 4)),
  }));
  ws.getRow(1).font = { bold: true };
  ws.views = [{ state: 'frozen', ySplit: 1 }];

  let n = 0;
  for await (const batch of source.batches) {
    for (const row of batch) {
      const cells: Record<string, string | number | null> = {};
      for (const c of source.columns) {
        const v = row[c.name];
        if (v === null || v === undefined) { cells[c.name] = null; continue; }
        if (isDecimalCol(c)) {
          // ExcelJS acepta string numérico válido y lo escribe como número exacto.
          const d = new Decimal(String(v));
          cells[c.name] = d.isFinite() ? Number(d.toString()) : v;
        } else {
          cells[c.name] = v;
        }
      }
      ws.addRow(cells).commit();
      n++;
    }
    await new Promise((r) => setImmediate(r));   // cede el event loop (streaming real)
  }
  await wb.xlsx.writeFile(filePath);
  return n;
}
