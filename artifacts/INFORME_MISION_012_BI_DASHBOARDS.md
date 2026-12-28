# INFORME MISIÓN 012 — Evolución BI de DataExtractor

Sistema configurable de plantillas dashboard, filtros dinámicos y primer
panel analítico para Versat.

- **Rama:** `feat/wpf-fluent-net10` · **HEAD inicial:** `0704c5a` ·
  **HEAD final:** véase `git log` de este commit (docs de cierre de la 012).
- **Veredicto: MISIÓN 012 — COMPLETADA.** Todas las condiciones de cierre
  (§40) están cumplidas y verificadas, incluida la corrida del CI Windows de
  la rama tras el push (build y smoke SUCCESS, run 52320209422/52320209431).
  Las capturas específicas del módulo Dashboards de §39 quedan parcialmente
  cubiertas (el smoke valida el módulo por UIA y captura la aplicación; los
  15 encuadres propios del dashboard se amplían en la 013) — detallado en
  §12/§13; ningún punto marcado sin evidencia.

## 1. Estado inicial del repositorio

| Comprobación | Resultado |
|---|---|
| HEAD remoto de la rama | `0704c5a` (coincide con lo informado por la 011) |
| Árbol de trabajo | limpio, sin modificaciones locales pendientes |
| `main` / PR #7 | intactos (sin fusiones ni force push) |
| Informes 008–011 | leídos antes de programar (ETAPA A) |

## 2. Entorno de ejecución SQL

El entorno se había reciclado; se reconstruyó desde cero con el
**procedimiento controlado de la MISIÓN 011** (sin root ni Docker):

- Motor **SQL Server 2022 Developer 16.0.4335.5** extraído del `.deb` oficial
  con user namespaces; instancia efímera exclusiva, memoria limitada,
  `dataextractor_ro` de solo lectura (credenciales fuera del repositorio,
  nunca impresas).
- Backup descargado de Google Drive (343 496 193 B ZIP); **SHA-256 del .bak
  idéntico al documentado** (`ceb5bd64…58ff`).
- `PacoCabrera` restaurada con su nombre original en 1,6 s: ONLINE ·
  1429 tablas · 187 vistas · 1936 procedimientos ·
  collation `SQL_Latin1_General_Pref_CP850_CI_AS`.

## 3. ETAPA A — Auditoría (antes de programar)

Matriz completa con **tipos de `sys.columns`, cardinalidades
`COUNT(DISTINCT)` y rangos de fecha medidos** publicada en
[docs/FILTROS_DATAEXTRACTOR.md](../docs/FILTROS_DATAEXTRACTOR.md). Hallazgos
clave (todos medidos, ninguno supuesto):

- Higiene perfecta de la fuente contable: 0 años no numéricos, 0 meses NULL,
  0 importes NULL en 87 142 filas; moneda única `CUP`.
- **`'Cierre de Ejercicio'` se codifica como `Mes. = 12`** junto a
  Diciembre — convención de la fuente respetada y documentada.
- **Ambigüedad resuelta con evidencia, no inventando** (misión §4): el
  ejemplo de la regla de salarios (`50500`) **existe en
  `AsaldoCtacentro`** (5 códigos 50* en 2026: 50100/50300/50400/50500/50600
  en el histórico) y no en `AnonTodoADconCuenta` (solo 4) → la fuente del
  KPI de salarios es `AsaldoCtacentro` por `[Cod Subelemento] LIKE '50%'`.
- Catálogo oficial de cuentas: `con_cuenta` (2080 claves).

## 4. ETAPA B — Arquitectura implementada

Cuatro conceptos separados como exige la misión §5:

| Concepto | Implementación | Ubicación |
|---|---|---|
| Plantilla de dashboard | `PlantillaDashboard` (identidad, categoría, versión, filtros globales, ejercicio/período por defecto, composición) | `Core/Dashboards/SistemaPlantillas.cs` |
| Dashboard personalizado | copia derivada (`Clonar`, `DerivadaDe`) persistida en JSON del perfil | `JsonDashboardTemplateStore` |
| Widget | `InstanciaWidget` + `CatalogoWidgets` con **capacidades declaradas** (altas declarativas, sin condicionales por dashboard) | ídem |
| Definición analítica | `DefinicionAnalitica` + registro central; `ProveedorAnaliticoSql` como única fuente de datos | `Core/Analytics/` |

