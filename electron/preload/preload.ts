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

export interface ProfileView {
  name: string; server: string; port: number; database: string;
  auth: 'sql' | 'windows'; user?: string; encrypt: boolean;
  trustServerCertificate: boolean; hasStoredPassword?: boolean;
}

export interface PagedResultView {
  columns: { name: string; sqlType: string; decimal?: string }[];
  rows: Record<string, string | number | null>[];
  total: number; page: number; pageSize: number; elapsedMs: number; queryId: string;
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
    test: (name: string, pass?: string): Promise<{ ok: boolean; message: string; serverVersion?: string }> =>
      ipcRenderer.invoke('dx:connections:test', name, pass),
    state: (): Promise<{ connected: boolean; profile?: string; auth?: string }> =>
      ipcRenderer.invoke('dx:connections:state'),
    disconnect: (): Promise<void> => ipcRenderer.invoke('dx:connections:disconnect'),
  },
  query: {
    run: (args: {
      queryId: string; filters: Record<string, string | number | null>;
      page?: number; pageSize?: number; sortColumn?: string; sortDir?: 'asc' | 'desc';
    }): Promise<PagedResultView> => ipcRenderer.invoke('dx:query:run', args),
    cancel: (requestId: string): Promise<boolean> => ipcRenderer.invoke('dx:query:cancel', requestId),
    export: (args: {
      queryId: string; filters: Record<string, string | number | null>;
      format: 'xlsx' | 'csv'; delim?: ';' | ',';
    }): Promise<{ ok: boolean; message: string; path?: string }> =>
      ipcRenderer.invoke('dx:query:export', args),
  },
};

contextBridge.exposeInMainWorld('dx', api);
export type DxApi = typeof api;
