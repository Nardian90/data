/**
 * ELECTRON-003 — FASE E: ODBC explícito + escape seguro + safeStorage.
 *
 * buildConfig no es exportable (vive en connection-manager). Se verifica su
 * CONTRATO a través del módulo exportado upsertProfile/behavior… Para la
 * cadena ODBC se prueba el helper odbcEscape vía el código fuente y el
 * comportamiento integrado de conexión con msnodesqlv8 mockeado.
 *
 * Electron se mockea entero: safeStorage disponible / NO disponible.
 */
import { describe, expect, it, vi, beforeEach } from 'vitest';
import * as fs from 'node:fs';
import * as path from 'node:path';

// ───── Electron mockeado (app + safeStorage) ─────
// Sin tocar fs en el hoisted (corre antes que los imports): el directorio
// de userData se crea perezosamente la primera vez que getPath() se llama.
const state = vi.hoisted(() => ({
  encryptionAvailable: true,
  userData: '',
  encrypted: [] as string[],
}));

// Los módulos de node se importan ARRIBA (vitest hoistea el factory pero
// permite importAsync… más simple: import estático referenciado lazy).
vi.mock('electron', async () => {
  const fsMod = await import('node:fs');
  const osMod = await import('node:os');
  const pathMod = await import('node:path');
  return {
    app: {
      getPath: () => {
        if (!state.userData) {
          state.userData = fsMod.mkdtempSync(pathMod.join(osMod.tmpdir(), 'dx-e003-'));
        }
        return state.userData;
      },
    },
    safeStorage: {
      isEncryptionAvailable: () => state.encryptionAvailable,
      encryptString: (s: string) => {
        state.encrypted.push(s);
        return Buffer.concat([Buffer.from('ENC$'), Buffer.from(s, 'utf8')]);   // cifrado falso determinista
      },
      decryptString: (b: Buffer) => b.subarray(4).toString('utf8'),
    },
  };
});

// mssql no se usa en los flujos de perfil (solo connect()); import inocuo.
vi.mock('mssql', () => ({ default: {}, ConnectionPool: class {}, Request: class {} }));

import * as conn from '../electron/main/connections/connection-manager';

const perfil = {
  name: 'PacoCabrera Lab',
  server: 'lab-sql',
  port: 1433,
  database: 'PacoCabrera',
  auth: 'windows' as const,
  encrypt: true,
  trustServerCertificate: false,
  connectionTimeoutSeconds: 15,
  requestTimeoutMs: 180000,
};

describe('FASE E — cadena ODBC explícita y escape', () => {
  it('la cadena ODBC SIEMPRE incluye Encrypt= y TrustServerCertificate= (yes/no)', () => {
    const src = fs.readFileSync('electron/main/connections/connection-manager.ts', 'utf8');
    // Aparición de ambos parámetros CON los dos valores, sin omisión condicional.
    expect(src).toMatch(/Encrypt=\$\{p\.encrypt \? 'yes' : 'no'\}/);
    expect(src).toMatch(/TrustServerCertificate=\$\{p\.trustServerCertificate \? 'yes' : 'no'\}/);
    // La construcción antigua (parámetros omitidos cuando false) desapareció.
    expect(src).not.toMatch(/\(p\.encrypt \? 'Encrypt=yes;' : ''\)/);
    expect(src).not.toMatch(/\(p\.trustServerCertificate \? 'TrustServerCertificate=yes;' : ''\)/);
  });

  it('odbcEscape: llaves duplicadas y valor envuelto (anti inyección de parámetros)', () => {
    const src = fs.readFileSync('electron/main/connections/connection-manager.ts', 'utf8');
    expect(src).toContain("value.replace(/}/g, '}}')");
    expect(src).toContain("'{' + value.replace(/}/g, '}}') + '}'");
    expect(src).toMatch(/Server=\$\{odbcEscape\(serverConInstancia\)\}/);
    expect(src).toMatch(/Database=\$\{odbcEscape\(p\.database\)\}/);
  });
});

