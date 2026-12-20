/**
 * ELECTRON-003 — FASE B: TODOS los handlers IPC protegidos.
 *
 * El registro de handlers de main.ts se hace EXCLUSIVAMENTE mediante
 * handleSecured(): este test impone ese contrato sobre el CÓDIGO FUENTE
 * (no basta con que existan los nombres de canales — Regla de la misión):
 *
 *  1. CERO llamadas directas a ipcMain.handle fuera del propio wrapper.
 *  2. TODOS los handlers registrados van por handleSecured.
 *  3. El wrapper llama a validateSender ANTES del body (orden verificado).
 *  4. validateSender exige senderFrame + frame principal + origen exacto.
 */
import { describe, expect, it } from 'vitest';
import * as fs from 'node:fs';
import { isAllowedIpcOrigin } from '../electron/main/security/ipc-guard';

const MAIN = fs.readFileSync('electron/main/main.ts', 'utf8');

/** Líneas ipcMain.handle que NO son la interna del wrapper handleSecured. */
function directHandles(): string[] {
  const lines = MAIN.split('\n');
  const bad: string[] = [];
  let insideWrapper = false;
  for (let i = 0; i < lines.length; i++) {
    const l = lines[i];
    if (l.includes('function handleSecured')) insideWrapper = true;
    if (insideWrapper && /^}\s*$/.test(l)) insideWrapper = false;
    if (l.includes('ipcMain.handle(')) {
      // La única permitida es la interna del wrapper (indentada en su cuerpo).
      if (!insideWrapper) bad.push(`L${i + 1}: ${l.trim()}`);
    }
  }
  return bad;
}

describe('FASE B — ningún handler IPC sin protección', () => {
  it('CERO registros directos ipcMain.handle fuera de handleSecured()', () => {
    expect(directHandles(), directHandles().join('\n')).toEqual([]);
  });

  it('los 14 canales de la whitelist están TODOS registrados por handleSecured', () => {
    const secured = [...MAIN.matchAll(/handleSecured\('([^']+)'/g)].map((m) => m[1]);
    expect(new Set(secured).size).toBe(14);   // 14 canales REALES (dx:catalog:columns eliminado: fantasma)
    for (const c of ['dx:catalog:list', 'dx:catalog:sql', 'dx:connections:list',
      'dx:connections:save', 'dx:connections:delete', 'dx:connections:setActive',
      'dx:connections:test', 'dx:connections:state', 'dx:connections:disconnect',
      'dx:query:begin', 'dx:query:page', 'dx:query:cancel', 'dx:query:close',
      'dx:query:export']) {
      expect(secured, `falta handleSecured para ${c}`).toContain(c);
    }
  });

  it('el handler de prueba de conexión (dx:connections:test) NO es una excepción', () => {
    // Regresión del hallazgo: era el único handler sin validateSender.
    const re = /handleSecured\('dx:connections:test'/;
    expect(re.test(MAIN)).toBe(true);
    // Y no queda ninguna variante ipcMain.handle('dx:connections:test'…
    expect(MAIN).not.toMatch(/ipcMain\.handle\('dx:connections:test'/);
  });

  it('el wrapper valida ANTES de ejecutar el body (orden del código)', () => {
    const m = MAIN.match(/function handleSecured[\s\S]*?\n}/);
    expect(m).toBeTruthy();
    const body = m![0];
    const iValidate = body.indexOf('validateSender(ev)');
    const iReturn = body.indexOf('return body(');
    expect(iValidate).toBeGreaterThan(-1);
    expect(iReturn).toBeGreaterThan(iValidate);
    // El wrapper RECHAZA (throw) cuando validateSender devuelve false.
    expect(body).toMatch(/if \(!validateSender\(ev\)\) throw/);
  });

  it('validateSender: senderFrame null, iframe y remitente ajeno quedan fuera (contrato)', () => {
    const m = MAIN.match(/function validateSender[\s\S]*?\n}/);
    expect(m).toBeTruthy();
    const v = m![0];
    expect(v).toMatch(/!ev\.senderFrame/);                 // null → rechazo
    expect(v).toMatch(/ev\.senderFrame !== ev\.sender\.mainFrame/); // solo frame principal
    expect(v).toMatch(/ev\.sender !== win\.webContents/);   // solo nuestra ventana
  });

  it('orígenes: permitidos y rechazados (incluye externos y rutas índice falsas)', () => {
    // Empaquetado: SOLO el index.html exacto del asar.
    expect(isAllowedIpcOrigin('file:///C:/app/resources/app.asar/dist/index.html', true)).toBe(true);
    expect(isAllowedIpcOrigin('file:///C:/app/resources/app.asar/dist/index.html?x=1', true)).toBe(true);
    expect(isAllowedIpcOrigin('file:///C:/evil/index.html', true)).toBe(false);   // otro index.html NO vale
    expect(isAllowedIpcOrigin('file:///C:/app/resources/app.asar/dist/sub/index.html', true)).toBe(false);
    expect(isAllowedIpcOrigin('https://externo.example/index.html', true)).toBe(false);
    expect(isAllowedIpcOrigin('http://localhost:5173/', false)).toBe(true);
    expect(isAllowedIpcOrigin('http://atacante:5173/', false)).toBe(false);
    expect(isAllowedIpcOrigin('https://evil.example/', false)).toBe(false);
    expect(isAllowedIpcOrigin('about:blank', false)).toBe(false);
  });

  it('main.ts mantiene bloqueadas navegaciones externas y webviews', () => {
    expect(MAIN).toMatch(/setWindowOpenHandler[\s\S]*?deny/);
    expect(MAIN).toMatch(/will-navigate/);
    expect(MAIN).toMatch(/will-attach-webview[\s\S]*?preventDefault/);
  });
});
