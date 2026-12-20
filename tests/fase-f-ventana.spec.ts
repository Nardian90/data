/**
 * ELECTRON-003 — FASE F: ventana adaptable a áreas lógicas pequeñas.
 *
 * main.ts no es importable sin Electron; se verifica el CÓDIGO de
 * createWindow() (contrato) y se SIMULA la aritmética de tamaños para los
 * escenarios del PC del propietario (1366×768 @125%, 1280×720 @150%).
 */
import { describe, expect, it } from 'vitest';
import * as fs from 'node:fs';

const MAIN = fs.readFileSync('electron/main/main.ts', 'utf8');

/** Misma aritmética que createWindow(): extraída del contrato del fuente. */
function windowSizes(area: { width: number; height: number }) {
  const ancho = Math.min(1400, Math.max(720, area.width - 40));
  const alto = Math.min(900, Math.max(420, area.height - 60));
  const minWidth = Math.min(1024, Math.max(720, area.width - 40));
  const minHeight = Math.min(600, Math.max(420, area.height - 60));
  return { ancho, alto, minWidth, minHeight };
}

describe('FASE F — tamaño de ventana derivado del área de trabajo real', () => {
  it('createWindow() mide workAreaSize y NUNCA impone un mínimo fijo absoluto', () => {
    expect(MAIN).toMatch(/screen\.getPrimaryDisplay\(\)\.workAreaSize/);
    // Los mínimos se calculan (no son literales 1024/600).
    expect(MAIN).toMatch(/const minWidth = Math\.min\(1024, Math\.max\(720, area\.width - 40\)\)/);
    expect(MAIN).toMatch(/const minHeight = Math\.min\(600, Math\.max\(420, area\.height - 60\)\)/);
    // El antiguo Math.max(1024, …) / Math.max(600, …) en el tamaño inicial desapareció.
    expect(MAIN).not.toMatch(/Math\.max\(1024, area\.width - 40\)/);
    expect(MAIN).not.toMatch(/Math\.max\(600, area\.height - 60\)/);
    expect(MAIN).not.toMatch(/minWidth: 1024/);
    expect(MAIN).not.toMatch(/minHeight: 600/);
  });

  it('escenario 1366×768 sin escalado: ventana dentro del área', () => {
    const s = windowSizes({ width: 1366, height: 768 });
    expect(s.ancho).toBeLessThanOrEqual(1366);
    expect(s.alto).toBeLessThanOrEqual(768);
    expect(s.minWidth).toBeLessThanOrEqual(1366);
    expect(s.minHeight).toBeLessThanOrEqual(768);
    expect(s.ancho).toBe(1326); expect(s.alto).toBe(708);
  });

  it('escenario 1366×768 con escalado 125%: área lógica 1093×614 — nada la excede', () => {
    const s = windowSizes({ width: 1093, height: 614 });
    expect(s.ancho).toBeLessThanOrEqual(1093);   // ≤ área lógica
    expect(s.alto).toBeLessThanOrEqual(614);
    expect(s.minWidth).toBeLessThanOrEqual(1093);
    expect(s.minHeight).toBeLessThanOrEqual(614);
    // El mínimo NO puede forzar una ventana mayor que el escritorio.
    expect(s.minWidth).toBe(1024);   // recortado por el tope 1024
    expect(s.minHeight).toBe(554);
  });

  it('escenario 1280×720 con escalado 150%: área lógica 853×480 — sigue cabiendo', () => {
    const s = windowSizes({ width: 853, height: 480 });
    expect(s.ancho).toBe(813);
    expect(s.alto).toBe(420);
    expect(s.minWidth).toBe(813);                // no 1024: se recorta
    expect(s.minHeight).toBe(420);
  });

  it('área mínima extrema 640×360 (multi-monitor): nunca por debajo del piso 720/420… pero tampoco NaN', () => {
    const s = windowSizes({ width: 640, height: 360 });
    expect(Number.isFinite(s.ancho)).toBe(true);
    expect(Number.isFinite(s.minWidth)).toBe(true);
    // La ventana puede quedar mayor que la pantalla diminuta (Electron lo
    // permite y el SO recorta), pero los valores son coherentes.
    expect(s.ancho).toBe(720);
    expect(s.minHeight).toBe(420);
  });

  it('el formulario de conexiones colapsa a UNA columna en paneles estrechos', () => {
    const conx = fs.readFileSync('src/renderer/pages/Conexiones.tsx', 'utf8');
    expect(conx).toMatch(/minmax\(min\(420px, 100%\), 1fr\)/);
    const css = fs.readFileSync('src/renderer/styles/theme.css', 'utf8');
    expect(css).toMatch(/\.dx-grid-form \{[^}]*minmax\(min\(180px, 100%\), 1fr\)/);
    // Los KPI también colapsan.
    expect(css).toMatch(/\.dx-kpis \{[^}]*minmax\(min\(170px, 100%\), 1fr\)/);
  });

  it('la ventana permite maximizar y restaurar (no fixed size, no resizable:false)', () => {
    expect(MAIN).not.toMatch(/resizable:\s*false/);
    expect(MAIN).not.toMatch(/maximizable:\s*false/);
  });
});
