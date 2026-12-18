# UX_DEMO_THEME_SPEC_001 — Especificación de diseño para PR #5
## Temas (Dark/Light), identidad visual (icono + iconografía), Modo Demo y pantalla de inicio con precarga

**Estado:** ESPECIFICACIÓN (no implementada en PR #4 — misión REMEDIACIÓN 009, Fase F).
**Destino:** PR #5 independiente sobre la misma arquitectura modular del PR #4.
**Base prevista:** HEAD del PR #4 en el momento de abrir PR #5 (`feature/nucleo-modular-plan-vs-real`).
**Tecnología invariante:** WPF + MVVM + .NET 10 (SDK exacto 10.0.405), sin microservicios, sin segunda navegación.

---

## 0. Principios rectores

1. **Cero lógica nueva en App**: todo lo demo/modelado de datos vive en proyectos de biblioteca; la vista solo enlaza. La lógica contable NO se duplica para generar datos demo (véase §4.1).
2. **Fail-closed heredado**: el Modo Demo NO toca `connections.json`, credenciales, DPAPI, perfiles ni rutas reales. Ninguna escritura demo fuera de `%LOCALAPPDATA%\DataExtractor\demo\` (y solo caché de preferencia de tema, no datos).
3. **Contratos primero**: los proveedores demo implementan las INTERFACES existentes (`IRealDataSource`, `IPlanDataSource`, `ValesRepository`-equivalente); la app no sabe con qué proveedor corre.
4. **Accesibilidad y contraste**: cada tema cumple WCAG 2.1 AA (≥ 4.5:1 texto normal, ≥ 3:1 componentes), probado con capturas reales en el smoke de Windows.
5. **Todo verificable**: cada sección tiene criterios de aceptación automatizables o visuales (§7) — nada se declara «probado» sin evidencia.

---

## 1. Sistema de temas (A)

### 1.1 Arquitectura de recursos
- **Diccionarios WPF centralizados** en `src/DataExtractor.App/Themes/`:
  - `Theme.Base.xaml` — paleta SEMÁNTICA (tokens): `Brush.Background`, `Brush.Surface`, `Brush.Text`, `Brush.TextSecondary`, `Brush.Accent`, `Brush.Border`, `Brush.Success`, `Brush.Warning`, `Brush.Danger`, `Brush.Disabled` + tipografías (`Font.Body`, `Font.Heading`) + espaciados (`Space.S`, `Space.M`, `Space.L`).
  - `Theme.Dark.xaml` / `Theme.Light.xaml` — SOLO valores de los tokens (nada más); sin estilos duplicados.
- **Estilos de control compartidos** consumen SOLO tokens: `Controls.Buttons.xaml`, `Controls.DataGrid.xaml`, `Controls.TextBox.xaml`, `Controls.Dialogs.xaml`, `Controls.Menu.xaml`, `Controls.TabControl.xaml`, `Controls.Notification.xaml` (toasts), `Controls.States.xaml` (hover/pressed/disabled/focus) — se fusionan en `Theme.Base` y NUNCA referencian colores literales (`StaticResource` a tokens, prohibido `#RGB` directo en vistas/controles).
- **Aplicación dinámica sin reinicio**: `ThemeManager` (App) con `ApplyTheme(ThemeKind)` que intercambia `MergedDictionaries` en `Application.Current` a nivel de RAÍZ; cualquier ventana/dialog hereda automáticamente. Prueba unitaria: cambio de tema con ventana abierta no lanza y `FindResource("Brush.Background")` resuelve a un `SolidColorBrush` distinto en cada tema.

### 1.2 Paletas (valores de token)
| Token | Dark | Light |
|---|---|---|
| Background | `#12161C` | `#F4F6F8` |
| Surface | `#1B222B` | `#FFFFFF` |
| Text | `#E7ECF2` | `#1A2027` |
| TextSecondary | `#98A2B0` | `#5A6674` |
| Accent | `#2E7CD6` | `#1F5FA8` |
| Success | `#2E9E6B` | `#1B7A4E` |
| Warning | `#C77D1A` | `#8A5A0E` |
| Danger | `#D0453E` | `#B3261E` |
| Border | `#2B3440` | `#D6DBE0` |
Contraste par verificado objetivo: texto/texto-secundario sobre background/surface ≥ 4.5:1; accent sobre background ≥ 4.5:1 (texto de acción) y ≥ 3:1 (borde/foco). Los valores EXACTOS se validan con un script de contraste WCAG en CI (prueba unitaria sobre las constantes de token).

### 1.3 Persistencia de preferencia
- `ThemeSettings` en `%LOCALAPPDATA%\DataExtractor\appsettings.json` (clave `theme`: `"dark"|"light"`, por defecto **dark** para pantallas de trabajo prolongado). Lectura al arranque en la precarga (§5). Escritura solo en el diálogo de Config. Si el archivo falla o no existe → dark por defecto, sin crash (patrón fail-open SOLO para preferencias estéticas, nunca para credenciales).
- El tema es GLOBAL e instantáneo; los modales y `MessageBox` nativos se migran a diálogos propios con estilos de tema (los nativos de Windows no siguen el tema — motivo de migración).

### 1.4 Estados y notificaciones
- Toast/estado con `Brush.Success/Warning/Danger` + icono vectorial (§2.3); estados vacíos (`IsEnabled=false`, tablas sin filas, carga) definidos en `Controls.States` para que TODA vista muestre el mismo aspecto.

**Criterios de aceptación (A):** cambio dark↔light en caliente actualiza MainWindow y todos los diálogos sin reinicio ni fugas de recursos; 0 colores literales en `*.xaml` de vistas (test: grep en CI); contraste WCAG AA verificado por test unitario; preferencia persiste entre sesiones; ningún `MessageBox.Show` nativo en el árbol de producción.

---

## 2. Identidad (B)

### 2.1 Icono original de DataExtractor
- **Diseño**: glifo «DX» estilizado — monograma con una hoja de cálculo disuelta en barras (alusión a vales/análisis) en accent sobre fondo del token `Background` redondeado (esquinas 22%). Nada de logotipos de terceros, ni fuentes del sistema como identidad, ni imágenes de stock. Vectorial MAESTRO en SVG (curvas, no raster) + versión `.ico` multi-tamaño.
- **Formatos requeridos** (todos generados desde el mismo maestro, sin redibujar):
  | Uso | Formato | Detalle |
  |---|---|---|
  | App WPF (ventana + taskbar) | `.ico` | tamaños 16/24/32/48/64/128/256, 32-bit RGBA |
  | Ejecutable publish | `.ico` incrustado vía `<ApplicationIcon>` | idem |
  | Acceso directo | el mismo `.ico` | idem |
  | Splash/pantalla de inicio | PNG 256×256 (o XAML PathVector) | vectorial cuando sea posible |
  | Tienda/Docs (futuro) | PNG 512 | opcional, del mismo maestro |

### 2.2 Sistema local de iconos vectoriales
- **Paquete de recursos embebidos**: `src/DataExtractor.App/Assets/Icons.xaml` — `PathGeometry`/`StreamGeometry` estáticas como `Geometry` en `ResourceDictionary` + `controls:IconIcon` (control `ContentControl` que renderiza la geometría con `Fill="{Binding Foreground}"`). ~20 glifos iniciales: conectar, desconectar, guardar, borrar, buscar, exportar, tabla, gráfico, ajustes, tema (luna/sol), demo (pill), cerrar, advertencia, éxito, error, refrescar, anterior, siguiente, año, filtro.
- **Prohibición de recursos externos**: sin CDN, sin descarga, sin `pack://siteoforigin` a Internet; todo es `Resource` en el ensamblado. Los emojis ACTUALES (`📊` en `MainWindow.xaml:49`, `🔍` en `ConsultasView.xaml:35` y `DiagnosticoView.xaml:56`, y el resto de glifos decorativos) se sustituyen por estos iconos vectoriales — nunca coexistirán ambas cosas (prueba CI: regex de emojis en XAML devuelve 0 coincidencias en vistas).

### 2.3 Coherencia de estado
- Los iconos heredan el color del texto (`Foreground`) y así quedan cubiertos por los tokens de tema automáticamente; tamaños normalizados 16/20/24 px.

**Criterios de aceptación (B):** ejecutable con icono propio visible en taskbar/desktop (captura del smoke); `Assets/Icons.xaml` resuelve TODOS los glifos usados; 0 emojis en XAML (test automatizado); el `.ico` cubre 16→256 sin degradación (generado del maestro vectorial).

---

## 3. Modo Demo (C)

### 3.1 Arquitectura de proveedores
```
DataExtractor.Platform.Application   (contratos: IRealDataSource, IPlanDataSource, …)
        ▲                                ▲
        │ implementa                     │ implementa
DataExtractor.Platform.Infrastructure  DataExtractor.Modules.Demo
  (SqlRealDataSource, Workbook…)        (DemoRealDataSource, DemoPlanDataSource,
                                         DemoValesProvider, DemoCatalogProvider)
```
- **Nuevo proyecto** `src/DataExtractor.Modules.Demo` (biblioteca, referencia SOLO a `Platform.Application` y `Core` models). Registra un `IModule` propio en el `ModuleRegistry` existente — NO se crea un segundo registro ni una segunda navegación.
- El Modo Demo se activa desde la pantalla de inicio (§5) y desde el menú; `AppState.Modo = ModoApp.Real | ModoApp.Demo` decide QUÉ proveedor instancia la factoría `DataSourceFactory` (nueva, en App; ~40 líneas, sin tocar contratos).

### 3.2 Aislamiento estricto (fail-closed del demo)
1. **PROHIBIDO** en modo Demo: cualquier `SqlConnection`, `BuildConnectionString`, lectura del libro `02-GE.xlsm` real, DPAPI (`PasswordProtector`), `connections.json` (lectura y escritura), escrituras en rutas reales. Prueba CI (U12): en Demo, ninguna clase de `Platform.Infrastructure` con SQL se instancia (assert por tipo) y `ConnectionProfileStore.Load/Save` no se invocan (spy en pruebas).
2. **Datos sintéticos deterministas**: `DemoData` genera el dataset completo con semilla fija (`Random(42)`) — misma salida en cada ejecución para aserciones exactas. No se presentan NUNCA como datos reales (§3.6 indicador permanente).
3. **Separación de configuración**: en Demo NO se cargan perfiles ni credenciales; Config solo muestra preferencia de tema y datos del dataset demo (población, año base). Las claves reales (`connections.json`, `appsettings.json` con cadena de conexión) permanecen intocadas — el demo usa `appsettings.demo.json` opcional en `%LOCALAPPDATA%\DataExtractor\demo\` (solo semilla/año).
4. **Ninguna escritura demo en archivos reales** — exportaciones en Demo van a la carpeta elegida por el usuario con sufijo `_DEMO` obligatorio en el nombre de archivo propuesto.

### 3.3 Dataset sintético — Plan vs Real (sin duplicar lógica contable)
- La **lógica** (Desviación = Plan − Real, redondeo contable, agrupación por área/partida/subgrupo) sigue SIENDO la del `PlanVsRealUseCase` — el demo solo provee FILAS de `IPlanDataSource`/`IRealDataSource` (mismos contratos). Se prohíbe un segundo motor de desviaciones.
- Contenido sintético coherente (todo determinista con semilla):
  - 12 meses del año base + año anterior parcial (para YoY si se añade);
  - 3 áreas × 6 partidas × 4 subgrupos (72 celdas/mes, 864 filas/año aprox.);
  - importes con estructura realista: 60% ±5% del plan (desviación pequeña), 25% ±20% (moderada), 10% casos especiales y 5% extremos — con importe 0, plan 0 con real >0, real 0 con plan >0, negativos por ajuste (devoluciones), subgrupo inexistente en el plan (solo real), partida solo-plan (real 0), y TOTALES que cuadran analíticamente (la suma de subgrupos = partida = área; verificado por el propio UseCase → demo establece el invariante, no lo re-implementa);
  - granularidad mensual en la clave (REM-003 intacta), filtros año/partida/área/12 meses, paginación completa y exportación XLSX/CSV funcionales con el MISMO `IReportExporter` real (exporta igual que producción).
- **Pruebas U12 (demo)**: la salida del UseCase sobre proveedores demo cumple los TOTALES de áreas/partidas con `decimal` (usa `CheckEq` de la suite existente); los casos especiales están presentes (aserciones de contenido); los filtros y paginación devuelven exactamente las mismas formas que con datos reales (misma firma de contratos).

### 3.4 Vales, Consultas y Diagnóstico en Demo
- `DemoValesProvider` (misma superficie pública que `ValesRepository`: `GetValesAsync`, `GetTotalesAsync`, `ReadValesStreamAsync`, `GetCatalogoAsync`, `GetRangoFechasAsync`, `GetEngineInfoAsync`, `GetEsquemaCheckAsync`, `GetVistaBAsync`, `GetComparacionAsync`) con datos sintéticos coherentes: ~500 vales/12 meses con conceptos de salida del catálogo demo, 3 almacenes, 2 `motor`-version «Demo Engine 2026.1 (SQL simulado NO CONECTADO)»; ValesView, ConsultasView y DiagnosticoView operan EXPLORABLES: filtros por fecha/concepto/almacén, totales de líneas, exportación funcional (sufijo `_DEMO`).
- La vista NO cambia: consume el mismo ViewModel con el proveedor demo inyectado (los VM reciben el repo por interfaz — ajuste mínimo: extraer `IValesProvider` del repo actual, delegación 1:1, sin lógica duplicada).
- `GetEngineInfoAsync` en demo marca `Edition = "DEMO"` — usado por el indicador (§3.6).

### 3.5 Estado de conexión visible y no bloqueante
- En Demo: chip «DEMO — datos sintéticos» en la barra de estado SIEMPRE visible (no solo una vez), color `Brush.Warning` + icono pill; el botón «Conectar SQL» se sustituye por «Salir del modo Demo» (§3.7).

### 3.6 Indicador permanente de entorno DEMO
- `EnvironmentBadge` (control de usuario): enlazado a `AppState.Modo`; en Demo se muestra además en el título de la ventana («DataExtractor — DEMO») y en CADA exportación (el archivo `_DEMO` y una primera fila de metadatos «Entorno: DEMO — datos sintéticos no productivos» en XLSX). En capturas del smoke se verifica por OCR de plantilla o por aserción del título exacto.

### 3.7 Salida segura del modo Demo
- Menú/salida de Demo en la misma pantalla de inicio: sin escrituras pendientes, cierre de recursos (streams demo son en-memoria), y el chip desaparece; NO se borran datos reales ni preferencias. Al entrar en Demo la conexión activa real (si la había) se DESCONECTA limpiamente (`AppState.Desactivar`) y el password activo se descarta — nunca queda estado mixto Real+Demo (prueba U12: tras activar demo, `AppState.PerfilActivo == null` y `PasswordActiva == null`).

**Criterios de aceptación (C):** U12 suite completa verde en CI Windows; smoke verifica título DEMO + badge en capturas; exportación `_DEMO` con fila de metadatos; la entrada en Demo desde arranque limpio NO crea `connections.json` si no existía (aserción de archivos).

---

## 4. Inicio y precarga (D)

### 4.1 Pantalla de bienvenida profesional
- **Splash WPF** (`SplashWindow`, frameless, centrado, 480×280): logo vectorial (§2.1), nombre de producto, versión del ensamblado, y una fila de progreso REAL con 5 pasos publicados por el `SplashProgress` (IProgress<string>):
  1. «Cargando configuración» — tema (appsettings), NO perfiles si viene a Demo;
  2. «Inicializando módulos» — `ModuleRegistry` (PlanReal, Demo);
  3. «Precargando catálogos» — solo en Demo: dataset sintético (determinista);
  4. «Verificando entorno» — SDK/entorno diagnóstico rápido (sin red);
  5. «Listo» — cierre del splash y apertura de MainWindow.
- **Sin esperas artificiales**: cada paso corresponde a trabajo real (si el trabajo dura <30 ms el paso se muestra y avanza sin sleep); PROHIBIDO `Thread.Sleep`/delay decorativo (prueba CI: grep sin `Sleep` en Splash path).
- **Acceso directo al Demo**: botón «Probar Demo» en el splash → entra en MainWindow ya en modo Demo sin SQL/Excel/configuración (§3). Botón «Continuar» → modo Real normal (ConexionesView).

### 4.2 Precarga real y no bloqueante
- El trabajo pesado (carga de perfiles, dataset demo, catálogos) corre en `Task.Run` con `Dispatcher` para UI; el estado de conexión (`ConexionDetalle`) es visible en MainWindow (barra de estado existente) y NO bloquea la navegación (el usuario puede abrir Vales/Consultas y ver estados vacíos controlados — comportamiento ya presente, se preserva).

**Criterios de aceptación (D):** splash con 5 pasos reales, sin sleeps; entrada al Demo desde splash sin ninguna configuración previa; MainWindow navegable mientras carga el estado de conexión; el splash nunca se cuelga si un paso falla (try/catch por paso con paso marcado «(error)» y continuación fail-open de la UI, log en `AppLogger`).

---

## 5. Arquitectura y gobernanza (E)

### 5.1 Mapa de archivos/proyectos (propuesta)
| Cambio | Elemento |
|---|---|
| NUEVO proyecto | `src/DataExtractor.Modules.Demo/` (DemoModule.cs, DemoData.cs, DemoRealDataSource.cs, DemoPlanDataSource.cs, DemoValesProvider.cs, tests) |
| App — temas | `Themes/Theme.Base|Dark|Light.xaml`, `Controls.*.xaml`, `ThemeManager.cs`, `ThemeSettings.cs` |
| App — iconos | `Assets/Icons.xaml`, `Controls/Icon.cs`, `Assets/dataextractor.ico`, maestro `art/icon_master.svg` (fuera del build) |
| App — splash | `Views/SplashWindow.xaml(.cs)`, `SplashProgress.cs` |
| App — badges | `Controls/EnvironmentBadge.cs` (Demo) |
| Core/App ajuste | extraer `IValesProvider` de `ValesRepository` (delegación 1:1); `AppState.Modo`; `DataSourceFactory` |
| Docs | `docs/UX_TEMA_DEMO.md` (usuario), actualizar `SEGURIDAD.md` (demo no toca credenciales), `INSTALACION.md` |
| Tests | `tests/DataExtractor.Platform.Tests`: bloque [U12] (demo), [U13] (temas/tokens WCAG); smoke: pasos splash/Demo/badge/temas |

### 5.2 Pruebas y riesgos
- **Riesgos identificados**: (1) fuga de recursos al intercambiar diccionarios → prueba de 100 cambios de tema con conteo de `WeakReference`; (2) regresión del smoke actual (aserciones de título exacto cambian con «— DEMO») → mantener título exacto SOLO en Real, actualizar smoke con A/B/Demo tres escenarios; (3) exportación en Demo contaminando nombres reales → sufijo forzado + test; (4) complejidad del dataset → determinismo por semilla; (5) XAML dinámico oscuro en CI sin monitor → capturas del smoke validan pixeles (no solo ausencia de excepción).
- **Plan de pruebas visuales en Windows**: el smoke existente añade pasos: splash → (a) Real título exacto, (b) entrar Demo desde splash, captura con badge visible (contraste verificado en pixeles del chip), cambio de tema dark↔light en caliente con captura antes/después y comparación de 4 muestras de color de fondo (±10%), exportación `_DEMO` con fila de metadatos verificada abriendo el XLSX por OpenXML. Todo con control negativo del smoke intacto (35 aserciones base no se tocan, solo se añaden).

### 5.3 Propuesta de estructura de commits (PR #5)
1. `feat(theme): semantic tokens + ThemeManager + dark/light dictionaries` (+ U13 contraste)
2. `feat(theme): control styles (buttons, grids, dialogs, menus, states, toasts)`
3. `feat(identity): original icon master + ico pipeline + vector icon set (no emojis)`
4. `feat(demo): Modules.Demo project + deterministic synthetic dataset + providers (IReal/IPlan/IVales)`
5. `feat(demo): environment badge, isolation guarantees, demo export suffix`
6. `feat(startup): splash with real 5-step preload + direct demo entry`
7. `test(smoke): A/B/Demo scenarios, theme pixel checks, demo export metadata`
8. `docs(ux): theme/demo user docs + security notes`

**Fuera de alcance del PR #5:** módulos KPI/Auditoría/Cuadres/Costos/Presupuestos (quedan como `IModule` posteriores — la factoría y el registro ya los admiten sin cambios); no se convierte a microservicios; no se duplica lógica contable; no se sustituye DPAPI ni se toca la seguridad de 007-009.

---

## 6. Trazabilidad con los requisitos de la misión 009 (Fase F)
- A. Sistema de temas → §1 (dark/light, persistencia, dinámico, recursos centralizados, controles/tablas/diálogos/menús/estados/notificaciones, contraste/accesibilidad/consistencia).
- B. Identidad → §2 (icono original, formatos WPF/exe/ventana/taskbar/accesos, iconografía vectorial local, sustitución de emojis, sin externos/CDN).
- C. Modo Demo → §3 (proveedores con mismos contratos, prohibición SQL/libro real, sintéticos coherentes para todos los módulos, Plan vs Real con meses/áreas/partidas/importes/desviaciones/casos especiales, Vales/Consultas/Diagnóstico explorables, filtros/paginación/exportaciones, indicador permanente, separación estricta, sin escrituras demo en reales, salida segura).
- D. Inicio y precarga → §4 (splash profesional, carga real de recursos y comprobaciones, acceso directo al Demo, sin esperas artificiales, estado visible y no bloqueante).
- E. Arquitectura → §5 (WPF+MVVM+.NET 10, sin microservicios, sin duplicar contable, sin segunda navegación, módulos futuros admitidos, archivos/proyectos/interfaces/pruebas/riesgos identificados, criterios verificables §1-§4 y §5.2, plan de pruebas visuales §5.2, estructura de commits §5.3).
