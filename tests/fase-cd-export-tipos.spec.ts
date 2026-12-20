/**
 * ELECTRON-003 — FASE C (XLSX tipos y precisión) + FASE D (CSV delimitadores).
 *
 * No basta con que el archivo exista: se REABRE con ExcelJS y se verifica
 * cada celda (tipo, valor y dígitos exactos), y los CSV se RELEEN campo a
 * campo con ambos delimitadores.
 */
import { describe, expect, it, beforeAll, afterAll } from 'vitest';
import * as fs from 'node:fs';
import * as os from 'node:os';
import * as path from 'node:path';
import ExcelJS from 'exceljs';
import * as exporters from '../electron/main/exporters/exporters';

const tmp = fs.mkdtempSync(path.join(os.tmpdir(), 'dx-003-'));

// ───────── Datos de prueba: tipos SQL reales de una app contable ─────────
const columns: exporters.ExportColumn[] = [
  { name: 'Empresa', sqlType: 'nvarchar(100)' },
  { name: 'Importe', sqlType: 'decimal(18,2)', decimal: 'exact' },
  { name: 'ImporteAltaPrecision', sqlType: 'decimal(38,10)', decimal: 'exact' },
  { name: 'ImporteNegativo', sqlType: 'money' },
  { name: 'Cantidad', sqlType: 'int' },
];

// Valores exactos como llegan del CONVERT(varchar…, 2) del motor (texto).
const ROWS: Record<string, string | number | null>[] = [
  { Empresa: 'Empresa, Sucursal', Importe: '128.45', ImporteAltaPrecision: '12345678901234567.89', ImporteNegativo: '-1540.75', Cantidad: 3 },
  { Empresa: 'Empresa; Sucursal', Importe: '0.10', ImporteAltaPrecision: '-99999999999999999999.01', ImporteNegativo: '-0.01', Cantidad: -7 },
  { Empresa: 'Texto "entre comillas"', Importe: '1000000.00', ImporteAltaPrecision: '0.123456789012345678901', ImporteNegativo: '-1000000.00', Cantidad: 42 },
  { Empresa: 'l1\nl2', Importe: '99.99', ImporteAltaPrecision: '123456789012345.67', ImporteNegativo: '-99.99', Cantidad: 100 },
  { Empresa: null, Importe: null, ImporteAltaPrecision: null, ImporteNegativo: null, Cantidad: null },
  { Empresa: '=SUM(A1:A9)', Importe: '1.00', ImporteAltaPrecision: '999999999999999999999999.99', ImporteNegativo: '-1.00', Cantidad: 0 },
  { Empresa: '+CMD', Importe: '2.50', ImporteAltaPrecision: '3.141592653589793238462643383', ImporteNegativo: '-2.50', Cantidad: -1 },
  { Empresa: '@injection', Importe: '10.00', ImporteAltaPrecision: '10000000000000000000.00', ImporteNegativo: '-10.00', Cantidad: 2 },
  { Empresa: 'última fila con datos', Importe: '5.55', ImporteAltaPrecision: '12.5', ImporteNegativo: '-5.55', Cantidad: 9 },
];

const meta: exporters.ExportMeta = {
  queryId: 'test-003', queryName: 'Prueba tipos', version: '1',
  filters: { empresa: 'demo' }, totalRows: ROWS.length,
};

function source(delimBatches = 3): exporters.RowSource {
  const batches: typeof ROWS[] = [];
  for (let i = 0; i < ROWS.length; i += delimBatches) {
    batches.push(ROWS.slice(i, i + delimBatches));
  }
  return {
    batches: (async function* () { for (const b of batches) yield b; })(),
    columns,
  };
}

