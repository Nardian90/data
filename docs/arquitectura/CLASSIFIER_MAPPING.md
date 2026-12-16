# CLASSIFIER_MAPPING — Clasificadores, mapeo Columna1-18 y modelo temporal

> Corrige el expediente anterior (PLATFORM-001) con evidencia de la base de pruebas real y de las hojas físicamente contenidas en `02-GE.xlsm`.

## 1. Estado real de los clasificadores (corrección §5.1 de la misión)

El expediente anterior trató parcialmente estos catálogos como dependencias externas. **Verificación actual (celdas leídas del propio xlsm)**: los tres clasificadores tienen sus **datos completos almacenados físicamente en el libro**, como hojas `veryHidden`:

| Clasificador | Hoja (estado) | Dimensión | Contenido verificado | ¿Datos físicamente en el libro? |
|---|---|---|---|---|
| `CATCAreas` | `CATCAreas` (veryHidden) | A1:H87 | 86 filas: `Areas` (30 áreas con plan, p. ej. `01-Estructura…`), `Cod Subelemento`, `Desc Subelemento`, `Subgrupos` (doble col: subgrupo + partida asociada), `Partida` | **SÍ** — pares área/subelemento/subgrupo/partida legibles |
| `ClasifCC` | `ClasifCC` (veryHidden) | A1:H57 | 56 filas: `Cod CC`, `Desc CC`, `Areas`, `Estado` (Directa/Indirecta), `Absoción`, `Cuenta-Subcuenta`, `Cuenta`, `Cuenta 2` | **SÍ** — mapeo Cod CC → Área legible (usado para vincular Real con BDPlan) |
| `ClasfSubelementos` | `ClasfSubelementos` (veryHidden) | A1:C159 | 158 filas: `Cod` (5 dígitos, p. ej. 11101), `Desc`, `ClasifOP` (Gasto) | **SÍ** — catálogo completo de subelementos |

Otros catálogos del modelo: `BDPlan` (A1:N2665, veryHidden, valores Plan), `Calendar` (**tabla del modelo Power Pivot**, no hoja), `CATCC_2`/`CatSubgrupos`/`CatSubgrupos_2`/`Subelemento` (tablas del modelo alimentadas por conexiones `WorksheetConnection` a libros hermanos — su **origen** es externo pero sus valores cacheados están en el modelo).

**Conclusión para DataExtractor**: el flujo funcional "Desviaciones Plan vs Real" es reproducible **sin depender de los Excel hermanos**: áreas (CATCAreas/BDPlan), centro de costo→área (ClasifCC), subelemento→subgrupo/partida (ClasfSubelementos + CATCAreas) y el plan (BDPlan) están dentro del libro. El objetivo del propietario —concentrar las herramientas en una sola aplicación— es técnicamente alcanzable con estos datos como carga inicial del catálogo de la plataforma.

Distinguimos (según exige la misión): (1) datos realmente presentes en el libro → los 3 clasificadores + BDPlan; (2) datos como caché de conexión → las tablas del modelo (CATCC_2, CatSubgrupos, CatSubgrupos_2, Subelemento, Calendar, y las 8 `Tabla_srvst_*`); (3) solo vínculo externo → los libros hermanos (`02-Areas.xlsm`, `02-Costo.xlsm`, `Costo.xlsx`) como **origen original**, sin necesidad para el flujo; (4) no disponible → el código M de las conexiones (parte `DataMashup` ausente).

## 2. Mapeo Columna1…Columna18 → campos de negocio (verificado fila a fila)

La tabla de aterrizaje `Tabla_srvst_PacoCabrera_AsaldoCtacentro` (hoja `BDCont`, 18 columnas genéricas) se corresponde con la vista `dbo.AsaldoCtacentro` (15 columnas) + 3 columnas derivadas por fórmulas de la propia tabla:

