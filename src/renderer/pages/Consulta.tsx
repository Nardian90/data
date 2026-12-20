/** Página Consulta — sesiones B4/B6: filtros, tabla, paginación, totales decimales, export. */
import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import type { CatalogSummary, PagedResultView } from '../app/types';
import { fmtImporte } from '../app/types';
import Decimal from 'decimal.js';

export function Consulta({ id }: { id: string }): JSX.Element {
  const [meta, setMeta] = useState<CatalogSummary | null>(null);
  const [filtros, setFiltros] = useState<Record<string, string | number | null>>({});
  const [res, setRes] = useState<PagedResultView | null>(null);
  const [totalSQL, setTotalSQL] = useState<number | null>(null);   // total del conjunto (SQL)
  const [estado, setEstado] = useState<'idle' | 'ejecutando' | 'cancelando' | 'listo' | 'error'>('idle');
  const [msg, setMsg] = useState<string | null>(null);
  const [page, setPage] = useState(1);
  const [sort, setSort] = useState<{ col: string; dir: 'asc' | 'desc' } | null>(null);
  const [verSql, setVerSql] = useState(false);
  // B4: sessionId generado ANTES de ejecutar; guardado al instante para el botón Cancelar.
  const sessionRef = useRef<string | null>(null);

  useEffect(() => {
    setMeta(null); setRes(null); setTotalSQL(null); setMsg(null); setEstado('idle');
    sessionRef.current = null;
    void window.dx.catalog.list().then((cs) => {
      setMeta(cs.find((c) => c.id === id) ?? null);
      setFiltros({});
      setPage(1); setSort(null);
    });
    return () => { // cerrar sesión al desmontar
      if (sessionRef.current) void window.dx.query.close(sessionRef.current);
    };
  }, [id]);

  const ejecutar = useCallback(async (): Promise<void> => {
    if (!meta) return;
    const sessionId = crypto.randomUUID();   // B4: ANTES de iniciar la ejecución
    sessionRef.current = sessionId;
    setEstado('ejecutando'); setMsg(null); setRes(null); setTotalSQL(null);
    try {
      // 1) materializa la sesión (el botón Cancelar YA puede actuar sobre este id)
      const info = await window.dx.query.begin({ sessionId, queryId: id, filters: filtros });
      setTotalSQL(info.total);
      // 2) primera página
      const r = await window.dx.query.page({
        sessionId, page: 1, pageSize: meta.pageSize,
        sortColumn: sort?.col, sortDir: sort?.dir,
      });
      setRes(r); setPage(1);
      setEstado('listo');
      if (r.rows.length === 0) setMsg('La consulta no devolvió filas con los filtros aplicados.');
    } catch (e) {
      const es = String(e);
      setEstado('error');
      setMsg(es.includes('Canceled') || es.includes('cancel')
        ? 'Consulta cancelada por el usuario.'
        : es);
      sessionRef.current = null;
    }
  }, [meta, id, filtros, sort]);

  const irAPagina = useCallback(async (p: number): Promise<void> => {
    const sid = sessionRef.current;
    if (!sid || !meta) return;
    setEstado('ejecutando');
    try {
      const r = await window.dx.query.page({
        sessionId: sid, page: p, pageSize: meta.pageSize,
        sortColumn: sort?.col, sortDir: sort?.dir,
      });
      setRes(r); setPage(p); setEstado('listo');
    } catch (e) {
      setEstado('error'); setMsg(String(e));
    }
  }, [meta, sort]);

  const cancelar = useCallback((): void => {
    const sid = sessionRef.current;
    if (sid) {
      setEstado('cancelando');
      void window.dx.query.cancel(sid);
    }
  }, []);

  // B6: totales de la PÁGINA con Decimal.js (nunca Number para dinero)
  const totalsPagina = useMemo(() => {
    if (!res || !meta) return null;
    const out: Record<string, string> = {};
    for (const c of meta.columns) {
      if (c.decimal !== 'exact') continue;
      let s = new Decimal('0');
      let hay = false;
      for (const r of res.rows) {
        const v = r[c.name];
        if (typeof v === 'string' && v !== '') { s = s.plus(new Decimal(v)); hay = true; }
        else if (typeof v === 'number') { s = s.plus(new Decimal(String(v))); hay = true; }
      }
      if (hay) out[c.name] = s.toString();
    }
    return out;
  }, [res, meta]);

  if (!meta) return <div className="dx-empty">Consulta no encontrada.</div>;

  const pages = Math.max(1, Math.ceil((totalSQL ?? 0) / meta.pageSize));
  const isNum = (c: { sqlType: string; decimal?: string }) =>
    c.decimal === 'exact' || /int|decimal|numeric|money|date/i.test(c.sqlType);

  return (
    <div>
      <p style={{ color: 'var(--text-secondary)', marginTop: 0 }}>{meta.description}</p>

      <div className="dx-card" style={{ marginBottom: 14 }}>
        <div className="dx-grid-form">
          {meta.filters.map((f) => (
            <div className="dx-field" key={f.param}>
              <label>{f.label}</label>
              {f.type === 'date' ? (
                <input className="dx-input" type="date"
                  onChange={(e) => setFiltros((fs) => ({ ...fs, [f.param]: e.target.value || null }))} />
              ) : f.type === 'int' ? (
                <input className="dx-input" type="number"
                  onChange={(e) => setFiltros((fs) => ({ ...fs, [f.param]: e.target.value === '' ? null : Number(e.target.value) }))} />
              ) : (
                <input className="dx-input"
                  onChange={(e) => setFiltros((fs) => ({ ...fs, [f.param]: e.target.value || null }))} />
              )}
            </div>
          ))}
        </div>
        <div style={{ display: 'flex', gap: 10, marginTop: 12 }}>
          <button className="btn-primary" disabled={estado === 'ejecutando' || estado === 'cancelando'}
                  onClick={() => void ejecutar()}>
            {estado === 'ejecutando' ? 'Ejecutando…' : estado === 'cancelando' ? 'Cancelando…' : 'Ejecutar'}
          </button>
          {(estado === 'ejecutando' || estado === 'cancelando') && (
            <button className="btn-ghost" onClick={cancelar} disabled={estado === 'cancelando'}>
              Cancelar
            </button>
          )}
          {res && estado === 'listo' && sessionRef.current && (
            <>
              <button className="btn-ghost"
                onClick={() => void window.dx.query.export({ sessionId: sessionRef.current!, format: 'xlsx', filters: filtros })
                  .then((r) => setMsg(r.ok ? `Exportado: ${r.path}` : r.message))}>
                Exportar Excel
              </button>
              <button className="btn-ghost"
                onClick={() => void window.dx.query.export({ sessionId: sessionRef.current!, format: 'csv', filters: filtros })
                  .then((r) => setMsg(r.ok ? `Exportado: ${r.path}` : r.message))}>
                Exportar CSV
              </button>
            </>
          )}
          <span style={{ flex: 1 }} />
          <button className="btn-ghost" onClick={() => setVerSql(!verSql)}>
            {verSql ? 'Ocultar SQL' : 'Ver SQL'}
          </button>
        </div>
        {msg && <p className={`dx-status-msg ${estado === 'error' ? 'error' : ''}`}>{msg}</p>}
      </div>

      {verSql && <SqlViewer id={id} />}

      {estado === 'ejecutando' && <div className="dx-empty"><div className="dx-spinner" /></div>}
      {estado === 'listo' && res && (
        <>
          <div className="dx-kpis" style={{ gridTemplateColumns: 'repeat(auto-fit, minmax(min(150px, 100%), 1fr))' }}>
            <div className="dx-kpi"><div className="k-label">Filas del conjunto (SQL)</div>
              <div className="k-value">{(totalSQL ?? 0).toLocaleString('es-ES')}</div></div>
            <div className="dx-kpi"><div className="k-label">Tiempo de página</div>
              <div className="k-value">{(res.elapsedMs / 1000).toFixed(2)} s</div></div>
            <div className="dx-kpi"><div className="k-label">Página</div>
              <div className="k-value">{page} / {pages}</div></div>
            {totalsPagina && Object.entries(totalsPagina).slice(0, 3).map(([k, v]) => (
              <div className="dx-kpi" key={k}><div className="k-label">Σ página · {k}</div>
                <div className="k-value" style={{ fontSize: 16 }}>{fmtImporte(v)}</div></div>
            ))}
          </div>

          {res.rows.length === 0 ? (
            <div className="dx-empty">Sin resultados con los filtros indicados.</div>
          ) : (
            <div className="dx-tablewrap">
              <div style={{ overflow: 'auto', maxHeight: 'calc(100vh - 320px)' }}>
                <table className="dx-table">
                  <thead>
                    <tr>
                      {meta.columns.map((c) => (
                        <th key={c.name}
                          onClick={() => { setSort((s) => ({ col: c.name, dir: s?.col === c.name && s.dir === 'asc' ? 'desc' : 'asc' })); }}>
                          {c.name}{sort?.col === c.name ? (sort.dir === 'asc' ? ' ▲' : ' ▼') : ''}
                        </th>
                      ))}
                    </tr>
                  </thead>
                  <tbody>
                    {res.rows.map((r, i) => (
                      <tr key={i}>
                        {meta.columns.map((c) => {
                          const v = r[c.name];
                          return (
                            <td key={c.name} className={isNum(c) ? 'num' : ''}
                                title={v === null ? 'NULL' : String(v)}>
                              {c.decimal === 'exact' ? fmtImporte(v as string | null)
                                : v === null || v === '' ? '—' : String(v)}
                            </td>
                          );
                        })}
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
              <div className="dx-pager">
                <button className="btn-ghost" disabled={page <= 1} onClick={() => void irAPagina(page - 1)}>◀ Anterior</button>
                <span>Página {page} de {pages} · {(totalSQL ?? 0).toLocaleString('es-ES')} filas del conjunto · {res.rows.length} en esta página</span>
                <span style={{ flex: 1 }} />
                <button className="btn-ghost" disabled={page >= pages} onClick={() => void irAPagina(page + 1)}>Siguiente ▶</button>
              </div>
            </div>
          )}
        </>
      )}
      {estado === 'idle' && !res && (
        <div className="dx-empty">
          Pulse <b>Ejecutar</b> para lanzar la consulta contra la conexión activa.<br />
          <span style={{ fontSize: 12 }}>Los totales Σ corresponden a la página visible; el total del conjunto lo calcula SQL Server.</span>
        </div>
      )}
    </div>
  );
}

function SqlViewer({ id }: { id: string }): JSX.Element {
  const [sqlText, setSql] = useState('…');
  useEffect(() => { void window.dx.catalog.sql(id).then(setSql); }, [id]);
  return (
    <div className="dx-card" style={{ marginBottom: 14 }}>
      <pre style={{ margin: 0, fontSize: 11.5, overflowX: 'auto', maxHeight: 320 }}>{sqlText}</pre>
    </div>
  );
}
