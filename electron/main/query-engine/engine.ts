/**
 * DataExtractor — Motor de consultas con SESIONES DE RESULTADOS (ELECTRON-002).
 *
 * Corrige los defectos B3, B4 y B8 de la misión:
 *
 * B3 (precisión decimal): Tedious convierte DECIMAL a number ANTES de que
 *   podamos intervenir (evidencia experimental en tests/manual: el valor
 *   12345678901234567.89 llega como 12345678901234568 y la SUMA de 50.000
 *   filas deriva en 4 unidades). El envoltorio convierte EN SQL SERVER las
 *   columnas exactas a varchar estilo 2 (CONVERT(varchar(60), x, 2)), que
 *   conserva el valor decimal completo; todo el pipeline posterior
 *   (Decimal.js, exportadores, totales) opera sobre esa cadena exacta.
 *   El ORDER BY y los totales siguen calculándose sobre la columna NUMÉRICA
 *   de la tabla temporal (SQL ordena números; solo la SALIDA viaja como
 *   texto exacto).
 *
 * B8 (paginación): cada página re-materializaba el CTE completo en #temp.
 *   Ahora beginSession() materializa UNA VEZ el resultado filtrado en una
 *   tabla temporal sobre una CONEXIÓN DEDICADA (pool max=1: las #temp son
 *   por conexión). sessionPage()/sessionBatches() leen del temp ya
 *   materializado: ninguna página ni bloque de exportación re-ejecuta el
 *   CTE. Las sesiones se cierran solas por inactividad (10 min).
 *
 * B4 (cancelación): el ID de sesión lo genera el RENDERER antes de
 *   comenzar; el main lo registra al iniciar y cancelSession() aborta la
 *   petición Tedious en curso en cualquier momento (materialización,
 *   página o bloque de exportación).
 *
 * ELECTRON-003 — FASE A: la sesión se registra como PENDIENTE ('materializing')
 *   ANTES del primer request, de modo que cancelSession() la encuentra y
 *   aborta también DURANTE la materialización; la sesión incompleta y su
 *   conexión dedicada se eliminan en cualquier salida de error (sin fugas,
 *   sin sesiones parcialmente registradas). FASE G: barrido periódico cada
 *   minuto (nunca sobre peticiones activas) + cierre de todas al salir.
 */
import sql from 'mssql';
import { CatalogEntry, loadSql } from '../sql/catalog-registry';
import { filterClause, bindParams, QueryFilterValues } from './filters';

export interface PageRequest {
  page: number;
  pageSize: number;
  sortColumn?: string;
  sortDir?: 'asc' | 'desc';
}

export interface PagedResult {
  columns: { name: string; sqlType: string; decimal?: string }[];
  rows: Record<string, string | number | null>[];
  total: number;
  page: number;
  pageSize: number;
  elapsedMs: number;
  sessionId: string;
}

export interface SessionInfo {
  sessionId: string;
  queryId: string;
  total: number;
  createdAt: number;
}

/** Sesión de resultados: conexión dedicada + tabla temporal materializada. */
interface Session {
  id: string;
  pool: sql.ConnectionPool;          // max=1: SIEMPRE la misma conexión
  entry: CatalogEntry;
  tempName: string;
  total: number;
  createdAt: number;
  lastUsedAt: number;
  /** 'materializing': beginSession() en curso; 'ready': consultable. */
  status: 'materializing' | 'ready';
  /** Marcada por cancelSession(): la materialización en curso debe abortar. */
  cancelRequested?: boolean;
  activeRequest?: sql.Request;
}

const SESSIONS = new Map<string, Session>();
const SESSION_IDLE_MS = 10 * 60 * 1000;      // cierre por inactividad: 10 min
const SESSION_MAX_MS = 60 * 60 * 1000;       // vida máxima absoluta: 1 h
const SWEEP_INTERVAL_MS = 60 * 1000;         // barrido periódico: cada 1 min

