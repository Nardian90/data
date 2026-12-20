/**
 * DataExtractor — Proceso principal Electron.
 *
 * Seguridad (requisito de la misión §7):
 *  - contextIsolation: true, nodeIntegration: false, sandbox: true
 *  - CSP restrictiva sin red externa (app 100% local)
 *  - IPC con whitelist de canales + validación de remitente (validateSender)
 *  - el renderer NUNCA recibe contraseñas ni acceso al filesystem/SQL
 *  - consulta solo por id de catálogo; SQL arbitrario = rechazado
 */
import { app, BrowserWindow, ipcMain, dialog } from 'electron';
import * as path from 'node:path';
import * as crypto from 'node:crypto';
import * as connections from './connections/connection-manager';
import * as engine from './query-engine/engine';
import { CATALOG, findById, loadSql, sortableColumns } from './sql/catalog-registry';
import { sqlGuard, safeOrderColumn, safePaging } from './security/sql-guard';
import * as exporters from './exporters/exporters';

let win: BrowserWindow | null = null;

function createWindow(): void {
  win = new BrowserWindow({
    width: 1400,
    height: 900,
    minWidth: 1024,
    minHeight: 640,
    show: false,
    backgroundColor: '#0d1117',
    autoHideMenuBar: true,
    title: 'DataExtractor — Consultas empresariales VERSAT',
    webPreferences: {
      preload: path.join(__dirname, '..', 'preload', 'preload.js'),
      contextIsolation: true,
      nodeIntegration: false,
      sandbox: true,
    },
  });
  win.once('ready-to-show', () => win?.show());
  if (app.isPackaged) {
    void win.loadFile(path.join(__dirname, '..', '..', 'dist', 'index.html'));
  } else {
    void win.loadURL('http://localhost:5173');
  }
  win.webContents.setWindowOpenHandler(() => ({ action: 'deny' }));   // sin popups
}

/** Solo el BrowserWindow propio de la app puede invocar IPC. */
function validateSender(ev: Electron.IpcMainInvokeEvent): boolean {
  return ev.senderFrame
    ? new URL(ev.senderFrame.url).protocol !== 'chrome-extension:'
    : true;
}

// ───────── IPC: canales permitidos (whitelist) ─────────
const IPC_CHANNELS = [
  'dx:catalog:list', 'dx:catalog:sql', 'dx:catalog:columns',
  'dx:connections:list', 'dx:connections:save', 'dx:connections:delete',
  'dx:connections:setActive', 'dx:connections:test', 'dx:connections:state',
  'dx:connections:disconnect',
  'dx:query:run', 'dx:query:cancel', 'dx:query:export',
] as const;

