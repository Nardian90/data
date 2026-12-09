# Funcionamiento de la aplicación

## Visión general

DataExtractor es una aplicación de escritorio (C#/WPF) organizada en tres capas:

| Capa | Responsabilidad |
| --- | --- |
| Interfaz (WPF) | Ventanas, formularios y visualización de resultados |
| Lógica | Validaciones, transformaciones y control del flujo de extracción |
| Acceso a datos | Conexión y consultas SQL contra la base de datos |

La configuración de la conexión se lee de la configuración local del equipo; el código nunca contiene credenciales (ver [`SEGURIDAD.md`](SEGURIDAD.md)).

## Flujo de trabajo típico

1. **Iniciar la aplicación** desde Visual Studio (`F5`) o desde el ejecutable compilado en Release.
2. **Comprobar la conexión** con la base de datos (leída de la configuración local).
3. **Ejecutar las consultas** de extracción, definidas en `sql/` o lanzadas desde la propia interfaz.
4. **Revisar y validar** los resultados (número de filas, valores de control).
5. **Guardar/exportar** los resultados en el equipo local.

## Dónde se guardan los datos

- Los resultados de las extracciones se guardan SOLO en el equipo local (por ejemplo en una carpeta `exports/` fuera del repositorio, o ignorada por `.gitignore`).
- El repositorio almacena el código, la documentación y las consultas SQL: nunca los datos extraídos (precaución nº 3).
- GitHub conserva el historial del código y permite recuperar versiones anteriores o continuar el desarrollo desde otro equipo clonando el repositorio.

## Mantenimiento y versiones

- Cada cambio relevante se registra en [`CHANGELOG.md`](../CHANGELOG.md).
- Las versiones estables se etiquetan `vX.Y.Z` (SemVer) y pueden publicarse como Release en GitHub.
- Para continuar el desarrollo en otro equipo: clonar + restaurar + compilar (ver [`INSTALACION.md`](INSTALACION.md)).

## Resolución de problemas básicos

| Síntoma | Primera revisión |
| --- | --- |
| No conecta a la base de datos | Cadena de conexión en la configuración local y red/VPN |
| La aplicación arranca sin datos | Permisos del usuario de base de datos y consultas en `sql/` |
| Errores al abrir el proyecto | Ejecutar `dotnet restore` y recompilar |