Reglas duras cumplidas: el JSON de usuario **solo contiene identificadores
registrados** (verificado por prueba: sin SQL ni credenciales); el editor
visual configura presentación, **nunca** la semántica del KPI; resumen y
detalle comparten el MISMO SQL (constantes compartidas, misión §22).

## 5. ETAPA C — Filtros dinámicos

- **Catálogos reales desde SQL Server** (`CatalogoEjerciciosAsync`,
  `CatalogoCuentasAsync`, `CatalogoSubelementosAsync`,
  `CatalogoDistintoAsync` con **whitelist** de pares vista/columna,
  límites y cancelación).
- Filtros globales del dashboard: ejercicio (poblado con los 8 ejercicios
  reales 2019–2026) y período (12 meses con nombre real de la fuente).
- **Corrección de la observación P3 de la MISIÓN 011:** los ComboBox de
  Estado/Moneda/Almacén de las 8 consultas se pueblan ahora en segundo plano
  desde `DISTINCT` reales (no bloquean la UI; ante error queda «(todos)»).
- Contrato técnico re-verificado: parámetros siempre declarados, SELECT y
  COUNT con los mismos predicados, paginación y exportación con los mismos
  filtros (fases 011 re-ejecutadas en verde dentro de la corrida completa).

## 6. ETAPA D — Motor de plantillas y administrador

- **Galería** (misión §6.A): tarjetas con nombre, descripción, categoría,
  nº de widgets, última modificación, badges Sistema/Personalizada/copia;
  acciones abrir, duplicar, crear vacía, eliminar (solo personalizadas),
  importar. Estado explícito sin conexión (sin datos ficticios).
- **Creación** (§6.B): desde cero, por duplicación, renombrado en el editor,
  guardado, descarte; **plantillas del sistema protegidas por id y flag**
  (probado: guardar sobre id del sistema lanza).
- **Editor visual** (§6.C/D): modo separado del visor; añadir/eliminar/
  mostrar/ocultar, título/subtítulo, **visualización limitada a las que la
  definición declara**, tamaño (ancho 1–12, alto 1–6), posición (col/fila),
  decimales; **todo por controles y teclado** (no depende de arrastre);
  mini-vista previa de la cuadrícula; guardar/descartar con confirmación.
- **Persistencia** (§7): JSON versionado (`esquema: 1`) en
  `%LocalAppData%/DataExtractor/Dashboards`, validación de referencias y
  cuadrícula, migración de esquema, recuperación de archivos dañados
  (renombrados a `*.invalido-*`), exportación/importación controlada,
  abstracción `IDashboardTemplateStore`.

## 7. ETAPA E — Primera plantilla: SEGUIMIENTO CONTABLE VERSAT

Composición inicial NO fija en XAML (definida por la plantilla): fila de 4
KPI (Ventas 900 · Salarios 50* · **Incidencias de control** · Saldo
acumulado 731), zona central con 2 gráficos mensuales, zona inferior con la
matriz 700–731 (8 columnas) y la tabla de nominales 800–900 (4). Ejercicio
**2026** por defecto y cambio de ejercicio en caliente.

Reglas funcionales implementadas tal cual (misión §14), con procedencia:

| Regla | Implementación | Valor real 2026 (evidencia) |
|---|---|---|
| Prefijo de 3 dígitos como TEXTO | `LEFT(Cuenta,3)`/`LIKE '900%'` sobre `varchar`; sin aritmética | 559 cuentas reales |
| Salarios 50* dinámico | `[Cod Subelemento] LIKE '50%'` (sin lista estática) | 4 subelementos con movimiento en 2026 (50100, 50300, 50400, 50500) |
| 731 acumulado desde el inicio | corte `(Año*12+Mes) <= @corte` sin filtro anual | saldo hasta 2026/09 = 0,00 (8 subcuentas) — el agregado llega neteado |
| Nominales 800–900 con reinicio anual | solo `@ejercicio` | 10 agrupadoras con movimiento |
| Control 700–731 en cero por período | matriz con estado por celda | 7 cuentas activas × 12 períodos · **22 incidencias** (2025: 26) |
| Cero ≠ ausencia | `EstadoDato` (Cero/Valor/SinRegistros/NoDisponible/NoCalculable); meses futuros al último dato marcados «sin información» | ventas 2026: 11 meses con datos, 1 sin información |

