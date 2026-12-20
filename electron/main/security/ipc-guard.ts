/**
 * Fase C + FASE B (ELECTRON-003) — Contrato puro del guard IPC (testeable
 * sin Electron). main.ts aplica EXACTAMENTE esta regla sobre
 * ev.senderFrame.url más las comprobaciones de frame (sender ===
 * win.webContents, senderFrame === mainFrame).
 */

/**
 * ¿Es el origen desde el que el renderer de la app puede invocar IPC?
 *
 * Empaquetado: SOLO la ruta EXACTA del index.html de NUESTRA app — un
 * fichero ajeno llamado igual (file:///C:/evil/index.html) no vale: la
 * ruta debe ser …/app.asar/dist/index.html (la que carga createWindow()).
 */
export function isAllowedIpcOrigin(url: string, packaged: boolean): boolean {
  try {
    const u = new URL(url);
    if (packaged) {
      if (u.protocol !== 'file:') return false;
      const p = decodeURIComponent(u.pathname).replace(/\/+$/, '');
      return /\/app\.asar\/dist\/index\.html$/.test(p);
    }
    // desarrollo: solo vite en localhost:5173
    return u.protocol === 'http:' && u.hostname === 'localhost' && u.port === '5173';
  } catch {
    return false;   // URL malformada: fail-closed
  }
}
