# QUERY_CATALOG — Catálogo de consultas y dependencias del libro 02-GE

> Fuente: `xl/connections.xml`, `xl/queryTables/*.xml`, `xl/tables/*.xml` y caches de pivote. Las definiciones SQL de los objetos `dbo.A*` **viven en SQL Server, no en el libro**: el libro solo los invoca por nombre. No se inventa su SQL.

## 1. Consultas principales (objetos del servidor invocados por OLE DB)

Todas comparten el mismo patrón de conexión: `Provider=SQLOLEDB.1`, servidor `192.168.26.200` (sin instancia/puerto explícitos — ver `CONNECTION_ANALYSIS.md` §1), catálogo inicial `PacoCabrera`, autenticación SQL (credenciales embebidas — ver `CONNECTION_ANALYSIS.md`). El `commandText` OLE DB referencia el objeto en formato `"PacoCabrera"."dbo"."<Objeto>"`. Desde el libro no es distinguible el tipo de objeto, pero la misión DB-REVERSE-002 **lo verificó contra la base de pruebas real**: los ocho son **vistas (VIEW)**, con definiciones recuperadas y columnas verificadas (`SQL_OBJECT_CATALOG.md`); ninguna tiene parámetros.

| # | Conexión | Objeto servidor | Hoja de aterrizaje | Tabla | Filas × Col |
|---|---|---|---|---|---|
| Q1 | `srvst PacoCabrera AsaldoCtacentro` | `dbo.AsaldoCtacentro` | `BDCont` | `Tabla_srvst_PacoCabrera_AsaldoCtacentro` | 83.634 × 18 |
| Q2 | `srvst PacoCabrera AInvGastoCCosto` | `dbo.AInvGastoCCosto` | `BDVales` | `Tabla_srvst_PacoCabrera_AInvGastoCCosto` | 101.760 × 27 |
| Q3 | `srvst PacoCabrera AnonTodoAD` | `dbo.AnonTodoADconCuenta` | `BDNom` | `Tabla_srvst_PacoCabrera_AnonTodoAD` | 227.838 × 20 |
| Q4 | `srvst PacoCabrera Aventas` | `dbo.Aventas` | `BDFact` | `Tabla_srvst_PacoCabrera_Aventas` | 21.202 × 27 |
| Q5 | `srvst PacoCabrera AactaConcProducc1` | `dbo.AactaConcProducc` | `BDActa` | `Tabla_srvst_PacoCabrera_AactaConcProducc12` | 19.327 × 25 |
| Q6 | `srvst PacoCabrera Afzas80000` | `dbo.Afzas80000` | `BDFinan` | `Tabla_srvst_PacoCabrera_Afzas80000` | 10.546 × 23 |
| Q7 | `srvst PacoCabrera Acompras` | `dbo.Acompras` | `BDEntrada` | `Tabla_srvst_PacoCabrera_Acompras` | 8.045 × 24 |
| Q8 | `srvst PacoCabrera ADisponta` | `dbo.ADisponta` | `BDExist` | `Tabla_srvst_PacoCabrera_ADisponta` | 7.044 × 14 |

## 2. Esquema de salida por consulta (columnas tal como aterrizan)

**Q1 `AsaldoCtacentro` (objeto de referencia de la misión).** La tabla de aterrizaje usa cabeceras genéricas (`Columna1…Columna18`); el esquema de negocio real quedó en el modelo Power Pivot, cuyos campos son: `Cuenta`, `Cod Subelemento`, `Desc Subelemento`, `Partida`, `C Costo`, `Desc C Costo`, `Mes`, `Mes.`, `Año`, `Expr1`, `Importe 2`, `SaldoInvert` (+ campos auxiliares). `Expr1` ya no es opaca: es la descripción de la cuenta por naturaleza (`AsaldoCtacentro3.descripcion` — `CLASSIFIER_MAPPING.md` §5). Es la fuente de los tableros Plan vs Real: saldo/movimiento **por cuenta contable, centro de costo, subelemento y partida, mensual**. `SaldoInvert` (saldo invertido) indica que el objeto entrega al menos una medida con signo revertido para presentación (naturaleza deudor/acreedor). *(Corregido en 004: la frase «Expr1 es una columna calculada opaca» era un residuo contradictorio de la revisión 003.)* **Mapeo Columna_n → campo: RESUELTO y verificado contra la base real** (misión DB-REVERSE-002, ver `CLASSIFIER_MAPPING.md` §2): Columna1=Cuenta, 2=Expr1, 3=naturaleza, 4=C Costo, 5=Desc C Costo, 6=OP, 7=descripcion, 8=Partida, 9=Cod Subelemento, 10=Desc Subelemento, 11=Moneda, 12=Importe, 13=Mes, 14=Año, 15=Mes., 16==EOMONTH(Mes.&"/"&Mes.&"/"&Año,0), 17==MID(Cuenta,4,4), 18==LEFT(Cuenta,3).

