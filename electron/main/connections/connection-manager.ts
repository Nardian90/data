/**
 * DataExtractor — Gestión de conexiones SQL Server (Fase D, ELECTRON-002).
 *
 * D1: perfiles COMPLETOS por empresa: servidor/instancia, puerto, catálogo,
 *     autenticación SQL o Windows integrada, usuario, contraseña, cifrado de
 *     transporte, confianza de certificado, timeout de conexión y de petición.
 * D2: secretos SOLO en el proceso principal, cifrados con safeStorage (DPAPI
 *     en Windows); fail-closed (sin DPAPI no se persisten); se conservan al
 *     editar sin tocar la contraseña; se destruyen al eliminar el perfil;
 *     jamás viajan al renderer (ni en list() ni en logs ni en errores).
 * D4: connect() ejecuta una consulta de solo lectura de identidad:
 *     DB_NAME(), SUSER_SNAME(), SYSTEM_USER, @@SERVERNAME, @@VERSION — y
 *     reporta el tiempo empleado; errores traducidos a mensajes accionables.
 *
 * Autenticación Windows integrada: msnodesqlv8 + ODBC Driver 18 (Tedious no
 * la soporta); dependencia opcional con diagnóstico explícito si falta.
 */
import * as fs from 'node:fs';
import * as path from 'node:path';
import { app, safeStorage } from 'electron';
import sql from 'mssql';

export type AuthMode = 'sql' | 'windows';

export interface ConnectionProfile {
  name: string;
  server: string;
  /** Instancia nombrada opcional (se une al servidor como SVR\INSTANCIA). */
  instance?: string;
  port: number;
  database: string;
  auth: AuthMode;
  user?: string;                       // solo auth=sql
  encrypt: boolean;
  trustServerCertificate: boolean;
  /** Timeout de conexión (s) y de ejecución de consultas (ms). */
  connectionTimeoutSeconds: number;
  requestTimeoutMs: number;
  /** Secreto cifrado (base64 de safeStorage) — NUNCA sale del main. */
  encryptedPassword?: string;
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
    store = { profiles: [] };   // primera ejecución o fichero corrupto: estado limpio
  }
}

function persist(): void {
  fs.mkdirSync(path.dirname(storePath()), { recursive: true });
  const tmp = storePath() + '.tmp';
  fs.writeFileSync(tmp, JSON.stringify(store, null, 2));   // atómico: tmp + rename
  fs.renameSync(tmp, storePath());
}

/** Vista de perfil para el renderer: SIN el secreto (D2). */
export function listProfiles(): ConnectionProfile[] {
  return store.profiles.map((p) => ({ ...p, encryptedPassword: undefined }));
}

/** Guarda/actualiza un perfil. Contraseña vacía = conservar la anterior (D2). */
export function upsertProfile(p: ConnectionProfile, plainPassword?: string): ConnectionProfile {
  if (!p.name?.trim()) throw new Error('El perfil necesita un nombre.');
  if (!p.server?.trim()) throw new Error('Indique el servidor.');
  if (!p.database?.trim()) throw new Error('Indique la base de datos.');
  if (p.auth === 'sql' && !p.user?.trim()) throw new Error('Autenticación SQL: indique el usuario.');
  const existing = store.profiles.find((x) => x.name === p.name);
  const next: ConnectionProfile = {
    ...p,
    user: p.auth === 'windows' ? undefined : p.user,
  };
  if (plainPassword !== undefined && plainPassword !== '') {
    if (!safeStorage.isEncryptionAvailable()) {
      // FASE E — FAIL-CLOSED explícito: sin backend seguro (DPAPI), NO se
      // persiste la contraseña ni en claro ni cifrada, y NO se informa de
      // éxito engañoso: el guardado del SECRETO falla con error claro. El
      // resto del perfil sí se guarda: la conexión seguirá pidiendo la
      // contraseña en cada uso (modo temporal, sin persistencia).
      throw new Error(
        'Almacenamiento seguro no disponible en este equipo (DPAPI/safeStorage). ' +
        'La contraseña NO se ha guardado. Configure la conexión de nuevo en cada ' +
        'sesión o active el cifrado del sistema (Windows Data Protection).',
      );
    }
    next.encryptedPassword = safeStorage.encryptString(plainPassword).toString('base64');
    next.hasStoredPassword = true;
  } else if (existing?.encryptedPassword) {
    next.encryptedPassword = existing.encryptedPassword;   // conserva al editar (D2)
    next.hasStoredPassword = true;
  } else {
    next.hasStoredPassword = !!next.encryptedPassword;
  }
  store.profiles = [
    ...store.profiles.filter((x) => x.name !== p.name),
    { ...next, encryptedPassword: next.encryptedPassword },
  ];
  if (!store.active) store.active = p.name;
  persist();
  return { ...next, encryptedPassword: undefined };
}

/** Elimina el perfil Y su secreto asociado (D2). */
export function deleteProfile(name: string): void {
  store.profiles = store.profiles
    .filter((x) => x.name !== name)
    .map((x) => (x.name === name ? { ...x, encryptedPassword: undefined } : x));
  if (store.active === name) store.active = store.profiles[0]?.name;
  persist();
}

export function setActive(name: string): void {
  if (!store.profiles.some((p) => p.name === name)) throw new Error('Perfil inexistente');
  store.active = name;
  persist();
}

/**
 * FASE E (ELECTRON-003): escapa un valor para connectionString ODBC.
 * Los caracteres {} ; y = rompen o inyectan parámetros en la cadena ODBC;
 * ODBC exige envolver el valor entre llaves y duplicar las llaves internas
 * ({ → {{). Así ningún carácter configurable del perfil (servidor, base,
 * instancia, usuario) puede escapar de su parámetro.
 */
