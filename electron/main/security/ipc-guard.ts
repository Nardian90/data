/**
 * Fase C — Contrato puro del guard IPC (testeable sin Electron).
 * main.ts aplica EXACTAMENTE esta regla sobre ev.senderFrame.url más las
 * comprobaciones de frame (sender === win.webContents, senderFrame === mainFrame).
 */

/** ¿Es el origen desde el que el renderer de la app puede invocar IPC? */
export function isAllowedIpcOrigin(url: string, packaged: boolean): boolean {
  try {
    const u = new URL(url);
    if (packaged) {
      // app empaquetada: solo el index.html del asar (file:)
      return u.protocol === 'file:' && u.pathname.endsWith('index.html');
    }
    // desarrollo: solo vite en localhost:5173
    return u.protocol === 'http:' && u.hostname === 'localhost' && u.port === '5173';
  } catch {
    return false;   // URL malformada: fail-closed
  }
}