**Q2 `AInvGastoCCosto`.** `Cod CC, Desc CC, COD OP, OP, codigo, Desc Producto, fecha, Mes, Año, Cantidad, Importe CUP, Importe CUC, Importe MT, Almacen, numero, Partida, Subelemento, descripcion, Cuenta CUP, Cuenta CUC, Cta Inv CUP, UM, numctrl, CodCustodio, NomCustodio, Estado, ordenv` — consumo/gasto por centro de costo con dimensión partida/subelemento (equivale funcional al MODO A de DataExtractor; la vista original Versat `AInvGastoCCostoAlmacen` usada en las pruebas T10 del repo es de la misma familia).

**Q3 `AnonTodoADconCuenta` (nómina).** `codigo, nombre, A Cobrar, tiempo, CodTipopago, DescTipoPago, sigla, tiempoacumulado, importeAcumulado, Mes, Año, Nomina, Cod CC, Cuenta, OP, Subelemento, DescCentro, CodArea, DescArea, Fecha` — nómina completa con acumulados ya calculados en el servidor.

**Q4 `Aventas`.** 27 columnas de facturación: producto, cantidades, precios y importes CUP/CUC, costo (`PCosto*`, `ImpteCto*`), transporte (`nombretrans, chapa, licenciatrans, citrans`), contrato, cuentas.

**Q5 `AactaConcProducc`.** Actas de conciliación de producción: almacen, pedido/acta, cantidades y precios costo/venta CUP-CUC, concepto, centro de costo.

**Q6 `Afzas80000`.** Finanzas (cuentas 80000): documento, entidad, trabajador, partida/subelemento, importe y moneda, estados y fechas de emisión/procesamiento/operación.

**Q7 `Acompras`.** Entradas por compras: factura, importes de factura CUP/CUC, producto, tipo/estado de documento, entidad, cuentas contables de compra y obligación.

**Q8 `ADisponta`.** Existencias: almacén, producto, existencia, reservada, disponible, precios e importes CUP/CUC, cuentas.

## 3. Conexiones Power Query (sin M recuperable)

| Conexión | Command | Estado |
|---|---|---|
| `Consulta - Tabla_srvst_PacoCabrera_AsaldoCtacentro` | `SELECT * FROM [Tabla_srvst_PacoCabrera_AsaldoCtacentro]` | Expone la tabla al libro/modelo; su M visible produce solo la dimensión OP — la tabla de hechos del modelo no procede de esta consulta. **La definición M fue recuperada por CONTINUATION-005** (parte DataMashup en `customXml/item41.xml`, codificada): las tres consultas solo construyen dimensiones (`Tabla_srvst…AsaldoCtacentro` → dimensiones OP; `CATCC` → Areas; `CatSubgrupos` → Subgrupos) desde ListObjects del propio libro; ninguna trae la tabla de hechos |
| `Consulta - CATCC` | `SELECT * FROM [CATCC]` | Igual |
| `Consulta - CatSubgrupos` | `SELECT * FROM [CatSubgrupos]` | Igual |

## 4. Catálogos y datos de apoyo

