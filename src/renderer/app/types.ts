/** Tipos del renderer — reflejan exactamente la API del preload. */
// La API la expone el preload vía contextBridge; aquí solo su FORMA tipada.
export interface CatalogSummary {
  id: string; name: string; description: string; version: string;
  columns: { name: string; sqlType: string; decimal?: string }[];
  filters: { param: string; label: string; type: string }[];
  pageSize: number;
  origin: { view: string; excelConnection: string };
}
export interface ConnectionTestResult {
  ok: boolean;
  message: string;
  serverName?: string;
  database?: string;
  loginUser?: string;
  serverVersion?: string;
  elapsedMs?: number;
}

export interface ProfileView {
  name: string; server: string; instance?: string; port: number; database: string;
  auth: 'sql' | 'windows'; user?: string; encrypt: boolean;
  trustServerCertificate: boolean;
  connectionTimeoutSeconds: number; requestTimeoutMs: number;
  hasStoredPassword?: boolean;
}
export interface PagedResultView {
  columns: { name: string; sqlType: string; decimal?: string }[];
  rows: Record<string, string | number | null>[];
  total: number; page: number; pageSize: number; elapsedMs: number; sessionId: string;
}
export interface DxApi {
  catalog: { list: () => Promise<CatalogSummary[]>; sql: (id: string) => Promise<string> };
  connections: {
    list: () => Promise<ProfileView[]>;
    save: (p: ProfileView, pass?: string) => Promise<ProfileView>;
    remove: (name: string) => Promise<boolean>;
    setActive: (name: string) => Promise<boolean>;
    test: (name: string, pass?: string) => Promise<ConnectionTestResult>;
    state: () => Promise<{ connected: boolean; profile?: string; auth?: string }>;
    disconnect: () => Promise<void>;
  };
  query: {
    begin: (args: {
      sessionId: string; queryId: string; filters: Record<string, string | number | null>;
    }) => Promise<{ sessionId: string; queryId: string; total: number; createdAt: number }>;
    page: (args: {
      sessionId: string; page?: number; pageSize?: number;
      sortColumn?: string; sortDir?: 'asc' | 'desc';
    }) => Promise<PagedResultView>;
    cancel: (sessionId: string) => Promise<boolean>;
    close: (sessionId: string) => Promise<void>;
    export: (args: {
      sessionId: string; format: 'xlsx' | 'csv'; delim?: ';' | ',';
      filters: Record<string, string | number | null>;
    }) => Promise<{ ok: boolean; message: string; path?: string }>;
  };
}

declare global {
  interface Window { dx: DxApi }
}

/** Importes DECIMAL como texto exacto — formateo ES con miles. */
export function fmtImporte(v: string | number | null): string {
  if (v === null || v === undefined || v === '') return '—';
  const s = String(v);
  try {
    const [ent, dec] = s.split('.');
    const entFmt = ent.replace(/^(-?)(\d+)$/, (_, sig, d) =>
      sig + Number(d).toLocaleString('es-ES'));
    return dec ? `${entFmt},${dec}` : entFmt;
  } catch { return s; }
}
