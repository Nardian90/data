# Instalación

Guía para dejar el entorno listo y reconstruir la aplicación desde este repositorio.

## 1. Requisitos previos

| Requisito | Detalle |
| --- | --- |
| Sistema operativo | Windows 10 o 11 |
| IDE | Visual Studio 2022 (carga de trabajo "Desarrollo de escritorio de .NET") o VS Code |
| SDK de .NET | La versión concreta está definida en el `.csproj` del proyecto; comprobar con `dotnet --list-sdks` |
| Git | Para clonar y versionar |
| Base de datos | Acceso al servidor con credenciales gestionadas localmente |

## 2. Clonar el repositorio

```bash
git clone https://github.com/Nardian90/data.git
cd data
```

El repositorio es privado: Git pedirá autenticación (usuario + token de acceso personal, o clave SSH). Recomendación: crear un token con el mínimo alcance necesario y no guardarlo en texto plano en ningún archivo.

## 3. Incorporar la solución en `src/`

El código fuente C#/WPF vive en `src/`. Si el equipo actual aún no la tiene:

1. Copiar la solución (`DataExtractor.sln`) y su proyecto dentro de `src/` (ver [`src/README.md`](../src/README.md)).
2. Comprobar con `git status` que no aparecen carpetas `bin/`, `obj/` ni `.vs/`; si aparecen, revisar el `.gitignore` antes de continuar.

## 4. Restaurar dependencias (NuGet)

```bash
dotnet restore src/DataExtractor.sln
```

O bien, en Visual Studio: clic derecho sobre la solución → **Restaurar paquetes NuGet**.

## 5. Configuración local de la conexión

IMPORTANTE: las credenciales y la cadena de conexión se configuran SOLO en el equipo local. Nunca dentro del repositorio.

- Guardar la cadena de conexión en un archivo ignorado por Git (por ejemplo `secrets.json` o una variable de entorno), según lo descrito en [`SEGURIDAD.md`](SEGURIDAD.md).
- Verificar antes de cada commit que la configuración con credenciales no aparece en `git status`.

## 6. Verificación final

```bash
dotnet build src/DataExtractor.sln
```

Si la compilación termina sin errores, el entorno está listo. Para ejecutar la aplicación, abrir la solución en Visual Studio y pulsar F5 (ver [`COMPILACION.md`](COMPILACION.md) y [`FUNCIONAMIENTO.md`](FUNCIONAMIENTO.md)).

## Problemas comunes de instalación

| Síntoma | Solución |
| --- | --- |
| `git clone` pide credenciales y falla | Usar un token de acceso personal con permiso de lectura sobre repos privados, o configurar SSH |
| `dotnet` no se reconoce | Instalar el SDK de .NET y reabrir la terminal |
| Error de SDK no encontrado al compilar | Instalar la versión indicada en el `.csproj` y comprobar con `dotnet --list-sdks` |
| La solución no se abre en Visual Studio | Confirmar que está instalada la carga de trabajo "Desarrollo de escritorio de .NET" |
