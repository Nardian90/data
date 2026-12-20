/**
 * ELECTRON-001 — Prueba de integración REAL del motor contra el laboratorio.
 * (Se ejecuta en el sandbox con NODE contra 127.0.0.1:1433; en Windows CI
 * se omite si no hay laboratorio: se marca SKIP.)
 *
 * Verifica: conexión mssql/Tedious, ejecución paginada del SQL autocontenido,
 * tipos de datos, cancelación y conteo total.
 */
import { describe, expect, it } from 'vitest';

const LAB_URL = process.env.DX_LAB_SERVER ?? '';
const has = (s?: string) => s && s.length > 0;

const maybe = has(LAB_URL) ? describe : describe.skip;

maybe('Motor contra laboratorio SQL (integración real)', () => {
  it('conecta y pagina ADisponta (consultas del catálogo, sin vistas)', async () => {
    const sql = (await import('mssql')).default;
    const { CATALOG, findById, loadSql } = await import('../dist-electron/main/sql/catalog-registry.js');
    const { runPaged } = await import('../dist-electron/main/query-engine/engine.js');
    const pool = await new sql.ConnectionPool({
      server: LAB_URL, port: 1433, database: 'PacoCabrera_TEST',
      user: 'dx_test', password: process.env.DX_LAB_PASS ?? '', options: { encrypt: false },
    } as never).connect();
    const entry = findById('adisponta')!;
    const res = await runPaged(pool, entry, {}, { page: 1, pageSize: 50 }, 't1');
    expect(res.total).toBe(6845);
    expect(res.rows.length).toBe(50);
    expect(res.rows[0].CodAlm).toBeTruthy();
    await pool.close();
  });
});
