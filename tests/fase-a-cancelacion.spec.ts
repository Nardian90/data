/**
 * ELECTRON-003 — FASE A: cancelación DURANTE la materialización.
 *
 * Prueba determinista con un fake del driver mssql que reproduce el ciclo
 * real de beginSession(): la sesión 'materializing' debe estar registrada
 * ANTES del primer request, cancelSession() debe devolver true, el
 * request.cancel() debe invocarse, beginSession() debe terminar en estado
 * cancelado y la sesión+pool deben limpiarse (sin fugas).
 *
 * Regla 9 de la misión: una prueba que permita que la consulta termine
 * normalmente sin cancelarse NO puede pasar aquí — el fake exige la
 * interrupción: si el batch no recibe cancel(), el test FALLA.
 */
import { describe, it, expect, vi, beforeEach } from 'vitest';

/**
 * Driver mssql FALSO — todo dentro del factory de vi.mock (vitest hoistea
 * los factories por encima de los imports: nada de variables top-level).
 * Registra cada invocación para que el test EXIJA la interrupción real.
 */
const registry = vi.hoisted(() => ({
  batchStarted: 0,      // batch() arrancados
  cancelOnBatch: 0,     // request.cancel() reales
  poolClosed: 0,         // pool.close()
  batchCompletes: [] as Array<(err: Error | null) => void>,
}));

vi.mock('mssql', () => {
  class FakeRequest {
    cancelled = false;
    constructor(public pool: unknown) {}
    batch(sqlText: string): Promise<unknown> {
      registry.batchStarted++;
      // Los DROP TABLE de closeSession() resuelven enseguida (limpieza);
      // SOLO la materialización queda pendiente hasta cancel()/complete.
      if (/^\s*DROP TABLE/i.test(sqlText)) {
        return Promise.resolve({ recordset: [] });
      }
      return new Promise((resolve, reject) => {
        registry.batchCompletes.push((err) => {
          if (err) reject(err);
          else resolve({ recordset: [] });
        });
      });
    }
    query<T>(): Promise<{ recordset: T[] }> {
      return Promise.resolve({ recordset: [{ total: 0 } as unknown as T] });
    }
    cancel(): boolean {
      this.cancelled = true;
      registry.cancelOnBatch++;
      // Tedious: cancel() provoca el error "Canceled." en la petición en curso.
      const cb = registry.batchCompletes.shift();
      if (cb) cb(new Error('Canceled.'));
      return true;
    }
  }
  class FakePool {
    closed = false;
    constructor(public config: unknown) {}
    async connect(): Promise<FakePool> { return this; }
    async close(): Promise<void> { registry.poolClosed++; this.closed = true; }
    request(): FakeRequest { return new FakeRequest(this); }
  }
  const mod = {
    ConnectionPool: FakePool as unknown as never,
    Request: FakeRequest as unknown as never,
    // Tipos de parámetro usados por filters.ts (bindParams).
    Date: {}, Int: {}, NVarChar: (n: number) => ({ n }),
  };
  return { default: mod, ...mod };
});

// El catálogo se carga por id → se mockea su registro SQL.
const ENTRY_SQL = vi.hoisted(() =>
  'WITH cte_resultado AS (SELECT 1 AS Importe) SELECT * FROM cte_resultado;');

const entry = vi.hoisted(() => ({
  id: 'test-cancel',
  name: 'Consulta de cancelación',
  description: '',
  version: '1',
  origin: 'laboratorio',
  timeoutSeconds: 30,
  pageSize: 100,
  columns: [
    { name: 'Importe', sqlType: 'decimal(38,10)', decimal: 'exact' },
    { name: 'Empresa', sqlType: 'nvarchar(100)' },
  ],
  filters: [] as never[],
  sqlFile: 'test-cancel.sql',
  sortable: [] as string[],
})) as unknown as import('../electron/main/sql/catalog-registry').CatalogEntry;

vi.mock('../electron/main/sql/catalog-registry', () => ({
  loadSql: () => ENTRY_SQL,
}));

// Módulo bajo prueba DESPUÉS de mockear el driver.
import * as engine from '../electron/main/query-engine/engine';


// eslint-disable-next-line @typescript-eslint/no-explicit-any
function basePool(): any {
  return { config: { server: 'lab', options: {} }, connected: true };
}