// ───────────────────────── FASE C — XLSX ─────────────────────────
describe('FASE C — XLSX: tipos reales y precisión (reabierto con ExcelJS)', () => {
  const file = path.join(tmp, 'tipos.xlsx');
  let sheet: ExcelJS.Worksheet;
  let dataRows: ExcelJS.Row[];

  beforeAll(async () => {
    const n = await exporters.exportXlsx(file, source(), meta);
    expect(n).toBe(ROWS.length);
    const wb = new ExcelJS.Workbook();
    await wb.xlsx.readFile(file);
    sheet = wb.getWorksheet('Datos')!;
    dataRows = [];
    // includeEmpty: la fila todo-nulos EXISTE como fila (se escribió); no
    // puede desaparecer del recuento.
    sheet.eachRow({ includeEmpty: true }, (row, nr) => { if (nr > 1) dataRows.push(row); });
  });

  it('el archivo se creó y tiene la hoja Datos con cabecera+8 filas', () => {
    expect(fs.existsSync(file)).toBe(true);
    expect(fs.statSync(file).size).toBeGreaterThan(1000);
    expect(sheet).toBeTruthy();
    // rowCount = cabecera + 8 filas escritas (la todo-nuls incluida).
    expect(sheet.rowCount).toBe(ROWS.length + 1);
    expect(dataRows).toHaveLength(ROWS.length);
  });

  it('un decimal ORDINARIO se almacena como CELDA NUMÉRICA (no texto)', () => {
    const importe = dataRows[0].getCell(2) as ExcelJS.Cell;
    expect(importe.type).toBe(ExcelJS.ValueType.Number);
    expect(importe.value).toBe(128.45);            // número real de Excel
    expect(typeof importe.value).toBe('number');
  });

  it('decimales ordinarios con más filas: 0.10 y 1000000.00 numéricos exactos', () => {
    expect((dataRows[1].getCell(2) as ExcelJS.Cell).value).toBe(0.1);
    expect((dataRows[2].getCell(2) as ExcelJS.Cell).value).toBe(1000000);
  });

  it('un decimal de PRECISIÓN SUPERIOR se almacena como TEXTO EXACTO (sin redondeo)', () => {
    const alta = dataRows[0].getCell(3) as ExcelJS.Cell;
    expect(alta.type).toBe(ExcelJS.ValueType.String);
    expect(alta.value).toBe('12345678901234567.89');   // ni un dígito perdido
    expect((dataRows[1].getCell(3) as ExcelJS.Cell).value).toBe('-99999999999999999999.01');
    expect((dataRows[2].getCell(3) as ExcelJS.Cell).value).toBe('0.123456789012345678901');
  });

  it('frontera 15 dígitos: sd<=15 numérico exacto, sd>=16 texto', () => {
    // La política se verifica en la fuente de verdad (fitsExcelNumber)…
    expect(exporters.fitsExcelNumber('123456789012345')).toBe(true);    // 15 dígitos
    expect(exporters.fitsExcelNumber('1234567890123456')).toBe(false);  // 16 dígitos
    expect(exporters.fitsExcelNumber('123456789012345.67')).toBe(false); // 17 dígitos
    expect(exporters.fitsExcelNumber('-99999999999999.99')).toBe(false);  // 16 dígitos
    expect(exporters.fitsExcelNumber('-9999999999999.99')).toBe(true);   // 15 con escala
    // …y en el archivo: 123456789012345.67 (17 sig.) viaja como TEXTO EXACTO.
    const celda = dataRows[3].getCell(3) as ExcelJS.Cell;
    expect(celda.type).toBe(ExcelJS.ValueType.String);
    expect(celda.value).toBe('123456789012345.67');
    // 999999999999999999999999.99 (24 dígitos): TEXTO.
    expect((dataRows[5].getCell(3) as ExcelJS.Cell).type).toBe(ExcelJS.ValueType.String);
    expect((dataRows[5].getCell(3) as ExcelJS.Cell).value).toBe('999999999999999999999999.99');
  });

  it('negativos: importes negativos legítimos como números reales negativos', () => {
    const neg = dataRows[0].getCell(4) as ExcelJS.Cell;
    expect(neg.type).toBe(ExcelJS.ValueType.Number);
    expect(neg.value).toBe(-1540.75);
    expect((dataRows[1].getCell(4) as ExcelJS.Cell).value).toBe(-0.01);
    expect((dataRows[6].getCell(4) as ExcelJS.Cell).value).toBe(-2.5);
    expect((dataRows[7].getCell(4) as ExcelJS.Cell).value).toBe(-10);
  });

  it('enteros SQL siguen siendo números', () => {
    expect((dataRows[0].getCell(5) as ExcelJS.Cell).type).toBe(ExcelJS.ValueType.Number);
    expect((dataRows[0].getCell(5) as ExcelJS.Cell).value).toBe(3);
    expect((dataRows[1].getCell(5) as ExcelJS.Cell).value).toBe(-7);
  });

  it('las sumas FUNCIONAN con las celdas numéricas (Enter en Excel)', () => {
    let sum = 0;
    for (const r of dataRows) {
      const v = (r.getCell(2) as ExcelJS.Cell).value;
      if (typeof v === 'number') sum += v;
    }
    expect(sum).toBeCloseTo(128.45 + 0.1 + 1000000 + 99.99 + 1 + 2.5 + 10 + 5.55, 10);
  });

  it('nulos (fila intermedia) → celda vacía, no "undefined" ni "null"', () => {
    const c = dataRows[4].getCell(2) as ExcelJS.Cell;
    expect(c.value === null || c.value === undefined || c.value === '').toBe(true);
  });

  it('numFmt solo como DISFRAZ de celdas NUMÉRICAS: el texto exacto no lo lleva', () => {
    // WorkbookWriter usa useStyles:false (streaming puro): el numFmt visual
    // no viaja en el archivo — el TIPO de celda es lo que Excel usa para
    // sumar. Un texto exacto JAMÁS lleva numFmt numérico (no se disfraza).
    const num = dataRows[0].getCell(2) as ExcelJS.Cell;
    const texto = dataRows[0].getCell(3) as ExcelJS.Cell;
    expect(num.type).toBe(ExcelJS.ValueType.Number);
    expect(texto.type).toBe(ExcelJS.ValueType.String);
    expect(texto.numFmt === undefined || texto.numFmt === 'General').toBe(true);
  });
});

