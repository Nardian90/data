# Consultas SQL

Este directorio contiene las **consultas reales que ejecuta DataExtractor** (las mismas definidas en `src/DataExtractor.Core/Data/SqlQueries.cs`), incorporadas como referencia auditable y reproducible.

## Archivos

| Archivo | Qué es |
| --- | --- |
| `consulta_vales_salida.sql` | **MODO A**: vales de salida por recursos con todos los parámetros (`@FechaIni`…`@PorPagina`) y la regla de signo Versat. Incluye un bloque `DECLARE` con valores de ejemplo para probarla en SSMS. |
| `consulta_almacenes.sql` | Catálogos: almacenes, estados de documento, áreas (centros de costo) y responsables. |
| `consulta_conceptos.sql` | Catálogo de conceptos de salida (`inv_regdocum.tipo = −1`) y de todos los conceptos. |
| `consultas_diagnostico.sql` | Diagnóstico: verificación de esquema (19 tablas), información del motor, rango histórico, vista original MODO B y comparación clave a clave A↔B. |
| `plantilla_consulta.sql` | **Plantilla de cabecera para escribir consultas nuevas. NO es una consulta de extracción funcional**: `dbo.TablaEjemplo` es ficticia. |

## Reglas de las consultas del proyecto

- Solo **SELECT de lectura**: sin INSERT/UPDATE/DELETE/DDL, sin instalar vistas ni procedimientos en las bases conectadas.
- **Parametrizadas** (`@FechaIni`, `@AlmacenCod`, …): nunca se concatenan valores del usuario.
- Límite superior de fecha **exclusivo** (`fecha < DATEADD(day, 1, @FechaFin)`): el último día queda incluido completo.
- Ordenación por **whitelist** definida en el código; los scripts de referencia muestran una ordenación concreta.
- Identificadores de concepto **dinámicos**: se consultan del catálogo en tiempo de ejecución; nunca se fijan ids de una instalación concreta.

## Reglas de seguridad del directorio

- Solo se versionan las **consultas**: nunca resultados de ejecución, conteos, sumas ni datos reales del entorno PacoCabrera.
- No incluir credenciales ni cadenas de conexión en los scripts.
- Si una consulta necesita datos de ejemplo, usar registros ficticios.

## Ejecución

- Desde **SSMS** o `sqlcmd`, conectado a la base de análisis con un usuario de solo lectura (ver [../docs/CONFIGURACION_CONEXION.md](../docs/CONFIGURACION_CONEXION.md)).
- El parámetro `@ConSep` de `consulta_vales_salida.sql` admite ids de concepto separados por coma (u omitirse para «todos»).
- Desde la propia aplicación: el módulo Vales de salida ejecuta exactamente la consulta del MODO A.

## Checklist antes de subir una consulta nueva

- [ ] La consulta ejecuta sin errores contra la base de análisis.
- [ ] Tiene cabecera completa (propósito, tablas, fecha) como la plantilla.
- [ ] No contiene datos reales, resultados ni credenciales.
- [ ] Es SELECT de lectura, parametrizada y con límite de fecha exclusivo.
- [ ] El nombre sigue el patrón `consulta_<modulo>.sql` (o `consultas_<conjunto>.sql`).
