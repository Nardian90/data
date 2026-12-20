/**
 * ELECTRON-002 B3 — Evidencia experimental: ¿qué hace el driver con un
 * DECIMAL(19,2) de 19 dígitos significativos?
 *
 * Ejecuta contra el laboratorio valores extremos de precisión y compara:
 *  1. Lo que devuelve Tedious (number) — el defecto actual.
 *  2. Lo que devuelve Tedious con la lectura como texto — la solución.
 *  3. El valor exacto que calcula SQL Server (control).
 */
import * as sql from 'mssql';

const CFG = {
  server: process.env.DX_LAB_SERVER ?? '127.0.0.1',
  port: 1433,
  database: 'PacoCabrera_TEST',
  user: 'dx_test',
  password: process.env.DX_LAB_PASS ?? 'DxReadOnly_2026!',
  options: { encrypt: false, trustServerCertificate: true },
} as sql.config;

const VALORES = [
  '12345678901234567.89',
  '999999999999999999.9999',
  '0.10',
  '0.20',
  '1.05',
  '1234567.895',
  '-8123456789.12',
];

async function main(): Promise<void> {
  const pool = await new sql.ConnectionPool(CFG).connect();
  console.log('VALOR_EXACTO            | TEDIOUS_number        | PÉRDIDA | CONV_varchar(OK)');
  for (const v of VALORES) {
    const r = await pool.request().query<{ n: number; s: string; chk: number }>(
      `SELECT CAST('${v}' AS DECIMAL(38,10)) AS n, ` +
      `CONVERT(varchar(60), CAST('${v}' AS DECIMAL(38,10)), 2) AS s, ` +
      `0 AS chk`,
    );
    const row = r.recordset[0];
    const num = String(row.n);
    const exacto = num === v || num.startsWith(v);
    console.log(
      `${v.padEnd(24)}| ${String(row.n).padEnd(22)}| ${exacto ? 'ok' : 'PÉRDIDA'} | ${row.s}`,
    );
  }
  // suma de muchos registros: float vs exacto
  const rs = await pool.request().query<{ sum_num: number; sum_txt: string }>(
    `WITH t AS (SELECT CAST('123456789.99' AS DECIMAL(38,10)) AS x FROM syscolumns a CROSS JOIN syscolumns b)
     SELECT TOP 50000 SUM(x) AS sum_num, CONVERT(varchar(60), SUM(x), 2) AS sum_txt FROM t`,
  );
  console.log('\nSUMA 50.000 × 123456789.99:');
  console.log('  Tedious number  :', rs.recordset[0].sum_num);
  console.log('  SQL exacto      :', rs.recordset[0].sum_txt);
  await pool.close();
}

void main().catch((e) => { console.error(e); process.exit(1); });
