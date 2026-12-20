# UX, Tema y Modo Demo — DataExtractor (PR #5)

Guía de usuario de la experiencia de escritorio, temas y Modo Demo.

## Tema de interfaz (oscuro/claro)

- **Oscuro por defecto** (trabajo contable prolongado); **Claro** disponible.
- Cambio en **Configuración → Apariencia**; se aplica **al instante** en toda la
  aplicación (ventanas, diálogos, tablas) y **se recuerda** entre sesiones
  (`%LOCALAPPDATA%\DataExtractor\appsettings.json`, clave `theme`).
- Si el archivo de preferencia falla o no existe, la app arranca en Oscuro sin error.
- Tokens semánticos centralizados; contraste WCAG 2.1 AA verificado por pruebas
  (U14-2: texto ≥ 4.5:1, componentes ≥ 3:1 en ambos temas).

## Navegación

- Panel lateral con 7 secciones (Inicio, Conexiones, Consultas, Plan vs Real, Vales
  de salida, Diagnóstico, Configuración) e iconos vectoriales propios.
- Botón **contraer/expandir** el panel (232 ↔ 56 px) para dar el espacio al dato.
- Atajos de teclado: **Ctrl+1..7** cambia de sección; foco visible en todo.

## Modo Demo — explorar sin SQL Server

- En el arranque, el splash ofrece **«Probar Demo»**: entra directamente, sin
  conexión, sin libro `02-GE.xlsm`, sin perfiles ni configuración previa.
- Funcionan: navegación, **Plan vs Real con el motor real** sobre datos sintéticos
  deterministas (12 meses × 3 áreas × 6 partidas × 4 subgrupos + casos extremos),
  **Vales** (~500 líneas sintéticas con filtros y totales), Consultas, Diagnóstico
  y **exportaciones XLSX/CSV**.
- Identificación permanente: título de ventana «DataExtractor — DEMO», chip
  «DEMO — DATOS SINTÉTICOS» en la barra de estado y archivos exportados con sufijo
  **`_DEMO`** y una primera fila de metadatos «Entorno: DEMO — datos sintéticos no
  productivos».
- Aislamiento: el Demo no abre conexiones SQL, no lee el libro real, no toca
  `connections.json`, ni DPAPI, ni credenciales; al entrar se descarta cualquier
  conexión activa (sin estado mixto).
- «Continuar» lleva al flujo Real habitual (Conexiones + SQL Server).

## Splash de arranque

Cinco pasos con trabajo real (configuración → módulos → catálogos → entorno →
listo), sin esperas artificiales; si un paso no crítico falla, se marca «(error)»
y el arranque continúa.

## Limitaciones

- El dataset del Demo es sintético: NO sirve para validación contable real.
- Vales/Consultas/Diagnóstico en modo Real requieren SQL Server (Versat).
