# Historial de evolución de DataExtractor

> Trazabilidad verificable de las misiones del proyecto (misión §28): cada fila
> procede de commits, informes y evidencias reales del repositorio — nada
> declarado sin evidencia. Las misiones 002–004 (cierre del expediente
> original) quedaron documentadas en sus commits e informes históricos; la
> tabla recoge las misiones con informe publicado en `artifacts/`.

| Misión | Objetivo | Resultado | Commit de cierre | Informe | Estado |
|---|---|---|---|---|---|
| 005 | Publicación y auditoría de arquitectura BI inicial | Estudio de arquitectura BI, visión de evolución y cierre técnico del expediente | `f12a0c4` | `artifacts/INFORME_MISION_005.md` | ✅ Completada |
| 007 | Publicación autónoma en GitHub | Pipelines de publicación win-x64 y evidencia de despliegue | `e7e7966` | `artifacts/INFORME_PUBLICACION_GITHUB_007.md` | ✅ Completada |
| 008 | Rediseño UX/UI del módulo Consultas | Biblioteca de tarjetas + espacio de trabajo; contraste WCAG real | `b293ee7` + fixes CI (`96810cd`) | `artifacts/INFORME_MISION_008_UX_UI.md` | ✅ Completada |
| 009 | Auditoría visual de aceptación | D-009-1 (ListBox accesible) y D-009-2 (notificación sin solapes) corregidos; 12 evidencias a 1920×1080/1366×768 Dark/Light | `6672409` (informe; correcciones `5466a6f`, `987b700`) | `artifacts/INFORME_ACEPTACION_VISUAL_009.md` | ✅ Completada |
| 010 | Estabilización | Correcciones P2 verificadas, selftests de regresión UIA obligatorios, 105 OK en CI | `df68834` | `artifacts/INFORME_MISION_010_ESTABILIZACION.md` | ✅ Completada |
| 011 | Validación SQL real de las 8 consultas | Base Versat restaurada en SQL Server 2022 (sin root); D-011-1 (esquema real) y D-011-2 (flujo de exportación) corregidos; 8/8 consultas VALIDADAS celda a celda; suite 303 OK | `0704c5a` (HEAD de la misión; corrección de esquema `4ed1929`) | `artifacts/INFORME_MISION_011_VALIDACION_SQL.md` | ✅ Completada |
| **012** | **Evolución BI: sistema de plantillas, filtros dinámicos y primer dashboard** | **Ver sección inferior** | `51099e3` (auditoría+Core), `cae234b` (WPF), docs final | `artifacts/INFORME_MISION_012_BI_DASHBOARDS.md` | ✅ Completada |
| **013** | **Madurez funcional del dashboard BI y apertura de PR #8** | **Ver sección inferior** | rama `feat/dashboard-functional-maturity-013` desde `3b567d8` (merge del PR #7) | `artifacts/INFORME_MISION_013_DASHBOARD_MADUREZ.md` | ✅ Completada (PR #8 abierto, sin fusionar) |
| **014** | **Motor contable, clasificador jerárquico y catálogo unificado de KPI/Cuadres** | **Ver sección inferior** | rama `feat/motor-contable-014` derivada del PR #8 abierto (dc8b871) — dependencia documentada | `artifacts/INFORME_MISION_014_MOTOR_CONTABLE.md` | ✅ Completada (PR apilado sobre PR #8, sin fusionar) |

## MISIÓN 012 — detalle verificable

- **Auditoría medida:** matriz de filtros de las 8 consultas con tipos
  `sys.columns`, cardinalidades `COUNT(DISTINCT)` y rangos reales
  (`docs/FILTROS_DATAEXTRACTOR.md`), ejecutada contra la base `PacoCabrera`
  restaurada de nuevo en una instancia efímera SQL Server 2022 (SHA-256 del
  backup idéntico al documentado).
- **Arquitectura (ETAPA B):** `DefinicionAnalitica` + `ProveedorAnaliticoSql`
  (agregación en SQL Server, sin SQL duplicado entre resumen y detalle),
  sistema de plantillas (`PlantillaDashboard`/`InstanciaWidget`/catálogo de
  widgets con capacidades) y persistencia JSON versionada
  (`IDashboardTemplateStore`).