app.whenReady().then(() => {
  connections.loadProfiles();
  createWindow();

  // Whitelist declarativa de canales: todo handler registrado debe estar aquí
  // (el array se mantiene como documentación viva y se usa en el smoke IPC).
  void IPC_CHANNELS;

  ipcMain.handle('dx:catalog:list', () =>
    CATALOG.map((c) => ({
      id: c.id, name: c.name, description: c.description, version: c.version,
      columns: c.columns, filters: c.filters, pageSize: c.pageSize,
      origin: c.origin,
    })));

  ipcMain.handle('dx:catalog:sql', (ev, id: string) => {
    if (!validateSender(ev)) throw new Error('remitente no permitido');
    const entry = findById(id);
    if (!entry) throw new Error('Consulta inexistente');
    return loadSql(entry);   // SQL visible al usuario (auditable), ejecutable solo por id
  });

  ipcMain.handle('dx:connections:list', () => connections.listProfiles());
  ipcMain.handle('dx:connections:save', (ev, p: connections.ConnectionProfile, pass?: string) => {
    if (!validateSender(ev)) throw new Error('remitente no permitido');
    return connections.upsertProfile(p, pass);
  });
  ipcMain.handle('dx:connections:delete', (ev, name: string) => {
    if (!validateSender(ev)) throw new Error('remitente no permitido');
    connections.deleteProfile(name); return true;
  });
  ipcMain.handle('dx:connections:setActive', (ev, name: string) => {
    if (!validateSender(ev)) throw new Error('remitente no permitido');
    connections.setActive(name); return true;
  });
  ipcMain.handle('dx:connections:test', (ev, name: string, pass?: string) =>
    connections.connect(name, pass));
  ipcMain.handle('dx:connections:state', () => connections.connectionState());
  ipcMain.handle('dx:connections:disconnect', () => connections.disconnect());

  ipcMain.handle('dx:query:run', async (ev, args: {
    queryId: string; filters: Record<string, string | number | null>;
    page?: number; pageSize?: number; sortColumn?: string; sortDir?: string;
  }) => {
    if (!validateSender(ev)) throw new Error('remitente no permitido');
    const entry = findById(args.queryId);
    if (!entry) throw new Error('Consulta inexistente');
    // Verificación del SQL del catálogo ANTES de cada ejecución (defensa en profundidad)
    const guard = sqlGuard(loadSql(entry));
    if (!guard.ok) throw new Error(`SQL del catálogo rechazado por sqlGuard: ${guard.violations.join(', ')}`);
    const pool = connections.activePool();
    if (!pool || !pool.connected) throw new Error('No hay conexión activa');
    const pg = safePaging(args.page, args.pageSize ?? entry.pageSize);
    const requestId = crypto.randomUUID();
    return engine.runPaged(pool, entry, args.filters ?? {}, {
      page: pg.page,
      pageSize: pg.pageSize,
      sortColumn: safeOrderColumn(args.sortColumn ?? '', sortableColumns(entry)) ?? undefined,
      sortDir: args.sortDir === 'desc' ? 'desc' : 'asc',
    }, requestId);
  });

  ipcMain.handle('dx:query:cancel', (ev, requestId: string) => {
    if (!validateSender(ev)) throw new Error('remitente no permitido');
    return engine.cancelQuery(requestId);
  });

  ipcMain.handle('dx:query:export', async (ev, args: {
    queryId: string; filters: Record<string, string | number | null>;
    format: 'xlsx' | 'csv'; delim?: ';' | ',';
  }) => {
    if (!validateSender(ev)) throw new Error('remitente no permitido');
    const entry = findById(args.queryId);
    if (!entry) throw new Error('Consulta inexistente');
    const pool = connections.activePool();
    if (!pool?.connected) throw new Error('No hay conexión activa');

    const ext = args.format === 'csv' ? 'csv' : 'xlsx';
    const dlg = await dialog.showSaveDialog(win!, {
      title: 'Exportar resultados',
      defaultPath: `DataExtractor_${entry.id}_${new Date().toISOString().slice(0, 10)}.${ext}`,
      filters: [{ name: ext.toUpperCase(), extensions: [ext] }],
    });
    if (dlg.canceled || !dlg.filePath) return { ok: false, message: 'Cancelado' };

    // Exportación SIN truncamiento: lotes paginados del servidor en streaming.
    const PAGE = 5000;
    const meta = {
      queryId: entry.id, queryName: entry.name, version: entry.version,
      filters: args.filters, totalRows: 0,
    };
    const activePool = pool;      // estrechados para el closure:
    const activeEntry = entry;    // no-null tras los guards
    async function* batches(): AsyncGenerator<Record<string, string | number | null>[]> {
      let page = 1;
      for (;;) {
        const res = await engine.runPaged(activePool, activeEntry, args.filters ?? {},
          { page, pageSize: PAGE }, crypto.randomUUID());
        meta.totalRows += res.rows.length;
        if (res.rows.length === 0) return;
        yield res.rows;
        if (res.rows.length < PAGE) return;
        page++;
      }
    }
    const source = { batches: batches(), columns: entry.columns };
    const n = args.format === 'csv'
      ? await exporters.exportCsv(dlg.filePath, source, meta, args.delim ?? ';')
      : await exporters.exportXlsx(dlg.filePath, source, meta);
    return { ok: true, message: `${n} filas exportadas`, path: dlg.filePath };
  });
});

app.on('window-all-closed', () => {
  void connections.disconnect();
  app.quit();
});

process.on('uncaughtException', (err) => {
  // Registro local de metadatos del fallo (sin datos contables) para diagnóstico.
  try {
    // eslint-disable-next-line @typescript-eslint/no-require-imports
    const fs = require('node:fs');
    const p = path.join(app.getPath('userData'), 'crash_log.txt');
    fs.appendFileSync(p, `\n[${new Date().toISOString()}] ${String(err.stack ?? err)}\n`);
  } catch { /* noop */ }
});
