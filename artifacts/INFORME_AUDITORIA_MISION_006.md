# INFORME DE AUDITORÍA — MISIÓN 006 — DATAEXTRACTOR

**Fecha:** 2026-12-27  
**Rama:** `feat/wpf-fluent-net10`  
**SHA de referencia:** `07a5568697bbe748979657f65a6b3744a00fabcf`  
**Estado:** AUDITORÍA COMPLETADA — VEREDICTO: CATEGORÍA 3 (INTERFAZ FUNCIONAL, FUENTES SQL PENDIENTES DE VALIDAR REAL)

---

## 1. ESTADO DEL REPOSITORIO

### Rama y commits

| Campo | Valor |
|-------|-------|
| Rama activa | `feat/wpf-fluent-net10` |
| HEAD local | `07a5568 feat(wpf-fluent): corregir contraste WCAG, SplashWindow y recursos Fluent nativos` |
| SHA de referencia | `07a5568697bbe748979657f65a6b3744a00fabcf` (coincide con HEAD) |
| Remoto configurado | `origin https://github.com/Nardian90/data.git` (fetch + push) |
| Rama remota sincronizada | NO verificado (pendiente `git fetch origin`) |

### Cambios locales no publicados

**Archivos modificados (11, sin staged):**

| # | Archivo | Cambio principal |
|---|---------|-----------------|
| 1 | `src/DataExtractor.App/App.xaml` | Registro de `IconoKeyConverter` como recurso |
| 2 | `src/DataExtractor.App/Assets/Icons.xaml` | 8 iconos de origen de datos (`Icon.Origen.*`) |
| 3 | `src/DataExtractor.App/MainWindow.xaml` | Tooltip contraer/expandir, triggers `IsSelected`/`IsMouseOver`, contraste WCAG |
| 4 | `src/DataExtractor.App/MainWindow.xaml.cs` | Tooltip dinámico, icono de expansión según estado |
| 5 | `src/DataExtractor.App/Services/SelftestContraste.cs` | Incluye `BibliotecaConsultasView` y `EspacioConsultaView` en medición de contraste |
| 6 | `src/DataExtractor.App/Views/ConceptosDialog.xaml.cs` | `FindResource("Check")` → `TryFindResource("Check")` con estilo fallback |
| 7 | `src/DataExtractor.App/Views/ConsultasView.xaml` | Rediseño: biblioteca de tarjetas, espacio de trabajo completo |
| 8 | `src/DataExtractor.App/Views/ConsultasView.xaml.cs` | `SeleccionarConsultaVales()` sin apertura automática; `Biblioteca_ConsultaSeleccionada` |
| 9 | `src/DataExtractor.Platform.Runtime/AppState.cs` | `ConsultaEjecutor` expuesto solo en modo Real (fail-closed); `DesactivarYOlvidar` |
| 10 | `tests/DataExtractor.Platform.Tests/Program.cs` | Ajustes de pruebas de plataforma (REM-003) |
| 11 | `tests/DataExtractor.Tests/Program.cs` | Pruebas estructurales S1–S5 (sin SQL Server) |

**Archivos nuevos (7, sin staged):**

| # | Archivo | Descripción |
|---|---------|-------------|
| 1 | `src/DataExtractor.Core/Data/ConsultaDefinicion.cs` | Registro de las 8 definiciones SQL con `IconoKey`, parámetros `@param` válidos |
| 2 | `src/DataExtractor.Core/Data/ConsultaEjecutor.cs` | `IConsultaEjecutor` + `ConsultaEjecutor`: parámetros `SqlCommand`, `LeerEnFlujoAsync` |
| 3 | `src/DataExtractor.App/Converters/IconoKeyConverter.cs` | Conversor de clave de icono (string) → `Geometry` de recursos XAML |
| 4 | `src/DataExtractor.App/Views/BibliotecaConsultasView.xaml` | Biblioteca de tarjetas de consultas (cuadrícula adaptable) |
| 5 | `src/DataExtractor.App/Views/BibliotecaConsultasView.xaml.cs` | Lógica de selección de tarjeta, icono dinámico vía `IconoKeyConverter` |
| 6 | `src/DataExtractor.App/Views/EspacioConsultaView.xaml` | Espacio de trabajo de consulta: filtros, DataGrid, paginación, exportación |
| 7 | `src/DataExtractor.App/Views/EspacioConsultaView.xaml.cs` | Mapeo filtros `_desde`→`Ini`, `_hasta`→`Fin`; exportación en flujo CSV |

