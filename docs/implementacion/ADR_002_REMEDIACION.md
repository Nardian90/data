# ADR-002 — Correcciones de la revisión del PR #4 (misión REMEDIATION-002)

**Estado:** aceptado · **Fecha:** 2026-12-17 · **Revisión de:** commit 9b9f863 (PR #4)

## Decisiones de la remediación

| Defecto | Decisión | Implementación |
|---|---|---|
| B1 Moneda asumida CUP | Moneda LEÍDA y validada por grupo; consultas por moneda explícita; cruce solo en la moneda del plan; otras monedas visibles como «no comparables» (excluidas de totales); moneda desconocida ⇒ excepción | `ParseMoneda`, `MonedaTexto`, `@Moneda` en todas las consultas, índice de cruce con moneda, `FilasMonedaNoComparable` |
| B2 Granularidad/paginación | Clave del hecho sin descripciones: (Cuenta, CC, Partida, CodSub, Moneda, Año, Mes); COUNT = misma granularidad; desempate completo en ORDER BY; `PorPagina` efectivo devuelto (≤100.000) | `SqlRealDataSource` reescrito; prueba de cobertura COMPLETA de todas las páginas |
| B3 Redondeo sucesivo | Precisión de origen preservada (`Money.SinRedondear`); redondeo contable UNA sola vez en la granularidad final | Lector SQL/libro sin redondeo; `Cruzar` acumula sin redondear; resumen redondea al final |
| B4 Plan vacío = cero | `PlanRow.PlanInformado` distingue celda informada (aunque sea 0,00) de vacía; solo informadas cruzan | Lector + motor; indicadores `FilasConPlan/SinPlan` correctos |
| C1 Áreas del selector | Solo el clasificador con dimensión destino Área (`clasifcc`) | `PlanRealViewModel.CargarMetadatosAsync` |
| C2 Meses 1-6 | Los DOCE meses disponibles (cierre sigue siendo período aparte del núcleo) | `Meses` con 1..12, marcados 1-6 por defecto |
| C3 Resumen ≠ tabla con área | `ConsultarBaseAsync` común con los mismos filtros; resumen expone `Area` | `PlanVsRealUseCase` |
| C4 Paginación invisible | Página actual/total/página/registros/filas visibles + botones Anterior/Siguiente; tarjeta muestra el TOTAL | VM + XAML |
| C5 Exportación de página | `GetFilasExportacionAsync` = TODA la población del filtro | VM usa el flujo completo con cancelación |
| D Números como texto cultural | `CeldaExport` tipada (decimal|string): el exportador JAMÁS parsea texto; XLSX numérico nativo con estilo 0,00; textos con ceros iniciales preservados; fórmulas neutralizadas en CSV | `StreamReportExporter` reescrito; pruebas es-ES/en-US verificando el XML real |
| E Libro en rutas fijas | Diálogo «Seleccionar libro…», persistencia %LOCALAPPDATA% (JSON, sin secretos), validación de estructura, pantalla con Reintentar | `PlanRealView.xaml.cs` |
| F Incidencia única por fila | `ClassificationStatus` convertido a `[Flags]` combinable con extensiones tipadas | Dominio + motor + resumen |

## Pruebas (86 verificaciones: 33 unitarias + 6 libro + 47 integración; +52 Core en verde)

Cada defecto tiene SU prueba: U3 (redondeo con demostración del valor erróneo evitado), U4 (CUP/CUC/MLC separadas + resumen no comparable), U5 (vacío/0/valor), U6 (doble incidencia), U10 (culturas es-ES/en-US verificando el XML del XLSX: números reales y códigos texto), I3 (moneda desde la fuente; CUC/MLC vacíos), I4 (cobertura completa 1.022/1.022 claves únicas), I5 (empates sin solape), C3 (resumen=tabla con área), GD-1/GD-2 intactos al céntimo. La tautología `sinSubgrupo.Count >= 0` fue eliminada.
