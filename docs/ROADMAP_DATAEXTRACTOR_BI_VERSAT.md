# Roadmap BI de DataExtractor para Versat

> Documento de referencia estratégica del producto (misión §27). Estado real al
> cierre de la **MISIÓN 012** (HEAD de `feat/wpf-fluent-net10`). No hay fechas
> comprometidas: cada fase avanza por misiones con evidencia verificable
> (informe + pruebas + commits). Regla documental del proyecto: un cambio
> funcional no se considera concluido sin pruebas, informe y actualización de
> este roadmap y del [historial](HISTORIAL_EVOLUCION_DATAEXTRACTOR.md).

Leyenda de estado: **Completada** (evidencia publicada) · **En curso** ·
**Iniciada** (primeros cimientos implementados) · **Pendiente**.

---

## FASE 0 — Fundación técnica — **Completada** (misiones 002–011)

- **Objetivo:** aplicación de escritorio fiable que consulta SQL Server real.
- **Funcionalidades:** WPF nativo + .NET 10, `DataExtractor.Core`,
  `Microsoft.Data.SqlClient`, biblioteca de 8 consultas, ejecutor SQL
  parametrizado y cancelable, paginación, exportación CSV, temas Dark/Light,
  accesibilidad UI Automation, perfiles de conexión con DPAPI, CI Windows
  (build + smoke + UIA).
- **Dependencias:** ninguna (fase raíz).
- **Riesgos residuales:** ninguno abierto; la suite de regresión
  (estructura 10 + integración 52 + SQL 011/012 333) queda en verde.
- **Criterios de aceptación:** cumplidos y evidenciados en
  `artifacts/INFORME_MISION_011_VALIDACION_SQL.md` (validación contra la base
  real restaurada, 303 OK de la 011).
- **Misiones:** 002–011.

## FASE 1 — Exploración analítica — **Iniciada** (misiones 011–012)

- **Objetivo:** que los filtros y catálogos conviertan la exploración en una
  herramienta real, no decorativa.
- **Funcionalidades:** filtros dinámicos con catálogos reales, clasificación
  por cardinalidad, búsqueda, filtros dependientes, períodos, exportación
  avanzada, configuraciones reutilizables.
- **Estado real tras la 012:**
  - ✅ Auditoría completa de filtros de las 8 consultas con cardinalidades
    medidas ([FILTROS_DATAEXTRACTOR.md](FILTROS_DATAEXTRACTOR.md)).
  - ✅ Catálogo SQL reutilizable (`ProveedorAnaliticoSql`) con whitelist,
    límites y cancelación.
  - ✅ ComboBoxes de las consultas poblados desde SQL (observación P3 de la
    011 corregida).
  - ✅ Filtros globales del dashboard (ejercicio/período) poblados desde la
    fuente.
  - MISIÓN 013: ✅ búsqueda incremental del dashboard (cuentas, centros de
    costo, subelementos) con debounce, cancelación y límites.
  - ⏳ Pendiente: búsqueda incremental en los filtros de las 8 consultas
    (Cliente, NumCons, Acta), filtros dependientes demostrables y
    autocompletado.
- **Dependencias:** FASE 0.
- **Riesgos:** sobrecargar la barra de filtros; mitigado con clasificación de
  cardinalidad y carga bajo demanda.
- **Criterios de aceptación:** catálogos reales, SQL parametrizado,
  COUNT/SELECT coherentes, UI sin bloqueos (verificado en la suite 012:
  fases `catalogos` y `filtros`).
- **Misiones:** 011–012 (continúa).

## FASE 2 — Modelo analítico y semántico — **En curso** (misiones 012–014)

- **Objetivo:** pasar de consultas aisladas a un modelo reutilizable.
- **Funcionalidades:** datasets, dimensiones, medidas, relaciones,
  jerarquías, formatos, metadatos, agregaciones, reutilización.
- **Estado real tras la 012:** existe la abstracción **`DefinicionAnalitica`**
  (registro central con origen, medida, dimensiones, filtros permitidos,
  regla aprobada y visualizaciones) y el **`ProveedorAnaliticoSql`** que
  agrega EN SQL Server. Cinco definiciones reales en uso (ventas-900,
  salarios-50, control-700-731, saldo-731, nominales-800-900).