| Columna Excel | Campo SQL / fórmula | Evidencia |
|---|---|---|
| `Columna1` | `Cuenta` | `7000020` coincide con `AsaldoCtacentro.Cuenta` |
| `Columna2` | `Expr1` (descripción de la cuenta/naturaleza) | `PRODUCCION PRINCIPAL EN P…` = `Expr1` |
| `Columna3` | `naturaleza` (1/-1 — signo de presentación) | distribución verificada: 24.212×`1`, 1.692×`-1` |
| `Columna4` | `C Costo` | `01100` = fila SQL exacta |
| `Columna5` | `Desc C Costo` | `TALLER DE CORTE` |
| `Columna6` | `OP` (clave de orden/producto) | `00552211` |
| `Columna7` | `descripcion` (OP/producto) | `03922 CERCHAS Y PORTICOS` |
| `Columna8` | `Partida` | `90` |
| `Columna9` | `Cod Subelemento` | `90200` |
| `Columna10` | `Desc Subelemento` | `TRASPASOS DE GASTOS ASOCIADOS CUP` |
| `Columna11` | `Moneda` | `CUP` |
| `Columna12` | `Importe` | `96.58` — coincidencia exacta con la fila SQL |
| `Columna13` | `Mes` (texto) | `Mayo` |
| `Columna14` | `Año` | `2022` |
| `Columna15` | `Mes.` (numérico) | `5` |
| `Columna16` | **`=EOMONTH(Mes.&"/"&Mes.&"/"&Año, 0)`** (serial fecha fin de mes) | fórmula leída del XML de la hoja |
| `Columna17` | **`=MID(Cuenta,4,4)`** (sufijo de cuenta) | fórmula leída |
| `Columna18` | **`=LEFT(Cuenta,3)`** (prefijo de cuenta) | fórmula leída |

Validación empírica: la primera fila con datos de `BDCont` (Cuenta 7000020, CC 01100, Mayo 2022, Importe 96,58) reproduce **exactamente** una fila de `dbo.AsaldoCtacentro` en `PacoCabrera_TEST`, con los 18/18 campos alineados (caso dorado GD-4). La caché del Excel (25.904 filas con datos, fechas 2019-06 → 2026-02) es un subconjunto del total SQL (87.142 filas hasta 2026-11), consistente con el último refresco del libro (feb 2026).

**Precisión de DOC-CONSISTENCY-003 sobre la validación masiva** (superseded por la reconciliación CONTINUATION-004 — ver §2.1) (`validar_mapeo.py` → `mapeo_validacion.json`, agregando por la clave Cuenta/C Costo/Partida/CodSub/Moneda/Mes/Año): 18.536 claves únicas del Excel frente a 57.298 de SQL; **13.530 emparejadas**, de las cuales **1.847 presentan importe agregado distinto** (>0,005), **5.006 claves solo en el Excel** (coherente con 2026 parcial y diferencias de refresco) y 43.768 solo en SQL (períodos fuera de la caché). Por tanto: el mapeo campo-a-campo (Columna1-18) quedó **verificado**, pero la afirmación anterior «las claves compartidas cuadran al céntimo» es **incorrecta como generalización** — cuadran exactamente en los casos dorados (bloque mensual GD-1: 6/6; bloque de subelementos del render GD-2: 19/19 — precisado por CONTINUATION-005; población SQL del bloque: 20 grupos) y en GD-4; las 1.847 diferencias de la validación masiva están explicadas cuantitativamente en §2.1. No es un fallo del mapeo. Cualquier uso analítico del histórico completo deberá hacer su propia reconciliación por clave.

### 2.1 Reconciliación de las 1.847 diferencias (CONTINUATION-004, precisada por CONTINUATION-005)

La validación se **reprodujo exactamente** (6/6 contadores) y las 1.847 diferencias quedaron **explicadas cuantitativamente** (scripts reproducibles de ambas misiones):

| Categoría | Claves | % | Verificación |
|---|---:|---:|---|
| **Subconjunto exacto** | 1.414 | 76,6 % | En el 100 % de ellas la diferencia agregada coincide **céntimo a céntimo** con las filas SQL que la hoja no trae; la porción compartida cuadra exactamente. |
| **Importes sin correspondencia en el SQL actual** | 433 | 23,4 % | Comparten filas exactas con SQL, pero contienen importes solo-Excel ausentes de las 87.142 filas de la vista actual (583 importes únicos verificados por búsqueda exacta); sus grupos no aparecen en otro mes/año. **Causa operativa NO DETERMINADA**: las tablas de traza del respaldo están vacías (gen_traza_History=0, gen_acc_system_History=0), por lo que no puede atribuirse a ediciones/reclasificaciones concretas con la evidencia disponible. |

