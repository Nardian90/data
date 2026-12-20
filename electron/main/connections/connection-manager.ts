/**
 * DataExtractor — Gestión de conexiones SQL Server (Electron Main).
 *
 * Dos modos de autenticación:
 *  1. SQL Server (usuario/contraseña) — driver `mssql` (Tedious). Soportado en
 *     cualquier Windows/Linux.
 *  2. Windows integrada (Trusted Connection) — driver `msnodesqlv8` vía ODBC
 *     Driver 18. REQUISITO EXTERNO documentado (README): ODBC Driver 18 for
 *     SQL Server instalado. Tedious NO soporta autenticación integrada; el
 *     libro histórico Excel usa Windows integrada → requisito cubierto por
 *     msnodesqlv8 como dependencia opcional con degradación explícita y
 *     mensaje de error accionable si falta el controlador.
 *
 * Credenciales: cifradas con Electron safeStorage (DPAPI en Windows).
 * FAIL-CLOSED: si safeStorage no está disponible, NO se persiste el secreto
 * (el perfil se guarda sin contraseña y el usuario la reintroduce).
 * Las contraseñas NUNCA salen del main process (IPC solo expone nombres).
 */
import * as fs from 'node:fs';
import * as path from 'node:path';
import { app, safeStorage } from 'electron';
import sql from 'mssql';

export type AuthMode = 'sql' | 'windows';

export interface ConnectionProfile {
  name: string;
  server: string;
  port: number;
  database: string;
  auth: AuthMode;
  user?: string;            // solo auth=sql
  encrypt: boolean;
  trustServerCertificate: boolean;
  /** Blob cifrado de la contraseña (safeStorage) — nunca en claro. */
  encryptedPassword?: string; // base64
  hasStoredPassword?: boolean;
}

interface Store {
  profiles: ConnectionProfile[];
  active?: string;
}

let store: Store = { profiles: [] };
let pool: sql.ConnectionPool | null = null;
let poolAuth: AuthMode | null = null;

function storePath(): string {
  return path.join(app.getPath('userData'), 'connections.json');
}

export function loadProfiles(): void {
  try {
    store = JSON.parse(fs.readFileSync(storePath(), 'utf8'));
  } catch {
    store = { profiles: [] };   // archivo nuevo o corrupto: perfil limpio (no crash)
  }
}

function persist(): void {
  fs.mkdirSync(path.dirname(storePath()), { recursive: true });
  const tmp = storePath() + '.tmp';
  fs.writeFileSync(tmp, JSON.stringify(store, null, 2));   // atómico: temp + rename
  fs.renameSync(tmp, storePath());
}

export function listProfiles(): ConnectionProfile[] {
  // Nunca expone la contraseña (ni el blob) al renderer.
  return store.profiles.map((p) => ({ ...p, encryptedPassword: undefined }));
}

export function upsertProfile(p: ConnectionProfile, plainPassword?: string): ConnectionProfile {
  const existing = store.profiles.find((x) => x.name === p.name);
  const next: ConnectionProfile = { ...p };
  if (plainPassword !== undefined && plainPassword !== '') {
    if (!safeStorage.isEncryptionAvailable()) {
      // FAIL-CLOSED: sin DPAPI no se guarda el secreto; el perfil funciona con
      // contraseña reintroducida en la sesión.
      next.encryptedPassword = undefined;
      next.hasStoredPassword = false;
    } else {
      next.encryptedPassword = safeStorage
        .encryptString(plainPassword)
        .toString('base64');
      next.hasStoredPassword = true;
    }
  } else if (existing?.encryptedPassword) {
    next.encryptedPassword = existing.encryptedPassword;   // conserva la guardada
    next.hasStoredPassword = true;
  }
  store.profiles = [
    ...store.profiles.filter((x) => x.name !== p.name),
    { ...next, user: next.auth === 'windows' ? undefined : next.user },
  ];
  if (!store.active) store.active = p.name;
  persist();
  return { ...next, encryptedPassword: undefined };
}

export function deleteProfile(name: string): void {
  store.profiles = store.profiles.filter((x) => x.name !== name);
  if (store.active === name) store.active = store.profiles[0]?.name;
  persist();
}

export function setActive(name: string): void {
  if (!store.profiles.some((p) => p.name === name)) throw new Error('Perfil inexistente');
  store.active = name;
  persist();
}

function buildConfig(p: ConnectionProfile, password: string | null): sql.config {
  const common = {
    server: p.server,
    port: p.port,
    database: p.database,
    options: {
      encrypt: p.encrypt,
      trustServerCertificate: p.trustServerCertificate,
    },
    requestTimeout: 180_000,
  };
  if (p.auth === 'windows') {
    return {
      ...common,
      driver: 'msnodesqlv8' as never,      // Trusted Connection por ODBC
      connectionString:
        `Server=${p.server},${p.port};Database=${p.database};` +
        `Trusted_Connection=yes;Driver={ODBC Driver 18 for SQL Server};` +
        (p.encrypt ? 'Encrypt=yes;' : '') +
        (p.trustServerCertificate ? 'TrustServerCertificate=yes;' : ''),
    } as sql.config;
  }
  return { ...common, user: p.user, password: password ?? undefined } as sql.config;
}

function storedPassword(p: ConnectionProfile): string | null {
  if (!p.encryptedPassword) return null;
  if (!safeStorage.isEncryptionAvailable()) return null;   // fail-closed
  try {
    return safeStorage.decryptString(Buffer.from(p.encryptedPassword, 'base64'));
  } catch {
    return null;                                          // blob corrupto: pedir de nuevo
  }
}

/** Conecta el pool activo. Devuelve diagnóstico amigable. */
export async function connect(name: string, interactivePassword?: string): Promise<{ ok: boolean; message: string; serverVersion?: string }> {
  const p = store.profiles.find((x) => x.name === name);
  if (!p) return { ok: false, message: `No existe el perfil «${name}»` };
  await disconnect();
  const pass = interactivePassword ?? storedPassword(p) ?? (p.auth === 'sql' ? '' : null);
  if (p.auth === 'sql' && !pass) {
    return { ok: false, message: 'Falta la contraseña del perfil (no guardada o no disponible).' };
  }
  try {
    const cfg = buildConfig(p, p.auth === 'sql' ? pass : null);
    pool = await new sql.ConnectionPool(cfg).connect();
    poolAuth = p.auth;
    const v = await pool.request().query<{ v: string }>('SELECT @@VERSION AS v');
    store.active = name;
    persist();
    return { ok: true, message: 'Conexión establecida.', serverVersion: String(v.recordset[0].v).split('\n')[0] };
  } catch (e) {
    pool = null; poolAuth = null;
    const msg = e instanceof Error ? e.message : String(e);
    if (/msnodesqlv8|ODBC Driver/i.test(msg)) {
      return {
        ok: false,
        message:
          'Autenticación de Windows requiere el controlador ODBC Driver 18 for SQL Server ' +
          'y el módulo msnodesqlv8. Instale ODBC Driver 18 desde microsoft.com/odbc y reintente.',
      };
    }
    return { ok: false, message: msg };
  }
}

export async function disconnect(): Promise<void> {
  if (pool) { try { await pool.close(); } catch { /* noop */ } pool = null; poolAuth = null; }
}

export function activePool(): sql.ConnectionPool | null {
  return pool;
}

export function connectionState(): { connected: boolean; profile?: string; auth?: AuthMode } {
  return {
    connected: !!pool?.connected,
    profile: store.active,
    auth: poolAuth ?? undefined,
  };
}
