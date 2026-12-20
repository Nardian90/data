/** Página Conexiones — Fase D: perfiles completos, secretos y prueba de conexión D4. */
import { useEffect, useState } from 'react';
import type { ConnectionTestResult, ProfileView } from '../app/types';

const VACIO: ProfileView = {
  name: '', server: '', instance: '', port: 1433, database: '',
  auth: 'sql', user: '', encrypt: false, trustServerCertificate: true,
  connectionTimeoutSeconds: 15, requestTimeoutMs: 180000,
};

export function Conexiones(): JSX.Element {
  const [perfiles, setPerfiles] = useState<ProfileView[]>([]);
  const [form, setForm] = useState<ProfileView>({ ...VACIO });
  const [password, setPassword] = useState('');
  const [msg, setMsg] = useState<{ text: string; kind: 'ok' | 'error' | 'info' } | null>(null);
  const [detalle, setDetalle] = useState<ConnectionTestResult | null>(null);
  const [ocupado, setOcupado] = useState(false);

  const refrescar = (): void => {
    void window.dx.connections.list().then((ps) => {
      setPerfiles(ps);
      void window.dx.connections.state().then((st) => {
        if (st.connected && st.profile) {
          setForm((f) => (f.name ? f : { ...(ps.find((p) => p.name === st.profile) ?? VACIO) }));
        }
      });
    });
  };
  useEffect(refrescar, []);

  const set = (k: keyof ProfileView, v: string | number | boolean): void =>
    setForm((f) => ({ ...f, [k]: v }));

  async function guardar(): Promise<void> {
    setMsg(null); setDetalle(null);
    if (form.auth === 'sql' && !form.user) {
      setMsg({ text: 'Autenticación SQL: indique el usuario.', kind: 'error' });
      return;
    }
    setOcupado(true);
    try {
      await window.dx.connections.save(form, password || undefined);
      setPassword('');
      setMsg({ text: 'Perfil guardado. La contraseña se cifra con DPAPI de Windows y nunca sale de la aplicación.', kind: 'ok' });
      refrescar();
    } catch (e) {
      setMsg({ text: `No se pudo guardar: ${String(e)}`, kind: 'error' });
    } finally { setOcupado(false); }
  }

  async function probar(p: ProfileView): Promise<void> {
    setOcupado(true); setMsg({ text: `Probando «${p.name}»…`, kind: 'info' }); setDetalle(null);
    try {
      const r = await window.dx.connections.test(p.name, p.hasStoredPassword ? undefined : password || undefined);
      setDetalle(r);
      setMsg({ text: r.ok ? '✓ Conexión establecida.' : `✗ ${r.message}`, kind: r.ok ? 'ok' : 'error' });
      refrescar();
    } catch (e) {
      setMsg({ text: String(e), kind: 'error' });
    } finally { setOcupado(false); }
  }

  async function activar(p: ProfileView): Promise<void> {
    await window.dx.connections.setActive(p.name);
    await probar(p);
  }

  return (
    // FASE F (ELECTRON-003): columnas adaptativas — en ventanas estrechas
    // (p.ej. 1366×768 con escalado 150% ⇒ área lógica ~853px) el bloque de
    // perfiles y el de detalle pasan a UNA columna; nunca controles cortados.
    <div style={{
      display: 'grid',
      gridTemplateColumns: 'repeat(auto-fit, minmax(min(420px, 100%), 1fr))',
      gap: 16,
    }}>
      <div className="dx-card">
        <h2 style={{ margin: '0 0 12px', fontSize: 14 }}>Perfil de conexión</h2>
        <div className="dx-grid-form">
          <div className="dx-field">
            <label>Nombre del perfil *</label>
            <input className="dx-input" value={form.name} onChange={(e) => set('name', e.target.value)} placeholder="Empresa / conexión" />
          </div>
          <div className="dx-field">
            <label>Servidor (IP o nombre) *</label>
            <input className="dx-input" value={form.server} onChange={(e) => set('server', e.target.value)} placeholder="192.168.26.200" />
          </div>
          <div className="dx-field">
            <label>Instancia (opcional)</label>
            <input className="dx-input" value={form.instance ?? ''} onChange={(e) => set('instance', e.target.value)} placeholder="SQLEXPRESS" />
          </div>
          <div className="dx-field">
            <label>Puerto</label>
            <input className="dx-input" type="number" value={form.port} onChange={(e) => set('port', Number(e.target.value) || 1433)} />
          </div>
          <div className="dx-field">
            <label>Base de datos (catálogo) *</label>
            <input className="dx-input" value={form.database} onChange={(e) => set('database', e.target.value)} placeholder="PacoCabrera" />
          </div>
          <div className="dx-field">
            <label>Autenticación</label>
            <select className="dx-select" value={form.auth}
              onChange={(e) => set('auth', e.target.value === 'windows' ? 'windows' : 'sql')}>
              <option value="sql">SQL Server (usuario y contraseña)</option>
              <option value="windows">Windows integrada (ODBC Driver 18)</option>
            </select>
          </div>
          <div className="dx-field">
            <label>User ID {form.auth === 'windows' && '(no aplica con Windows integrada)'}</label>
            <input className="dx-input" value={form.user ?? ''} disabled={form.auth === 'windows'}
              onChange={(e) => set('user', e.target.value)} placeholder="vrst_pub" />
          </div>
          <div className="dx-field">
            <label>
              Password {form.hasStoredPassword ? '(guardada — vacío = conservar)' : ''}
            </label>
            <input className="dx-input" type="password" value={password} disabled={form.auth === 'windows'}
              onChange={(e) => setPassword(e.target.value)} placeholder="••••••••" />
          </div>
          <div className="dx-field">
            <label>Cifrar conexión (Encrypt)</label>
            <select className="dx-select" value={form.encrypt ? 'si' : 'no'}
              onChange={(e) => set('encrypt', e.target.value === 'si')}>
              <option value="no">No</option>
              <option value="si">Sí</option>
            </select>
          </div>
          <div className="dx-field">
            <label>Confiar en certificado del servidor</label>
            <select className="dx-select" value={form.trustServerCertificate ? 'si' : 'no'}
              onChange={(e) => set('trustServerCertificate', e.target.value === 'si')}>
              <option value="no">No</option>
              <option value="si">Sí</option>
            </select>
          </div>
          <div className="dx-field">
            <label>Timeout de conexión (s)</label>
            <input className="dx-input" type="number" value={form.connectionTimeoutSeconds}
              onChange={(e) => set('connectionTimeoutSeconds', Number(e.target.value) || 15)} />
          </div>
          <div className="dx-field">
            <label>Timeout de consulta (s)</label>
            <input className="dx-input" type="number" value={Math.round(form.requestTimeoutMs / 1000)}
              onChange={(e) => set('requestTimeoutMs', (Number(e.target.value) || 180) * 1000)} />
          </div>
        </div>
        <div style={{ display: 'flex', gap: 10, marginTop: 16 }}>
          <button className="btn-primary" disabled={ocupado} onClick={() => void guardar()}>Guardar</button>
          <button className="btn-ghost" disabled={ocupado} onClick={() => { setForm({ ...VACIO }); setPassword(''); }}>Limpiar</button>
        </div>
        {msg && <p className={`dx-status-msg ${msg.kind}`}>{msg.text}</p>}
        {detalle?.ok && (
          <div className="dx-card" style={{ marginTop: 10, background: 'var(--surface-alt)' }}>
            <b>Prueba de conexión</b>
            <table style={{ fontSize: 12.5, borderCollapse: 'collapse', width: '100%' }}>
              <tbody>
                <tr><td style={{ color: 'var(--text-secondary)' }}>Servidor</td><td>{detalle.serverName}</td></tr>
                <tr><td style={{ color: 'var(--text-secondary)' }}>Base de datos</td><td>{detalle.database}</td></tr>
                <tr><td style={{ color: 'var(--text-secondary)' }}>Autenticado como</td><td>{detalle.loginUser}</td></tr>
                <tr><td style={{ color: 'var(--text-secondary)' }}>Versión SQL Server</td><td>{detalle.serverVersion}</td></tr>
                <tr><td style={{ color: 'var(--text-secondary)' }}>Tiempo</td><td>{detalle.elapsedMs} ms</td></tr>
              </tbody>
            </table>
          </div>
        )}
      </div>

      <div className="dx-card">
        <h2 style={{ margin: '0 0 12px', fontSize: 14 }}>Perfiles guardados</h2>
        {perfiles.length === 0 && <div className="dx-empty">Sin perfiles todavía.</div>}
        {perfiles.map((p) => (
          <div key={p.name} style={{
            display: 'flex', alignItems: 'center', gap: 10, padding: '10px 0',
            borderBottom: '1px solid var(--border)',
          }}>
            <div style={{ flex: 1, minWidth: 0 }}>
              <div style={{ fontWeight: 600 }}>{p.name}</div>
              <div style={{ fontSize: 12, color: 'var(--text-secondary)', whiteSpace: 'nowrap', overflow: 'hidden', textOverflow: 'ellipsis' }}>
                {p.server}{p.instance ? `\\${p.instance}` : ''}:{p.port} · {p.database} · {' '}
                {p.auth === 'windows' ? 'Windows integrada' : `SQL: ${p.user ?? ''}`}
                {p.hasStoredPassword ? ' · 🔒' : ''}
              </div>
            </div>
            <button className="btn-ghost" onClick={() => void activar(p)}>Conectar</button>
            <button className="btn-ghost" onClick={() => { setForm(p); setPassword(''); }}>Editar</button>
            <button className="btn-ghost" style={{ color: 'var(--danger)' }}
              onClick={() => {
                if (window.confirm(`¿Eliminar el perfil «${p.name}» y su contraseña guardada?`)) {
                  void window.dx.connections.remove(p.name).then(refrescar);
                }
              }}>✕</button>
          </div>
        ))}
        <p style={{ fontSize: 12, color: 'var(--text-secondary)', marginTop: 12 }}>
          Cada perfil guarda sus propias credenciales cifradas con DPAPI (safeStorage de Electron).
          Con «Windows integrada», el usuario y la contraseña no se usan. Se recomienda una
          cuenta de SQL Server de <b>solo lectura</b>.
        </p>
      </div>
    </div>
  );
}