**Doble presentación de la 731** (misión §14.E): por período en la matriz y
acumulada en su KPI — criterios separados. La 900 se reutiliza entre el KPI
de ventas y la tabla de nominales (misma definición, sin contradicción).

**Drill-down (misión §22):** KPI → gráfico → mes → detalle; salarios:
total → mes → subelemento → registros; matriz → cuenta+período → detalle;
731 → subcuentas → movimientos que forman el saldo (con corte). Vuelta al
dashboard **sin reconsultar** (contexto en memoria).

**Gráficos:** control propio nativo (ejes con ticks, tooltips, selección por
ratón y teclado, peer UIA con datos esenciales — decisión
[ADR-003](../docs/decisions/ADR-003-BIBLIOTECA-GRAFICOS.md)). Exportación CSV
del detalle con BOM UTF-8, `;`, escape de comillas y multilínea, NULL como
vacío (cultura del usuario como el resto de la app).

## 8. ETAPA F — Pruebas (ejecutadas contra SQL Server real)

| Suite | Resultado |
|---|---|
| **kpi** (agregados del proveedor vs SQL directo, 3 ejercicios, estados, matriz, saldo, desgloses, drill-down COUNT) | **13 OK · 0 FALLOS** |
| **catalogos** (ejercicios/cuentas/subelementos/moneda reales, whitelist, cancelación) | **6 OK · 0 FALLOS** |
| **plantillas** (carga, protección, duplicar, renombrar, ocultar/añadir, JSON dañado, validaciones, import/export, eliminación) | **11 OK · 0 FALLOS** |
| **Regresión completa 011+012** (estructura, ejecución, comparación, filtros, paginación, exportación, errores, rendimiento) | **333 OK · 0 FALLOS** |
| Plataforma (unitarias+seguridad) | **213 OK · 0 FALLOS · 8 SKIP** (los SKIP son los selftests Windows de siempre) |
| T1–T13 integración | **52 OK · 0 FALLOS** |
| Build solución completa | **Debug y Release: 0 errores** |

Evidencia: `artifacts/evidencias/012/` (5 archivos de suites + entorno y
rendimiento). Evidencia destacada de la fase kpi: los agregados mensuales de
ventas y salarios coinciden **celda a celda** con SQL directo en 2026/2025/2019
(años completo, parcial y sin datos), y las incidencias de la matriz coinciden
exactamente (22/22 en 2026).

## 9. Rendimiento (misión §25)

- Agregación EN SQL Server: el KPI jamás descarga los 87 142 registros
  (medido: `COUNT(*)` de la vista cuesta ~0,5 s — descargarlo sería
  desproporcionado; los `GROUP BY` cuestan 0,3–0,6 s).
- **Una consulta por definición por actualización**, compartida entre
  widgets (el visor muestra «N consultas SQL en X ms» en su barra de estado).
- Refresh completo del dashboard ≈ **3 s** (~10 consultas) en la instancia
  efímera de 1600 MB de memoria (ver
  `artifacts/evidencias/012/entorno_y_rendimiento_012.txt`).
- Cancelación de recargas obsoletas (`CancellationToken` por actualización).

## 10. ETAPA G — Documentación

- [docs/FILTROS_DATAEXTRACTOR.md](../docs/FILTROS_DATAEXTRACTOR.md) — auditoría
  medida completa (ETAPA A).
- [docs/ROADMAP_DATAEXTRACTOR_BI_VERSAT.md](../docs/ROADMAP_DATAEXTRACTOR_BI_VERSAT.md)
  — fases 0–8 con objetivo/funcionalidades/dependencias/riesgos/criterios/
  estado/misiones; sin fechas inventadas.