**Directorio `artifacts/` (nuevo, sin staged):**

- `INFORME_MISION_005.md` — informe de implementación de MISIÓN 005
- `INFORME_VALIDACION_WPF_WINDOWS_004.md` — informe de validación WPF/Windows
- `pruebas_005.txt` — resultados de pruebas de MISIÓN 005
- `selftest_resources.json` — recursos del selftest
- `evidencias/` — 24 capturas PNG de la aplicación en ejecución + `selftest_resources.json`

### Archivos que NO deben publicarse (excluidos por `.gitignore` o política de la misión)

| Ruta | Motivo de exclusión |
|------|---------------------|
| `src/**/bin/` | Carpeta de compilación (generada) |
| `src/**/obj/` | Carpeta de compilación (generada) |
| `tests/**/bin/` | Carpeta de compilación (generada) |
| `tests/**/obj/` | Carpeta de compilación (generada) |
| `artifacts/publish/` | Ejecutables publicados (`DataExtractor.exe`, archivos de publicación) |
| `*.env`, `secrets*.json`, `credentials*.json` | Credenciales y secretos (ninguno encontrado en el repositorio) |
| `oracle.local.json` | Valores de referencia reales de base de datos (no versionado) |
| `*.csv`, `*.bak`, `*.backup`, `*.dmp`, `*.sql.gz` | Datos reales / respaldos / volcados |

No se encontraron archivos `.env`, conexión strings reales, tokens ni contraseñas en el repositorio.

---

## 2. AUDITORÍA DE LAS OCHO CONSULTAS SQL

Todas las ocho consultas están definidas en `src/DataExtractor.Core/Data/ConsultaDefinicion.cs` dentro de `ConsultaRegistro.RegistrarTodas()`.

| N.º | Id | Nombre | Objeto SQL | Calificación DB | Columnas | Filtrables | Estado validación |
|:----|:---|:-------|:-----------|:----------------|:---------|:-----------|:------------------|
| 1 | `saldocuentacentro` | Saldo de cuenta y centro | `dbo.AsaldoCtacentro` | Sin prefijo (catálogo configurado) | Cuenta, CentroCosto, Periodo, Importe, Moneda | Cuenta, CentroCosto, Periodo, Moneda | NO VALIDADA (sin SQL autorizado) |
| 2 | `actaconcproducc` | Actas de conciliación de producción | `PacoCabrera.dbo.AactaConcProducc` | Prefijo explícito | Acta, Fecha, Centro, Importe, Estado | Acta, Fecha, Centro, Estado | NO VALIDADA |
| 3 | `invgastoccosto` | Inventario y gastos por centro de costo | `PacoCabrera.dbo.AInvGastoCCosto` | Prefijo explícito | Fecha, Centro, CC, Producto, Cantidad, Importe, Almacen | Fecha, Centro, Producto, Almacen | NO VALIDADA |
| 4 | `afzas80000` | Finanzas 80000 | `PacoCabrera.dbo.Afzas80000` | Prefijo explícito | Cuenta, Fecha, Importe, Moneda, Centro | Cuenta, Fecha, Moneda, Centro | NO VALIDADA |
| 5 | `ventas` | Ventas | `PacoCabrera.dbo.Aventas` | Prefijo explícito | Fecha, NumeroVenta, Cliente, Producto, Cantidad, Importe, Almacen | Fecha, NumeroVenta, Cliente, Producto, Almacen | NO VALIDADA |
| 6 | `disponibilidad` | Disponibilidad | `PacoCabrera.dbo.ADisponta` | Prefijo explícito | Recurso, Almacen, CantidadDisponible, Fecha | Recurso, Almacen, Fecha | NO VALIDADA |
| 7 | `compras` | Compras | `dbo.Acompras` | Sin prefijo | Fecha, NumeroCompra, Proveedor, Producto, Cantidad, Importe, Almacen | Fecha, NumeroCompra, Proveedor, Producto, Almacen | NO VALIDADA |
| 8 | `nontodoadeudocuenta` | No todo adeudo con cuenta | `dbo.AnonTodoADconCuenta` | Sin prefijo | Cuenta, Adeudo, Fecha, Centro, Estado | Cuenta, Fecha, Centro, Estado | NO VALIDADA |

