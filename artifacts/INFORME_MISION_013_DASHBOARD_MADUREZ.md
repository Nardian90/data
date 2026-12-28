# INFORME MISIÓN 013 — Madurez funcional del dashboard BI y apertura de PR #8

- **Rama:** `feat/dashboard-functional-maturity-013` (independiente, creada
  desde `origin/main`) · **SHA base de main:** `3b567d8` (merge del PR #7,
  confirmado por API: PR #7 merged=true y los commits de la 012 presentes en
  main) · **SHA final:** véase la tabla de commits (§13).
- **Veredicto: MISIÓN 013 — COMPLETADA.** Todas las prioridades P1–P6
  implementadas y probadas; PR #8 abierto dirigido a `main`, sin fusionar.
  La única entrega parcial declarada son las **capturas con datos reales en
  CI** (el runner de GitHub no tiene SQL Server): mecanismo reproducible
  documentado en §11 y las capturas estructurales reales sí están en el smoke.

## 1. Estado inicial del repositorio

| Comprobación | Resultado |
|---|---|
| `git fetch origin`; PR #7 integrado en `main` | ✅ merged=true, merge commit `3b567d8` |
| MISIONES 012 en `main` | ✅ `b834732` y todos los commits previos presentes |
| Árbol de trabajo | limpio; rama nueva creada desde `origin/main` |
| Documentación leída antes de programar | roadmap, historial, filtros, informe 012, ADR 001–003, README y tests |

## 2. Entorno de ejecución

El entorno cloud se recicló (SQL Server, SDK y herramientas perdidos; el
clon sobrevivió). Se reconstruyó **reutilizando el procedimiento
controlado de la 011**: SQL Server 2022 Developer 16.0.4335.5 sin root ni
Docker (user namespaces), backup de Google Drive con **SHA-256 idéntico**
(`ceb5bd64…58ff`), `PacoCabrera` restaurada (1429 tablas · 187 vistas),
`dataextractor_ro` de solo lectura con credenciales fuera del repositorio.
No se reconstruyó nada de lo que sobrevivió sin comprobarlo primero.

## 3. Problemas encontrados y soluciones (P1–P6)

### P1 — Filtros analíticos funcionales

- **Filtros globales dimensionales** (ADR-004): centro de costo
  (multi-selección con búsqueda incremental) y moneda; aplicados como
  parámetros `@ccN/@moneda` en TODAS las consultas del proveedor (serie,
  matriz, saldo, desgloses, detalle paginado y en flujo). SELECT y COUNT
  reciben los mismos predicados (verificado).
- **Aplicación por pasos:** los cambios marcan «modificado» y solo consultan
  al pulsar **Aplicar filtros**; **Descartar cambios** restaura el estado
  aplicado. **Chips de filtros activos** con limpieza individual y global.
  Nunca consultas sorpresivas.
- **Búsqueda incremental** (§4.3): debounce 300 ms (DispatcherTimer),
  cancelación de la solicitud anterior al seguir escribiendo
  (`CancellationTokenSource` intercambiado por pulsación), resultados
  LIMITados con el total real y aviso de truncado («n de N coincidencias»),
  estados de carga/sin resultados/error, teclado (↓/↑/Enter/Esc).
- **Herencia por widget:** por defecto heredan los globales; los que no,
  usan centros específicos y muestran el chip «filtros propios» en su
  cabecera — nunca ignoran en silencio (regla de la 012 §21 cumplida y
  reforzada).
- **Contexto conservado** (§4.4): el drill-down recibe los filtros efectivos
  del widget y los aplica a desglose, registros y exportación; la vuelta al
  dashboard no reconsulta.
- **Filtros incompatibles:** cuenta/subcuenta NO se ofrecen como globales
  porque contradicen las reglas aprobadas de las definiciones (ADR-004);
  documentado en `docs/FILTROS_DATAEXTRACTOR.md` §6.2.

### P2 — Configuración real de widgets