/** Timer de barrido periódico (FASE G): null hasta el primer arranque. */
let sweepTimer: NodeJS.Timeout | null = null;

export function startSessionSweeper(): void {
  if (sweepTimer) return;
  sweepTimer = setInterval(() => { void sweepSessions(); }, SWEEP_INTERVAL_MS);
  // El timer no debe mantener el proceso vivo por sí solo.
  sweepTimer.unref?.();
}

export function stopSessionSweeper(): void {
  if (sweepTimer) { clearInterval(sweepTimer); sweepTimer = null; }
}

/** Columnas exactas → CONVERT(varchar(60), [col], 2) AS [col] (B3). */
export function selectColumns(entry: CatalogEntry): string {
  return entry.columns.map((c) =>
    c.decimal === 'exact'
      ? `CONVERT(varchar(60), [${c.name}], 2) AS [${c.name}]`
      : `[${c.name}]`,
  ).join(', ');
}

function tempNameFor(id: string): string {
  return `#dxr_${id.replace(/-/g, '')}`;
}

/** ORDER BY válido: solo columnas declaradas + clave completa determinista. */
export function orderByFor(entry: CatalogEntry, page: PageRequest): string {
  let col = entry.columns[0]?.name ?? '(SELECT NULL)';
  if (page.sortColumn) {
    const found = entry.columns.find((c) => c.name === page.sortColumn);
    if (!found) throw new Error(`Columna de orden no permitida: ${page.sortColumn}`);
    col = found.name;
  }
  // Clave secundaria: TODAS las columnas MENOS la principal (SQL Server
  // rechaza columnas repetidas en el ORDER BY) → sin duplicados ni
  // omisiones entre páginas cuando hay empates en la columna principal (B8).
  const tie = entry.columns
    .filter((c) => c.name !== col)
    .map((c) => `[${c.name}]`)
    .join(', ');
  const dir = page.sortDir === 'desc' ? 'DESC' : 'ASC';
  return tie ? `[${col}] ${dir}, ${tie}` : `[${col}] ${dir}`;
}

async function sweepSessions(): Promise<void> {
  const now = Date.now();
  for (const [id, s] of SESSIONS) {
    // FASE G: NUNCA cerrar una sesión con una petición SQL activa
    // (materialización, página o exportación en curso).
    if (s.activeRequest) continue;
    // Las sesiones 'materializing' que aún NO tienen Request activo (p.ej.
    // conectando el pool) se limpian por el propio beginSession en su
    // catch; no las tocamos aquí para no cerrar su pool por debajo.
    if (s.status === 'materializing') continue;
    if (now - s.lastUsedAt > SESSION_IDLE_MS || now - s.createdAt > SESSION_MAX_MS) {
      await closeSession(id).catch(() => undefined);
    }
  }
}

/**
 * Materializa UNA VEZ el resultado de la consulta con sus filtros en una
 * tabla temporal sobre una conexión dedicada. Devuelve el total de filas.
 *
 * FASE A (ELECTRON-003): la sesión se registra como PENDIENTE antes del
 * request de materialización; una cancelación concurrente la aborta y la
 * sesión incompleta se elimina con su conexión (sin fugas).
 */
