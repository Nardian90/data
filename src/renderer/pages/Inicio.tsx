/** Página Inicio — estado de conexión y accesos a las 8 consultas. */
import { useEffect, useState } from 'react';
import { navigate } from '../stores/app-store';
import type { CatalogSummary } from '../app/types';

export function Inicio(): JSX.Element {
  const [catalogo, setCatalogo] = useState<CatalogSummary[]>([]);
  const [conn, setConn] = useState<{ connected: boolean; profile?: string; auth?: string }>({ connected: false });

  useEffect(() => {
    void window.dx.catalog.list().then(setCatalogo);
    void window.dx.connections.state().then(setConn);
  }, []);

  return (
    <div>
      <div className="dx-kpis">
        <div className="dx-kpi">
          <div className="k-label">Estado</div>
          <div className="k-value" style={{ color: conn.connected ? 'var(--accent)' : 'var(--danger)' }}>
            {conn.connected ? 'Conectado' : 'Sin conexión'}
          </div>
        </div>
        <div className="dx-kpi">
          <div className="k-label">Perfil activo</div>
          <div className="k-value" style={{ fontSize: 16 }}>{conn.profile ?? '—'}</div>
        </div>
        <div className="dx-kpi">
          <div className="k-label">Autenticación</div>
          <div className="k-value" style={{ fontSize: 16 }}>
            {conn.auth === 'windows' ? 'Windows integrada' : conn.auth === 'sql' ? 'SQL Server' : '—'}
          </div>
        </div>
        <div className="dx-kpi">
          <div className="k-label">Consultas del catálogo</div>
          <div className="k-value">{catalogo.length}</div>
        </div>
      </div>

      {!conn.connected && (
        <div className="dx-card" style={{ marginBottom: 16 }}>
          <p style={{ margin: '0 0 12px' }}>
            Configure la conexión a su servidor SQL Server (VERSAT) para comenzar.
            Las consultas se ejecutan directamente contra las tablas de su base,
            sin necesidad de vistas personalizadas.
          </p>
          <button className="btn-primary" onClick={() => navigate.to('conexiones')}>
            Configurar conexión
          </button>
        </div>
      )}

      <h2 style={{ fontSize: 14, color: 'var(--text-secondary)', margin: '18px 0 10px' }}>
        Informes disponibles (motor propio, SQL autocontenido)
      </h2>
      <div className="dx-kpis">
        {catalogo.map((c) => (
          <div key={c.id} className="dx-kpi" style={{ cursor: 'pointer' }}
               onClick={() => navigate.to(`consulta:${c.id}`)}>
            <div className="k-label">{c.origin.excelConnection.split(' ').slice(-1)[0]}</div>
            <div style={{ fontWeight: 600, marginTop: 6 }}>{c.name}</div>
            <div style={{ fontSize: 12, color: 'var(--text-secondary)', marginTop: 6 }}>
              {c.columns.length} columnas · v{c.version}
            </div>
          </div>
        ))}
      </div>
    </div>
  );
}