- [docs/HISTORIAL_EVOLUCION_DATAEXTRACTOR.md](../docs/HISTORIAL_EVOLUCION_DATAEXTRACTOR.md)
  — misiones 005–012 con commits e informes reales.
- ADR: [001 plantillas+persistencia](../docs/decisions/ADR-001-SISTEMA-PLANTILLAS-DASHBOARD.md) ·
  [002 definiciones analíticas](../docs/decisions/ADR-002-DEFINICIONES-ANALITICAS.md) ·
  [003 biblioteca de gráficos](../docs/decisions/ADR-003-BIBLIOTECA-GRAFICOS.md).
- README principal actualizado con los enlaces (roadmap, historial,
  arquitectura, filtros, dashboards, validación SQL).
- `tests/README.md` documenta las fases nuevas de la suite.

## 11. Condiciones de cierre (misión §40) — estado real

**Sistema de plantillas:** galería ✅ · abrir Seguimiento Contable ✅ ·
duplicar ✅ · crear nuevas ✅ · añadir/eliminar widgets compatibles ✅ ·
ordenar y configurar ✅ · guardar ✅ · original conservada ✅ · persistencia
estable ✅ (probado todo por la fase `plantillas`).

**Filtros:** dinámicos reales ✅ · catálogos desde SQL Server ✅ · afectan a
widgets compatibles ✅ · conteo/consultas coherentes ✅ · no bloquean la UI ✅.

**Dashboard:** 4 KPI ✅ · 2 gráficos mensuales ✅ · matriz 700–731 ✅ · detalle
navegable ✅ · composición modificable ✅ · cambio de ejercicio ✅ · cero ≠
ausencia ✅.

**Arquitectura y pruebas:** widgets reutilizan definiciones ✅ · sin consultas
duplicadas ✅ · pruebas SQL en verde (333 OK) ✅ · **aplicación Windows
compila: CI Windows EN VERDE (Debug y Release, run 52320209422)** ·
**UI Automation continúa funcionando: smoke EN VERDE (run 52320209431)** —
incluye el selftest de recursos con la navegación de 7 módulos
(U17: 57 checks · 0 fallas) y la verificación UIA del módulo nuevo
(nav 'Dashboards': search exit=0 y presente en el árbol). Evidencia:
`artifacts/evidencias/012/ci_windows_smoke_012.txt`.

**Trazabilidad:** roadmap ✅ · historial ✅ · README ✅ · ADR ✅ · este informe ✅ ·
commits publicados: al hacer push de esta misión.

## 12. Limitaciones declaradas

1. **Capturas reales específicas del módulo Dashboards** (galería, KPI,
   gráficos, matriz, detalle, editor, duplicada…, Dark/Light, 1920×1080 y
   1366×768): el smoke de Windows del CI es **verde** y ya valida el módulo
   por UIA (presencia y accesibilidad en el árbol), pero sus secciones de
   captura aún no incluyen ejercicios propios del dashboard — este entorno es
   Linux y no se simulan capturas. Recomendación principal de la 013.
2. La exportación está disponible en el **detalle**; exportar la matriz o
   los gráficos desde el widget queda para la 013 (el contrato CSV ya está
   fijado).
3. Arrastrar y soltar en el editor: no implementado (la reorganización es
   100 % accesible por controles/teclado, que es lo que exige la misión).
4. Umbrales visuales configurables desde la UI del editor: pendiente (la
   capacidad ya está modelada en `ConfigVisualizacion`).
5. El **signo** de la cuenta 900 llega negado de la fuente (naturaleza
   acreedora): se muestra el agregado tal cual, sin invertir el signo —
   validación contable pendiente del responsable (documentado en la
   definición `ventas-900`).

## 13. Próxima misión recomendada (013)

1. CI Windows de la rama: **ya verde** (build + smoke + UIA del módulo).
   Ampliar el smoke con capturas del módulo Dashboards (galería → abrir →
   editar → detalle, Dark/Light, 1920×1080 y 1366×768).
2. Exportación desde cada widget (matriz, gráficos, tabla).
3. Búsqueda incremental para filtros de alta cardinalidad de las consultas.
4. Umbrales visuales por widget en el editor.
