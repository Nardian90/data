# Compilación y publicación

Cómo compilar DataExtractor a partir del código fuente y cómo generar el ejecutable autónomo para Windows x64.

## La solución

- Archivo de solución: `src/DataExtractor.slnx` (formato XML de solución de .NET; lo abren Visual Studio 2022 17.14+ y el SDK de .NET 9.0.200+ / 10).
- Proyectos:
  - `src/DataExtractor.App` — aplicación WPF (`net10.0-windows`, `UseWPF`), genera `DataExtractor.exe`.
  - `src/DataExtractor.Core` — núcleo de datos (`net10.0`): modelos, consultas fijas, repositorio y exportadores.
  - `tests/DataExtractor.Tests` — suite de pruebas de integración (`net10.0`, consola).
- `Directory.Build.props` (raíz del repositorio) define `EnableWindowsTargeting=true`, que permite **compilar** el proyecto WPF también desde Linux/macOS. La **ejecución** del resultado siempre requiere Windows.

## Opción A: Visual Studio (Windows)

1. Abrir `src/DataExtractor.slnx`.
2. Configuración `Debug` para desarrollo o `Release` para entrega.
3. Compilar con **Compilar → Compilar solución** (`Ctrl+Mayús+B`) o ejecutar con `F5`.

## Opción B: línea de comandos (Windows o Linux)

```bash
# Restaurar paquetes
dotnet restore src/DataExtractor.slnx

# Compilar en Release (0 errores esperados)
dotnet build src/DataExtractor.slnx -c Release

# Ejecutar la aplicación (solo Windows)
dotnet run --project src/DataExtractor.App -c Release
```

Compilación verificada: la solución compila en Release con **0 errores y 0 advertencias**, tanto en Windows como en Linux (compilación cruzada con `EnableWindowsTargeting`).

## Publicación del ejecutable autónomo (FASE de distribución)

El objetivo: un único `DataExtractor.exe` para Windows de 64 bits que incluya el runtime de .NET, de forma que el PC destino **no necesite instalar nada** (solo el SQL Server externo con la base).

La configuración ya está definida en `src/DataExtractor.App/DataExtractor.App.csproj`:

| Propiedad | Valor | Efecto |
| --- | --- | --- |
| `RuntimeIdentifier` | `win-x64` | Binario específico de Windows 64 bits |
| `SelfContained` | `true` | Incluye el runtime de .NET 10 en el ejecutable |
| `PublishSingleFile` | `true` | Todo en un único `DataExtractor.exe` |
| `IncludeNativeLibrariesForSelfExtract` | `true` | Empaqueta las bibliotecas nativas (WPF, SqlClient/SNI) |
| `EnableCompressionInSingleFile` | `true` | Comprime el paquete (~65 MB en lugar de ~138 MB) |

Comando:

```bash
dotnet publish src/DataExtractor.App/DataExtractor.App.csproj -c Release
```

Salida: `src/DataExtractor.App/bin/Release/net10.0-windows/win-x64/publish/DataExtractor.exe` (≈ 65 MB, ejecutable PE x64 de interfaz gráfica).

Verificación de la publicación (hecha en este repositorio):

1. ☐ El comando termina sin errores y genera `DataExtractor.exe`.
2. ☐ El archivo es un ejecutable PE32+ x86-64 de subsistema GUI (autónomo: no hay DLL de dependencia sueltas junto al exe).
3. ☐ **Pendiente en Windows**: arrancar el exe y validar la interfaz gráfica (ventana, módulos, exportación). Una compilación exitosa **no** equivale a una prueba funcional.

## Salidas de compilación

| Configuración | Carpeta de salida | ¿Se versiona en Git? |
| --- | --- | --- |
| Debug | `src/**/bin/Debug/` | No (excluida por `.gitignore`) |
| Release | `src/**/bin/Release/` | No (excluida por `.gitignore`) |
| Publicación | `**/publish/` | No (excluida por `.gitignore`) |

`bin/`, `obj/`, `publish/` y `*.user` son temporales: cualquiera que clone el repositorio los regenera compilando (precauciones nº 2 y nº 4 del proyecto). El ejecutable publicado se entrega mediante *Releases* de GitHub cuando esté verificado, nunca como código fuente.

## Problemas comunes de compilación

| Síntoma | Solución |
| --- | --- |
| «SDK no encontrado» / NETSDK1045 | Instalar el SDK de .NET **10.0.405** exacto (fijado por `global.json`); comprobar `dotnet --list-sdks` |
| Errores de restauración de NuGet | Revisar conexión/proxy; limpiar caché con `dotnet nuget locals all --clear` |
| Errores XAML/wpf en Linux | Confirmar que `Directory.Build.props` está en la raíz (`EnableWindowsTargeting`) |
| Referencias rotas tras clonar | `dotnet restore` y recompilar; las rutas del `.slnx` son relativas |
| El exe no arranca en el PC destino | Verificar Windows 10/11 x64; revisar %LOCALAPPDATA%\DataExtractor\logs; el antivirus puede marcar el binario sin firma (recompilar con BUILD desde el propio PC) |
| SmartScreen bloquea el exe | «Más información → Ejecutar de todas formas» (binario sin firma digital) |
