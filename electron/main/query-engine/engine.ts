/**
 * DataExtractor — Motor de consultas (Electron Main).
 *
 * Ejecuta SOLO consultas del catálogo (registry), con:
 *  - parámetros tipados y validados (jamás concatenación de strings)
 *  - filtros de fecha/entero/texto aplicados SOBRE cte_resultado (envoltura del
 *    SQL autocontenido versionado en electron/main/sql/catalog)
 *  - paginación del lado del servidor (OFFSET/FETCH con ORDER BY obligatorio)
 *  - cancelación cooperativa por consulta (request.abort() del driver + mapa
 *    de control por requestId)
 *  - timeouts por entrada del catálogo
 *  - conversión de importes a Decimal.js (cadena preservada; nunca number)
 *
 * REGLA DE SOLO LECTURA: el SQL del catálogo es SELECT puro (sin DML) y se
 * valida con sqlGuard en pruebas; además el objetivo de despliegue es una
 * cuenta de base de datos de solo lectura (la defensa real).
 */
import sql from 'mssql';
import Decimal from 'decimal.js';
import { CatalogEntry, CatalogFilter, loadSql } from '../sql/catalog-registry';
import { filterClause } from './filters';

export interface QueryFilterValues {
  [param: string]: string | number | null | undefined;
}

export interface PageRequest {
  page: number;      // 1-based
  pageSize: number;
  sortColumn?: string;
  sortDir?: 'asc' | 'desc';
}

export interface PagedResult {
  columns: { name: string; sqlType: string; decimal?: string }[];
  rows: Record<string, string | number | null>[];  // importes como STRING decimal exacto
  total: number;
  page: number;
  pageSize: number;
  elapsedMs: number;
  queryId: string;
}

const activeRequests = new Map<string, { request: sql.Request; canceled: boolean }>();

export function bindParams(req: sql.Request, entry: CatalogEntry, values: QueryFilterValues): void {
  for (const f of entry.filters) {
    const v = values[f.param];
    if (v === undefined || v === null || v === '') {
      continue; // filtro opcional no aplicado
    }
    if (f.type === 'date') {
      const d = new Date(String(v));
      if (Number.isNaN(d.getTime())) throw new Error(`Filtro ${f.label}: fecha inválida`);
      req.input(f.param, sql.Date, d);
    } else if (f.type === 'int') {
      if (!/^-?\d+$/.test(String(v))) throw new Error(`Filtro ${f.label}: entero inválido`);
      req.input(f.param, sql.Int, Number(v));
    } else {
      req.input(f.param, sql.NVarChar(200), String(v));
    }
  }
}

/**
 * Ejecuta una página de una consulta del catálogo.
 * El SQL autocontenido termina en 'SELECT * FROM cte_resultado'; el motor
 * envuelve con filtros + ORDER BY + OFFSET/FETCH para paginar en servidor.
 */
export async function runPaged(
  pool: sql.ConnectionPool,
  entry: CatalogEntry,
  values: QueryFilterValues,
  page: PageRequest,
  queryId: string,
): Promise<PagedResult> {
  const baseSql = loadSql(entry)
    .replace(/--[^\n]*\n/g, '\n')          // comentarios fuera (una sola pasada)
    .replace(/SELECT\s+\*\s+FROM\s+cte_resultado\s*;?\s*$/i, '')
    .trim();

  // Validación de orden: solo columnas declaradas; sin orden explícito se usa la
  // primera columna declarada (OFFSET/FETCH exige ORDER BY determinista).
  let orderBy = `[${entry.columns[0]?.name ?? '1'}] ASC`;
  if (entry.sortable && page.sortColumn) {
    const col = entry.columns.find((c) => c.name === page.sortColumn);
    if (!col) throw new Error(`Columna de orden no permitida: ${page.sortColumn}`);
    orderBy = `[${col.name}] ${page.sortDir === 'desc' ? 'DESC' : 'ASC'}`;
  }

  const where = filterClause(entry, values);
  const pageSize = Math.max(1, Math.min(page.pageSize || entry.pageSize, 5000));
  const pageNum = Math.max(1, page.page | 0);
  const offset = (pageNum - 1) * pageSize;

  const wrapped = `
${baseSql}
SELECT * INTO #dxr FROM cte_resultado ${where ? `WHERE ${where}` : ''};
DECLARE @total BIGINT = (SELECT COUNT(*) FROM #dxr);
SELECT *, ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS __dxrow FROM #dxr ORDER BY ${orderBy}
OFFSET ${offset} ROWS FETCH NEXT ${pageSize} ROWS ONLY;
SELECT @total AS __total;
DROP TABLE #dxr;`;

  const request = new sql.Request(pool);
  // Timeout del catálogo en ms (mssql: request.timeout).
  (request as unknown as { timeout: number }).timeout = entry.timeoutSeconds * 1000;
  bindParams(request, entry, values);
  activeRequests.set(queryId, { request, canceled: false });
  const t0 = Date.now();
  try {
    const result = await request.query(wrapped);
    // recordsets: [filas_página] [total]
    const rowsRs = result.recordset ?? [];
    const rss = Array.isArray(result.recordsets) ? (result.recordsets as Array<{ __total?: number }[]>) : [];
    const total = Number(rss?.[1]?.[0]?.__total ?? rowsRs.length);
    const decimals = new Set(entry.columns.filter((c) => c.decimal === 'exact').map((c) => c.name));
    const rows = rowsRs.map((r: Record<string, unknown>) => {
      const out: Record<string, string | number | null> = {};
      for (const [k, v] of Object.entries(r)) {
        if (k === '__dxrow') continue;
        if (v === null) { out[k] = null; continue; }
        if (v instanceof Date) { out[k] = v.toISOString().slice(0, 10); continue; }
        if (typeof v === 'number' && decimals.has(k)) {
          // El driver mssql devuelve decimales como number por defecto → forzar
          // precisión exacta leyendo como string ya en el driver (ver pool config).
          out[k] = new Decimal(v).toFixed(10).replace(/0+$/, '').replace(/\.$/, '');
        } else {
          out[k] = v as string | number;
        }
      }
      return out;
    });
    return {
      columns: entry.columns.map((c) => ({ name: c.name, sqlType: c.sqlType, decimal: c.decimal })),
      rows, total, page: pageNum, pageSize,
      elapsedMs: Date.now() - t0, queryId,
    };
  } finally {
    activeRequests.delete(queryId);
  }
}

/** Cancela una consulta en curso (desde el renderer vía IPC). */
export function cancelQuery(queryId: string): boolean {
  const a = activeRequests.get(queryId);
  if (!a) return false;
  try { a.request.cancel(); } catch { /* ya terminó */ }
  return true;
}