describe('FASE A — cancelación durante la materialización (determinista)', () => {
  beforeEach(() => {
    registry.batchStarted = 0;
    registry.cancelOnBatch = 0;
    registry.poolClosed = 0;
    registry.batchCompletes = [];
  });

  it('la sesión pendiente está registrada ANTES de que arranque la materialización', async () => {
    const beginPromise = engine.beginSession(basePool() as never, entry, {}, 'sess-a1');
    // En cuanto beginSession alcanza el batch, la sesión 'materializing'
    // YA existe en el mapa (FASE A: registro previo).
    await vi.waitFor(() => {
      const snap = engine.sessionsSnapshot();
      expect(snap).toHaveLength(1);
      expect(snap[0].status).toBe('materializing');
    });
    // Deja terminar el batch para limpiar el estado del test.
    const cb = registry.batchCompletes.shift();
    cb?.(null);
    await beginPromise;
    expect(engine.sessionsSnapshot()[0].status).toBe('ready');
    await engine.closeAllSessions();
  });

  it('cancelSession() durante el batch: true, request.cancel() real y estado CANCELLED propagado', async () => {
    const beginPromise = engine.beginSession(basePool() as never, entry, {}, 'sess-a2');
    // Espera a que la petición esté ACTIVA (batch en vuelo).
    await vi.waitFor(() => { expect(registry.batchStarted).toBe(1); });
    // La sesión pendiente ya es visible…
    expect(engine.sessionsSnapshot().some((s) => s.sessionId === 'sess-a2' && s.status === 'materializing')).toBe(true);

    // …y se cancela MIENTRAS beginSession() sigue en el await del batch.
    const ok = engine.cancelSession('sess-a2');
    expect(ok).toBe(true);                       // exige devolver true
    expect(registry.cancelOnBatch).toBe(1);         // exige request.cancel() REAL

    // beginSession() DEBE terminar en estado cancelado (error Canceled.).
    await expect(beginPromise).rejects.toThrow(/Cancel/i);
    // La sesión incompleta se elimina y su pool se cierra (sin fugas).
    expect(engine.sessionsSnapshot()).toHaveLength(0);
    expect(registry.poolClosed).toBe(1);
  });

  it('una cancelación tardía NO afecta a otra consulta: id distinto → false', async () => {
    const beginPromise = engine.beginSession(basePool() as never, entry, {}, 'sess-a3');
    await vi.waitFor(() => { expect(registry.batchStarted).toBe(1); });
    // Cancelar una sesión INEXISTENTE no toca la activa.
    expect(engine.cancelSession('otra-sesion-que-no-existe')).toBe(false);
    expect(registry.cancelOnBatch).toBe(0);         // ningún request.cancel()
    const cb = registry.batchCompletes.shift();
    cb?.(null);                                 // la consulta termina normal
    const info = await beginPromise;
    expect(info.total).toBe(0);                  // no fue cancelada
    expect(engine.sessionsSnapshot()[0].status).toBe('ready');
    await engine.closeAllSessions();
  });

  it('cancelación JUSTO tras terminar el batch: la sesión se descarta igualmente', async () => {
    const beginPromise = engine.beginSession(basePool() as never, entry, {}, 'sess-a4');
    await vi.waitFor(() => { expect(registry.batchStarted).toBe(1); });
    const cb = registry.batchCompletes.shift();
    cb?.(null);                                 // batch termina…
    engine.cancelSession('sess-a4');            // …pero la cancel llegó antes del 'ready'
    // beginSession detecta cancelRequested y descarta la sesión.
    await expect(beginPromise).rejects.toThrow(/CANCELLED|Cancel/i);
    expect(engine.sessionsSnapshot()).toHaveLength(0);
    expect(registry.poolClosed).toBe(1);
  });
});

describe('FASE G — sweeper periódico y ciclo de vida', () => {
  beforeEach(() => {
    registry.batchStarted = 0;
    registry.poolClosed = 0;
    registry.batchCompletes = [];
  });

  it('el sweeper NO cierra sesiones con petición activa', async () => {
    const beginPromise = engine.beginSession(basePool() as never, entry, {}, 'sess-g1');
    await vi.waitFor(() => { expect(registry.batchStarted).toBe(1); });
    const before = registry.poolClosed;
    // El sweeper dispara con la sesión 'materializing' + request activo.
    await engine.sweepForTests();
    // La sesión sigue viva y el batch NO se ha cerrado por debajo.
    expect(engine.sessionsSnapshot().some((s) => s.sessionId === 'sess-g1')).toBe(true);
    expect(registry.poolClosed).toBe(before);
    const cb = registry.batchCompletes.shift();
    cb?.(null);
    await beginPromise;
    await engine.closeAllSessions();
  });

  it('closeAllSessions() cierra TODO y detiene el sweeper', async () => {
    const p1 = engine.beginSession(basePool(), entry, {}, 'sess-g2');
    await vi.waitFor(() => { expect(registry.batchStarted).toBe(1); });
    const cb = registry.batchCompletes.shift();
    cb?.(null);
    await p1;
    expect(engine.sessionsSnapshot()).toHaveLength(1);
    await engine.closeAllSessions();
    expect(engine.sessionsSnapshot()).toHaveLength(0);
    expect(registry.poolClosed).toBeGreaterThanOrEqual(1);
  });
});
