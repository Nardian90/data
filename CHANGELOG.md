# Changelog

Historial de cambios del proyecto DataExtractor.
Formato basado en [Keep a Changelog](https://keepachangelog.com) y versionado según [SemVer](https://semver.org/lang/es/).

Cada versión estable se etiqueta en Git como `vMAJOR.MINOR.PATCH` y, opcionalmente, se publica como Release en GitHub.

## [Sin publicar]

### Añadido

- Especificación técnica del dominio **Fichas de Costo** en `docs/fichas-costo/` y decisiones `ADR-FC-001`…`ADR-FC-008` (MISIÓN 002): arquitectura y modelo de dominio, motor de cálculo decimal, lenguaje de fórmulas con gramática EBNF, persistencia documental JSON, contratos C#, arquitectura WPF, fronteras con otros dominios, estrategia de pruebas y roadmap. Solo documentación; sin cambios funcionales.

- Integración de la **solución real** de DataExtractor en `src/`: aplicación WPF `DataExtractor.App` (`net10.0-windows`) y núcleo `DataExtractor.Core` (`net10.0`), con solución `DataExtractor.slnx` y `Directory.Build.props` (`EnableWindowsTargeting`).
- Suite de pruebas automatizada `tests/DataExtractor.Tests` (52 comprobaciones, bloques T1–T13) con **credenciales externalizadas**: cadena de conexión por variable de entorno `DATAEXTRACTOR_TEST_CS` y valores de referencia en `oracle.local.json` (no versionado, plantilla `oracle.example.json` incluida).
- Consultas SQL reales en `sql/` (vales de salida, catálogos, diagnóstico), idénticas a las que ejecuta la aplicación.
- Documentación nueva: `CONFIGURACION_CONEXION.md`, `RESTAURACION_BASE.md` y `VALIDACION_SQL.md`.
- Configuración de **publicación autónoma** en `DataExtractor.App.csproj`: `win-x64`, autocontenido, archivo único (~65 MB) con compresión y extracción de bibliotecas nativas.

### Corregido

- Advertencia CS4014 en `MainWindow.xaml.cs` (descarte explícito de la tarea de refresco asíncrono); la solución compila ahora con 0 errores y 0 advertencias.
- Documentación alineada con el código real: rutas de solución y proyectos reales (`.slnx`, `DataExtractor.App`/`Core`/`Tests`), SDK .NET 10, dependencias NuGet reales, procedimientos de instalación/compilación/conexión, y publicación autónoma (antes documentada como dependiente de framework).

### Seguridad

- Sanitización del proyecto de pruebas: eliminada la cadena de conexión con credencial real incluida en el paquete original (nunca llegó a publicarse en el historial; la credencial queda fuera del repositorio).
- Valores de referencia reales de la base (conteos y sumas del negocio) movidos a `oracle.local.json` no versionado.
- `.gitignore` reforzado: `*.mdf`, `*.ldf`, `*.ndf`, `*.log` y `oracle.local.json`.
- El repositorio se verificó y mantuvo **privado** durante toda la operación (se corrigió una visibilidad pública detectada al inicio de la integración).

### Verificado

- Restauración NuGet de los 3 proyectos; compilación Release 0 errores / 0 advertencias (incluida compilación cruzada Linux→Windows); publicación autónoma genera `DataExtractor.exe` (~65 MB, PE x64 GUI).
- Validación estática de la solución (rutas `.slnx`, referencias, XAML y recursos, manejadores de eventos, solo SELECT en `SqlQueries`).
- Pendiente: ejecución de la GUI en Windows y suite completa contra la base restaurada (sin SQL Server en el entorno de integración).

## [0.1.0] - 2026-12-09

### Añadido

- Estructura profesional del repositorio: `README.md`, `docs/`, `src/`, `sql/`.
- Documentación de instalación, compilación, funcionamiento y seguridad.
- `.gitignore` para C#/.NET/WPF y Visual Studio (excluye `bin/`, `obj/`, `.vs/`, secretos y datos reales).
- `.editorconfig` con el estándar de código C#.
- Aviso de licencia propietaria.
- Plantilla de consulta SQL y convenciones de pruebas en `sql/`.

### Seguridad

- Establecidas las cinco precauciones del proyecto: repositorio privado, solo código reconstruible, cero secretos, sin carpetas temporales y copia de respaldo externa.