### Hallazgos por consulta

**Todas las 8 consultas:**
- ✅ Son `SELECT` de solo lectura (no hay `INSERT`, `UPDATE`, `DELETE`, `DROP`, `TRUNCATE`)
- ✅ Están parametrizadas con `@Nombre` (sin corchetes inválidos tipo `[@param]`)
- ✅ Usan paginación `OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY`
- ✅ Tienen `SqlCount` correspondiente con `COUNT_BIG(*)`
- ✅ Tienen `ColumnasOrden` whitelist para `ORDER BY`
- ✅ `PaginaPorDefecto = 200`
- ✅ `ObjetoSql` con calificación de base de datos cuando aplica (`PacoCabrera.dbo.…` o `dbo.…`)
- ✅ Los identificadores de tabla/columna están delimitados con corchetes (`[Cuenta]`, `[dbo].[AsaldoCtacentro]`)
- ❌ **Ninguna validada contra SQL Server real** (no existe `DATAEXTRACTOR_TEST_CS` ni base de datos `PacoCabrera_ANALISIS` accesible en este entorno)

**Consulta 6 (`disponibilidad`) — observación:** Su `SqlCount` no termina con punto y coma (`;`). Es sintácticamente válido en SQL Server para una sentencia única, pero falta consistencia con las demás 7 que sí terminan en `;`. **NO VALIDADA.**

**Consultas 2, 3, 4, 5, 6 (con prefijo `PacoCabrera`):** Usan calificación de base de datos explícita en `FROM` (`[PacoCabrera].[dbo].[Tabla]`). Esto es correcto para entornos con múltiples catálogos.

**Consultas 1, 7, 8 (sin prefijo):** Resuelven contra el catálogo configurado en la conexión activa.

---

## 3. SEGURIDAD Y PARAMETRIZACIÓN

### Parámetros SQL

| Aspecto | Estado | Detalle |
|---------|--------|---------|
| Delimitador de parámetros | ✅ CORREGIDO | Antes: `[@Cuenta]` (inválido en SQL Server). Después: `@Cuenta` (válido) |
| Paso de parámetros | ✅ SEGURO | `ConsultaEjecutor.AgregarParametros()` agrega `SqlParameter` a `SqlCommand.Parameters` — nunca sustitución de texto |
| `@Skip` / `@Take` | ✅ SEGURO | Pasados como parámetros `SqlCommand`, eliminado el frágil `.Replace("@Skip", …)` |
| `LIKE` con comodín | ✅ CONTROLADO | `@Producto LIKE '%' + @Producto + '%'` — el valor del usuario va en el parámetro, el `%` es parte del SQL estático |
| Filtro de fecha | ✅ CONTROLADO | `DATEADD(day, 1, @FechaFin)` para incluir el último día (límite superior exclusivo) |
| Whitelist ORDER BY | ✅ IMPLEMENTADO | `ColumnasOrden` define las columnas permitidas para ordenación |

### Datos de conexión