export async function beginSession(
  basePool: sql.ConnectionPool,
  entry: CatalogEntry,
  values: QueryFilterValues,
  sessionId: string,
): Promise<SessionInfo> {
  if (SESSIONS.has(sessionId)) {
    throw new Error(`La sesión ${sessionId} ya existe; cierre la anterior.`);
  }
  const baseSql = loadSql(entry)
    .replace(/--[^\n]*\n/g, '\n')
    .replace(/SELECT\s+\*\s+FROM\s+cte_resultado\s*;?\s*$/i, '')
    .trim();
  const where = filterClause(entry, values);     // B7: throw si filtro inválido
  const temp = tempNameFor(sessionId);

  // Conexión dedicada (max=1): las tablas #temp viven en UNA conexión.
  const profile = (basePool as unknown as { config: sql.config }).config;
  const cfg: sql.config = {
    ...profile,
    pool: { max: 1, min: 0, idleTimeoutMillis: SESSION_IDLE_MS + 60_000 },
  };
  // FASE A (ELECTRON-003): la sesión se registra como PENDIENTE ('materializing')
  // ANTES de crear el pool y ANTES del primer request.batch(). Así
  // cancelSession() la encuentra aunque la materialización siga en curso.
  // Los pasos previos (parseo SQL, filtros) no tocan la red ni el pool: se
  // ejecutan primero para fallar rápido sin registrar nada.
  const pool = await new sql.ConnectionPool(cfg).connect();

  const session: Session = {
    id: sessionId, pool, entry, tempName: temp, total: -1,
    createdAt: Date.now(), lastUsedAt: Date.now(), status: 'materializing',
  };
  SESSIONS.set(sessionId, session);

  const request = new sql.Request(pool);
  (request as unknown as { timeout: number }).timeout = entry.timeoutSeconds * 1000;
  session.activeRequest = request;      // cancelable desde AHORA
  bindParams(request, entry, values);

  try {
    await request.batch(`
${baseSql}
SELECT * INTO ${temp} FROM cte_resultado ${where ? `WHERE ${where}` : ''};
`);
    if (session.cancelRequested) {
      // La cancelación llegó justo tras terminar el batch: la sesión ya no
      // es útil; se descarta igual que si se hubiera cancelado a mitad.
      throw new Error('CANCELLED:during-materialization');
    }
    session.activeRequest = undefined;
    session.status = 'ready';
    const r2 = new sql.Request(pool);
    session.activeRequest = r2;
    try {
      const rs = await r2.query<{ total: number }>(`SELECT COUNT_BIG(*) AS total FROM ${temp}`);
      session.total = Number(rs.recordset[0].total);
    } finally {
      session.activeRequest = undefined;
    }
    session.lastUsedAt = Date.now();
    startSessionSweeper();          // FASE G: barrido periódico independiente
    return { sessionId, queryId: entry.id, total: session.total, createdAt: session.createdAt };
  } catch (e) {
    // FASE A: materialización cancelada o fallida → la sesión incompleta se
    // elimina SIEMPRE y su conexión dedicada se cierra (sin fugas).
    SESSIONS.delete(sessionId);
    await pool.close().catch(() => undefined);
    throw e;
  }
}

/** Página N del resultado YA materializado (lectura barata del temp). */
export async function sessionPage(
  sessionId: string,
  page: PageRequest,
): Promise<PagedResult> {
  const s = SESSIONS.get(sessionId);
  if (!s) throw new Error('La sesión de resultados expiró o no existe. Vuelva a ejecutar la consulta.');
  s.lastUsedAt = Date.now();
  const pageSize = Math.max(1, Math.min(page.pageSize || s.entry.pageSize, 5000));
  const pageNum = Math.max(1, page.page | 0);
  const offset = (pageNum - 1) * pageSize;
  const order = orderByFor(s.entry, page);

  const request = new sql.Request(s.pool);
  (request as unknown as { timeout: number }).timeout = s.entry.timeoutSeconds * 1000;
  s.activeRequest = request;
  const t0 = Date.now();
  try {
    const rs = await request.query<Record<string, unknown>>(`
SELECT ${selectColumns(s.entry)}, ROW_NUMBER() OVER (ORDER BY ${order}) AS __dxrow
FROM ${s.tempName}
ORDER BY ${order}
OFFSET ${offset} ROWS FETCH NEXT ${pageSize} ROWS ONLY;
`);
    const rows = rs.recordset.map((r: Record<string, unknown>) => {
      const out: Record<string, string | number | null> = {};
      for (const [k, v] of Object.entries(r)) {
        if (k === '__dxrow') continue;
        if (v === null) { out[k] = null; continue; }
        if (v instanceof Date) { out[k] = v.toISOString().slice(0, 10); continue; }
        // B3: las columnas exactas llegan como TEXTO exacto desde SQL.
        out[k] = v as string | number;
      }
      return out;
    });
    return {
      columns: s.entry.columns.map((c) => ({ name: c.name, sqlType: c.sqlType, decimal: c.decimal })),
      rows, total: s.total, page: pageNum, pageSize,
      elapsedMs: Date.now() - t0, sessionId,
    };
  } finally {
    s.activeRequest = undefined;
  }
}