- **Decisiones:** [ADR-002](decisions/ADR-002-DEFINICIONES-ANALITICAS.md).
- **MISIÓN 014:** ✅ motor contable independiente (`Core/Contabilidad`):
  clasificador en capas (nomenclador oficial Resolución 494/2016 OCR +
  empresarial JSON con precedencia), jerarquía virtual sin doble
  contabilización, reglas de saldos confirmadas (reales/nominales/memorándum,
  inicio histórico dinámico) y **catálogo unificado KPI/Cuadre** con expresión
  controlada tipada — ver [MOTOR_CONTABLE.md](MOTOR_CONTABLE.md).
- **MISIÓN 015:** ✅ auditoría adversarial y endurecimiento: nomenclador
  corregido contra el original (242 rangos / 266 subcuentas, regímenes),
  corrección de la jerarquía padre+hoja, de los widgets mensuales de la 012
  (cierre de ejercicio excluido) y del selector exacto; catálogo versionado,
  atómico y recuperable; filtro «sin centro de costo»; fase de validación
  `auditoria015` (SQL directo vs sistema) — ver
  `artifacts/INFORME_AUDITORIA_015.md`.
- **MISIÓN 015.1:** ✅ cierre de la auditoría sobre el PR #10: regla 5.1 también en
  las consultas SQL del proveedor, detalle de cuenta real reconciliado con el saldo,
  contador de registros descartados, controles preventivos por estado del período
  (Abierto / Cerrado / Sin definir, por entidad, ejercicio y mes, con cierre anual
  explícito) y nomenclador conciliado uno a uno con el Anexo 1 (242 / 266) — ver
  `artifacts/INFORME_MISION_015_1.md`.
- **Pendiente:** validar con el responsable contable la lectura de
  `saldo-731`, la semántica de los códigos prefijo de otros (`6991   1`,
  `6992   1`) y el régimen del nomenclador aplicable; incorporar el resto de
  la base con UX real (requiere Windows + SQL Server).
- **Pendiente (anterior):** relaciones entre definiciones y extensión de las 8 vistas
  como datasets del motor.
- **Dependencias:** FASE 0.
- **Riesgos:** sobre-abstraer para solo 5 definiciones; se adoptó el modelo
  mínimo que ya consume la primera plantilla.
- **Criterios de aceptación:** una definición se reutiliza en KPI, gráficos,
  matriz y detalle sin SQL duplicado (verificado por la fase `kpi`).
- **Misiones:** 012 (continúa).

## FASE 3 — Plantillas y dashboards — **Iniciada** (misión 012)

- **Objetivo:** paneles configurables y reutilizables sobre el modelo
  analítico.
- **Funcionalidades:** sistema de plantillas, galería, editor, widgets
  (KPI, gráficos, matriz, tabla), filtros globales, drill-down.
- **Estado real tras la 012 (implementado y probado en Linux; UI pendiente de
  CI Windows):**
  - ✅ Sistema de plantillas con cuatro conceptos separados (plantilla,
    dashboard personalizado, widget, definición analítica).
  - ✅ Galería con sistema/personalizadas/derivadas, duplicar, crear,
    eliminar, importar.
  - ✅ Editor visual separado del visor, por controles y teclado.
  - ✅ Persistencia JSON versionada con validación, migración de esquema y
    recuperación de archivos dañados (`IDashboardTemplateStore`).
  - ✅ Primera plantilla **Seguimiento Contable Versat** con los 4 KPI, 2
    gráficos mensuales, matriz 700–731 y tabla de nominales 800–900.
  - ✅ Drill-down desde cada widget hasta registros, conservando contexto.
  - MISIÓN 013 (maduración): ✅ filtros globales dimensionales (centro de
    costo multi-selección con búsqueda incremental, moneda) con aplicación
    por pasos y chips activos; ✅ herencia de filtros por widget con chip
    honesto; ✅ umbrales visuales configurables y persistentes (esquema v2);
    ✅ exportación contextual CSV desde cada widget (ADR-005);
    ✅ aceptación visual del módulo en el smoke CI con capturas reales.
  - ⏳ Pendiente: arrastrar y soltar opcional en el editor; capturas con
    DATOS reales del dashboard en CI (requieren SQL Server en el runner:
    mecanismo manual documentado en INFORME_MISION_013 §P5).
- **Decisiones:** [ADR-001](decisions/ADR-001-SISTEMA-PLANTILLAS-DASHBOARD.md).
- **Dependencias:** FASE 2.
- **Riesgos:** complejidad del editor; mitigado con capacidades declaradas
  por widget y regla dura: la UI configura presentación, nunca semántica.
- **Criterios de aceptación:** misión §40 (galería, duplicación, edición,
  KPI, matriz, detalle, cambio de ejercicio, cero≠ausencia).
- **Misiones:** 012 (se inicia).

## FASE 4 — Diseñador avanzado — **Pendiente**

