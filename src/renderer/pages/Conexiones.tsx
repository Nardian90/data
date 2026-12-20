/** Página Conexiones — perfiles SQL Server (SQL / Windows integrada), prueba y activación. */
import { useEffect, useState } from 'react';
import type { ProfileView } from '../app/types';

const VACIO: ProfileView = {
  name: '', server: '', port: 1433, database: '',
  auth: 'sql', user: '', encrypt: true, trustServerCertificate: true,
};

export function Conexiones(): JSX.Element {
  const [perfiles, setPerfiles] = useState<ProfileView[]>([]);
  const [form, setForm] = useState<ProfileView>({ ...VACIO });
  const [password, setPassword] = useState('');
  const [msg, setMsg] = useState<{ text: string; kind: 'ok' | 'error' | 'info' } | null>(null);
  const [ocupado, setOcupado] = useState(false);

  const refrescar = (): void => {
    void window.dx.connections.list().then(setPerfiles);
  };
  useEffect(refrescar, []);

  const set = (k: keyof ProfileView, v: string | number | boolean): void =>
    setForm((f) => ({ ...f, [k]: v }));

  async function guardar(): Promise<void> {
    setMsg(null);
    if (!form.name || !form.server || !form.database) {
      setMsg({ text: 'Complete nombre, servidor y base de datos.', kind: 'error' });
      return;
    }
    setOcupado(true);
    try {
      await window.dx.connections.save(form, password || undefined);
      setPassword('');
      setMsg({ text: 'Perfil guardado. La contraseña se cifra con las credenciales de Windows (DPAPI).', kind: 'ok' });
      refrescar();
    } catch (e) {
      setMsg({ text: `No se pudo guardar: ${String(e)}`, kind: 'error' });
    } finally { setOcupado(false); }
  }

  async function probar(p: ProfileView): Promise<void> {
    setOcupado(true); setMsg({ text: `Probando «${p.name}»…`, kind: 'info' });
    try {
      const r = await window.dx.connections.test(p.name, p.hasStoredPassword ? undefined : password || undefined);
      setMsg({ text: r.ok ? `✓ ${r.message} ${r.serverVersion ?? ''}` : `✗ ${r.message}`, kind: r.ok ? 'ok' : 'error' });
      refrescar();
    } finally { setOcupado(false); }
  }

  async function activar(p: ProfileView): Promise<void> {
    await window.dx.connections.setActive(p.name);
    await probar(p);
  }

  return (
    <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: 16 }}>
      <div className="dx-card">
        <h2 style={{ margin: '0 0 12px', fontSize: 14 }}>Nuevo / editar perfil</h2>
        <div className="dx-grid-form">
          <div className="dx-field">
            <label>Nombre del perfil</label>
            <input className="dx-input" value={form.name} onChange={(e) => set('name', e.target.value)} placeholder="Producción" />
          </div>
          <div className="dx-field">
            <label>Servidor (instancia)</label>
            <input className="dx-input" value={form.server} onChange={(e) => set('server', e.target.value)} placeholder="SRVST\INSTANCIA" />
          </div>
          <div className="dx-field">
            <label>Puerto</label>
            <input className="dx-input" type="number" value={form.port} onChange={(e) => set('port', Number(e.target.value) || 1433)} />
          </div>
          <div className="dx-field">
            <label>Base de datos</label>
            <input className="dx-input" value={form.database} onChange={(e) => set('database', e.target.value)} placeholder="MiBase_VERSAT" />
          </div>
          <div className="dx-field">
            <label>Autenticación</label>
            <select className="dx-select" value={form.auth}
              onChange={(e) => set('auth', e.target.value === 'windows' ? 'windows' : 'sql')}>
              <option value="sql">SQL Server (usuario y contraseña)</option>
              <option value="windows">Windows integrada (requiere ODBC Driver 18)</option>
            </select>
          </div>
          {form.auth === 'sql' && (
            <>
              <div className="dx-field">
                <label>Usuario</label>
                <input className="dx-input" value={form.user ?? ''} onChange={(e) => set('user', e.target.value)} />
              </div>
              <div className="dx-field">
                <label>Contraseña {form.hasStoredPassword && '(guardada — dejar vacía para conservar)'}</label>
                <input className="dx-input" type="password" value={password} onChange={(e) => setPassword(e.target.value)} />
              </div>
            </>
          )}
        </div>
        <div style={{ display: 'flex', gap: 10, marginTop: 16 }}>
          <button className="btn-primary" disabled={ocupado} onClick={() => void guardar()}>Guardar</button>
          <button className="btn-ghost" disabled={ocupado} onClick={() => setForm({ ...VACIO })}>Limpiar</button>
        </div>
        {msg && <p className={`dx-status-msg ${msg.kind}`}>{msg.text}</p>}
      </div>

      <div className="dx-card">
        <h2 style={{ margin: '0 0 12px', fontSize: 14 }}>Perfiles guardados</h2>
        {perfiles.length === 0 && <div className="dx-empty">Sin perfiles todavía.</div>}
        {perfiles.map((p) => (
          <div key={p.name} style={{
            display: 'flex', alignItems: 'center', gap: 10, padding: '10px 0',
            borderBottom: '1px solid var(--border)',
          }}>
            <div style={{ flex: 1 }}>
              <div style={{ fontWeight: 600 }}>{p.name}</div>
              <div style={{ fontSize: 12, color: 'var(--text-secondary)' }}>
                {p.server},{p.port} · {p.database} · {p.auth === 'windows' ? 'Windows integrada' : `SQL: ${p.user ?? ''}`}
                {p.hasStoredPassword ? ' · 🔒' : ''}
              </div>
            </div>
            <button className="btn-ghost" onClick={() => void activar(p)}>Conectar</button>
            <button className="btn-ghost" onClick={() => { setForm(p); }}>Editar</button>
            <button className="btn-ghost" style={{ color: 'var(--danger)' }}
              onClick={() => { void window.dx.connections.remove(p.name).then(refrescar); }}>✕</button>
          </div>
        ))}
        <p style={{ fontSize: 12, color: 'var(--text-secondary)', marginTop: 12 }}>
          Las contraseñas se cifran con DPAPI de Windows y nunca salen de la aplicación.
          Se recomienda usar una cuenta de SQL Server de <b> solo lectura</b>.
        </p>
      </div>
    </div>
  );
}