/**
 * Exportación en bloques desde el temp YA materializado: cero
 * re-ejecuciones del CTE y cero re-materializaciones (B5/B8).
 */
export async function* sessionBatches(
  sessionId: string,
  pageSize = 5000,
): AsyncGenerator<Record<string, string | number | null>[]> {
  const s = SESSIONS.get(sessionId);
  if (!s) throw new Error('La sesión de resultados expiró o no existe.');
  let page = 1;
  for (;;) {
    const res = await sessionPage(sessionId, { page, pageSize });
    if (res.rows.length === 0) return;
    yield res.rows;
    if (res.rows.length < pageSize) return;
    page++;
  }
}

/**
 * Cancela la sesión: la petición SQL en curso (materialización, página o
 * bloque de exportación) se aborta de verdad con request.cancel() (B4).
 *
 * FASE A (ELECTRON-003): encuentra la sesión incluso mientras
 * beginSession() está materializando ('materializing'), porque la sesión
 * ahora se registra ANTES del primer request. Si la materialización ya
 * terminó pero la sesión nunca llegó a 'ready', marca cancelRequested para
 * que beginSession() la descarte al retomar el control.
 * Devuelve true si la sesión existía y se solicitó la cancelación.
 */
export function cancelSession(sessionId: string): boolean {
  const s = SESSIONS.get(sessionId);
  if (!s) return false;
  s.cancelRequested = true;            // idempotente y seguro en cualquier fase
  let cancelled = false;
  if (s.activeRequest) {
    try { s.activeRequest.cancel(); cancelled = true; } catch { /* ya terminó */ }
  }
  // 'materializing' sin request activo (conectando): beginSession() lo
  // detectará al llegar aquí la cancelación vía cancelRequested.
  return cancelled || s.status === 'materializing';
}

/** Cierra la sesión: DROP del temp + cierre de la conexión dedicada. */
export async function closeSession(sessionId: string): Promise<void> {
  const s = SESSIONS.get(sessionId);
  if (!s) return;
  SESSIONS.delete(sessionId);
  if (s.activeRequest) {
    try { s.activeRequest.cancel(); } catch { /* ya terminó */ }
  }
  try {
    await new sql.Request(s.pool).batch(`DROP TABLE IF EXISTS ${s.tempName};`);
  } catch { /* la conexión puede haber muerto */ }
  await s.pool.close().catch(() => undefined);
}

/** Cierra TODAS las sesiones (cierre de la aplicación: sin huérfanas). */
export async function closeAllSessions(): Promise<void> {
  const ids = [...SESSIONS.keys()];
  for (const id of ids) {
    await closeSession(id).catch(() => undefined);
  }
  stopSessionSweeper();
}

export function sessionInfo(sessionId: string): SessionInfo | null {
  const s = SESSIONS.get(sessionId);
  return s ? { sessionId: s.id, queryId: s.entry.id, total: s.total, createdAt: s.createdAt } : null;
}

/** Exposición para pruebas: sesiones vivas y su estado (sin pools). */
export function sessionsSnapshot(): Array<{ sessionId: string; status: string; total: number }> {
  return [...SESSIONS.values()].map((s) => ({
    sessionId: s.id, status: s.status, total: s.total,
  }));
}

/** Exposición para pruebas: barrido manual (mismo código que el timer). */
export async function sweepForTests(): Promise<void> {
  await sweepSessions();
}
