# ADR-005 — Contrato CSV de la exportación de widgets

- **Estado:** Aceptada (MISIÓN 013)
- **Fecha:** 2026-12-29

## Contexto

La MISIÓN 012 exportaba el detalle del drill-down con un CSV ad-hoc
(cultura del proceso, `AppendLine`, BOM). La MISIÓN 013 exige exportación
contextual desde cada widget (KPI, gráfico, matriz, tabla, drill-down) con
contrato explícito.

## Problema

Definir un contrato CSV único para todas las exportaciones de widgets que
sea interpretable por Excel Windows y por máquinas, sin romper el contrato
ya validado del módulo Consultas (MISIÓN 011, suite T11).

## Alternativas

1. **Reutilizar el formato del módulo Consultas** (cultura del proceso,
   `;`, BOM) — Excel es-ES lo abre bien, pero «1234,56» es ambiguo para
   cualquier consumidor no español y el contrato no estaba escrito.
2. **CSV invariante RFC 4180 estricto** para los widgets — decimales con
   `.` sin separador de miles, CRLF, escape completo, UTF-8 con BOM.
3. **Formato dual configurable por el usuario** — complejidad de UI para
   un problema que no se ha materializado.

## Decisión

Alternativa 2 para TODAS las exportaciones de widgets del dashboard
(exportador compartido `ExportadorCsv`), con:

- **RFC 4180**: terminador CRLF, escape de comillas (doblando `"`), campos
  con separador/`"`/CR/LF entrecomillados.
- **UTF-8 con BOM** (Excel Windows abre con doble clic).
- **Separador `;`** (constante con el resto de la aplicación).
- **Decimales invariantes** (`1234567.89`, sin separador de miles) — la
  misión 013 §6 lo prescribe explícitamente; verificado aislado de la
  cultura del proceso (prueba con es-ES activa).
- **NULL como vacío** y fechas ISO `yyyy-MM-dd`.
- **Contexto opcional** (configurable por widget): filas iniciales de una
  columna `# Campo: valor` con plantilla, widget, ejercicio, filtros y fecha —
  CSV válido y legible; se puede desactivar en el editor o recortar.
- **Streaming** para conjuntos grandes (detalle 20 333 filas medidas a
  688 ms) y constructores en memoria para los pequeños (serie 12 filas,
  matriz ~192 celdas, desglose ≤ 60).

El **módulo Consultas conserva su contrato 011** (cultura del usuario,
validado por T11): cambiarlo exigiría revalidar su suite y no aporta nada
al objetivo de la misión. Ambos contratos quedan documentados.

## Justificación

El export de widgets es nuevo: puede nacer con el contrato estricto que la
misión pide sin coste de migración. Romper el contrato validado del módulo
Consultas sería un cambio sin defecto demostrado (regla del proyecto).

## Consecuencias

- Positivas: un consumidor programático puede re-leer los CSV de widgets sin
  configuración regional (verificado: re-lectura de 22 filas del detalle sin
  pérdida); el usuario de Excel ve el contexto sin estorbar los datos.
- Negativas: un usuario de Excel es-ES que importe por asistente verá `.` —
  la decisión es prescriptible de la misión y queda documentada como
  intercambio deliberado; si el responsable lo pide, el exportador admite
  opciones sin tocar a los consumidores (campo `OpcionesCsv`).
