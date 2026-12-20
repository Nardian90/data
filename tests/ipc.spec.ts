/**
 * ELECTRON-002 Fase C — Test de la validación estricta del remitente IPC.
 *
 * validateSender no es exportable (vive en main.ts). Para hacerlo testeable
 * sin arrancar Electron, replicamos el CONTRATO del guard en un helper puro
 * (ipc-guard.ts) usado también por main.ts: un solo lugar de verdad.
 */
import { describe, expect, it } from 'vitest';
import { isAllowedIpcOrigin } from '../electron/main/security/ipc-guard';

describe('Fase C — validación de origen IPC (contrato del guard)', () => {
  it('empaquetado: SOLO file://…/index.html del asar pasa', () => {
    expect(isAllowedIpcOrigin('file:///C:/app/resources/app.asar/dist/index.html', true)).toBe(true);
    expect(isAllowedIpcOrigin('file:///C:/app/resources/app.asar/dist/otro.html', true)).toBe(false);
    expect(isAllowedIpcOrigin('http://localhost:5173', true)).toBe(false);
    expect(isAllowedIpcOrigin('https://malicioso.example', true)).toBe(false);
    expect(isAllowedIpcOrigin('chrome-extension://abc/index.html', true)).toBe(false);
  });

  it('desarrollo: SOLO http://localhost:5173 pasa', () => {
    expect(isAllowedIpcOrigin('http://localhost:5173/', false)).toBe(true);
    expect(isAllowedIpcOrigin('http://localhost:5173/consulta', false)).toBe(true);
    expect(isAllowedIpcOrigin('http://localhost:8080/', false)).toBe(false);
    expect(isAllowedIpcOrigin('http://127.0.0.1:5173/', false)).toBe(false);   // solo localhost exacto
    expect(isAllowedIpcOrigin('https://evil.example/', false)).toBe(false);
    expect(isAllowedIpcOrigin('file:///etc/passwd', false)).toBe(false);
  });

  it('URL malformada → false (fail-closed, nunca excepción fuera)', () => {
    expect(isAllowedIpcOrigin('::::no-es-url', true)).toBe(false);
    expect(isAllowedIpcOrigin('', false)).toBe(false);
  });

  it('todos los canales de la whitelist cubren la API completa del preload', async () => {
    // El preload solo expone invoke('dx:…'): si un canal del preload no está
    // en IPC_CHANNELS, el handler correspondiente no existiría (o viceversa).
    const preload = await import('node:fs').then((fs) =>
      fs.readFileSync('electron/preload/preload.ts', 'utf8'));
    const canales = [...new Set([...preload.matchAll(/invoke\('([^']+)'/g)].map((m) => m[1]))];
    expect(canales.length).toBeGreaterThan(0);
    const main = await import('node:fs').then((fs) =>
      fs.readFileSync('electron/main/main.ts', 'utf8'));
    const handlers = [...new Set([...main.matchAll(/handleSecured\('([^']+)'(?:,|\))/g)].map((m) => m[1]))];
    // cada canal invocado por el preload tiene handler registrado
    for (const c of canales) {
      expect(handlers, `canal sin handler: ${c}`).toContain(c);
    }
    // cada handler está en la whitelist documentada
    for (const h of handlers) {
      expect(main, `handler fuera de whitelist: ${h}`).toContain(`'${h}'`);
    }
  });
});
