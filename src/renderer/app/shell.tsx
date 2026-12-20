/** Shell: sidebar + topbar + routing simple entre páginas. */
import { useEffect, useState } from 'react';
import { navigate, useDxState } from '../stores/app-store';
import type { CatalogSummary } from './types';
import { Inicio } from '../pages/Inicio';
import { Conexiones } from '../pages/Conexiones';
import { Catalogo } from '../pages/Catalogo';
import { Consulta } from '../pages/Consulta';

export function Shell(): JSX.Element {
  const st = useDxState();
  const [catalogo, setCatalogo] = useState<CatalogSummary[]>([]);
  const [conn, setConn] = useState<{ connected: boolean; profile?: string; auth?: string }>({ connected: false });

  useEffect(() => {
    void window.dx.catalog.list().then(setCatalogo);
    const tick = () => void window.dx.connections.state().then(setConn);
    tick();
    const id = setInterval(tick, 4000);
    return () => clearInterval(id);
  }, []);

  const page = st.page;
  const consultaId = page.startsWith('consulta:') ? page.slice('consulta:'.length) : null;

  return (
    <div className="dx-shell">
      <aside className="dx-sidebar">
        <div className="dx-logo">
          <div className="dx-logo-mark">DX</div>
          <div className="dx-logo-name">DataExtractor</div>
        </div>
        <nav className="dx-nav">
          <button className={`dx-nav-item ${page === 'inicio' ? 'active' : ''}`} onClick={() => navigate.to('inicio')}>
            🏠 Inicio
          </button>
          <button className={`dx-nav-item ${page === 'conexiones' ? 'active' : ''}`} onClick={() => navigate.to('conexiones')}>
            🔌 Conexiones
          </button>
          <div className="dx-nav-section">Consultas</div>
          {catalogo.map((c) => (
            <button
              key={c.id}
              className={`dx-nav-item ${consultaId === c.id ? 'active' : ''}`}
              onClick={() => navigate.to(`consulta:${c.id}`)}
            >
              {c.name}
            </button>
          ))}
        </nav>
        <div className="dx-conn-badge" title={conn.connected ? `Perfil: ${conn.profile ?? ''}` : 'Sin conexión'}>
          <span className={`dx-dot ${conn.connected ? 'on' : ''}`} />
          {conn.connected ? conn.profile ?? 'Conectado' : 'Sin conexión'}
        </div>
      </aside>
      <main className="dx-main">
        <header className="dx-topbar">
          <h1>
            {page === 'inicio' && 'Inicio'}
            {page === 'conexiones' && 'Conexiones SQL Server'}
            {page === 'catalogo' && 'Catálogo de consultas'}
            {consultaId && (catalogo.find((c) => c.id === consultaId)?.name ?? 'Consulta')}
          </h1>
          <span style={{ flex: 1 }} />
          <button className="btn-ghost" onClick={navigate.toggleTheme}>
            {st.theme === 'dark' ? '☀ Claro' : '🌙 Oscuro'}
          </button>
        </header>
        <div className="dx-content">
          {page === 'inicio' && <Inicio />}
          {page === 'conexiones' && <Conexiones />}
          {page === 'catalogo' && <Catalogo />}
          {consultaId && <Consulta id={consultaId} />}
        </div>
      </main>
    </div>
  );
}