- **Esquema v2** (`PlantillaDashboard.EsquemaActual = 2`): `UmbralMin`,
  `UmbralMax`, `UmbralDentro` (modo dentro/fuera), `HeredaFiltrosGlobales`,
  `CentrosCostoEspecificos`, `ExportarContexto`.
- **Migración v1→v2** verificada con una plantilla legada literal de la 012:
  `UmbralAlerta`→`UmbralMax`, herencia=true, contexto=true; guardado
  re-escribe con esquema 2. Las plantillas ya guardadas no se rompen
  (probado).
- **Validación:** mínimo ≤ máximo; no-herencia exige centros específicos.
- **Umbrales sin significado contable:** solo colorean el KPI y dibujan
  líneas discontinuas en el gráfico, con tooltip que lo declara. Sin
  configuración → presentación neutral.
- **Editor comprensible:** la nueva fila de configuración usa lenguaje
  llano («Umbrales visuales (opcional)», «Hereda filtros globales», «Incluir
  contexto al exportar»); los valores persisten y se recuperan.

### P3 — Exportación desde cada widget

- Botón **CSV** en la cabecera de cada widget + exportación del drill-down:
  KPI (serie/saldo/matriz subyacente), gráficos (serie), matriz (celdas con
  estado), tabla (desglose) y detalle (en flujo, paginado a nivel SQL).
- **Contrato RFC 4180** (ADR-005): CRLF, escape de comillas/separador/saltos,
  UTF-8 con BOM, decimales **invariantes**, NULL como vacío, fechas ISO.
- **Contexto configurable:** filas `# Campo: valor` (plantilla, widget,
  ejercicio, filtros, fecha) recortables por widget.
- **Streaming:** 20 333 filas exportadas en 688 ms medidos sin materializar.

### P4 — Experiencia visual

Cabecera de widget con procedencia de la definición y tooltip con la regla
aprobada; barra de filtros agrupada con etiquetas legibles; estados de
carga/error/vacío por widget; chips de filtros; KPI con umbrales; gráfico
con líneas de umbral; galería navegable sin conexión (estado honesto).

### P5 — Aceptación visual real

Sección **[16]** nueva en `ci/wpf-ui-smoke.ps1` (ver §11).

### P6 — Rendimiento (medido, instancia efímera 1600 MB)

| Operación | Medido |
|---|---|
| Carga completa del dashboard (5 definiciones, ~10 consultas) | 4040 ms |
| Recarga con filtro de centro aplicado | 222–318 ms |
| Búsqueda incremental (cuentas '9' → 20 de 110) | 1 ms |
| Búsqueda de catálogo de centros completo (59) | ~1 s |
| Apertura de detalle (drill-down paginado 200) | 508–739 ms |
| Exportación en flujo 829 / 20 333 filas | 589 / 688 ms |
| Cancelación de recarga obsoleta | observada (OperationCanceledException) |
| Error SQL (base inexistente) | mensaje controlado, sin excepción al usuario ni contraseñas |
| Consultas duplicadas | 0 (una por definición+filtros, compartidas) |

## 4. Archivos modificados

**Core:** `Analytics/TiposAnaliticos.cs` (FiltrosAnaliticos + declaraciones),
`Analytics/ProveedorAnaliticoSql.cs` (filtros dimensionales + búsqueda
incremental), `Dashboards/SistemaPlantillas.cs` (esquema v2 + validaciones),
`Analytics/ExportadorCsv.cs` (nuevo). **App:**
`Controls/BusquedaIncrementalBox.cs` y `Controls/FiltroMultiSeleccionControl.cs`
(nuevos), `Controls/GraficoSerieControl.cs` (umbrales),
`Views/DashboardsView.xaml.cs` (filtros, exportación, chips),
`Views/DashboardEditorView.cs` (configuración v2),
`Views/DetalleWidgetView.cs` (contexto + contrato CSV).
**CI:** `ci/wpf-ui-smoke.ps1` (sección [16]).
**Tests:** `tests/DataExtractor.SqlValidation/Program.cs` (4 fases nuevas).
**Docs:** FILTROS §6, ROADMAP, HISTORIAL, ADR-004/005, README, tests/README.

