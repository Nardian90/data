/**
 * ELECTRON-002 B5 — Prueba REAL de exportación grande contra el laboratorio.
 * Exporta AnonTodoAD (240.175 filas) por bloques del temp de sesión a XLSX
 * (WorkbookWriter streaming) y CSV, y mide: memoria del heap y tiempos.
 * SKIP en CI sin laboratorio.
 */
import { describe, expect, it } from 'vitest';

const LAB_URL = process.env.DX_LAB_SERVER ?? '';
const maybe = LAB_URL ? describe : describe.skip;
const OUT = process.env.DX_EXPORT_DIR ?? '/tmp/dx-exports';

maybe('Exportación 240k en streaming (B5/B8)', () => {
  it('AnonTodoAD completo a XLSX y CSV con memoria acotada', async () => {
    const sql = (await import('mssql')).default;
    const fs = (await import('node:fs')).default;
    fs.mkdirSync(OUT, { recursive: true });
    const { findById } = await import('../electron/main/sql/catalog-registry');
    const engine = await import('../electron/main/query-engine/engine');
    const ex = await import('../electron/main/exporters/exporters');

    const pool = await new sql.ConnectionPool({
      server: LAB_URL, port: 1433, database: 'PacoCabrera_TEST',
      user: 'dx_test', password: process.env.DX_LAB_PASS ?? 'DxReadOnly_2026!',
      options: { encrypt: false, trustServerCertificate: true },
    } as never).connect();
    const entry = findById('anon-todo-ad')!;
    const sid = 'exp-anon-1';
    const t0 = Date.now();
    const info = await engine.beginSession(pool, entry, {}, sid);
    const tMat = Date.now() - t0;
    expect(info.total).toBe(240175);

    const meta = {
      queryId: entry.id, queryName: entry.name, version: entry.version,
      filters: {}, totalRows: info.total,
    };
    const heapInicio = process.memoryUsage().heapUsed;

    // CSV completo
    const tCsv0 = Date.now();
    const nCsv = await ex.exportCsv(`${OUT}/anonTodoAD.csv`,
      { batches: engine.sessionBatches(sid, 5000), columns: entry.columns }, meta);
    const tCsv = Date.now() - tCsv0;

    // XLSX completo (WorkbookWriter streaming)
    const tX0 = Date.now();
    const nXlsx = await ex.exportXlsx(`${OUT}/anonTodoAD.xlsx`,
      { batches: engine.sessionBatches(sid, 5000), columns: entry.columns }, meta);
    const tX = Date.now() - tX0;

    const heapFin = process.memoryUsage().heapUsed;
    await engine.closeSession(sid);
    await pool.close();

    console.log(JSON.stringify({
      total: info.total, materializar_ms: tMat,
      csv: { filas: nCsv, ms: tCsv },
      xlsx: { filas: nXlsx, ms: tX },
      heap_MB: { inicio: Math.round(heapInicio / 1048576), fin: Math.round(heapFin / 1048576) },
      csv_bytes: fs.statSync(`${OUT}/anonTodoAD.csv`).size,
      xlsx_bytes: fs.statSync(`${OUT}/anonTodoAD.xlsx`).size,
    }, null, 1));

    expect(nCsv).toBe(240175);
    expect(nXlsx).toBe(240175);
    // streaming: el heap no debe crecer >150 MB al exportar 240k filas
    expect(heapFin - heapInicio).toBeLessThan(150 * 1048576);
    // los ficheros existen y no están vacíos
    expect(fs.statSync(`${OUT}/anonTodoAD.csv`).size).toBeGreaterThan(1_000_000);
    expect(fs.statSync(`${OUT}/anonTodoAD.xlsx`).size).toBeGreaterThan(1_000_000);
  }, 300_000);

  it('CSV: protección formula-injection (=, +, -, @)', async () => {
    const fs = (await import('node:fs')).default;
    const ex = await import('../electron/main/exporters/exporters');
    const cols = [{ name: 'texto', sqlType: 'nvarchar(50)' }];
    async function* batch(): AsyncGenerator<Record<string, string | number | null>[]> {
      yield [
        { texto: '=1+1' }, { texto: '+CMD' }, { texto: '-2+3' }, { texto: '@SUM(A1)' },
        { texto: 'normal' }, { texto: 'con;puntoycoma' }, { texto: 'con"comilla' },
      ];
    }
    const meta = { queryId: 't', queryName: 't', version: '1', filters: {}, totalRows: 7 };
    await ex.exportCsv(`${OUT}/inj.csv`, { batches: batch(), columns: cols }, meta);
    const txt = fs.readFileSync(`${OUT}/inj.csv`, 'utf8');
    expect(txt).toContain("'=1+1");
    expect(txt).toContain("'+CMD");
    expect(txt).toContain("'-2+3");
    expect(txt).toContain("'@SUM(A1)");
    expect(txt).toContain('normal');           // texto normal intacto
    expect(txt).toContain('"con;puntoycoma"'); // quoted por el ;
    expect(txt).toContain('"con""comilla"');   // comillas escapadas
  });
});