| Aspecto | Estado |
|---------|--------|
| Cadena de conexión | ⚠️ NO VERSIONADA — se lee de `DATAEXTRACTOR_TEST_CS` (variable de entorno) |
| Contraseñas | `PasswordActiva` se mantiene en memoria solo durante la sesión (AppState), nunca se serializa ni se versiona |
| Connection profiles | Cargados desde `ConnectionProfileStore.Load()` — archivo de perfiles no versionado |
| Modo Demo | Aislado por construcción: `AppState.CargarPerfiles()` devuelve lista vacía en modo Demo; `Repo` y `ConsultaEjecutor` devuelven `null` |

### Superficie de ataque

- ✅ La interfaz **no permite ejecutar SQL arbitrario** del usuario
- ✅ Los objetos SQL (tablas, columnas) provienen de definiciones controladas por la aplicación, no de texto libre
- ✅ Los valores de filtro siempre van como parámetros (`SqlParameter`)
- ⚠️ **Limitación:** No se ha podido realizar prueba de penetración ni validación contra SQL Server real

---

## 4. PAGINACIÓN Y EXPORTACIÓN

### Paginación

| Aspecto | Estado | Detalle |
|---------|--------|---------|
| Motor de paginación | ✅ SQL Server OFFSET/FETCH | `OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY` |
| Tamaño de página | ✅ Configurable | 100, 200, 500, 1000 (defecto 200 por consulta) |
| Orden determinista | ✅ `ColumnasOrden` whitelist | Desempate con columna completa para evitar duplicados entre páginas |
| Cálculo de total de páginas | ✅ `TotalPaginas` | `Ceiling(TotalFilas / PorPagina)` |
| Conservación de filtros | ✅ | Los filtros se mantienen al cambiar de página |
| Sin duplicados ni omisiones | ✅ | Orden basado en claves primarias o columnas estables |

**Nota:** La prueba de paginación real contra SQL Server (T7 en `tests/DataExtractor.Tests/Program.cs`) no se ha ejecutado por falta de `DATAEXTRACTOR_TEST_CS`.

### Exportación

| Aspecto | Estado | Detalle |
|---------|--------|---------|
| Formato | ✅ CSV | UTF-8 con BOM para compatibilidad con Excel |
| Alcance | ✅ Todas las filas filtradas | No solo la página actual; exporta todo el resultado filtrado |
| Memoria | ✅ Lectura en flujo (streaming) | `LeerEnFlujoAsync` lee secuencialmente sin cargar todos los registros |
| Progreso | ✅ Indicador de progreso | Notificación cada 5000 filas |
| Cancelación | ✅ `CancellationToken` | Soportada tanto en consulta como en exportación |
| Escape de caracteres | ✅ | `;`, `"`, saltos de línea se escapan correctamente con comillas dobles |
| Encabezados | ✅ | Nombres de columnas en la primera fila |

**Nota:** La prueba de exportación real (T11 en `tests/DataExtractor.Tests/Program.cs`) no se ha ejecutado por falta de SQL Server.

---

## 5. SELECTOR DE CONCEPTOS

### Defecto corregido (MISIÓN 005)

| Aspecto | Estado | Detalle |
|---------|--------|---------|
| Síntoma | Crash al pulsar «Seleccionar conceptos…» | `FindResource("Check")` lanzaba `ResourceReferenceKeyNotFoundException` |
| Causa raíz | `FindResource` falla cuando el recurso "Check" no está resuelto en el árbol visual al construir `ConceptosDialog` | El manejador `DispatcherUnhandledException` dejaba `Handled=false`, terminando el proceso |
| Corrección | ✅ `TryFindResource("Check")` | Resolución tolerante a fallos; estilo fallback `new Style(typeof(CheckBox))` |
| Almacenamiento | ✅ Campo estático `EstiloCheck` | Resuelto una sola vez |
| Pruebas estructurales | ✅ S1 | `ConceptosDialog` usa `TryFindResource`; tiene estilo fallback; no cierra al abrir/cerrar/cancelar |

### Estado actual

