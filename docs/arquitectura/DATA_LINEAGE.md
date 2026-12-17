# DATA_LINEAGE — Trazabilidad desde SQL Server hasta cada resultado del libro

> Reconstrucción verificada a partir de connections.xml, rels de hojas, caches de pivote y VBA. Diagrama en Mermaid (compatible con la futura documentación de la plataforma).

## 1. Diagrama general

```mermaid
flowchart LR
    subgraph SRV["SQL Server 192.168.26.200 · PacoCabrera (Versat)"]
        A1["dbo.AsaldoCtacentro"]
        A2["dbo.AInvGastoCCosto"]
        A3["dbo.AnonTodoADconCuenta"]
        A4["dbo.Aventas"]
        A5["dbo.AactaConcProducc"]
        A6["dbo.Afzas80000"]
        A7["dbo.Acompras"]
        A8["dbo.ADisponta"]
    end

    subgraph HOJAS["02-GE.xlsm · hojas de aterrizaje (veryHidden)"]
        B1["BDCont (83,6k)"]
        B2["BDVales (101,7k)"]
        B3["BDNom (227,8k)"]
        B4["BDFact (21,2k)"]
        B5["BDActa (19,3k)"]
        B6["BDFinan (10,5k)"]
        B7["BDEntrada (8,0k)"]
        B8["BDExist (7,0k)"]
    end

    subgraph HERMANOS["Libros hermanos (enlaces tipo 102)"]
        H1["02-Areas.xlsm → CATCC_2, CatSubgrupos(_2)"]
        H2["02-Costo.xlsm → BDPlan (2,6k)"]
        H3["Costo.xlsx → CATCC, Subelemento, variantes Tabla_srvst_*"]
    end

    subgraph MODELO["Power Pivot (item.data 11,6 MB)"]
        M1["Tabla_srvst_…_AsaldoCtacentro"]
        M2["Tabla_srvst_…_AInvGastoCCosto"]
        M3["Tabla_srvst_…_AnonTodoAD"]
        M4["Resto Tabla_srvst_*"]
        M5["Calendar (jerarquía Año/Mes/Día)"]
        M6["Catálogos: CATCC_2, CatSubgrupos_2"]
        M7["BDPlan"]
    end

    subgraph SALIDA["Presentación y distribución"]
        P1["37 tablas dinámicas · 16 gráficos · 35 segmentadores"]
        T1["Tablero0…VI · Desviaciones · AreaDet* · SerTiemp · DetTransp · TablaDash"]
        E1["Exportación PDF (áreas de impresión)"]
        C1["Correos (matriz) + VBA Outlook → 17 informes por área"]
    end

    A1 -->|OLE DB Q1| B1 --> M1
    A2 -->|Q2| B2 --> M2
    A3 -->|Q3| B3 --> M3
    A4 -->|Q4| B4 --> M4
    A5 -->|Q5| B5 --> M4
    A6 -->|Q6| B6 --> M4
    A7 -->|Q7| B7 --> M4
    A8 -->|Q8| B8 --> M4
    H1 --> M6
    H2 --> M7
    H3 --> M6
    M1 & M5 & M6 & M7 --> P1
    M2 & M3 & M4 --> P1
    P1 --> T1 --> E1 --> C1
```

## 2. Linaje por salida (destino → origen)

| Salida (hoja) | Caches/pivotes | Origen de datos | Medidas/filtros dominantes |
|---|---|---|---|
| `Desviaciones` | pivotes 4-7 (cache 5,7,8,16,17,18) | **AsaldoCtacentro + BDPlan + catálogos** | `Suma de Plan` vs `Suma de Importe 2` por Área/Subgrupo/Partida × Año/Mes |
| `TablaDash` | pivotes 1-3 (caches 1,2,3,4) | AsaldoCtacentro | Importe 2 por C Costo/Subelemento/Partida × Año/Mes.; `StdDev de Importe` |
| `Tablero0`…`TableroVI` | 1-3 pivotes c/u (caches 35,36,41,42,44…) | AsaldoCtacentro / Afzas80000 / AInvGastoCCosto (según tablero) | Filtro global por `Areas` y Calendar |
| `AreaDet`, `AreaDetIII`, `AreaDetIIIVI` | 3-4 pivotes c/u (caches 19-22, 26, 28, 30) | AsaldoCtacentro (incluye `Cuenta`, `SaldoInvert` en variantes VI) | Detalle por área con impresión (`Print_Area` definida) |
| `SerTiemp` | pivotes 31-34 (caches 11, 33) | AnonTodoAD | `Suma de A Cobrar`, `Suma de tiempo`, `Suma de importeAcumulado` |
| `DetTransp` | pivote 26 (cache 12) | Afzas80000 | Finanzas por entidad/documento para el informe de transporte |
| `Apoyo` | pivotes 36-37 (cache 6) | BDPlan | Apoyo de constantes de año para encabezados |
| `Correos` | — (fórmulas) | Rutas de PDF y destinatarios | Ensambla el envío por área |
| `DashBoard` | 0 pivotes + segmentador | Presenta el tablero general | — |