function odbcEscape(value: string): string {
  return '{' + value.replace(/}/g, '}}') + '}';
}

function buildConfig(p: ConnectionProfile, password: string | null): sql.config {
  const serverConInstancia = p.instance?.trim()
    ? `${p.server}\\${p.instance.trim()}`
    : p.server;
  const common = {
    server: serverConInstancia,
    port: p.port || 1433,
    database: p.database,
    connectionTimeout: Math.max(1, p.connectionTimeoutSeconds || 15) * 1000,
    requestTimeout: p.requestTimeoutMs || 180000,
    options: {
      encrypt: p.encrypt,
      trustServerCertificate: p.trustServerCertificate,
    },
  };
  if (p.auth === 'windows') {
    // Windows integrada: msnodesqlv8 + ODBC Driver 18 (Tedious no la soporta).
    // FASE E: Encrypt y TrustServerCertificate SIEMPRE explícitos — ODBC 18
    // cifra por defecto (Encrypt=yes), por lo que omitirlos cuando el
    // usuario desactiva el cifrado dejaría la conexión cifrada contra su
    // voluntad. Ahora la opción visual y el comportamiento coinciden.
    return {
      ...common,
      driver: 'msnodesqlv8' as never,
      connectionString:
        `Server=${odbcEscape(serverConInstancia)},${p.port};` +
        `Database=${odbcEscape(p.database)};` +
        `Trusted_Connection=yes;Driver={ODBC Driver 18 for SQL Server};` +
        `Encrypt=${p.encrypt ? 'yes' : 'no'};` +
        `TrustServerCertificate=${p.trustServerCertificate ? 'yes' : 'no'};`,
    } as unknown as sql.config;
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

export interface TestResult {
  ok: boolean;
  message: string;
  /** Detalles de identidad (D4) — sin datos sensibles. */
  serverName?: string;
  database?: string;
  loginUser?: string;
  serverVersion?: string;
  elapsedMs?: number;
}

export async function connect(
  name: string,
  interactivePassword?: string,
): Promise<TestResult> {
  const p = store.profiles.find((x) => x.name === name);
  if (!p) return { ok: false, message: `No existe el perfil «${name}»` };
  await disconnect();
  const pass = interactivePassword ?? storedPassword(p);
  if (p.auth === 'sql' && !pass) {
    return {
      ok: false,
      message: 'Falta la contraseña del perfil (no guardada o el almacenamiento seguro no está disponible).',
    };
  }
  const t0 = Date.now();
  try {
    const cfg = buildConfig(p, p.auth === 'sql' ? pass : null);
    pool = await new sql.ConnectionPool(cfg).connect();
    poolAuth = p.auth;
    // D4: identidad real de la sesión con SELECT de solo lectura.
    const r = await pool.request().query<{
      db: string; login: string; sysuser: string; ver: string; srv: string;
    }>(`SELECT DB_NAME() AS db, SUSER_SNAME() AS login, SYSTEM_USER AS sysuser,
               @@VERSION AS ver, @@SERVERNAME AS srv;`);
    const row = r.recordset[0];
    store.active = name;
    persist();
    return {
      ok: true,
      message: 'Conexión establecida.',
      serverName: String(row.srv),
      database: String(row.db),
      loginUser: String(row.login),
      serverVersion: String(row.ver).split('\n')[0],
      elapsedMs: Date.now() - t0,
    };
  } catch (e) {
    pool = null; poolAuth = null;
    return { ok: false, message: traducirError(e, p), elapsedMs: Date.now() - t0 };
  }
}

/** Errores frecuentes de SQL Server traducidos a mensajes comprensibles. */
function traducirError(e: unknown, p: ConnectionProfile): string {
  const msg = e instanceof Error ? `${e.message} ${(e as { code?: string }).code ?? ''}` : String(e);
  if (/msnodesqlv8|ODBC Driver/i.test(msg)) {
    return 'La autenticación de Windows requiere Microsoft ODBC Driver 18 for SQL Server. ' +
      'Descárguelo desde learn.microsoft.com/sql/connect/odbc y reintente, o use autenticación SQL.';
  }
  if (/ENOTFOUND|EAI_AGAIN/i.test(msg)) {
    return `No se pudo resolver el servidor «${p.server}». Compruebe el nombre o IP.`;
  }
  if (/ETIMEDOUT|ESOCKET|ECONNREFUSED/i.test(msg)) {
    return `Sin ruta TCP a ${p.server}:${p.port}. Compruebe el puerto, el firewall y que SQL Server acepte conexiones remotas.`;
  }
  if (/Login failed|18456/i.test(msg)) {
    return 'Usuario o contraseña incorrectos para SQL Server.';
  }
  if (/password|expired/i.test(msg)) {
    return 'La contraseña del usuario ha expirado o es inválida.';
  }
  if (/Cannot open database|4064/i.test(msg)) {
    return `La base de datos «${p.database}» no existe o el usuario no tiene acceso.`;
  }
  if (/self-signed|certificate|SELF/i.test(msg)) {
    return 'El certificado del servidor no es de confianza. Active «Confiar en certificado del servidor» si su red lo permite.';
  }
  return msg.slice(0, 300);
}

export async function disconnect(): Promise<void> {
  if (pool) { try { await pool.close(); } catch { /* noop */ } pool = null; poolAuth = null; }
}

export function activePool(): sql.ConnectionPool | null {
  return pool;
}

export function connectionState(): { connected: boolean; profile?: string; auth?: AuthMode } {
  return { connected: !!pool?.connected, profile: store.active, auth: poolAuth ?? undefined };
}