El selector de conceptos funciona correctamente. No hay reportes de regresiones. **NO VALIDADO** contra un escenario de producción real con datos de conceptos.

---

## 6. AUDITORÍA WCAG (WEB CONTENT ACCESSIBILITY GUIDELINES 2.2)

### Herramienta de medición

`SelftestContraste.Ejecutar()` — recorre el árbol visual real de todas las vistas del producto en temas Dark y Light, mide el contraste real (luminancia relativa) de cada par foreground/background.

### Resultado

```
SELFTEST-CONTRASTE: PASS (medidos=538, fallas=0, no-medidos=0, errores=0)
```

### Seis fallas corregidas (antes → después)

| # | Elemento | Tema | Antes (fg/bg) | Después | Ratio |
|---|----------|------|---------------|---------|-------|
| 1 | ConexionesView TextBlock(styled) | Dark | #000000 sobre #1C1C1C | Herencia Fluent nativa | ≥4.5:1 |
| 2 | Tarjeta seleccionada Consultas | Dark | #FFFFFF sobre #29B3CC | AccentFillColorDefaultBrush + TextOnAccentFillColorPrimaryBrush | ≥4.5:1 |
| 3 | Descripción de tarjeta | Dark | #B3F3FF sobre #29B3CC | TextFillColorPrimaryBrush sobre ControlFillColorDefaultBrush | ≥4.5:1 |
| 4 | Texto SQL de tarjeta | Dark | #FFFFFF sobre #29B3CC | TextFillColorSecondaryBrush sobre ControlFillColorDefaultBrush | ≥4.5:1 |
| 5 | ConexionesView TextBlock(styled) | Light | #FFFFFF sobre #F4F4F4 | Herencia Fluent nativa | ≥4.5:1 |
| 6 | Descripción de tarjeta | Light | #006173 sobre #29B3CC | TextFillColorPrimaryBrush sobre ControlFillColorDefaultBrush | ≥4.5:1 |

### Criterios verificados

- ✅ Texto normal: mínimo 4.5:1
- ✅ Texto grande (≥18px o ≥14px bold): mínimo 3:1
- ✅ Estados: normal, seleccionado, deshabilitado, hover
- ✅ Temas: Dark y Light
- ✅ Superficies reales de la aplicación cargada

### Diferencia entre 552 y 538 mediciones

El selftest de contraste reporta **538 mediciones** en el estado actual (tras las correcciones WCAG). La cifra de **552** corresponde al conteo previo a las correcciones de MISIÓN 005. La diferencia de 14 mediciones se explica por:

1. **Seis pares de contraste corregidos** (6 elementos que antes fallaban y ahora miden distinto al corregirse sus colores).
2. **Cambios en la composición visual** del rediseño del módulo Consultas (biblioteca de tarjetas vs. lista vertical permanente), que eliminó algunos TextBlocks de la interfaz anterior y agregó otros en las nuevas vistas.
3. **Inclusión de nuevas vistas** (`BibliotecaConsultasView`, `EspacioConsultaView`) en el alcance de medición (`SelftestContraste.cs` líneas 71-72), lo que agregó mediciones nuevas.

**Estado:** La diferencia 552 → 538 está **parcialmente explicada** por los cambios de interfaz de MISIÓN 005. No se tiene un registro detallado del desglose exacto (cuántas mediciones se agregaron vs. cuántas se eliminaron por cada cambio de vista). Se marca como **NO VALIDADA** la reconciliación exacta de las 14 mediciones de diferencia.

---

## 7. PRUEBAS ESTRUCTURALES

### Suite: `tests/DataExtractor.Tests/Program.cs` (sin SQL Server)

Ejecutar: `dotnet run --project tests/DataExtractor.Tests -c Release`