- **Objetivo:** composición flexible y nuevos tipos de visualización.
- **Funcionalidades:** barras apiladas, circulares, combinados, tarjetas de
  comparación, indicadores de cumplimiento, tablas dinámicas, drag & drop
  opcional, reutilización de widgets entre plantillas, configuración avanzada
  (umbrales visuales por widget desde la UI).
- **Dependencias:** FASE 3.
- **Riesgos:** derivar hacia un diseñador universal prematuro; solo se
  añadirán familias con consumidor real (catálogo de widgets ya extensible
  sin condicionales por dashboard).
- **Criterios de aceptación:** una familia nueva se registra sin tocar los
  dashboards existentes.
- **Misiones:** futuras (013+).

## FASE 5 — Informes — **Pendiente**

- **Objetivo:** informes personalizados exportables.
- **Funcionalidades:** selección de datasets/dimensiones/medidas, filtros,
  visualizaciones, plantillas de informe, guardado, versionado, exportación
  **PDF y Excel** (hoy solo CSV).
- **Dependencias:** FASE 2 y 3.
- **Riesgos:** bibliotecas pesadas (ClosedXML ya presente vía OpenXML para
  XLSX); se evaluará PDF frente a necesidad real.
- **Criterios de aceptación:** informe reproducible desde configuración
  guardada sin reprogramar.
- **Misiones:** futuras.

## FASE 6 — Multiusuario — **Pendiente**

- **Objetivo:** usuarios, roles, permisos y bibliotecas compartidas.
- **Funcionalidades:** usuarios, roles, dashboards compartidos, bibliotecas
  comunes, auditoría, separación de entornos/empresas.
- **Dependencias:** FASE 3 con `IDashboardTemplateStore` migrable a base de
  datos (abstracción ya definida en la 012).
- **Riesgos:** infraestructura desproporcionada para un producto de
  escritorio; se activará con un caso de uso real.
- **Criterios de aceptación:** persistencia migrada sin reescribir el
  sistema de dashboards (el contrato de la interfaz se mantiene).
- **Misiones:** futuras.

## FASE 7 — Rendimiento y escalabilidad — **Pendiente** (cimientos en 012)

- **Objetivo:** uso profesional sin hardware desproporcionado.
- **Funcionalidades:** agregaciones (✅ ya en SQL Server desde la 012),
  caché con política, concurrencia, materialización selectiva,
  observabilidad (✅ nº de consultas y ms por actualización en la 012).
- **Dependencias:** FASE 2–3.
- **Riesgos:** caché sin invalidación (regla del proyecto: no implementar
  sin necesidad demostrada).
- **Criterios de aceptación:** tiempos medidos por widget/actualización y
  política de reutilización documentada (una consulta por definición por
  actualización: ya implementado).
- **Misiones:** 012 pone los cimientos; continúa.

## FASE 8 — Automatización y distribución — **Pendiente**

- **Objetivo:** actualizaciones e informes programados y distribución
  controlada.
- **Funcionalidades:** actualizaciones programadas, informes periódicos,
  historial de ejecuciones, distribución, registro de errores, auditoría.
- **Dependencias:** FASE 5 y 6.
- **Riesgos:** ejecutar SQL fuera de la sesión interactiva (necesita
  credenciales seguras y planificación).
- **Criterios de aceptación:** ejecución programada verificable con
  evidencia de corrida.
- **Misiones:** futuras.

---

## Fuera de alcance actual (documentado expresamente, misión §36)

Motor semántico completo · diseñador de medidas arbitrarias · editor SQL
para usuarios finales · cross-filtering avanzado entre todos los gráficos ·
dashboards compartidos en la nube · multiusuario · permisos empresariales
completos · informes programados · distribución automática · sistema
completo de plugins. Ninguno bloquea la arquitectura actual: las interfaces
(`IDashboardTemplateStore`, catálogo de widgets, definiciones) permiten
incorporarlos sin reescribir.

## Próxima misión recomendada (015)

1. Capturas con datos reales del dashboard/componentes en Windows con la base
   restaurada (procedimiento reproducible) o SQL Server como servicio en CI.
2. Catálogo de componentes: edición de componentes DESDE el editor del
   dashboard (hoy se añaden desde el catálogo), importación/exportación de
   componentes y objetivos/umbrales en KPI.
3. FASE 1 restante: búsqueda incremental en los filtros de las 8 consultas
   (Cliente, NumCons, Acta) y filtros dependientes demostrables.
4. FASE 4: dona/cumplimiento reales en KPI de componentes (visual declarada).