- **Primer dashboard (ETAPA E):** plantilla del sistema **Seguimiento Contable
  Versat** con 8 widgets (4 KPI, 2 gráficos mensuales, matriz 700–731, tabla
  de nominales 800–900), ejercicio 2026 por defecto y cambio de ejercicio,
  distinción cero real / sin registros / sin información disponible, y
  drill-down con desglose → registros paginados → exportación CSV.
- **Pruebas (ETAPA F, Linux):** fases nuevas `kpi` (13 OK), `catalogos`
  (6 OK) y `plantillas` (11 OK) contrastadas contra SQL directo; regresión
  íntegra: 011+012 = **333 OK · 0 FALLOS**; plataforma 213 OK; T1–T13 52 OK.
- **CI Windows de la rama (verificado tras el push):** build Debug+Release
  **SUCCESS** (run 52320209422) y smoke WPF **SUCCESS** (run 52320209431):
  selftest de recursos con navegación de 7 módulos (57 checks · 0 fallas) y
  verificación UIA de «Dashboards» en el árbol. Las **capturas específicas
  del dashboard** quedan para la 013 (declarado, no simulado).


## MISIÓN 013 — detalle verificable

- **Base:** `origin/main` = `3b567d8` (merge del PR #7); rama independiente
  `feat/dashboard-functional-maturity-013`. La base Versat se restauró de
  nuevo en una instancia efímera SQL Server 2022 (SHA-256 idéntico) porque el
  entorno cloud se recicló.
- **P1 Filtros:** globales dimensionales (centro de costo multi-selección
  con búsqueda incremental —debounce 300 ms, cancelación, límites con total
  real— y moneda), aplicación por pasos con Aplicar/Descartar, chips activos
  con limpieza individual, herencia por widget con chip honesto, drill-down
  que conserva el contexto (ADR-004).
- **P2 Configuración:** esquema v2 (umbrales UmbralMin/UmbralMax con modo
  dentro/fuera, herencia de filtros, centros específicos, contexto de
  exportación) con migración v1→v2 verificada y plantillas de la 012 intactas.
- **P3 Exportación:** CSV contextual desde cada widget (KPI, gráficos,
  matriz, tabla, drill-down) con contrato RFC 4180 (ADR-005): CRLF, escape,
  BOM, decimales invariantes, contexto recortable; streaming para conjuntos
  grandes (20 333 filas → 688 ms medidos).
- **P5 Aceptación visual:** sección [16] del smoke CI con capturas REALES
  en Windows de galería, visor, editor, guardado, copia personalizada y
  temas (lo alcanzable sin SQL en el runner; lo dependiente de datos queda
  como procedimiento reproducible documentado).
- **Pruebas:** 4 fases nuevas (filtrosdash 10, busqueda 7, configuracion 7,
  exportacionwidget 9 = 33 OK) + regresión completa 011+012 (333 OK) y
  suites de plataforma/T1–T13 sin regresiones.


## MISIÓN 014 — detalle verificable

- **Base:** PR #8 SIGUE ABIERTO → la rama `feat/motor-contable-014` deriva de
  `dc8b871` (extremo del PR #8) y el PR de la 014 se abre APILADO sobre esa
  rama; al fusionarse el PR #8, GitHub reorienta automáticamente a `main`.
- **Motor contable** (`Core/Contabilidad`, independiente de SQL/UI):
  clasificador en dos capas (oficial Resolución 494/2016 por OCR de la Gaceta
  + empresarial JSON), jerarquía con padres virtuales y sin doble
  contabilización, reglas 5.1/5.2/5.3 con inicio histórico dinámico, y catálogo
  unificado KPI/Cuadre con expresión tipada controlada (sin SQL de usuario).
- **Semántica de cierres documentada** (inspección real): cierre(N) =
  −Σ ordinarios(N); con la regla 5.1 los saldos coinciden con Excel/SQL.
- **Pruebas:** fases `motor` (14 OK: Pruebas A–F exactas contra SQL, incluida
  la incidencia REAL de memorándum −1 357,08 en 2026) y `sintetico` (15 OK:
  signos, jerarquía, niveles configurables, inicio 2027, tolerancias, estados,
  capas, catálogo) + regresión completa previa en verde.
- **UI:** catálogo de componentes (crear/editar/duplicar/desactivar/eliminar/
  restaurar/previsualizar/añadir al dashboard), widgets de componente en el
  dashboard y drill-down hasta registros con exportación CSV. Smoke CI con
  sección [17] del catálogo.

## MISIÓN 015 — Auditoría adversarial, validación contable y hardening

- **Estado del repositorio (hallazgo de proceso):** `main` contiene la 013
  (PR #8) pero **no** la 014: el PR #9 se integró en la rama
  `feat/dashboard-functional-maturity-013`, no en `main`. La auditoría parte
  de esa rama (SHA `6f612bd`) y su PR se apila sobre ella.
- **Hallazgos corregidos (P1):** jerarquía que perdía los registros propios de
  un nodo padre+hoja (cuenta 646 en la base real); widgets mensuales de la
  012 que mezclaban el cierre de ejercicio con diciembre (ventas-900 ·
  diciembre 2022: −15 720 073,22 correcto frente a +160 211 024,85 con el
  cierre); selector exacto y series que ignoraban el mes de corte; neto de
  memorándum a un corte que incluía el cierre del ejercicio y ejercicios
  posteriores.
- **Hallazgos corregidos (P2/P3):** catálogo sin versionado real, escrituras
  no atómicas, archivos no cargados silenciosos, eliminación sin
  confirmación ni recuperación, «Desactivar» sobre plantillas del sistema,
  KPI sin datos mostrado como 0,00, operando sin datos tratado como cero,
  frecuencia anual evaluada en cualquier mes, filas sin centro de costo no
  seleccionables, comodines de LIKE y rutas por Id sin validar, nomenclador
  con 8 códigos nuevos y 39 entradas de otro régimen ausentes (47 rangos), 2 subcuentas
  omitidas y 21 descripciones truncadas (conciliación exacta en la MISIÓN 015.1 §7).
- **Pruebas:** bloque `015-*` en Platform.Tests (59 comprobaciones sintéticas)
  y fase `auditoria015` en SqlValidation (15 comprobaciones contra la base
  real con SQL directo: reales 9/9, nominales 6/6, inicio histórico
  2019/2022/2027, jerarquía ≡ Σ de la vista, 710–799 individual, memorándum
  −1 357,08, widgets 012 ≡ SQL, filtro sin centro, LIKE, inyección, catálogo).
- **Smoke CI:** sección [18] (plantillas protegidas, duplicar, eliminación
  confirmada y recuperable, tema claro y 1366×768).

## MISIÓN 015.1 — Cierre de auditoría, correcciones y validación preventiva

- **Regla 5.1 en SQL:** `ProveedorAnaliticoSql` limita los ordinarios al ejercicio consultado y
  los cierres a `[inicio efectivo, ejercicio)`; el inicio no cambia con los filtros
  dimensionales (tampoco en el modelo en memoria, incluso si el filtro no devuelve filas).
- **Detalle reconciliado:** una cuenta real muestra los cierres anteriores y los ordinarios hasta
  el corte (ejercicio, período y tipo por registro); la suma de las páginas es el saldo del motor.
  En nominales/memorándum los cierres se marcan y no forman parte del acumulado. El inicio se pasa
  como parámetro (la subconsulta escalar dentro del `OR` costaba >72 s de CPU).
- **Registros descartados** contados por `COUNT(*)` (registros, no grupos).
- **Controles preventivos:** estado del período por entidad, ejercicio y mes (Abierto / Cerrado /
  Sin definir), cierre anual explícito, dictámenes «Desviación provisional», «Dentro de tolerancia
  (provisional)» y «Sin dictamen»; persistencia local atómica sin credenciales, con identificador
  estable del perfil y conservación de archivos no cargables. Los importes no cambian con el estado.
- **Nomenclador:** conciliación reproducible (`ci/nomenclador_conciliacion.py`): 242 rangos y 266
  subcuentas coinciden con la Gaceta; corregidos la descripción de 280–289 y la cuenta matriz de
  las seis subcuentas de 421–424; descripciones alineadas con el texto oficial.
- **Pruebas:** `015.1-*` en Platform.Tests (42 comprobaciones, incluidos los 12 escenarios
  sintéticos de estados) y pruebas I–L en `auditoria015` (regla 5.1 a tres bandas, detalle
  reconciliado, registros descartados, estados sobre la base real).