## 3. Claves de emparejamiento (lo que la plataforma debe tipar)

1. **Tiempo:** `Calendar` (Año/Mes/`Month Number`) es la única dimensión temporal compartida; los objetos SQL entregan `Mes` como texto y `Año` como nvarchar. La estructura de `Calendar` quedó documentada por DB-REVERSE-002 (`CLASSIFIER_MAPPING.md` §3: tabla del modelo, ~3.026 días, jerarquía); **pendiente** queda únicamente la receta de generación programática de la dimensión (1..12 + periodo 13 Cierre) y su LEFT JOIN, especificada para el MVP.
2. **Área:** `CATCC_2.Areas` (17 áreas + encabezado) se mapea desde `CATCC.Areas`/`BDNom.CodArea`/`BDPlan.Areas` — el catálogo hermano `02-Areas.xlsm` es autoridad.
3. **Partida/Subelemento/Subgrupo:** cadena `CatSubgrupos (Cod/Desc Subelemento → Subgrupos)` y `CatSubgrupos_2 (Subgrupos → Partida)`; los hechos (`AsaldoCtacentro.Partida`, `AInvGastoCCosto.Partida/Subelemento`, `BDPlan.Partida/Subgrupo`) emparejan por código.
4. **Plan vs Real:** `BDPlan.Key` es la clave de emparejamiento creada aguas arriba (en `02-Costo.xlsm` o su consulta). Su composición **fue demostrada** por DB-REVERSE-002 validando las 2.664 filas almacenadas: `Key = Areas & Partida & Subgrupo` (100 % — `PLAN_REAL_RECONSTRUCTION.md` §2).

## 4. Reglas de transformación identificadas (y dónde ocurren)

| # | Transformación | Lugar | Estado |
|---|---|---|---|
| T1 | Objeto remoto → tabla de aterrizaje (tipo de datos según importador Excel) | queryTable | Verificado |
| T2 | Aterrizaje → tabla del modelo con campos de negocio (renombres `Columna1…18` → `Cuenta`, `Importe 2`, `SaldoInvert`…) | Consulta M perdida / modelo | **Mapeo reconstruido y verificado** (DB-REVERSE-002: `CLASSIFIER_MAPPING.md` §2, GD-4); la consulta M original sigue sin ser recuperable |
| T3 | Generación de `Calendar` + jerarquía | Modelo | Verificado por caches; método pendiente |
| T4 | Agregaciones `Suma de X` | Pivotes (implícitas) | Verificado |
| T5 | Filtros por área/mes vía segmentadores compartidos | Tableros | Verificado (35 caches de segmentador) |
| T6 | PDF por área con `Print_Area` + nombre `NN-Area.pdf` | VBA + `Correos` | Verificado |
| T7 | Envío por Outlook con cuenta en nombre de otro buzón | VBA | Verificado (valores redactados) |

## 5. Qué reutiliza DataExtractor y qué descarta

- **Reutilizar como contratos:** los 8 objetos `dbo.A*` (esquema de columnas documentado en `QUERY_CATALOG.md`), la doble moneda CUP/CUC, la cadena Partida→Subgrupo→Área y el concepto Plan/Real con `BDPlan`.
- **Descartar:** aterrizaje en hojas (la plataforma consume datasets tipados en memoria), caches de pivote como almacenamiento, y el envío por Outlook hardcodeado (se reemplaza por el módulo de exportación/distribución con plantillas configurables).
- **Pendiente de reconstrucción antes de implementar cálculos:** solo la receta de generación de `Calendar` (mes texto → fecha, periodo 13). El mapeo `Columna_n` → campos de `AsaldoCtacentro` (18/18) y la composición de `BDPlan.Key` fueron **resueltos y verificados** en la misión DB-REVERSE-002 (`CLASSIFIER_MAPPING.md` §2, `PLAN_REAL_RECONSTRUCTION.md` §2).
