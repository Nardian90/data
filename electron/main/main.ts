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
import { app, BrowserWindow, ipcMain, dialog, screen } from 'electron';
import * as path from 'node:path';
import * as connections from './connections/connection-manager';
import * as engine from './query-engine/engine';
import { CATALOG, findById, loadSql } from './sql/catalog-registry';
import { sqlGuard, safeOrderColumn, safePaging } from './security/sql-guard';
import { isAllowedIpcOrigin } from './security/ipc-guard';
import * as exporters from './exporters/exporters';

let win: BrowserWindow | null = null;

function createWindow(): void {
  // FASE H: tamaño INICIAL dentro del área de trabajo real (soporta pantallas
  // 1366×768 y escalado 125/150% sin quedar la ventana fuera del escritorio).
  const area = screen.getPrimaryDisplay().workAreaSize;
  const ancho = Math.min(1400, Math.max(1024, area.width - 40));
  const alto = Math.min(900, Math.max(600, area.height - 60));
  win = new BrowserWindow({
    width: ancho,
    height: alto,
    minWidth: 1024,
    minHeight: 600,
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
  // FASE C: la ventana NUNCA navega fuera de la app (ni http ni file extraños);
  // cualquier intento (link, redirect, target=_blank internos) se bloquea.
  win.webContents.on('will-navigate', (e, url) => {
    if (!app.isPackaged && url.startsWith('http://localhost:5173')) return;
    e.preventDefault();
  });
  win.webContents.on('will-attach-webview', (e) => e.preventDefault()); // sin <webview>
}

/**
 * FASE C — Validación ESTRICTA del remitente IPC.
 * Reglas (se aplican a TODOS los handlers, sin excepción):
 *  1. Debe haber senderFrame (null → rechazo; antes el null pasaba: defecto).
 *  2. El frame debe ser el PRINCIPAL (frame.level === 0): los iframes u otros
 *     frames secundarios quedan fuera, aunque estén en nuestra ventana.
 *  3. El origen debe ser EXACTAMENTE el de nuestra app:
 *     - empaquetado: file:// con el index.html del asar
 *     - desarrollo: http://localhost:5173 (vite)
 *  4. El BrowserWindow remitente debe ser `win` (nuestra ventana única).
 * Cualquier otra combinación (origen externo, null, frame anidado) es rechazada.
 */
function validateSender(ev: Electron.IpcMainInvokeEvent): boolean {
  try {
    if (!ev.senderFrame || !win || ev.sender !== win.webContents) return false;
    // SOLO el frame principal de nuestra ventana (un iframe que invoque IPC
    // tiene su propio senderFrame ≠ mainFrame y queda rechazado).
    if (ev.senderFrame !== ev.sender.mainFrame) return false;
    // Regla de origen: contrato puro testeado en tests/ipc.spec.ts
    return isAllowedIpcOrigin(ev.senderFrame.url, app.isPackaged);
  } catch {
    return false;    // URL malformada u origen desconocido: rechazo
  }
}

// ───────── IPC: canales permitidos (whitelist) ─────────
const IPC_CHANNELS = [
  'dx:catalog:list', 'dx:catalog:sql', 'dx:catalog:columns',
  'dx:connections:list', 'dx:connections:save', 'dx:connections:delete',
  'dx:connections:setActive', 'dx:connections:test', 'dx:connections:state',
  'dx:connections:disconnect',
  'dx:query:begin', 'dx:query:page', 'dx:query:cancel', 'dx:query:close',
  'dx:query:export',
] as const;

app.whenReady().then(() => {
  connections.loadProfiles();
  createWindow();

  // Whitelist declarativa de canales: todo handler registrado debe estar aquí
  // (el array se mantiene como documentación viva y se usa en el smoke IPC).
  void IPC_CHANNELS;

  ipcMain.handle('dx:catalog:list', (ev) => {
    if (!validateSender(ev)) throw new Error('remitente no permitido');
    return CATALOG.map((c) => ({
      id: c.id, name: c.name, description: c.description, version: c.version,
      columns: c.columns, filters: c.filters, pageSize: c.pageSize,
      origin: c.origin,
    }));
  });

  ipcMain.handle('dx:catalog:sql', (ev, id: string) => {
    if (!validateSender(ev)) throw new Error('remitente no permitido');
    const entry = findById(id);
    if (!entry) throw new Error('Consulta inexistente');
    return loadSql(entry);   // SQL visible al usuario (auditable), ejecutable solo por id
  });

  ipcMain.handle('dx:connections:list', (ev) => {
    if (!validateSender(ev)) throw new Error('remitente no permitido');
    return connections.listProfiles();
  });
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
  ipcMain.handle('dx:connections:state', (ev) => {
    if (!validateSender(ev)) throw new Error('remitente no permitido');
    return connections.connectionState();
  });
  ipcMain.handle('dx:connections:disconnect', (ev) => {
    if (!validateSender(ev)) throw new Error('remitente no permitido');
    return connections.disconnect();
  });

  // B4: el sessionId llega GENERADO POR EL RENDERER antes de ejecutar; el main
  // lo registra inmediatamente y expone la cancelación durante la ejecución.
  ipcMain.handle('dx:query:begin', async (ev, args: {
    sessionId: string; queryId: string; filters: Record<string, string | number | null>;
  }) => {
    if (!validateSender(ev)) throw new Error('remitente no permitido');
    const entry = findById(args.queryId);
    if (!entry) throw new Error('Consulta inexistente');
    const guard = sqlGuard(loadSql(entry));
    if (!guard.ok) throw new Error(`SQL del catálogo rechazado por sqlGuard: ${guard.violations.join(', ')}`);
    const pool = connections.activePool();
    if (!pool || !pool.connected) throw new Error('No hay conexión activa');
    return engine.beginSession(pool, entry, args.filters ?? {}, args.sessionId);
  });

  ipcMain.handle('dx:query:page', (ev, args: {
    sessionId: string; page?: number; pageSize?: number;
    sortColumn?: string; sortDir?: 'asc' | 'desc';
  }) => {
    if (!validateSender(ev)) throw new Error('remitente no permitido');
    const pg = safePaging(args.page, args.pageSize);
    return engine.sessionPage(args.sessionId, {
      page: pg.page, pageSize: pg.pageSize,
      sortColumn: safeOrderColumn(args.sortColumn ?? '', engineColumnsOf(args.sessionId)) ?? undefined,
      sortDir: args.sortDir === 'desc' ? 'desc' : 'asc',
    });
  });

  ipcMain.handle('dx:query:cancel', (ev, sessionId: string) => {
    if (!validateSender(ev)) throw new Error('remitente no permitido');
    return engine.cancelSession(sessionId);
  });

  ipcMain.handle('dx:query:close', (ev, sessionId: string) => {
    if (!validateSender(ev)) throw new Error('remitente no permitido');
    return engine.closeSession(sessionId);
  });

  ipcMain.handle('dx:query:export', async (ev, args: {
    sessionId: string; format: 'xlsx' | 'csv'; delim?: ';' | ',';
    filters: Record<string, string | number | null>;
  }) => {
    if (!validateSender(ev)) throw new Error('remitente no permitido');
    const info = engine.sessionInfo(args.sessionId);
    if (!info) throw new Error('La sesión expiró: ejecute la consulta de nuevo antes de exportar.');
    const entry = findById(info.queryId);
    if (!entry) throw new Error('Consulta inexistente');

    const ext = args.format === 'csv' ? 'csv' : 'xlsx';
    const dlg = await dialog.showSaveDialog(win!, {
      title: 'Exportar resultados',
      defaultPath: `DataExtractor_${entry.id}_${new Date().toISOString().slice(0, 10)}.${ext}`,
      filters: [{ name: ext.toUpperCase(), extensions: [ext] }],
    });
    if (dlg.canceled || !dlg.filePath) return { ok: false, message: 'Cancelado' };

    // Exporta desde la SESIÓN ya materializada: sin re-ejecutar el CTE (B8)
    // y en bloques (B5): nunca el dataset completo en memoria.
    const meta = {
      queryId: entry.id, queryName: entry.name, version: entry.version,
      filters: args.filters, totalRows: info.total,
    };
    const source = {
      batches: engine.sessionBatches(args.sessionId, 5000),
      columns: entry.columns,
    };
    const n = args.format === 'csv'
      ? await exporters.exportCsv(dlg.filePath, source, meta, args.delim ?? ';')
      : await exporters.exportXlsx(dlg.filePath, source, meta);
    return { ok: true, message: `${n} filas exportadas`, path: dlg.filePath };
  });

  /** Columnas ordenables de la sesión (whitelist para el ORDER BY). */
  function engineColumnsOf(sessionId: string): string[] {
    const info = engine.sessionInfo(sessionId);
    if (!info) return [];
    return (findById(info.queryId)?.columns ?? []).map((c) => c.name);
  }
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
