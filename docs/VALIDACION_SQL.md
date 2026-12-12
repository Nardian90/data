# Validación SQL y suite de pruebas

Metodología de validación de DataExtractor y estado real de las verificaciones. **Regla del proyecto:** los valores exactos de referencia de la base real (conteos, sumas, totales del negocio) no se publican; se configuran localmente mediante el mecanismo de oráculo (ver §4).

## 1. La suite automatizada (`tests/DataExtractor.Tests`)

Suite de consola que prueba **la misma capa Core que usa la aplicación WPF** (`ValesRepository`, `SqlQueries`, `Exporters`), organizada en 13 bloques con 52 comprobaciones:

| Bloque | Qué valida |
|---|---|
| T1 | Conexión e información del motor (versión, collation CP850, nivel de compatibilidad 150) |
| T2 | Esquema: las 19 tablas Versat requeridas existen y tienen datos |
| T3 | Rango histórico de documentos |
| T4 | Catálogos dinámicos (conceptos de salida, almacenes, usuarios) |
| T5 | MODO A completo: líneas, vales, recursos y sumas de la ventana de análisis |
| T6 | Inclusión del último día (límite superior exclusivo) |
| T7 | Paginación OFFSET/FETCH (tamaño, sin solape, última página parcial) |
| T8 | Filtros: recurso, almacén, conceptos, estado y combinados (valores tomados dinámicamente de los datos) |
| T9 | Regla de signos (cantidad × tipo × −1) |
| T10 | MODO B: vista original ejecutable y comparación clave a clave |
| T11 | Exportaciones en flujo (CSV con BOM; XLSX SAX completo = total de líneas) |
| T12 | Cancelación de consulta (OperationCanceledException) |
| T13 | Seguridad: totales idénticos antes y después → la base no se modifica |

Ejecución y configuración (cadena de conexión por variable de entorno): ver [../tests/README.md](../tests/README.md).

## 2. Metodología clave

- **Límite superior exclusivo**: `fecha >= @FechaIni AND fecha < DATEADD(day, 1, @FechaFin)` — incluye el último día completo (el clásico `BETWEEN` con horas perdería filas del último día).
- **Regla de signo Versat**: `cantidad × inv_regdocum.tipo × −1` para que las salidas queden positivas.
- **ORDER BY por whitelist**: la única concatenación de texto en el SQL es la clave de ordenación, tomada de un diccionario fijo (`fecha|numero|recurso|cantidad|importecup|almacen|concepto|area`).
- **Comparación A↔B por clave** (fecha + nº vale + recurso + cantidad), no por posición de filas: tolera ordenaciones distintas y detecta duplicados que la vista original colapsa por su `DISTINCT`.
- **Conceptos por id dinámico**: nunca ids fijos de una instalación concreta; la app carga el catálogo y el usuario selecciona.

## 3. Resultados verificados y pendientes

**Verificado (2026-12, durante la integración del código):**

- Restauración NuGet de los 3 proyectos (nuget.org).
- Compilación `Release` completa: 0 errores, 0 advertencias (incluida compilación cruzada Linux→Windows con `EnableWindowsTargeting`).
- Publicación autónoma `win-x64`: `DataExtractor.exe` único de ~65 MB (PE32+ x64, GUI, autocontenido) — ver [COMPILACION.md](COMPILACION.md).
- Validación estática de la solución: rutas del `.slnx`, referencias de proyecto, XML/XAML bien formados, recursos `StaticResource` definidos, manejadores de eventos presentes, y solo SELECT en `SqlQueries`.
- Guard de seguridad de la suite: sin la variable de entorno, aborta con instrucciones (código de salida 2) sin exponer ninguna credencial.

**Verificado en la entrega original (Misión 002, contra la base restaurada):** la suite completa (52 OK · 0 fallos) se ejecutó contra `PacoCabrera_ANALISIS` en SQL Server 2022, con log conservado en la copia local del usuario (`EVIDENCIAS/`, no publicado).

**Pendiente (limitaciones declaradas):**

- **Ejecución de la interfaz gráfica en Windows**: la compilación es verificada, pero la ejecución de la ventana/grid/diálogos debe validarse abriendo el exe en un Windows real.
- **Suite contra la base durante esta integración**: este entorno de integración no tiene SQL Server ni la base `PacoCabrera_ANALISIS`; las pruebas T1–T13 dependen de ella. No se simulan resultados.
- **SQL Server 2019 real**: la suite original se ejecutó contra 2022; el T-SQL es estándar y compatible, pero se recomienda verificar el primer arranque en el motor definitivo.
- Variante de custodios (`AInvGastoCCostoCustodio`/`AParaCalCCCustodio`): la columna queda pendiente de validar con datos reales de custodios.

## 4. Oráculo local (valores de referencia exactos)

Las comprobaciones exactas (T3, T5, T6 y T10) comparan contra valores de referencia de **su** base. Esos valores no se versionan porque son resultados reales del negocio:

1. Copie `tests/DataExtractor.Tests/oracle.example.json` como `tests/DataExtractor.Tests/oracle.local.json`.
2. Rellene los campos que quiera controlar (el resto queda en `null` y se comprueba en modo estructural).
3. Ejecute la suite: los campos presentes activan la comparación exacta y los ausentes, la estructural.

`oracle.local.json` está excluido por `.gitignore` (precaución nº 3).

## 5. Rendimiento observado (instancia de análisis original, 2 vCPU)

| Operación | Tiempo |
|---|---|
| Totales del histórico completo | < 0,2 s |
| Página de 200 filas | < 0,2 s |
| Comparación MODO B completa | ~1,5 s |
| Exportación XLSX de decenas de miles de filas (flujo SAX) | ~2 s, memoria constante |
