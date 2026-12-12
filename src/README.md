# Código fuente (`src/`)

Solución real de **DataExtractor** (C# 13 / WPF / .NET 10) integrada y verificada. Compila en Release con 0 errores y 0 advertencias.

## Arquitectura

```text
src/
├── DataExtractor.slnx             Solución (formato XML) — App + Core (+ Tests en ../tests)
├── DataExtractor.App/             Aplicación WPF (net10.0-windows, WinExe → DataExtractor.exe)
│   ├── App.xaml / .cs             Recursos globales: paleta, estilos (botones, inputs, tarjetas, DataGrid)
│   ├── MainWindow.xaml / .cs      Ventana principal: panel lateral, navegación, notificaciones
│   ├── MainWindowViewModel.cs     Estado global de conexión (AppState) y ViewModel del indicador
│   ├── app.manifest               asInvoker, DPI PerMonitorV2, Windows 10/11
│   └── Views/
│       ├── InicioView             Resumen del motor y accesos
│       ├── ConexionesView         Perfiles de conexión, DPAPI, probar/desconectar
│       ├── ConsultasView          Biblioteca MODO A / MODO B
│       ├── ValesView              Filtros, indicadores, paginación, exportación
│       ├── DiagnosticoView        Esquema, rango, comparación A↔B, vista original
│       ├── ConfigView             Preferencias locales y logs
│       └── ConceptosDialog        Selección de conceptos de salida
└── DataExtractor.Core/            Núcleo de datos (net10.0, sin dependencias de UI)
    ├── Models/Models.cs           ConnectionProfile, EngineInfo, ValesFiltros, ValeSalida, catálogos, MODO B
    ├── Data/SqlQueries.cs         Consultas SELECT constantes + whitelist de ordenación
    ├── Data/ValesRepository.cs    Acceso a datos async/parametrizado/cancelable (solo lectura)
    └── Services/
        ├── AppServices.cs         ConnectionProfileStore, PasswordProtector (DPAPI), AppLogger
        └── Exporters.cs           Exportación en flujo CSV y XLSX (OpenXML SAX)
```

## Dependencias (NuGet, solo en Core)

| Paquete | Versión | Uso |
| --- | --- | --- |
| `Microsoft.Data.SqlClient` | 6.1.1 | Conexión TDS directa a SQL Server (sin ODBC) |
| `DocumentFormat.OpenXml` (+Framework) | 3.3.0 | Exportación XLSX en flujo SAX |
| `System.Security.Cryptography.Pkcs` | 11.0.1 | Soporte de cifrado de contraseñas |
| `System.Security.Cryptography.ProtectedData` | 9.0.9 | DPAPI de Windows (CurrentUser) |

## Comandos habituales

```bash
dotnet restore src/DataExtractor.slnx          # restaurar
dotnet build src/DataExtractor.slnx -c Release # compilar (0 errores, 0 advertencias)
dotnet run --project src/DataExtractor.App     # ejecutar (Windows)
dotnet publish src/DataExtractor.App/DataExtractor.App.csproj -c Release  # exe autónomo win-x64
```

## Notas técnicas

- `Directory.Build.props` (raíz del repo) define `EnableWindowsTargeting=true`: el proyecto WPF puede **compilarse** desde Linux/macOS; la ejecución requiere Windows.
- La configuración de publicación autónoma (`win-x64`, autocontenido, archivo único, ~65 MB) vive en `DataExtractor.App.csproj` — ver [../docs/COMPILACION.md](../docs/COMPILACION.md).
- El proyecto de pruebas automatizadas está en [`tests/`](../tests/), fuera de `src/`, incluido en la solución mediante `../tests/DataExtractor.Tests/DataExtractor.Tests.csproj`.
- Sin credenciales en el código: la conexión se configura en la aplicación (perfiles cifrados con DPAPI) o por variable de entorno en las pruebas — ver [../docs/SEGURIDAD.md](../docs/SEGURIDAD.md).

## Convenciones

- Estilo de código en [`.editorconfig`](../.editorconfig).
- Commits con prefijo de tipo (`feat:`, `fix:`, `refactor:`, `chore:`).
- Cambios de comportamiento documentados en [CHANGELOG.md](../CHANGELOG.md).

## Referencias

- [Guía de instalación](../docs/INSTALACION.md) · [Compilación](../docs/COMPILACION.md) · [Funcionamiento](../docs/FUNCIONAMIENTO.md) · [Seguridad](../docs/SEGURIDAD.md)