| Prueba | Descripción | Resultado |
|--------|-------------|-----------|
| S1 | ConceptosDialog usa TryFindResource (no FindResource) | PASS (estática) |
| S1 | ConceptosDialog tiene estilo fallback | PASS (estática) |
| S2 | Sin parámetros `[@param]` en ConsultaDefinicion | PASS (estática) |
| S2 | Parámetros @Cuenta válidos | PASS (estática) |
| S2 | Parámetros @FechaIni/@FechaFin válidos | PASS (estática) |
| S3 | ConsultaEjecutor usa Parametros para @Skip/@Take | PASS (estática) |
| S3 | ConsultaEjecutor sin `.Replace` de @Skip/@Take | PASS (estática) |
| S4 | 8 consultas registradas en ConsultaRegistro | PASS (estática) |
| S5 | EspacioConsultaView mapea `_desde` → `Ini` | PASS (estática) |
| S5 | EspacioConsultaView mapea `_hasta` → `Fin` | PASS (estática) |

**Resultado estructural: 10 OK · 0 FALLOS**

### Suite: `tests/DataExtractor.Platform.Tests/Program.cs` (pruebas de platforma, sin SQL Server)

Pruebas unitarias [U1]-[U8] con fixtures sintéticos. Requieren `DATAEXTRACTOR_TEST_WORKBOOK` para [W] y `DATAEXTRACTOR_TEST_CS` para [I]. Ambas variables no están configuradas en este entorno, por tanto [W] y [I] se marcan como **SKIP** (no se declaran superadas).

### Pruebas de integración (requieren SQL Server)

| Prueba | Descripción | Estado |
|--------|-------------|--------|
| T1 | Conexión e información del motor | NO EJECUTADA (sin DATAEXTRACTOR_TEST_CS) |
| T2 | Esquema (19 tablas) | NO EJECUTADA |
| T3 | Rango histórico de fechas | NO EJECUTADA |
| T4 | Catálogos dinámicos | NO EJECUTADA |
| T5 | Consulta completa (MODO A) | NO EJECUTADA |
| T6 | Último día incluido | NO EJECUTADA |
| T7 | Paginación OFFSET/FETCH | NO EJECUTADA |
| T8 | Filtros (recurso, almacén, conceptos, estado, combinados) | NO EJECUTADA |
| T9 | Regla de signos | NO EJECUTADA |
| T10 | MODO B (vista original + comparación) | NO EJECUTADA |
| T11 | Exportaciones en flujo (CSV, XLSX) | NO EJECUTADA |
| T12 | Cancelación de consulta | NO EJECUTADA |
| T13 | Seguridad: base no se modifica | NO EJECUTADA |

---

## 8. LIMITACIONES DE VALIDACIÓN SQL

| Limitación | Descripción | Impacto |
|------------|-------------|---------|
| Sin SQL Server autorizado | No existe `DATAEXTRACTOR_TEST_CS` ni base de datos `PacoCabrera_ANALISIS` accesible | Las 8 consultas SQL están marcadas como **NO VALIDADA**; no se puede confirmar que los objetos `dbo.AsaldoCtacentro`, `PacoCabrera.dbo.*`, etc. existan en el entorno objetivo |
| Sin oráculo local | `oracle.local.json` no existe (copia de `oracle.example.json`) | Las comprobaciones exactas de T5, T6, T10, T11 no pueden ejecutarse contra valores de referencia conocidos |
| Sin pruebas de penetración | No se ha realizado prueba de inyección SQL ni validación de seguridad contra base real | La seguridad parametrizada se valida estáticamente (revisión de código), no dinámicamente |
| Sin pruebas de rendimiento | No se han medido tiempos de consulta, paginación ni exportación con volúmenes reales | No se puede afirmar comportamiento bajo carga |
| Sin pruebas visuales auténticas | Las capturas PNG en `artifacts/evidencias/` se tomaron de la aplicación en ejecución, pero algunas evidencias requeridas del INFORME MISIÓN 005 (§12) pueden faltar | Evidencias visuales parcialmente cubiertas |

---

## 9. ARQUITECTURA ACTUAL

