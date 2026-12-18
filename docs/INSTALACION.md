# Instalación

Guía para dejar el entorno listo y reconstruir DataExtractor desde este repositorio.

## 1. Requisitos previos

| Requisito | Detalle |
| --- | --- |
| Sistema operativo | Windows 10 o 11 de 64 bits (para ejecutar la aplicación WPF) |
| SDK de .NET | **Exactamente 10.0.405** — el `global.json` de la raíz fija esa versión con `rollForward=disable`: cualquier otra (incluidas 10.0.x distintas o 11.x) hace fallar la compilación de forma intencionada (NETSDK1045) para garantizar un resultado reproducible. Comprobar con `dotnet --list-sdks` |
| IDE | Visual Studio 2022 17.14+ (carga de trabajo *Desarrollo de escritorio de .NET*) o VS Code / CLI |
| Git | Para clonar y versionar |
| Motor de base de datos | Microsoft SQL Server 2019 o 2022 (Express es suficiente) |

## 2. Clonar el repositorio

```bash
git clone https://github.com/Nardian90/data.git
cd data
```

El repositorio es privado: Git pedirá autenticación (token de acceso personal o clave SSH). Recomendación: token con el mínimo alcance necesario, nunca guardado en texto plano en ningún archivo del repo.

## 3. Restaurar dependencias (NuGet)

```bash
dotnet restore src/DataExtractor.slnx
```

Se descargan automáticamente: `Microsoft.Data.SqlClient 6.1.1`, `DocumentFormat.OpenXml 3.3.0` y paquetes de criptografía. En Visual Studio: clic derecho sobre la solución → **Restaurar paquetes NuGet**.

## 4. Preparar la base de datos

DataExtractor consulta una base de análisis restaurada a partir del respaldo de la empresa:

1. Instale SQL Server 2022 Express si no hay motor (descarga gratuita desde microsoft.com; basta la instancia `SQLEXPRESS` por defecto).
2. Restaure el respaldo como `PacoCabrera_ANALISIS` siguiendo [RESTAURACION_BASE.md](RESTAURACION_BASE.md). Resultado esperado: base **ONLINE**, 1429 tablas, 187 vistas.
3. Verifique que el servicio SQL Server está iniciado (`services.msc` → `SQL Server (SQLEXPRESS)`).

## 5. Compilar y ejecutar

```bash
dotnet build src/DataExtractor.slnx -c Release
dotnet run --project src/DataExtractor.App -c Release
```

O en Visual Studio: abrir `src/DataExtractor.slnx` y pulsar `F5`. Detalles y publicación del ejecutable autónomo en [COMPILACION.md](COMPILACION.md).

## 6. Configurar la conexión

En la aplicación, módulo **Conexiones**: servidor `.\SQLEXPRESS`, base `PacoCabrera_ANALISIS`, autenticación de Windows → **Probar conexión** (debe mostrar la versión del motor). Las credenciales nunca se guardan en el repositorio — ver [CONFIGURACION_CONEXION.md](CONFIGURACION_CONEXION.md).

**Nota sobre el perfil predeterminado (FINAL REVIEW 007):** en una instalación limpia la aplicación muestra un perfil de conveniencia «Local (predeterminado)» con esos mismos valores. Es una **plantilla editable, no una conexión activa**: la aplicación nunca conecta sola — el indicador permanece en «Sin conexión» hasta que usted pulsa **Probar conexión** con éxito. Ajuste servidor/base a su entorno y pruebe antes de usar cualquier módulo.

## 7. Verificación final de la instalación

Checklist tras el primer arranque:

1. ☐ La aplicación abre la ventana principal con el panel lateral y el indicador «Sin conexión».
2. ☐ Módulo **Conexiones** → *Probar conexión* → «Conexión correcta · Microsoft SQL Server…».
3. ☐ Módulo **Diagnóstico** → *Verificar esquema* → «✔ Esquema compatible: 19/19 tablas».
4. ☐ Módulo **Vales de salida** → *Consultar* con el rango predeterminado → los indicadores muestran líneas, vales y recursos > 0.
5. ☐ Módulo **Diagnóstico** → *Consultar rango* → muestra el rango histórico de la base restaurada.

## 8. Datos locales de la aplicación

| Ruta | Contenido |
| --- | --- |
| `%LOCALAPPDATA%\DataExtractor\connections.json` | Perfiles de conexión (contraseñas cifradas con DPAPI, ámbito usuario actual) |
| `%LOCALAPPDATA%\DataExtractor\settings.json` | Preferencias (timeout, filas por página) |
| `%LOCALAPPDATA%\DataExtractor\logs\dataextractor_YYYYMMDD.log` | Log técnico (sin contraseñas ni datos de negocio), rotación 2 MB |

## 9. Desinstalar

Borre el ejecutable (o la carpeta de compilación) y, si desea eliminar preferencias y perfiles, la carpeta `%LOCALAPPDATA%\DataExtractor`.

## Problemas comunes de instalación

| Síntoma | Solución |
| --- | --- |
| `git clone` pide credenciales y falla | Usar un token de acceso personal con permiso de lectura sobre repos privados, o configurar SSH |
| `dotnet` no se reconoce | Instalar el SDK de .NET **10.0.405** y reabrir la terminal |
| «No se encontró el servidor SQL» | Comprobar el nombre de la instancia (`.`, `.\SQLEXPRESS`…) y que el servicio esté iniciado |
| «No se puede abrir la base indicada» | La base no se restauró o tiene otro nombre — ver [RESTAURACION_BASE.md](RESTAURACION_BASE.md) |
| La solución no se abre en Visual Studio | Actualizar a VS 2022 17.14+ (soporte de `.slnx`) o usar la CLI `dotnet` |
| Error de SDK al compilar | El proyecto destina `net10.0` / `net10.0-windows`: instalar el SDK 10 y comprobar `dotnet --list-sdks` |


## Novedades de instalación (PR #5)

- Icono propio integrado (`dataextractor.ico` 16-256) en exe/ventana/taskbar.
- **Modo Demo sin requisitos**: «Probar Demo» en el splash explora el producto sin
  SQL Server ni libro del plan.
- `dotnet publish src/DataExtractor.App -c Release` → `DataExtractor.exe`
  autocontenido (win-x64, single-file).