| Fuente | Tabla/hoja | Contenido |
|---|---|---|
| `WorksheetConnection_Costo.xlsx!CATCC` | `CATCC` en `ClasifCC` (57×8) | Centros de costo con **área de agrupación, estado, absorción y cuentas** asociadas |
| `WorksheetConnection_02-Areas.xlsm!CATCC_2` | `CATCC_2` (19×1) | Lista de **áreas** (17 áreas operativas + encabezados) |
| `WorksheetConnection_02-Areas.xlsm!CatSubgrupos` | `CatSubgrupos` (87×3) | Subelemento → subgrupo |
| `WorksheetConnection_02-Areas.xlsm!CatSubgrupos_2` | `CatSubgrupos_2` (21×2) | Subgrupo → partida |
| `WorksheetConnection_Costo.xlsx!Subelemento` | `Subelemento` (159×3) | Subelementos con clasificación OP |
| `WorksheetConnection_02-Costo.xlsm!BDPlan` | `BDPlan` (2.665×14) | **Plan por área/subgrupo/partida/mes con `Real` y clave `Key`** (comparación plan-real) |
| Hoja local `Usuarios` | `Tabla12` (2×3) | Login de la aplicación (⚠ credenciales planas) |

## 5. Relaciones y dependencias

```text
SQL Server (PacoCabrera) ──OLE DB──► BD* (8 landing) ──► Modelo Power Pivot ──► 37 pivotes/16 gráficos
02-Areas.xlsm ─► CATCC_2 (áreas), CatSubgrupos(_2) ─► Modelo (catálogos de dimensiones)
02-Costo.xlsm ─► BDPlan ─► Modelo + pivotes de plan
Costo.xlsx   ─► CATCC, Subelemento, Tabla_srvst_* (variantes antiguas)
Correos (hoja) ─► configuración de destinatarios/adjuntos para el envío por VBA
```

Dependencias clave para la plataforma:

1. `Desviaciones`/`Tablero*` requieren **Q1 (AsaldoCtacentro) + BDPlan + catálogos de área/subgrupo/partida** simultáneamente: la comparación Plan vs Real es la operación central del libro.
2. El modelo une las medidas de `AsaldoCtacentro` (`Suma de Importe 2`, `Suma de SaldoInvert`) con `BDPlan` (`Suma de Plan`) mediante la dimensión **Calendar** (jerarquía Año/Mes/Día + `Month Number`) y las dimensiones `CATCC_2.Areas`, `CatSubgrupos_2.Subgrupos/Partida`.
3. Los 17 informes por área reutilizan los mismos pivotes filtrados por el segmentador `Areas`: **no hay cálculos duplicados por área** (una sola cadena de datos → N informes), patrón que la plataforma debe conservar.

## 6. Rendimiento y refresco

- Ninguna conexión tiene `refreshOnLoad`; el refresco es **manual** (VBA `ActTablaHoja` refresca todas las TD de la hoja activa). El usuario refresca tras la actualización mensual de Versat.
- Volumen en el libro: ~490.000 filas acumuladas; el modelo de datos interno pesa 11,6 MB y **los 37 pivotes leen el modelo** (44 caches `external`→`ThisWorkbookDataModel`, `recordCount=0`), no SQL en tiempo real ni la hoja BDCont; refresco de pivotes demostrado: **13/03/2026 13:01-13:04**. La hoja `BDCont` es la **cola (25.904 filas con datos) de un aterrizaje antiguo de 83.634 filas** — ver `CLASSIFIER_MAPPING.md` §2.1; su instantánea exacta **no es demostrable** con la evidencia disponible; no debe usarse como fuente de datos para la plataforma, cuya fuente de autoridad es la vista SQL. Los tiempos de refresco del libro en Windows siguen **pendientes de medición** (sin Excel ni red en el laboratorio); lo medido en el laboratorio son las consultas equivalentes sobre la base restaurada (62 ms–1,4 s por objeto; ver `DATABASE_REVERSE_ENGINEERING.md` §7), no el refresco del libro. Los tiempos de refresco del libro en Windows siguen **pendientes de medición** (sin Excel ni red en el laboratorio); lo medido en el laboratorio son las consultas equivalentes sobre la base restaurada (62 ms–1,4 s por objeto; ver `DATABASE_REVERSE_ENGINEERING.md` §7), no el refresco del libro.
- Riesgos: campos `Expr1`/`Columna1` opacos; sin `refreshOnLoad`, un usuario puede analizar datos desactualizados sin advertencia; las credenciales embebidas permiten que cualquier copia del libro se conecte al servidor.