## 5. Decisiones arquitectónicas

[ADR-004 — filtros globales y compatibilidad por definición](../docs/decisions/ADR-004-FILTROS-GLOBALES-COMPATIBILIDAD.md):
dimensionales SQL + semántica declarada por definición; cuenta/subcuenta no
globales por contradecir reglas aprobadas. Incluye el hallazgo: **la cuenta
900 lleva `[C Costo] NULL` en 2026 (22/22 filas)** — el filtro con rigor la
deja vacía; interpretación contable pendiente del responsable.

[ADR-005 — contrato CSV de widgets](../docs/decisions/ADR-005-CONTRATO-CSV-WIDGETS.md):
RFC 4180 + BOM + decimales invariantes + contexto recortable; el módulo
Consultas conserva su contrato 011 validado (cambio sin defecto demostrado,
regla del proyecto).

## 6. Pruebas ejecutadas y resultados exactos

| Suite | Resultado |
|---|---|
| `filtrosdash` (nueva) | **10 OK · 0 FALLOS** |
| `busqueda` (nueva) | **7 OK · 0 FALLOS** |
| `configuracion` (nueva) | **7 OK · 0 FALLOS** |
| `exportacionwidget` (nueva) | **9 OK · 0 FALLOS** |
| Regresión 011+012 completa (`todo`) | **333 OK · 0 FALLOS** |
| Plataforma (unitarias+seguridad) | **213 OK · 0 FALLOS · 8 SKIP** (selftests Windows, como siempre) |
| T1–T13 integración | **52 OK · 0 FALLOS** |
| Build solución (Linux) Debug+Release | **0 errores** |
| **CI Windows del PR (SHA `aec3aa0`)** | **build SUCCESS** (runs 52348381924/52348431021) · **smoke SUCCESS exit 0** (runs 52348381938/52348431005) con la sección [16] completa: 10 aserciones 013-AV OK y 5 capturas PNG reales |

Evidencias: `artifacts/evidencias/013/`.

## 7. Trazabilidad requisito → implementación → prueba → evidencia

| Requisito (misión) | Implementación | Prueba | Evidencia |
|---|---|---|---|
| §4.1 filtros globales con valor | filtros dimensionales + compatibilidad | filtrosdash 1–8 | suite_013_filtrosdash.txt |
| §4.2 aplicar/cancelar/chips | aplicación por pasos en DashboardsView | compilación + smoke [16] 013-AV 2 | capturas CI |
| §4.3 búsqueda incremental | BusquedaIncrementalBox + proveedor | busqueda 1–7 | suite_013_busqueda.txt |
| §4.4 contexto conservado | drill-down con FiltrosAnaliticos | filtrosdash 6–7 | suite_013_filtrosdash.txt |
| §5 configuración persistente | esquema v2 + migración | configuracion 1–7 | suite_013_configuracion.txt |
| §5 umbrales configurables | UmbralMin/Max/Dentro | configuracion 4 + compilación | suite_013_configuracion.txt |
| §6 exportación contextual | ExportadorCsv + botones CSV | exportacionwidget 1–9 | suite_013_exportacionwidget.txt |
| §8 aceptación visual | smoke sección [16] | CI Windows | capturas del run |
| §9 rendimiento | mediciones §3-P6 | medidor dedicado | rendimiento_013.txt |

## 8. Métricas de rendimiento

Ver tabla en §3-P6 (medidas contra la base real; el medidor completo queda
como evidencia `rendimiento_013.txt`). Sin consultas sin parámetros, sin
bloqueos de UI (todas las consultas asíncronas y cancelables), sin
materializar conjuntos grandes (agregación en SQL y exportación en flujo).

## 9. Seguridad

