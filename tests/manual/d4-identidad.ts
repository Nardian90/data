/** FASE E/D4 — identidad de sesión (lab): el mismo SELECT que usa connect(). */
import * as sql from 'mssql';
const CFG = {
  server: process.env.DX_LAB_SERVER ?? '127.0.0.1', port: 1433,
  database: 'PacoCabrera_TEST', user: 'dx_test',
  password: process.env.DX_LAB_PASS ?? 'DxReadOnly_2026!',
  options: { encrypt: false, trustServerCertificate: true },
} as sql.config;
async function main(): Promise<void> {
  const t0 = Date.now();
  const pool = await new sql.ConnectionPool(CFG).connect();
  const r = await pool.request().query(`SELECT DB_NAME() AS db, SUSER_SNAME() AS login, SYSTEM_USER AS sysuser, @@VERSION AS ver, @@SERVERNAME AS srv;`);
  const row = r.recordset[0];
  console.log(JSON.stringify({
    conectado_ms: Date.now() - t0,
    servidor: row.srv, base: row.db, login: row.login,
    version: String(row.ver).split('\n')[0],
  }, null, 1));
  await pool.close();
}
void main().catch((e) => { console.error(String(e)); process.exit(1); });
