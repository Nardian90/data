# Funcionamiento de la aplicación

## Visión general

DataExtractor es una aplicación de escritorio C#/WPF organizada en tres capas:

| Capa | Proyecto | Responsabilidad |
| --- | --- | --- |
| Interfaz (WPF) | `src/DataExtractor.App` | Ventana principal con panel lateral, seis módulos y notificaciones |
| Núcleo de datos | `src/DataExtractor.Core` | Modelos, consultas SQL fijas (`SqlQueries`), repositorio (`ValesRepository`), servicios y exportadores |
| Pruebas | `tests/DataExtractor.Tests` | Suite de integración que valida la capa Core contra la base restaurada |

Principios del núcleo: **solo SELECT**, consultas constantes parametrizadas (sin SQL dinámico de usuario), regla de signo original de Versat (`cantidad × inv_regdocum.tipo × −1`), límite superior de fecha **exclusivo** (`fecha < DATEADD(day, 1, @FechaFin)`) y ordenación solo desde una **whitelist**.

## Módulos de la aplicación

### 1. Inicio
Resumen del estado: servidor, base, motor (versión y edición de SQL Server), usuario conectado, collation y nivel de compatibilidad. Accesos directos a Vales y Conexiones.

### 2. Conexiones
Gestión de **perfiles de conexión** (nombre, servidor, base, autenticación de Windows o SQL, usuario/contraseña, *confiar en certificado*). Acciones: **Probar conexión** (muestra la versión del motor; traduce los errores SQL habituales a mensajes con causa probable), **Guardar perfil** (la contraseña se cifra con DPAPI de Windows, ámbito usuario actual, y se guarda en `%LOCALAPPDATA%\DataExtractor\connections.json`), **Desconectar** y borrado de perfiles. Véase [CONFIGURACION_CONEXION.md](CONFIGURACION_CONEXION.md).

### 3. Consultas
Biblioteca de las consultas externas disponibles (las mismas de `sql/`):
- **MODO A — vales de salida por recursos**: histórico general contra las tablas estándar de Versat.
- **MODO B — comparación con vistas originales**: consulta la vista `AInvGastoCCostoAlmacen` de la empresa y la compara con la extracción externa equivalente.

### 4. Vales de salida (MODO A)
- **Filtros**: rango de fechas (el último día queda incluido), recurso (código o texto, por «contiene»), almacén, estado, área destino, responsable y selección de conceptos de salida (diálogo con búsqueda; vacío = todos).
- **Indicadores**: líneas, vales, recursos distintos, total cantidad, total CUP y total MLC de la consulta filtrada.
- **Rejilla virtualizada** con 20 columnas, ordenación por whitelist (fecha, número, recurso, cantidad, importe, almacén, concepto, área) y paginación real en SQL (`OFFSET/FETCH`, 100/200/500/1000 filas por página).
- **Exportación en flujo**: XLSX (OpenXML SAX, memoria constante) o CSV (UTF-8 con BOM, separador `;`) de **todos** los resultados filtrados, no solo la página visible.
- **Cancelar** detiene la consulta o exportación en curso (`CancellationToken`).

### 5. Diagnóstico
- **Verificar esquema**: comprueba que existen las 19 tablas Versat requeridas y sus filas aproximadas.
- **Consultar rango**: fecha mínima y máxima de los documentos de la base.
- **Comparación MODO A ↔ MODO B**: ejecuta la comparación clave a clave (fecha + nº de vale + recurso + cantidad) entre la extracción externa (misma semántica de joins internos de la vista, ambos signos) y la vista original; muestra líneas, claves coincidentes, diferencias y sumas, con detalle de las primeras 200 diferencias.
- **Vista original**: previsualiza las primeras 200 filas de `AInvGastoCCostoAlmacen` como referencia.

### 6. Configuración
Preferencias locales (`%LOCALAPPDATA%\DataExtractor\settings.json`): timeout de consulta (15–600 s) y filas por página (50–5000). Acceso a la carpeta de logs (`%LOCALAPPDATA%\DataExtractor\logs`, rotación 2 MB, sin contraseñas ni datos de negocio).

## Flujo de trabajo típico

1. **Conectar**: módulo Conexiones → *Probar conexión* → el indicador del panel lateral pasa a «Conectado».
2. **Consultar**: módulo Vales de salida → ajustar fechas/filtros → *Consultar* → revisar indicadores y páginas.
3. **Validar**: módulo Diagnóstico → *Verificar esquema* (19/19) y *Ejecutar comparación* (control contra la vista original de la empresa).
4. **Exportar**: botón *Exportar* → XLSX o CSV con todos los resultados filtrados, en flujo.
5. **Respaldar**: las exportaciones se guardan SOLO en el equipo local (carpeta elegida por el usuario); nunca en el repositorio.

## Semántica MODO A vs. vista original (diferencias documentadas)

1. La vista original incluye entradas/devoluciones con signo negativo; el MODO A muestra solo salidas (`inv_regdocum.tipo = −1`); en la comparación se replica exactamente la semántica de la vista (ambos signos).
2. La vista exige documento con almacén y joins internos (gasto, subelemento, cuentas, existencia); el MODO A usa `LEFT JOIN` para no perder documentos sin área/almacén.
3. La vista aplica `DISTINCT` heredado del diseñador gráfico, que colapsa filas duplicadas; la extracción externa las muestra ambas (existen como movimientos reales distintos). Estas diferencias puntuales se explican en el detalle de la comparación.
4. La vista agregadora `AInvGastoCCosto` no se consulta: contiene el nombre de base `PacoCabrera` incrustado y falla en bases restauradas con otro nombre; se usan las subyacentes.

## Mantenimiento y versiones

- Cada cambio relevante se registra en [`CHANGELOG.md`](../CHANGELOG.md).
- Las versiones estables se etiquetan `vX.Y.Z` (SemVer) y pueden publicarse como *Release* de GitHub.
- Para continuar el desarrollo en otro equipo: clonar + restaurar + compilar (ver [`INSTALACION.md`](INSTALACION.md)).

## Resolución de problemas básicos

| Síntoma | Primera revisión |
| --- | --- |
| «Sin conexión» en el panel lateral | Módulo Conexiones → Probar conexión; servicio SQL iniciado |
| «No se encontró el servidor SQL» | Nombre de instancia (`.`, `.\SQLEXPRESS`…) y firewall |
| La consulta no devuelve datos | Rango de fechas y conceptos seleccionados (vacío = todos) |
| Exportación lenta con muchos datos | Es normal (flujo por bloques); puede Cancelar en cualquier momento |
| Errores al abrir el proyecto | `dotnet restore` y recompilar; ver [COMPILACION.md](COMPILACION.md) |
