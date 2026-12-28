# DataExtractor

Aplicación de escritorio en **C# / WPF (.NET 10)** para consultar y exportar el histórico de **vales de salida por recursos** de bases de datos del ERP **Versat** (entorno PacoCabrera), de forma externa y de **solo lectura**: no instala vistas ni procedimientos en la base conectada y no ejecuta sentencias de modificación.

Este repositorio (`Nardian90/data`, privado) conserva el código fuente, la documentación, las consultas SQL, la suite de pruebas y el historial de versiones, de forma que el proyecto pueda reconstruirse y continuarse desde cualquier equipo.

> **Novedad (misión IMPLEMENTATION-001):** además del módulo Vales, DataExtractor tiene ahora un **núcleo modular** (`Platform.Domain` / `Platform.Application` / `Platform.Infrastructure`) y un segundo módulo funcional, **Plan vs Real** (`Modules.PlanReal`): compara el plan del libro `02-GE.xlsm` (hoja `BDPlan`) contra el Real contable (`dbo.AsaldoCtacentro`) por área/partida/subgrupo, con desviaciones, clasificación pendiente visible, exportación y trazabilidad por fila. Diseño y receta para módulos futuros (KPI, Auditoría, Cuadres…): `docs/implementacion/`.
>
> **Remediación (misión REM-003, PR #4):** granularidad temporal del Real corregida (el mes es dimensión de la clave del hecho: cada importe pertenece a su período contable real, verificado contra GD-1 desde la consulta principal), política de moneda completa (ninguna moneda oculta; CUP/CUC/MLC separadas con comparabilidad visible; desviación ausente para no comparables), fin de la truncación silenciosa (recorrido de todas las páginas con verificación de cobertura), exportación no bloqueante atómica y CI de Windows operativa (ver `docs/implementacion/ADR_003_REMEDIACION.md`).
> **Novedad (MISIÓN 015 — auditoría y hardening):** auditoría adversarial con
> correcciones verificadas: nomenclador oficial corregido contra las páginas
> originales de la Resolución 494/2016 (242 rangos, 266 subcuentas, dos
> regímenes), jerarquía que conserva los registros propios de una cuenta
> general con subcuentas, widgets mensuales sin el cierre de ejercicio,
> catálogo de componentes versionado, atómico y recuperable, filtro «sin
> centro de costo» y una fase de validación independiente contra SQL
> (`auditoria015`). Informe: `artifacts/INFORME_AUDITORIA_015.md`.
>
> **Novedad (MISIÓN 014 — motor contable):** DataExtractor incorpora un motor contable independiente: clasificador en capas con el nomenclador oficial de la Resolución 494/2016 y personalización empresarial, jerarquía de cuentas con padres virtuales (sin doble contabilización), reglas de saldos confirmadas (reales, nominales, memorándum) con inicio histórico dinámico, y un catálogo unificado de KPI y Cuadres con expresiones controladas e integración en el Dashboard. Ver [docs/MOTOR_CONTABLE.md](docs/MOTOR_CONTABLE.md) y [artifacts/INFORME_MISION_014_MOTOR_CONTABLE.md](artifacts/INFORME_MISION_014_MOTOR_CONTABLE.md).

> **Novedad (MISIÓN 013 — madurez BI):** el dashboard estrena filtros globales reales (centro de costo multi-selección con búsqueda incremental, aplicación por pasos, chips activos), configuración de widgets persistente con umbrales visuales (esquema v2 con migración), exportación CSV contextual desde cada widget (RFC 4180) y aceptación visual con capturas reales en el CI de Windows. Ver [artifacts/INFORME_MISION_013_DASHBOARD_MADUREZ.md](artifacts/INFORME_MISION_013_DASHBOARD_MADUREZ.md).

> **Novedad (MISIÓN 012 — BI):** DataExtractor estrena el módulo **Dashboards**: sistema configurable de plantillas (galería, editor accesible por teclado, persistencia JSON versionada), filtros globales poblados desde SQL Server, definiciones analíticas reutilizables y la primera plantilla del sistema **Seguimiento Contable Versat** (ventas 900, salarios 50*, control 700–731, saldo acumulado 731 y nominales 800–900) con drill-down hasta los registros. Ver [artifacts/INFORME_MISION_012_BI_DASHBOARDS.md](artifacts/INFORME_MISION_012_BI_DASHBOARDS.md) y el [roadmap BI](docs/ROADMAP_DATAEXTRACTOR_BI_VERSAT.md).

> **Remediación (misión REM-002, PR #4):** corrección de los defectos de la revisión independiente — moneda real validada desde la fuente (nunca asumida ni mezclada), redondeo contable único en la granularidad final, plan vacío ≠ plan cero, clave del hecho Real sin descripciones con paginación de cobertura demostrada, selector de área solo del clasificador CC→Área, doce meses disponibles, resumen/tabla coherentes con el filtro, paginación visible, exportación de TODA la población, XLSX con números nativos (invariante ante culturas) y fórmulas neutralizadas, libro seleccionable con persistencia local, incidencias de clasificación combinables — todo con 86 pruebas específicas (ver `docs/implementacion/ADR_002_REMEDIACION.md`).

## Índice

- [Características](#características)
- [Estructura del repositorio](#estructura-del-repositorio)
- [Requisitos](#requisitos)
- [Inicio rápido](#inicio-rápido)
- [Documentación](#documentación)
- [Consultas SQL](#consultas-sql)
- [Pruebas](#pruebas)
- [Versiones](#versiones)
- [Seguridad y respaldo](#seguridad-y-respaldo)
- [Convenciones de trabajo](#convenciones-de-trabajo)
- [Licencia](#licencia)

## Características

- **MODO A — vales de salida por recursos**: histórico general contra las tablas estándar de Versat con la regla de signo original (`cantidad × tipo × −1`) y límite superior de fecha **exclusivo** (el último día del rango queda incluido completo).
- Filtros por fechas, recurso (código o descripción), almacén, estado, área de destino, responsable y conceptos de salida; ordenación por **whitelist** y paginación real en SQL Server (`OFFSET/FETCH`).
- **MODO B — comparación con la vista original** `AInvGastoCCostoAlmacen` de la empresa, clave a clave (fecha + nº de vale + recurso + cantidad), con detalle de diferencias.
- **Exportación XLSX y CSV en flujo** (OpenXML SAX): exporta todos los resultados filtrados con memoria constante, sin cargar la consulta en RAM.
- Conexión directa a SQL Server con **Microsoft.Data.SqlClient** (sin ODBC ni controladores), perfiles múltiples, contraseñas cifradas con **DPAPI de Windows** y `Encrypt=true` por defecto.
- Diagnóstico: verificación de esquema (19 tablas Versat), rango histórico, información del motor y comparación A↔B.
- Consultas **SELECT fijas y parametrizadas**, cancelables; la suite de pruebas verifica que la base nunca se modifica.

## Estructura del repositorio

```text
data/
├── README.md                  Este archivo: visión general y guía rápida
├── CHANGELOG.md               Historial de cambios (Keep a Changelog + SemVer)
├── LICENSE                    Aviso de licencia propietaria
├── .gitignore                 Exclusiones: bin/, obj/, secretos y datos reales
├── .editorconfig              Estándar de código C#
├── Directory.Build.props      EnableWindowsTargeting (compilación cruzada Linux→Windows)
├── docs/                      Documentación del proyecto
│   ├── INSTALACION.md             Puesta a punto del entorno paso a paso
│   ├── COMPILACION.md             Compilación y publicación autónoma (win-x64)
│   ├── FUNCIONAMIENTO.md          Módulos y uso real de la aplicación
│   ├── SEGURIDAD.md               Precauciones, secretos y política de respaldo
│   ├── CONFIGURACION_CONEXION.md  Perfiles de conexión y usuario de solo lectura
│   ├── RESTAURACION_BASE.md       Restauración de la base de análisis
│   └── VALIDACION_SQL.md          Suite de pruebas y metodología de validación
├── src/                       Código fuente (solución .slnx)
│   ├── DataExtractor.slnx         Solución (App + Core)
│   ├── DataExtractor.App/         Aplicación WPF (net10.0-windows)
│   ├── DataExtractor.Core/        Núcleo: modelos, consultas, repositorio, exportadores
│   └── README.md                  Arquitectura de la solución
├── sql/                       Consultas SQL reales de la app (solo lectura)
└── tests/                     Suite de pruebas automatizada de C#
    ├── DataExtractor.Tests/       52 comprobaciones en 13 bloques (T1–T13)
    └── README.md                  Cómo configurar y ejecutar la suite
```

## Requisitos

| Requisito | Detalle |
| --- | --- |
| Sistema operativo | Windows 10/11 x64 (para ejecutar la aplicación WPF) |
| SDK de .NET | **.NET 10** (`dotnet --list-sdks`); la app destina `net10.0-windows`, el núcleo y las pruebas `net10.0` |
| IDE (opcional) | Visual Studio 2022 17.14+ (carga de trabajo *Desarrollo de escritorio de .NET*; admite `.slnx`) o VS Code + CLI |
| Base de datos | Microsoft SQL Server 2019 o 2022 (Express es suficiente) con la base de análisis restaurada — ver [docs/RESTAURACION_BASE.md](docs/RESTAURACION_BASE.md) |
| Git | Para clonar y versionar |
| Paquetes NuGet | `Microsoft.Data.SqlClient 6.1.1`, `DocumentFormat.OpenXml 3.3.0` (se restauran solos) |

## Inicio rápido

```bash
# 1. Clonar
git clone https://github.com/Nardian90/data.git
cd data

# 2. Restaurar dependencias
dotnet restore src/DataExtractor.slnx

# 3. Compilar (Release)
dotnet build src/DataExtractor.slnx -c Release

# 4. Ejecutar la aplicación (solo Windows)
dotnet run --project src/DataExtractor.App -c Release

# 5. Ejecutar la suite de pruebas (requiere la base restaurada; ver tests/README.md)
dotnet run --project tests/DataExtractor.Tests -c Release
```

La primera vez, configure la conexión en el módulo **Conexiones** (servidor `.\SQLEXPRESS`, base `PacoCabrera_ANALISIS`, autenticación de Windows) — ver [docs/CONFIGURACION_CONEXION.md](docs/CONFIGURACION_CONEXION.md).

## Documentación

| Documento | Contenido |
| --- | --- |
| [docs/INSTALACION.md](docs/INSTALACION.md) | Requisitos, clonado, restauración de paquetes y configuración local. |
| [docs/COMPILACION.md](docs/COMPILACION.md) | Compilación desde Visual Studio y CLI; publicación autónoma `win-x64`. |
| [docs/FUNCIONAMIENTO.md](docs/FUNCIONAMIENTO.md) | Módulos de la aplicación (Inicio, Conexiones, Consultas, Vales, Diagnóstico, Configuración) y flujo de trabajo. |
| [docs/SEGURIDAD.md](docs/SEGURIDAD.md) | Las cinco precauciones del proyecto y cómo se aplican en el código real. |
| [docs/CONFIGURACION_CONEXION.md](docs/CONFIGURACION_CONEXION.md) | Perfiles, DPAPI, cifrado en tránsito y usuario SQL de solo lectura. |
| [docs/RESTAURACION_BASE.md](docs/RESTAURACION_BASE.md) | Restauración del respaldo como `PacoCabrera_ANALISIS` (manual y verificada). |
| [docs/VALIDACION_SQL.md](docs/VALIDACION_SQL.md) | Metodología de validación, suite de 52 comprobaciones y resultados pendientes. |
| [docs/ROADMAP_DATAEXTRACTOR_BI_VERSAT.md](docs/ROADMAP_DATAEXTRACTOR_BI_VERSAT.md) | **Referencia estratégica**: fases 0–8 de la evolución BI, estado real y criterios de aceptación. |
| [docs/HISTORIAL_EVOLUCION_DATAEXTRACTOR.md](docs/HISTORIAL_EVOLUCION_DATAEXTRACTOR.md) | Trazabilidad de misiones con commits e informes verificables. |
| [docs/FILTROS_DATAEXTRACTOR.md](docs/FILTROS_DATAEXTRACTOR.md) | Matriz de filtros de las 8 consultas con tipos, cardinalidades y catálogos reales medidos. |
| [docs/decisions/](docs/decisions/) | Decisiones arquitectónicas (ADR): plantillas, definiciones analíticas y gráficos. |

## Consultas SQL

El directorio [`sql/`](sql/) contiene las **consultas reales** que ejecuta la aplicación (las mismas que `src/DataExtractor.Core/Data/SqlQueries.cs`), auditadas como solo lectura, parametrizadas y sin datos ni credenciales:

- `consulta_vales_salida.sql` — MODO A completo con parámetros de ejemplo.
- `consulta_almacenes.sql` — catálogos de almacenes, estados, áreas y responsables.
- `consulta_conceptos.sql` — catálogos de conceptos de salida.
- `consultas_diagnostico.sql` — esquema, motor, rango histórico y comparación A↔B.
- `plantilla_consulta.sql` — **plantilla de cabecera para nuevas consultas** (no es una consulta funcional de extracción).

Regla del proyecto: en `sql/` nunca se guardan resultados de ejecución ni datos reales.

## Pruebas

- **Suite automatizada de C#** (`tests/DataExtractor.Tests`): 52 comprobaciones en 13 bloques contra la base restaurada, usando la misma capa `Core` que la aplicación. La cadena de conexión se toma de la variable de entorno `DATAEXTRACTOR_TEST_CS` y los valores de referencia exactos de un archivo local `oracle.local.json` **no versionado** — ver [tests/README.md](tests/README.md).
- **Validación SQL**: metodología y limitaciones en [docs/VALIDACION_SQL.md](docs/VALIDACION_SQL.md).

## Versiones

- [`CHANGELOG.md`](CHANGELOG.md): historial de cambios por versión, formato *Keep a Changelog*.
- Etiquetas de versiones estables: `vMAJOR.MINOR.PATCH` (SemVer). Todavía no se ha etiquetado ninguna versión: la etiqueta se creará cuando las verificaciones en Windows (arranque del ejecutable y suite completa contra la base) estén cerradas.
- Los binarios publicados se entregarán como *Releases* de GitHub una vez verificados, nunca como parte del código fuente.

## Seguridad y respaldo

Resumen de las cinco precauciones del proyecto (detalle en [docs/SEGURIDAD.md](docs/SEGURIDAD.md)):

1. **Repositorio privado**: mantener siempre *Private*; nunca hacerlo público.
2. **Solo lo necesario**: código fuente y archivos imprescindibles para reconstruir la aplicación; nada de binarios ni artefactos generados.
3. **Cero secretos y cero datos reales**: sin contraseñas, claves, cadenas de conexión privadas ni datos reales de PacoCabrera. Las contraseñas de la app se cifran con DPAPI (ámbito usuario) y la suite de pruebas lee la conexión de una variable de entorno. Si un secreto llegara al historial, se rota la credencial y se purga el historial.
4. **Sin carpetas temporales**: `bin/`, `obj/`, `.vs/`, `publish/` y similares están excluidos por `.gitignore`.
5. **Copia externa**: GitHub no sustituye el respaldo de la base de datos; mantener copia local y externa (política 3-2-1).

## Convenciones de trabajo

- Commits con prefijo de tipo: `feat:`, `fix:`, `docs:`, `chore:`, `test:`, `refactor:` (ejemplo: `feat: integrar solución DataExtractor`).
- Ramas de trabajo `feature/nombre` o `fix/nombre`, fusionadas a `main` mediante Pull Request.
- Estilo de código C# definido en [`.editorconfig`](.editorconfig).

## Licencia

Software propietario. Todos los derechos reservados. Véase [LICENSE](LICENSE).
