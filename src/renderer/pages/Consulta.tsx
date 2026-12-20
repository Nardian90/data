/** Página Consulta — filtros, ejecución, tabla virtualizada, paginación y exportación. */
import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import type { CatalogSummary, PagedResultView } from '../app/types';
import { fmtImporte } from '../app/types';

const ROW_H = 33;

export function Consulta({ id }: { id: string }): JSX.Element {
  const [meta, setMeta] = useState<CatalogSummary | null>(null);
  const [filtros, setFiltros] = useState<Record<string, string | number | null>>({});
  const [res, setRes] = useState<PagedResultView | null>(null);
  const [cargando, setCargando] = useState(false);
  const [msg, setMsg] = useState<string | null>(null);
  const [page, setPage] = useState(1);
  const [sort, setSort] = useState<{ col: string; dir: 'asc' | 'desc' } | null>(null);
  const [verSql, setVerSql] = useState(false);
  const cancelRef = useRef<string | null>(null);

  useEffect(() => {
    void window.dx.catalog.list().then((cs) => {
      const m = cs.find((c) => c.id === id) ?? null;
      setMeta(m);
      setFiltros({});
      setRes(null); setPage(1); setSort(null);
    });
  }, [id]);

  const ejecutar = useCallback(async (p = 1): Promise<void> => {
    if (!meta) return;
    setCargando(true); setMsg(null);
    try {
      const r = await window.dx.query.run({
        queryId: id, filters: filtros, page: p, pageSize: meta.pageSize,
        sortColumn: sort?.col, sortDir: sort?.dir,
      });
      cancelRef.current = r.queryId;
      setRes(r);
      setPage(p);
      if (r.rows.length === 0) setMsg('La consulta no devolvió filas con los filtros aplicados.');
    } catch (e) {
      setMsg(String(e));
    } finally { setCargando(false); }
  }, [meta, id, filtros, sort]);

  const totals = useMemo(() => {
    if (!res || !meta) return null;
    const out: Record<string, number> = {};
    for (const c of meta.columns) {
      if (c.decimal !== 'exact') continue;
      let s = 0;
      for (const r of res.rows) {
        const v = r[c.name];
        if (typeof v === 'number') s += v;
        else if (typeof v === 'string' && v !== '') s += Number(v);
      }
      out[c.name] = s;
    }
    return out;
  }, [res, meta]);

  if (!meta) return <div className="dx-empty">Consulta no encontrada.</div>;

  const pages = Math.max(1, Math.ceil((res?.total ?? 0) / meta.pageSize));
  const isNum = (c: { sqlType: string; decimal?: string }) =>
    c.decimal === 'exact' || /int|decimal|numeric|money|float|date/i.test(c.sqlType);

  return (
    <div>
      <p style={{ color: 'var(--text-secondary)', marginTop: 0 }}>{meta.description}</p>

      {/* Filtros */}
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
          <button className="btn-primary" disabled={cargando} onClick={() => void ejecutar(1)}>
            {cargando ? 'Ejecutando…' : 'Ejecutar'}
          </button>
          {cargando && (
            <button className="btn-ghost" onClick={() => cancelRef.current && void window.dx.query.cancel(cancelRef.current)}>
              Cancelar
            </button>
          )}
          {res && (
            <>
              <button className="btn-ghost" disabled={cargando}
                onClick={() => void window.dx.query.export({ queryId: id, filters: filtros, format: 'xlsx' })
                  .then((r) => setMsg(r.ok ? `Exportado: ${r.path}` : r.message))}>
                Exportar Excel
              </button>
              <button className="btn-ghost" disabled={cargando}
                onClick={() => void window.dx.query.export({ queryId: id, filters: filtros, format: 'csv' })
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
        {msg && <p className="dx-status-msg">{msg}</p>}
      </div>

      {verSql && (
        <div className="dx-card" style={{ marginBottom: 14 }}>
          <pre style={{ margin: 0, fontSize: 11.5, overflowX: 'auto', maxHeight: 340 }}>
            {`-- ${meta.name} (v${meta.version}) — origen: ${meta.origin.view}\n`}
            cargando…
          </pre>
        </div>
      )}
      {verSql && <SqlViewer id={id} />}

      {/* Resultados */}
      {cargando && <div className="dx-empty"><div className="dx-spinner" /></div>}
      {!cargando && res && (
        <>
          <div className="dx-kpis" style={{ gridTemplateColumns: 'repeat(auto-fit, minmax(150px,1fr))' }}>
            <div className="dx-kpi"><div className="k-label">Filas (total)</div>
              <div className="k-value">{res.total.toLocaleString('es-ES')}</div></div>
            <div className="dx-kpi"><div className="k-label">Tiempo</div>
              <div className="k-value">{(res.elapsedMs / 1000).toFixed(2)} s</div></div>
            <div className="dx-kpi"><div className="k-label">Página</div>
              <div className="k-value">{page} / {pages}</div></div>
            {totals && Object.entries(totals).slice(0, 3).map(([k, v]) => (
              <div className="dx-kpi" key={k}><div className="k-label">Σ {k}</div>
                <div className="k-value" style={{ fontSize: 16 }}>{fmtImporte(String(v))}</div></div>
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
                          onClick={() => setSort((s) => ({ col: c.name, dir: s?.col === c.name && s.dir === 'asc' ? 'desc' : 'asc' }))}>
                          {c.name}{sort?.col === c.name ? (sort.dir === 'asc' ? ' ▲' : ' ▼') : ''}
                        </th>
                      ))}
                    </tr>
                  </thead>
                  <tbody>
                    {res.rows.map((r, i) => (
                      <tr key={i} style={{ height: ROW_H }}>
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
                <button className="btn-ghost" disabled={page <= 1} onClick={() => void ejecutar(page - 1)}>◀ Anterior</button>
                <span>Página {page} de {pages} · {res.total.toLocaleString('es-ES')} filas · {res.rows.length} en pantalla</span>
                <span style={{ flex: 1 }} />
                <button className="btn-ghost" disabled={page >= pages} onClick={() => void ejecutar(page + 1)}>Siguiente ▶</button>
              </div>
            </div>
          )}
        </>
      )}
      {!cargando && !res && (
        <div className="dx-empty">
          Pulse <b>Ejecutar</b> para lanzar la consulta contra la conexión activa.<br />
          <span style={{ fontSize: 12 }}>Filtros opcionales; exportación sin truncamiento desde el botón correspondiente.</span>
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