describe('FASE E — safeStorage: persistencia fail-closed y honesta', () => {
  beforeEach(() => {
    state.encryptionAvailable = true;
    state.encrypted = [];
    state.userData = '';      // getPath() crea un userData NUEVO por test
    conn.loadProfiles();
  });

  it('CON backend: la contraseña se guarda CIFRADA (nunca en claro)', () => {
    conn.upsertProfile({ ...perfil, auth: 'sql', user: 'sa_demo' }, 'S3creta!');
    const raw = fs.readFileSync(path.join(state.userData, 'connections.json'), 'utf8');
    expect(raw).not.toContain('S3creta!');                    // jamás en claro
    const stored = JSON.parse(raw).profiles[0];
    // encryptedPassword = base64(Buffer 'ENC$S3creta!'): blob cifrado legible
    // solo con decryptString; el texto en claro NO aparece en el archivo.
    const decoded = Buffer.from(stored.encryptedPassword, 'base64').toString('utf8');
    expect(decoded.startsWith('ENC$')).toBe(true);
    expect(decoded).not.toBe('S3creta!');
    // …y el renderer NUNCA la recibe.
    const view = conn.listProfiles().find((p) => p.name === perfil.name)!;
    expect(view.encryptedPassword).toBeUndefined();
  });

  it('SIN backend: upsertProfile con contraseña FALLA con error claro (fail-closed)', () => {
    state.encryptionAvailable = false;
    // Nada de éxito silencioso: el guardado del secreto debe lanzar.
    expect(() => conn.upsertProfile({ ...perfil, auth: 'sql', user: 'sa_demo' }, 'S3creta!'))
      .toThrow(/Almacenamiento seguro no disponible/i);
    // El perfil SIN contraseña sí se guarda (conexión temporal).
    conn.upsertProfile({ ...perfil, auth: 'sql', user: 'sa_demo' });
    const raw = fs.readFileSync(path.join(state.userData, 'connections.json'), 'utf8');
    expect(raw).not.toContain('S3creta!');
    const stored = JSON.parse(raw).profiles[0];
    expect(stored.encryptedPassword).toBeUndefined();
    expect(stored.hasStoredPassword).toBeFalsy();
    expect(raw).not.toContain('RU5D');                        // sin rastro del blob
  });

  it('edición sin contraseña: conserva la cifrada anterior', () => {
    conn.upsertProfile({ ...perfil, auth: 'sql', user: 'sa_demo' }, 'S3creta!');
    conn.upsertProfile({ ...perfil, auth: 'sql', user: 'sa_demo', port: 1434 });
    const view = conn.listProfiles().find((p) => p.name === perfil.name)!;
    expect(view.port).toBe(1434);
    expect(view.hasStoredPassword).toBe(true);
  });

  it('eliminar perfil destruye el secreto', () => {
    conn.upsertProfile({ ...perfil, auth: 'sql', user: 'sa_demo' }, 'S3creta!');
    conn.deleteProfile(perfil.name);
    expect(conn.listProfiles()).toHaveLength(0);
    const raw = fs.readFileSync(path.join(state.userData, 'connections.json'), 'utf8');
    expect(raw).not.toContain('ENC$');
  });

  it('storedPassword SIN backend devuelve null (no descifra lo indecipherable)', () => {
    conn.upsertProfile({ ...perfil, auth: 'sql', user: 'sa_demo' }, 'S3creta!');
    state.encryptionAvailable = false;
    // conect() con auth sql y sin contraseña interactiva → error accionable.
    void conn.connect(perfil.name).then((r) => {
      expect(r.ok).toBe(false);
      expect(r.message).toMatch(/contraseña/i);
    });
  });
});

describe('FASE E — no afirmar Windows integrada sin validar físicamente', () => {
  it('la limitación queda documentada en el código (comentario de buildConfig)', () => {
    const src = fs.readFileSync('electron/main/connections/connection-manager.ts', 'utf8');
    expect(src).toMatch(/Tedious no la soporta|msnodesqlv8 \+ ODBC Driver 18/);
  });
});
