/**
 * DataExtractor — Puente preload tipado (contextBridge).
 * Única superficie de la API hacia el renderer: canales de la whitelist,
 * sin Node, sin internals de Electron, sin acceso a filesystem/red/SQL.
 */
import { contextBridge, ipcRenderer } from 'electron';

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

const api = {
  catalog: {
    list: (): Promise<CatalogSummary[]> => ipcRenderer.invoke('dx:catalog:list'),
    sql: (id: string): Promise<string> => ipcRenderer.invoke('dx:catalog:sql', id),
  },
  connections: {
    list: (): Promise<ProfileView[]> => ipcRenderer.invoke('dx:connections:list'),
    save: (p: ProfileView, pass?: string): Promise<ProfileView> =>
      ipcRenderer.invoke('dx:connections:save', p, pass),
    remove: (name: string): Promise<boolean> => ipcRenderer.invoke('dx:connections:delete', name),
    setActive: (name: string): Promise<boolean> => ipcRenderer.invoke('dx:connections:setActive', name),
    test: (name: string, pass?: string): Promise<ConnectionTestResult> =>
      ipcRenderer.invoke('dx:connections:test', name, pass),
    state: (): Promise<{ connected: boolean; profile?: string; auth?: string }> =>
      ipcRenderer.invoke('dx:connections:state'),
    disconnect: (): Promise<void> => ipcRenderer.invoke('dx:connections:disconnect'),
  },
  query: {
    // B4: el sessionId lo genera el renderer ANTES de ejecutar → cancelable
    // desde el primer milisegundo.
    begin: (args: {
      sessionId: string; queryId: string; filters: Record<string, string | number | null>;
    }): Promise<{ sessionId: string; queryId: string; total: number; createdAt: number }> =>
      ipcRenderer.invoke('dx:query:begin', args),
    page: (args: {
      sessionId: string; page?: number; pageSize?: number;
      sortColumn?: string; sortDir?: 'asc' | 'desc';
    }): Promise<PagedResultView> => ipcRenderer.invoke('dx:query:page', args),
    cancel: (sessionId: string): Promise<boolean> => ipcRenderer.invoke('dx:query:cancel', sessionId),
    close: (sessionId: string): Promise<void> => ipcRenderer.invoke('dx:query:close', sessionId),
    export: (args: {
      sessionId: string; format: 'xlsx' | 'csv'; delim?: ';' | ',';
      filters: Record<string, string | number | null>;
    }): Promise<{ ok: boolean; message: string; path?: string }> =>
      ipcRenderer.invoke('dx:query:export', args),
  },
};

contextBridge.exposeInMainWorld('dx', api);
export type DxApi = typeof api;