// ───────────────────────── FASE D — CSV ─────────────────────────
/** Parser RFC 4180 mínimo para verificar campo a campo. */
function parseCsv(text: string, delim: string): string[][] {
  // Saltar BOM + 4 líneas de metadatos (# …) + cabecera.
  const raw = text.replace(/^\uFEFF/, '').split(/\r\n/);
  const rows: string[][] = [];
  let field = '';
  let row: string[] = [];
  let inQuotes = false;
  const body = raw.slice(5).join('\r\n');   // 4 meta + 1 header
  for (let i = 0; i < body.length; i++) {
    const ch = body[i];
    if (inQuotes) {
      if (ch === '"') {
        if (body[i + 1] === '"') { field += '"'; i++; }
        else inQuotes = false;
      } else field += ch;
    } else if (ch === '"') {
      inQuotes = true;
    } else if (ch === delim) {
      row.push(field); field = '';
    } else if (ch === '\r' && body[i + 1] === '\n') {
      row.push(field); rows.push(row); row = []; field = ''; i++;
    } else if (ch === '\n') {
      row.push(field); rows.push(row); row = []; field = '';
    } else field += ch;
  }
  if (field.length || row.length) { row.push(field); rows.push(row); }
  return rows;
}

describe('FASE D — CSV con ; y , (relectura campo a campo)', () => {
  const casos: Array<{ delim: ';' | ','; file: string }> = [
    { delim: ';', file: path.join(tmp, 'csv-puntoycoma.csv') },
    { delim: ',', file: path.join(tmp, 'csv-coma.csv') },
  ];

  beforeAll(async () => {
    for (const c of casos) {
      const n = await exporters.exportCsv(c.file, source(), meta, c.delim);
      expect(n).toBe(ROWS.length);
    }
  });

  for (const { delim, file } of casos) {
    it(`delimitador "${delim}": BOM UTF-8 presente`, () => {
      const buf = fs.readFileSync(file);
      expect(buf[0]).toBe(0xEF); expect(buf[1]).toBe(0xBB); expect(buf[2]).toBe(0xBF);
    });

    it(`delimitador "${delim}": cada campo en SU columna y con su contenido íntegro`, () => {
      const text = fs.readFileSync(file, 'utf8');
      const rows = parseCsv(text, delim);
      expect(rows).toHaveLength(ROWS.length);
      for (let i = 0; i < ROWS.length; i++) {
        const orig = ROWS[i];
        const csvRow = rows[i];
        expect(csvRow).toHaveLength(columns.length);
        // Empresa textual: valores normales íntegros; los que empiezan por
        // =,+,+,-,@ llegan APOSTROFADOS (neutralización de formula injection).
        let esperadoEmpresa = orig.Empresa === null ? '' : String(orig.Empresa);
        const first = esperadoEmpresa.charAt(0);
        if (first === '=' || first === '+' || first === '@'
            || (first === '-' && !/-?\d/.test(esperadoEmpresa))) {
          esperadoEmpresa = "'" + esperadoEmpresa;
        }
        expect(csvRow[0]).toBe(esperadoEmpresa);
        expect(csvRow[1]).toBe(orig.Importe === null ? '' : String(orig.Importe));
        expect(csvRow[3]).toBe(orig.ImporteNegativo === null ? '' : String(orig.ImporteNegativo));
      }
    });

    it(`delimitador "${delim}": comillas internas escapadas ("" duplicada)`, () => {
      const rows = parseCsv(fs.readFileSync(file, 'utf8'), delim);
      expect(rows[2][0]).toBe('Texto "entre comillas"');
    });

    it(`delimitador "${delim}": multilínea conservada dentro del campo`, () => {
      const rows = parseCsv(fs.readFileSync(file, 'utf8'), delim);
      expect(rows[3][0]).toBe('l1\nl2');
    });

    it(`delimitador "${delim}": formula injection neutralizada (=, +, -texto, @)`, () => {
      const rows = parseCsv(fs.readFileSync(file, 'utf8'), delim);
      expect(rows[5][0]).toBe("'=SUM(A1:A9)");     // apóstrofo anti-fórmula
      expect(rows[6][0]).toBe("'+CMD");
      expect(rows[7][0]).toBe("'@injection");
    });

    it(`delimitador "${delim}": importes NEGATIVOS legítimos SIN apóstrofo`, () => {
      const rows = parseCsv(fs.readFileSync(file, 'utf8'), delim);
      // -1540.75 es un importe: no se puede neutralizar como fórmula.
      expect(rows[0][3]).toBe('-1540.75');
      expect(rows[1][3]).toBe('-0.01');
      expect(rows[6][3]).toBe('-2.50');
      expect(rows[7][3]).toBe('-10.00');
    });

    it(`delimitador "${delim}": alta precisión íntegra (sin redondeo)`, () => {
      const rows = parseCsv(fs.readFileSync(file, 'utf8'), delim);
      expect(rows[0][2]).toBe('12345678901234567.89');
      expect(rows[2][2]).toBe('0.123456789012345678901');
      expect(rows[5][2]).toBe('999999999999999999999999.99');
      expect(rows[7][2]).toBe('10000000000000000000.00');
    });
  }
});

afterAll(() => {
  fs.rmSync(tmp, { recursive: true, force: true });
});
