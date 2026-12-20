/** Página Catálogo — visión global de las 8 consultas del motor. */
import { useEffect, useState } from 'react';
import { navigate } from '../stores/app-store';
import type { CatalogSummary } from '../app/types';

export function Catalogo(): JSX.Element {
  const [cs, setCs] = useState<CatalogSummary[]>([]);
  useEffect(() => { void window.dx.catalog.list().then(setCs); }, []);
  return (
    <div>
      <p style={{ color: 'var(--text-secondary)' }}>
        Todas las consultas viven dentro de la aplicación como SQL autocontenido
        (CTEs contra tablas físicas VERSAT): su base de datos no necesita vistas
        personalizadas. Cada entrada declara columnas, filtros, paginación y versión.
      </p>
      <div className="dx-tablewrap">
        <table className="dx-table">
          <thead><tr><th>Consulta</th><th>Origen histórico</th><th>Columnas</th><th>Versión</th><th>Descripción</th></tr></thead>
          <tbody>
            {cs.map((c) => (
              <tr key={c.id} style={{ cursor: 'pointer' }} onClick={() => navigate.to(`consulta:${c.id}`)}>
                <td style={{ fontWeight: 600 }}>{c.name}</td>
                <td>{c.origin.excelConnection}</td>
                <td className="num">{c.columns.length}</td>
                <td>v{c.version}</td>
                <td style={{ maxWidth: 420, whiteSpace: 'normal' }}>{c.description}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  );
}
