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
| **012** | **Evolución BI: sistema de plantillas, filtros dinámicos y primer dashboard** | **Ver sección inferior** | `51099e3` (auditoría+Core), `cae234b` (WPF), docs final | `artifacts/INFORME_MISION_012_BI_DASHBOARDS.md` | ✅ Completada (evidencias Windows pendientes de CI — ver informe §Limitaciones) |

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
