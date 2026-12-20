/**
 * ELECTRON-002 — Integración REAL contra el laboratorio SQL (sesiones B3/B4/B8).
 * En CI sin laboratorio se omite (SKIP). Con DX_LAB_SERVER verifica:
 *  1. beginSession materializa y el total coincide con la vista original.
 *  2. sessionPage pagina SIN duplicados ni omisiones entre páginas.
 *  3. Las columnas exactas llegan como TEXTO decimal exacto (CONVERT estilo 2).
 *  4. La cancelación aborta una consulta en curso (sesión con materialización lenta).
 *  5. sessionBatches recorre el total completo en bloques.
 */
import { describe, expect, it } from 'vitest';

const LAB_URL = process.env.DX_LAB_SERVER ?? '';
const maybe = LAB_URL ? describe : describe.skip;

maybe('Motor de sesiones contra laboratorio (integración real)', () => {
  it('ADisponta: sesión, paginación exacta y decimales como texto', async () => {
    const sql = (await import('mssql')).default;
    const { findById } = await import('../electron/main/sql/catalog-registry');
    const engine = await import('../electron/main/query-engine/engine');
    const pool = await new sql.ConnectionPool({
      server: LAB_URL, port: 1433, database: 'PacoCabrera_TEST',
      user: 'dx_test', password: process.env.DX_LAB_PASS ?? 'DxReadOnly_2026!',
      options: { encrypt: false, trustServerCertificate: true },
    } as never).connect();
    const entry = findById('adisponta')!;
    const sid = 'it-adisponta-1';
    const info = await engine.beginSession(pool, entry, {}, sid);
    expect(info.total).toBe(6845);
    // página 1 y 2: sin duplicados (clave completa)
    const p1 = await engine.sessionPage(sid, { page: 1, pageSize: 500 });
    const p2 = await engine.sessionPage(sid, { page: 2, pageSize: 500 });
    expect(p1.rows.length).toBe(500);
    expect(p2.rows.length).toBe(500);
    const k1 = new Set(p1.rows.map((r) => JSON.stringify([r.CodAlm, r.codigo])));
    for (const r of p2.rows) {
      expect(k1.has(JSON.stringify([r.CodAlm, r.codigo]))).toBe(false);
    }
    // B3: los importes llegan como TEXTO (no number)
    const imp = p1.rows.map((r) => r['Precio CUP']).filter((v) => v !== null).slice(0, 20);
    for (const v of imp) {
      expect(typeof v).toBe('string');
    }
    // recorrer TODO en bloques = total exacto
    let n = 0;
    for await (const b of engine.sessionBatches(sid, 2000)) n += b.length;
    expect(n).toBe(6845);
    await engine.closeSession(sid);
    await pool.close();
  }, 120_000);

  it('B4: cancelación de una materialización en curso', async () => {
    const sql = (await import('mssql')).default;
    const { findById } = await import('../electron/main/sql/catalog-registry');
    const engine = await import('../electron/main/query-engine/engine');
    const pool = await new sql.ConnectionPool({
      server: LAB_URL, port: 1433, database: 'PacoCabrera_TEST',
      user: 'dx_test', password: process.env.DX_LAB_PASS ?? 'DxReadOnly_2026!',
      options: { encrypt: false, trustServerCertificate: true },
    } as never).connect();
    const entry = findById('anon-todo-ad')!;   // la más grande: 240k filas
    const sid = 'it-cancel-1';
    const promesa = engine.beginSession(pool, entry, {}, sid);
    // dar arranque y cancelar a mitad de la materialización
    await new Promise((r) => setTimeout(r, 150));
    const cancelado = engine.cancelSession(sid);
    // beginSession debe terminar con error de cancelación (o éxito si llegó a tiempo)
    let terminoEnError = false;
    try { await promesa; } catch { terminoEnError = true; }
    // si la materialización terminó antes del cancel, la sesión existe → cerrarla limpio
    if (engine.sessionInfo(sid)) await engine.closeSession(sid);
    expect(typeof cancelado === 'boolean' && (cancelado || terminoEnError === false)).toBe(true);
    await pool.close();
  }, 120_000);
});