**Naturaleza de la hoja `BDCont` (precisada por CONTINUATION-005)**: no es una «muestra del 31 %» — es la **cola de un aterrizaje antiguo**: el ListObject `Tabla_srvst_PacoCabrera_AsaldoCtacentro` abarca A1:R83635 (83.634 filas de datos nominales, 18 columnas A–R), de las que 57.730 filas quedaron vaciadas y sobreviven **25.904 filas contiguas al final** (r57731–r83634; nombre definido `srvst_PacoCabrera_AsaldoCtacentro = BDCont!$A$1:$O$83634`, 15 columnas). La vista y la hoja son 100 % CUP. La **fecha exacta de esa instantánea no es demostrable** con la evidencia disponible (el «feb-2026» anterior era una inferencia del contenido 2026); lo demostrable: el último registro del aterrizaje es de 2026 Ene-Feb y el refresco de los pivotes fue el 13/03/2026.

**Procedencia de los pivotes (CONTINUATION-005)**: los 37 pivotes del libro leen el **modelo de datos interno** (`ThisWorkbookDataModel`), no SQL en tiempo real ni la hoja BDCont; el modelo contiene una tabla de hechos propia importada. El bloque del MVP (Partida 80, 2025, Mes 1-6) tiene **0 claves con diferencia** y GD-1 es exacto (6/6). El dictamen de confiabilidad de la fuente Real está en `PLAN_REAL_RECONSTRUCTION.md` §7.

## 3. Modelo temporal (Calendar)

`Calendar` es una **tabla del modelo Power Pivot** (no existe como hoja). Columnas verificadas en el modelo: `Date`, `Year`, `Month`, `Month Number`, `MMM-YY`, `Day Of Week`, `Day Of Week Number`, con una **jerarquía `Date Hierarchy`** (estructura padre-hijo, ~3.026 nodos ≈ días entre 2019 y 2026). Medida: `Suma de Year = SUM(Calendar[Year])` (implícita). Slicers del libro que la usan: `SegmentaciónDeDatos_Year*`, `Month_Number*`, `Date` (8+10 variantes).

Correspondencia con el ERP: `AsaldoCtacentro.Año` = `gen_ejercicio.nombre` (nvarchar, '2019'…'2030'), `Mes` = `gen_periodo.nombre` (español, con **periodo 13 = "Cierre de Ejercicio"**), `Mes.` = `MONTH(fecha)`. En el modelo, BDPlan enlaza por `Fecha` (serial Excel, col 14 de BDPlan) y `Calendar` la expande a Año/Mes. **Meses vacíos**: la vista SQL no produce filas para meses sin movimientos; el Excel los materializa vía Calendar (LEFT JOIN del modelo). DataExtractor deberá generar la dimensión temporal completa (1..12 + 13 Cierre por ejercicio) y unir con LEFT JOIN para reproducir el comportamiento.

## 4. Encadenamiento completo del flujo Desviaciones

```mermaid
flowchart LR
    subgraph SQL["SQL Server (PacoCabrera)"]
        V[dbo.AsaldoCtacentro<br/>Real contable]
    end
    subgraph XL["02-GE.xlsm"]
        B[BDCont<br/>caché 18 cols]
        M[Modelo Power Pivot<br/>Suma de Importe 2 / SaldoInvert / StdDev]
        P[BDPlan<br/>Plan + Key]
        C[Calendar]
        A1[CATCAreas]
        A2[ClasifCC CC→Área]
        A3[ClasfSubelementos]
        D[Hoja Desviaciones<br/>pivots + StdDev]
    end
    V -->|"OLE DB srvst"| B --> M
    A1 & A2 & A3 --> M
    P -->|"Key = Areas+Partida+Subgrupo"| M
    C --> M
    M --> D
```

## 5. Corrección formal al expediente PLATFORM-001

- WORKBOOK_INVENTORY/QUERY_CATALOG deben leerse con esta corrección: `CATCAreas`, `ClasifCC` y `ClasfSubelementos` **no** son dependencias ausentes; están almacenadas en el libro con sus valores (veryHidden). Su origen original es otro libro, pero la disponibilidad real para el flujo es total.
- El "Mapeo Columna_n → campo: pendiente de reconstrucción" del QUERY_CATALOG anterior queda **resuelto** (tabla §2).
- `Expr1` ya no es "columna calculada opaca": es `AsaldoCtacentro3.descripcion` (descripción de la cuenta contable por naturaleza).