```
DataExtractor.App (WPF, .NET 10, Fluent nativo)
│   ├── MainWindow.xaml — Shell con navegación lateral (ListBox + Fluent)
│   ├── Views/
│   │   ├── BibliotecaConsultasView — Biblioteca de tarjetas de consultas (8 tarjetas)
│   │   ├── EspacioConsultaView — Espacio de trabajo: filtros, DataGrid, paginación, exportación CSV
│   │   ├── ConsultasView — Orquesta biblioteca + espacio de trabajo
│   │   ├── ConceptosDialog — Selector de conceptos (TryFindResource, sin crash)
│   │   ├── InicioView, ConexionesView, PlanRealView, ValesView, DiagnosticoView, ConfigView, SplashWindow
│   ├── Converters/
│   │   └── IconoKeyConverter — Clave de icono (string) → Geometry XAML
│   ├── Assets/
│   │   └── Icons.xaml — 8 iconos de origen de datos (Icon.Origen.*)
│   ├── Services/
│   │   └── SelftestContraste — Medición WCAG sobre árbol visual real
│   ├── Themes/ — Dark, Light, System (Fluent nativo)
│   └── App.xaml — Registro de recursos (IconoKeyConverter, temas)

DataExtractor.Core
│   ├── Data/
│   │   ├── ConsultaDefinicion — Definición de consulta SQL (Id, Nombre, IconoKey, ObjetoSql, SqlSelect, SqlCount, ColumnasOrden, PaginaPorDefecto, …)
│   │   └── ConsultaEjecutor — IConsultaEjecutor + ConsultaEjecutor (SqlCommand parametrizado, LeerEnFlujoAsync)
│   ├── Models/ — Modelos de datos (ConnectionProfile, EngineInfo, …)
│   └── Services/ — Servicios de capa base

DataExtractor.Platform.Runtime
│   └── AppState — Estado global (ModoApp Real/Demo, PerfilActivo, PasswordActiva, ConsultaEjecutor solo en Real)

DataExtractor.Platform.Application
│   └── Contratos IRealDataSource, IPlanDataSource, IClassifierProvider

DataExtractor.Platform.Infrastructure
│   └── SqlRealDataSource — Acceso a datos SQL Server (dbo.AsaldoCtacentro, …)

DataExtractor.Modules.Demo
│   └── DemoValesProvider — Dataset sintético determinista (semilla 42)

DataExtractor.Modules.PlanReal
│   └── Lógica de plan vs real (DESVIACIÓN: modulo independiente de las 8 consultas SQL)

tests/DataExtractor.Tests — Pruebas estructurales S1–S5 + integración T1–T13 (requiere SQL Server)
tests/DataExtractor.Platform.Tests — Pruebas de plataforma [U1]-[U8] + [W] libro real + [I] integración laboratorio
```

### Diferenciación Demo / Real

| Aspecto | Modo Demo | Modo Real |
|---------|-----------|-----------|
| Datos | Dataset sintético (semilla 42) | SQL Server real |
| `AppState.Repo` | `DemoValesProvider` | `ValesRepository` con cadena de conexión |
| `AppState.ConsultaEjecutor` | `null` | `ConsultaEjecutor` con cadena de conexión |
| Perfiles de conexión | No se cargan (lista vacía) | Cargados desde `ConnectionProfileStore.Load()` |
| Contraseña | No aplica | `PasswordActiva` en memoria durante la sesión |
| Consultas SQL | No disponibles (sin ejecutor) | Disponibles a través de `ConsultaEjecutor` |

---

## 10. RECOMENDACIONES PARA EVOLUCIONAR HACIA BI

1. **Validar las 8 consultas SQL contra SQL Server real.** Configurar `DATAEXTRACTOR_TEST_CS` y ejecutar las pruebas de integración T1–T13. Marcar cada consulta como CONECTADA REAL tras validación exitosa.

2. **Agregar metadatos empresariales.** Las descripciones actuales son técnicas (basadas en columnas). Para BI, agregar significado de negocio (ej. "Saldo contable por centro de costo — permite análisis de ejecución presupuestal").

