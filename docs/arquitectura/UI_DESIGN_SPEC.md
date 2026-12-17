# UI_DESIGN_SPEC — Sistema visual y experiencia de usuario de DataExtractor

> Objetivo: identidad propia de aplicación comercial profesional sobre WPF, sin sacrificar rendimiento ni legibilidad. Parte de la paleta y estilos ya existentes (`App.xaml`) y corrige los defectos visuales D1/D2 documentados.

## 1. Identidad

| Elemento | Especificación |
|---|---|
| Nombre | DataExtractor (subtítulo contextual del módulo activo) |
| Icono | Ícono de aplicación y de ventana (`.ico` multi-tamaño 16-256 px, generado a partir de la marca "DX") |
| Splash | Ventana sin borde con logotipo y estado ("Iniciando…", "Conectando…") mientras carga el shell |
| Versión | Mostrada en `Acerca de` y en la barra de título (`DataExtractor 0.x`) |
| Tipografía | Segoe UI Variable (fallback Segoe UI); tamaños escalados con estilos, no valores sueltos |

## 2. Ventana principal con barra de título personalizada

- `WindowChrome` nativo (NO bordes artificiales): **botones minimizar / maximizar-restaurar / cerrar funcionales**, snap de Windows, Aero Snap, redimensionamiento por bordes, doble clic en título para maximizar, menú de sistema.
- Conserva DPI correcto (`PerMonitorV2`, ya presente en `app.manifest`), accesibilidad (teclado, AutomationProperties) y 8 px de hit-area extendida para arrastrar.
- La barra de título integra: menú del sistema, título + módulo activo, **indicador de conexión** (corrección D2: color por estilo, sin `Fill` local), perfil activo (servidor·base·usuario), búsqueda futura, botones de ventana.
- Navegación lateral tipo `NavigationView`: módulos (Inicio, Conexiones, Consultas, Vales, Diagnóstico, Configuración) + módulos futuros (Presupuestos, Informes, Dashboard), con estado seleccionado, tooltip y atajos (Ctrl+1..N).

## 3. Sistema de temas (claro / oscuro / sistema)

- Tokens de diseño en `ResourceDictionary` único (`Themes/Tokens.xaml`): colores (fondo, superficie, texto, primario, éxito `#059669`, aviso `#D97706`, error `#DC2626`, borde), radios de esquina (4/6/8), espaciados (4/8/12/16/24), sombras y opacidades.
- Paleta actual conservada como tema **claro** (fondo `#F4F6F9`, sidebar `#1E2A38`, primario `#2563EB`); tema **oscuro** derivado (fondo `#0F172A`, superficie `#1E293B`, texto `#E2E8F0`) y tema **sistema** que sigue `Windows.UI.ViewManagement` (con detección de cambio en tiempo real).
- Catálogo ampliable: cualquier tema nuevo = un ResourceDictionary con los mismos tokens (sin tocar controles).
- El selector de tema vive en Configuración y persiste en `settings.json`.

## 4. Componentes reutilizables (biblioteca interna)

| Componente | Especificación |
|---|---|
| `DataGridResults` | Virtualización activa (UI virtualización + columnas congeladas), ordenación por encabezado, filtros de columna, formato de importes (CUP/CUC con separador), fila de totales, exportación contextual |
| `FilterBar` | Barra de filtros compuestos (fechas con límite exclusivo, combos de catálogo, texto "contiene") reutilizada por Vales/Dashboard/Presupuestos |
| `StatusPill` | Estados de carga/ok/aviso/error con color por token (resuelve D2 también aquí) |
| `EmptyState` / `ErrorState` | Estado vacío con acción sugerida; estado de error con detalle y botón reintentar (clasificación: conexión, permisos, timeout) |
| `BusyOverlay` | Indicador de operación cancelable (enlazado a `CancellationToken` existente) |
| `Toast` | Notificaciones no bloqueantes (ya existe `Notificar`; se estandariza con tokens y duraciones) |
| `KpiCard` | Tarjeta KPI con valor, delta y fuente (id de consulta/medida) — base del dashboard |
| `SlicerBar` | Equivalente de los segmentadores del Excel: Área / Año / Mes compartidos entre widgets de una vista |

## 5. Experiencia de usuario por módulo

- **Inicio**: tarjetas de estado del motor (corrección D1: INPC) + accesos rápidos; KPIs solo cuando existan consultas/medidas reales que los respalden (sin tarjetas inventadas).
- **Conexiones**: lista de perfiles + editor (nombre, servidor, instancia/puerto, base, autenticación, usuario, contraseña, Encrypt/TSC, timeout, predeterminado) y botón Probar con diagnóstico clasificado.
- **Consultas/Vales/Dashboard**: patrón común `FilterBar → resultados (grid/gráfico) → acciones (exportar, guardar escenario)`; metadatos de la última ejecución visibles (consulta, duración, filas).
- **Configuración**: tema, timeout, filas por página, carpeta de exportación, log.

## 6. Rendimiento y comportamiento

- Sin animaciones decorativas; transiciones ≤ 150 ms solo donde ayude (sidebar).
- Virtualización obligatoria en cualquier lista > 200 filas; ningún `ItemsControl` sobre datasets grandes.
- El refresco de datos nunca bloquea la UI (async + cancelación ya implementada en `ValesRepository`).
- Legibilidad primero: contraste AA mínimo (texto `#1F2937` sobre `#F4F6F9` en claro; `#E2E8F0` sobre `#0F172A` en oscuro).
- Escalado probado a 100%/125%/150% DPI y ventanas desde 1024×640 (mínimos actuales) hasta pantallas grandes.

## 7. Accesibilidad y localización

- Focos visibles por teclado (Tab order coherente), AutomationProperties en controles clave, atajos documentados.
- Textos en español (`SatelliteResourceLanguages=es` ya configurado); cadenas externalizables para futuras localizaciones.

## 8. No-objetivos de esta fase

- Sin skins por usuario, sin temas personalizados por módulo, sin efectos 3D/acrílico: el acabado profesional se logra con consistencia de tokens y estados, no con efectos.
