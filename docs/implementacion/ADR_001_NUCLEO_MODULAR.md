# ADR-001 — Núcleo modular y primer módulo Plan vs Real

**Estado:** aceptado · **Fecha:** 2026-12-16 · **Misión:** DATAEXTRACTOR-IMPLEMENTATION-001 · **Contexto:** expediente v4 (PR #3)

## Contexto

DataExtractor era una app WPF de 2 capas (`App` + `Core`) con un único módulo funcional (Vales de salida) y 52 pruebas de integración en verde. La visión del producto (doc. 18 del expediente) exige evolucionar a una **plataforma modular de inteligencia empresarial** con KPI, auditoría, cuadres, costos y automatización futuros, **sin** sacrificar el primer módulo ni reconstruir lo existente.

Hechos verificados que condicionan el diseño (BASELINE_IMPLEMENTATION_001):

- La vista `dbo.AsaldoCtacentro` (87.142 filas, 100 % CUP) es la fuente validada del Real; la hoja `BDCont` y el modelo Power Pivot **no** son fuentes (expediente v4).
- `BDPlan` vive en el libro `02-GE.xlsm` (2.664 filas, solo 2026, `Key = Areas & Partida & Subgrupo` verificado 2.664/2.664).
- El clasificador CC→Área validado es `ClasifCC` del libro (56 CC → 18 áreas); el mapeo propio de la BD (`cos_areacentro`: 23 CC → 4 áreas, nomenclatura distinta) **no es utilizable**.
- La vista actual **no contiene filas de período 13**; el cierre queda como concepto protegido por contrato (nunca mezclado).
- La hoja `CATCAreas` actual mapea 86 subelementos (incluye 81047 → INTERRUPCIONES COVID/Otros); cualquier subelemento sin mapeo debe quedar **visible** como pendiente, nunca oculto (misión 6.4).

## Decisiones

### D1. Capas: 4 proyectos nuevos, sin tocar los existentes

```
DataExtractor.Platform.Domain          (net10.0, sin dependencias)
DataExtractor.Platform.Application    (→ Domain)        contratos + casos de uso + motor
DataExtractor.Platform.Infrastructure (→ Application)   SQL, OpenXML, exportación
DataExtractor.Modules.PlanReal        (→ Domain + Application)  lógica del módulo
DataExtractor.App                     (→ Core + Infrastructure + Modules.PlanReal)  WPF: VM + vistas
```

- **Domain** no referencia nada: conceptos empresariales puros (`Money`, `Periodo`, `ModuleDefinition`, `Classifier`, `Evidence`, `PagedResult<T>`, medidas).
- **Application** define los **puertos** (`IRealDataSource`, `IPlanDataSource`, `IClassifierProvider`, `IReportExporter`, `IModuleRegistry`, `IQueryTrace`) y el **motor** (`DesviacionEngine`) + caso de uso (`PlanVsRealUseCase`).
- **Infrastructure** implementa SQL puro (`Microsoft.Data.SqlClient`, sin ORM nuevo) y OpenXML.
- **Modules.PlanReal** NO es dependencia del núcleo: el núcleo nunca lo referencia; se compone desde la raíz (App).
- `DataExtractor.Core` (Vales) **no se toca**: sigue siendo un módulo hermano con su suite de 52 pruebas.

**Alternativas descartadas:** (a) extender `Core` con el nuevo módulo — mezcla responsabilidades y acopla el futuro; (b) microservicios/plugins dinámicos — innecesarios y arriesgados hoy (misión 4.3: sin carga dinámica de DLL); (c) Dapper/EF — dependencia nueva injustificada: el patrón ADO existente cumple (se desmontó un borrador con Dapper antes de publicar nada).

### D2. Contratos con consumidores reales (nada abstracto sin uso)

Cada interfaz tiene ≥ 2 consumidores ya existentes: la implementación de Infrastructure, el módulo PlanReal y las dos suites de pruebas (la suite unitaria usa fakes de los mismos puertos). No se creó ningún «constructor universal».

### D3. Registro de módulos estático por DI

`IModuleRegistry`/`ModuleRegistry` en Application (lista en memoria + verificación perezosa de disponibilidad). Cada módulo declara `ModuleDefinition` (id, nombre, descripción, versión, capacidades requeridas) y se registra en la raíz de composición. Sin reflexión, sin DLL externas.

### D4. Regla contable única

`Desviación = Plan − Real`, `decimal` end-to-end, redondeo único en `Money.Redondear` (2 decimales, AwayFromZero), tolerancia de comparación 0,005. El mismo caso de uso alimenta dashboard, tabla, reporte y exportación (misión 6.3: UNA implementación).

### D5. Clasificación con estados visibles

`ClassificationStatus` (Classified / AreaPending / SubgroupPending / Unclassified). Los grupos sin clasificar van a buckets visibles («Sin clasificar», «Subgrupo pendiente»); el resumen los cuenta y la UI los muestra con aviso. **Nunca** se descartan ni se ocultan (el caso 81047 queda como prueba de regresión del comportamiento).

### D6. Seguridad heredada

Sin credenciales en código; DPAPI existente; consultas SELECT fijas con parámetros y whitelist de orden; sesión de solo lectura; TLS por defecto (`Encrypt=true`); `TrustServerCertificate` solo para laboratorios; cancelación con `CancellationToken`; exportación en flujo (SAX) con límites.

## Consecuencias

- **Positivas:** KPI/Auditoría/Cuadres podrán reutilizar `IRealDataSource` + clasificadores + `DesviacionEngine.Validar` + `Evidence`/`PagedResult` sin tocar PlanReal (ver GUIA_MODULOS.md); el módulo Vales queda intacto; las dos suites (55 + 52) son la regresión.
- **Negativas/riesgos:** la raíz de composición vive hoy en `PlanRealView` (aceptable con un módulo; mover a `CompositionRoot` cuando existan 2+); la vista WPF no se ejecuta en Linux (compilación verificada; runtime queda como puerta de verificación en Windows).
- **Verificación:** build 0 warnings/0 errores de los 8 proyectos; 55/55 plataforma + 52/52 Core contra el laboratorio (evidencias en la misión).