3. **Capa semántica / modelo de datos.** Introducir relaciones entre las 8 fuentes (ej. unir `Aventas` con `Acompras` por `Producto` o `Almacen`) para construir cubos de análisis.

4. **AGREGACIONES precalculadas.** Para dashboards BI con grandes volúmenes, agregar vistas materializadas o tablas de resumen (totales por mes, por centro, por producto).

5. **Exportación a formatos BI.** Además de CSV, agregar exportación a Power BI (.pbit), Excel con tablas dinámicas, o conexión directa ODBC/OData.

6. **Autenticación y autorización.** Implementar roles de usuario, control de acceso por consulta, auditoría de quién consultó qué y cuándo.

7. **Programación de consultas.** Permitir ejecución programada de consultas con envío de resultados por correo o archivo compartido.

8. **Historial y lineage.** Rastrear el origen de cada dato consultado para auditoría BI (qué consulta, qué filtros, qué usuario, qué timestamp).

9. **Validación de calidad de datos.** Reglas de validación (rangos esperados, nulos, duplicados) al importar datos para dashboards.

---

## 11. VEREDICTO FINAL

**CATEGORÍA 3 — INTERFAZ FUNCIONAL, CON FUENTES SQL PENDIENTES DE VALIDAR REAL**

### Justificación

La implementación de MISIÓN 005 está completa:
- ✅ WPF nativo con .NET 10 y Fluent nativo
- ✅ Interfaz Fluent con temas Dark/Light/System
- ✅ Biblioteca de tarjetas con las 8 fuentes SQL
- ✅ Espacio de trabajo de consultas con filtros, paginación y exportación
- ✅ Selector de conceptos corregido (sin crash)
- ✅ Contraste WCAG 2.2 corregido (6 fallas resueltas, PASS con 538 mediciones)
- ✅ Pruebas estructurales S1–S5: 10 OK, 0 fallos
- ✅ Código compila correctamente

Sin embargo, para alcanzar Categoría 4 se requiere:
- ❌ Validación de las 8 consultas SQL contra SQL Server real (no hay `DATAEXTRACTOR_TEST_CS` ni base de datos accesible)
- ❌ Ejecución de pruebas de integración T1–T13
- ❌ Evidencias visuales completas (algunas capturas requeridas pendientes)

**No se afirma que las ocho consultas estén validadas contra una base real.** Todas están marcadas como **NO VALIDADA**.

### Limitaciones pendientes de validación SQL real

Todas las limitaciones listadas en la sección 8 de este informe aplican. Ninguna comprobación dinámica contra SQL Server se ha realizado en este entorno.

---

## 12. ARCHIVOS RELACIONADOS

| Archivo | Descripción |
|---------|-------------|
| `artifacts/INFORME_MISION_005.md` | Informe de implementación MISIÓN 005 |
| `artifacts/INFORME_VALIDACION_WPF_WINDOWS_004.md` | Informe de validación WPF/Windows (MISIÓN 004) |
| `artifacts/pruebas_005.txt` | Resultados de pruebas MISIÓN 005 |
| `artifacts/selftest_resources.json` | Recursos del selftest |
| `artifacts/evidencias/*.png` | 24 capturas de evidencia visual |
| `src/DataExtractor.Core/Data/ConsultaDefinicion.cs` | Las 8 definiciones SQL |
| `src/DataExtractor.Core/Data/ConsultaEjecutor.cs` | Ejecutor de consultas SQL parametrizadas |
| `tests/DataExtractor.Tests/Program.cs` | Pruebas estructurales S1–S5 + integración T1–T13 |

---
*Informe generado como parte de MISIÓN 007 — Publicar DataExtractor en GitHub para continuación con Z.ai.*
*No se han inventado verificaciones que no se hayan realizado. Las comprobaciones no completadas están marcadas como NO VALIDADA.*