# ADR-003 — Biblioteca de gráficos para WPF nativo

- **Estado:** Aceptada (MISIÓN 012, revisión prevista en FASE 4)
- **Fecha:** 2026-12-28

## Contexto

La MISIÓN 012 necesita gráficos de columnas y de líneas para series
mensuales (12 puntos como máximo por ejercicio) con ejes, tooltips,
selección y accesibilidad (misión §18/§20), en WPF nativo/.NET 10 sin
bibliotecas pesadas (misión §37).

## Problema

Elegir entre una biblioteca de gráficos externa y un control propio.

## Alternativas evaluadas (misión §18: rendimiento, licencia,
mantenimiento, dependencias, accesibilidad, interactividad, compatibilidad)

| Criterio | LiveCharts2 | ScottPlot 5 | OxyPlot | Control propio (elegido) |
|---|---|---|---|---|
| Licencia | MIT | MIT | MIT | — |
| Dependencias | SkiaSharp (nativas multiplataforma) | SkiaSharp | ninguna relevante | ninguna |
| Mantenimiento | activo (v2 en beta estable) | muy activo | activo | interno, pequeño |
| Riesgo en CI Linux/Windows | restore de nativos SkiaSharp | ídem | bajo | ninguno |
| Accesibilidad UIA | limitada (canvas) | limitada | limitada | control total (peer propio) |
| Interactividad pedida | tooltips/selección | científica | básica | tooltips + selección por teclado |
| Coste para 12 puntos | alto | alto | medio | mínimo |

## Decisión

**Control propio** (`GraficoSerieControl`, ~250 líneas): `DrawingContext`
con ejes de ticks «bonitos», `PathGeometry`, tooltip `Popup`, selección de
mes por ratón **y teclado** (flechas + Enter) y `AutomationPeer` que expone
los datos esenciales y la selección (`IValueProvider`).

## Justificación

El volumen de datos real de la primera plantilla es 12 puntos × 5
definiciones; ninguna biblioteca justifica añadir dependencias nativas al
CI para ese caso (misión §18: «No añadas librerías por razones estéticas sin
justificación»). El control propio garantiza además accesibilidad y
comportamiento de estados (cero real ≠ ausencia) exactamente como el
producto exige.

## Consecuencias

- Positivas: cero dependencias nuevas, peer UIA completo, render trazable.
- Negativas: hay que mantener el control; si una misión futura necesita
  gráficos interactivos complejos (barras apiladas, combinados, cross-filter),
  se reabre esta decisión con medición real (FASE 4 del roadmap) — el
  catálogo de widgets permite cambiar la visualización sin tocar plantillas.