Sin credenciales en commits ni logs; secretos del sandbox en `chmod 600`
fuera del repositorio; la base solo en modo lectura (`dataextractor_ro`);
el JSON de plantillas solo contiene identificadores registrados (probado
en 012 y re-verificado en `configuracion`); sin tokens en documentación.
**Aviso reiterado: el token de GitHub personal del propietario sigue
expuesto en el chat de las misiones 012–013 y debe rotarse** (no se
reproduce aquí ni se incorpora a ningún archivo).

## 10. Limitaciones pendientes

1. **Capturas con DATOS reales del dashboard en CI**: el runner de GitHub
   Actions no tiene SQL Server. Ver §11 para el mecanismo reproducible.
2. Debounce/cancelación de la búsqueda son validados por compilación y
   contrato SQL (la fase `busqueda`); su ejercicio interactivo requiere
   Windows (el smoke navega el módulo y valida UIA).
3. Drag & drop opcional en el editor: pendiente (teclado y controles
   completos ya disponibles, como exige la misión).
4. El módulo Consultas mantiene su contrato CSV 011 (documentado en
   ADR-005): unificar contratos exigiría revalidar T11 sin defecto
   demostrado.

## 11. Aceptación visual real (P5) — mecanismo

**Integrado en el smoke (CI Windows, sección [16], EJECUTADO Y VERDE —
evidencia `ci_windows_smoke_013.txt`):** galería Dark/Light, visor con barra
de filtros y estado sin conexión, editor con configuración v2, guardado real
de una copia personalizada, galería con la copia persistida. 10 aserciones
013-AV OK (presencia UIA de filtros globales, botones CSV, umbrales,
herencia, guardado persistido) y 5 capturas PNG reales (1024×720,
resolución natural del runner).

**Estados dependientes de datos** (dashboard con datos, filtros aplicados,
KPI seleccionado, gráficos con series, matriz con incidencias, drill-down,
exportación con contenido): procedimiento reproducible en una máquina
Windows con la base restaurada (mismo procedimiento que
`docs/RESTAURACION_BASE.md`):

1. Restaurar la base y conectar el perfil (módulo Conexiones).
2. Abrir Dashboards → Seguimiento Contable Versat → capturar a 1920×1080 y
   1366×768, Dark y Light (sección de temas en Configuración).
3. Aplicar un centro de costo → capturar chips y widgets.
4. Abrir detalle de un KPI, una celda de la matriz y exportar CSV → capturar.
5. Entrar al editor, configurar umbrales/herencia y guardar → capturar.

El smoke CI valida el andamiaje de estos pasos (los controles existen y son
invocables por UIA); el contenido de datos requiere el SQL Server real.

## 12. Commits

| # | Commit | Contenido |
|---|---|---|
| 1 | Core | filtros dimensionales + búsqueda incremental + esquema v2 + ExportadorCsv |
| 2 | App | UI: filtros, chips, editor v2, exportación por widget, umbrales |
| 3 | Tests | 4 fases nuevas (33 OK) |
| 4 | CI + docs + informe | smoke [16], FILTROS §6, ADR 004/005, roadmap, historial, READMEs, este informe |

(SHAS exactos en el PR; la rama no contiene ningún commit ajeno ni
reescritura: creada desde `origin/main` `3b567d8`.)

## 13. SHA final y PR

- **SHA base:** `3b567d8` (origin/main, merge del PR #7).
- **Rama:** `feat/dashboard-functional-maturity-013`.
- **SHA final:** el extremo de la rama en el PR #8 al cierre de la misión
  (los commits posteriores a `aec3aa0` — cuyas evidencias de CI se citan
  en §6/§11 — son exclusivamente de documentación del propio informe:
  `27b8106` y `b771605`).
- **PR #8:** «feat: dashboard BI functional maturity and UX improvements» —
  **https://github.com/Nardian90/data/pull/8** — dirigido a `main`, ABIERTO y
  SIN FUSIONAR. CI del PR verde: build SUCCESS y smoke SUCCESS (sección [16]
  incluida).
