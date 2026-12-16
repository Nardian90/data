# WORKBOOK_INVENTORY — Inventario del libro Excel principal

> Misión DATAEXTRACTOR-PLATFORM-001 · FASE 0 · Ingiería inversa de `02-GE.xlsm`
> Base de evidencia: inspección XML de las partes OOXML del libro, en modo de solo lectura. No se ejecutaron macros ni se refrescaron conexiones, y el archivo original no fue modificado.

## 1. Identificación del objeto

| Atributo | Valor |
|---|---|
| Archivo entregado | `02-GE.zip` → `02-GE.xlsm` (único archivo dentro del ZIP) |
| Tamaño | 39.648.576 bytes (≈ 37,8 MB) |
| Formato | Microsoft Excel 2007+ habilitado para macros (`.xlsm`) |
| Nombre de referencia pedido | `Tabla_srvst_PacoCabrera_AsaldoCtacentro` |

**Determinación de la naturaleza del nombre de referencia.** `Tabla_srvst_PacoCabrera_AsaldoCtacentro` **no es un archivo**: dentro del libro existe simultáneamente como (a) una **conexión Power Query** denominada `Consulta - Tabla_srvst_PacoCabrera_AsaldoCtacentro` (`xl/connections.xml`, proveedor `Microsoft.Mashup.OleDb.1`, `Location=Tabla_srvst_PacoCabrera_AsaldoCtacentro`), (b) una **tabla estructurada de aterrizaje** en la hoja oculta `BDCont` (`A1:R83635`, 18 columnas), (c) una **tabla del modelo Power Pivot** con campos de negocio (Cuenta, Cod Subelemento, Desc Subelemento, Partida, C Costo, Desc C Costo, Mes, Mes., Año, Expr1, Importe 2, SaldoInvert) y (d) el origen de varios **caches de tablas dinámicas**. El prefijo `srvst` alude al servidor empresarial SRVST y `PacoCabrera` a la base de datos Versat de la empresa (ver `CONNECTION_ANALYSIS.md`).

## 2. Inventario de hojas (31)

Solo `Inicio` es visible; las 30 restantes están en estado `veryHidden` (no recuperables desde la interfaz, solo VBA/OM). El libro opera como una aplicación de "quiosco".

| Hoja | Filas × Col | Rol | Estado |
|---|---|---:|---|
| `Inicio` | 20 × 16 | Menú/launcher (bloqueo + menús como formas) | **visible** |
| `BDCont` | ListObject A1:R83635 (18 col A–R: 15 datos + 3 fórmulas); nombre definido `srvst_PacoCabrera_AsaldoCtacentro = BDCont!$A$1:$O$83634` (15 col). **Cola superviviente: 25.904 filas contiguas r57731–r83634 de un aterrizaje antiguo de 83.634** (50.196 materializadas: 1 cabecera + 24.290 vacías + 25.904 datos) | Aterrizaje `dbo.AsaldoCtacentro` (contabilidad) — **no copia completa** (hoy la vista tiene 87.142 filas, 100 % CUP); instantánea de fecha no demostrable; último registro 2026 Ene-Feb | veryHidden |
| `BDNom` | 227.839 × 20 | Aterrizaje `dbo.AnonTodoADconCuenta` (nómina) | veryHidden |
| `BDVales` | 101.761 × 27 | Aterrizaje `dbo.AInvGastoCCosto` (vales/gastos) | veryHidden |
| `BDFact` | 21.203 × 27 | Aterrizaje `dbo.Aventas` (ventas/facturas) | veryHidden |
| `BDActa` | 19.328 × 25 | Aterrizaje `dbo.AactaConcProducc` (actas producción) | veryHidden |
| `BDFinan` | 10.547 × 23 | Aterrizaje `dbo.Afzas80000` (finanzas/entidades) | veryHidden |
| `BDEntrada` | 8.046 × 24 | Aterrizaje `dbo.Acompras` (compras/entradas) | veryHidden |
| `BDExist` | 7.045 × 14 | Aterrizaje `dbo.ADisponta` (existencias) | veryHidden |
| `BDPlan` | 2.665 × 14 | **Plan contable/real enlazado desde `02-Costo.xlsm`** | veryHidden |
| `ClasifCC` | 57 × 8 | Catálogo centros de costo (`CATCC`) | veryHidden |
| `ClasfSubelementos` | 159 × 3 | Catálogo subelementos | veryHidden |
| `CATCAreas` | 87 × 8 | Catálogo áreas/subgrupos — **datos completos almacenados físicamente en el libro** (origen `02-Areas.xlsm`; disponibles sin el libro hermano; ver `CLASSIFIER_MAPPING.md`) | veryHidden |
| `Usuarios` | 2 × 3 | Credenciales de la aplicación (usuario/contraseña/perfil) ⚠ | veryHidden |
| `Correos` | 91 × 111 | Matriz de configuración de correos y PDF por área | veryHidden |
| `DashBoard` | 30 × 18 | Tablero general (segmentador) | veryHidden |
| `TablaDash` | 66 × 19 | Fuente de pivotes del tablero | veryHidden |
| `Tablero0`…`TableroVI` | 35…287 filas | 7 tableros temáticos con 1-3 pivotes c/u | veryHidden |
| `AreaDet`, `AreaDetIII`, `AreaDetIIIVI` | 226…621 filas | Detalle por área (informes imprimibles) | veryHidden |
| `Desviaciones` | 1.503 × 18 | Desviaciones Plan vs Real | veryHidden |
| `SerTiemp` | 135 × 27 | Seguimiento por tiempo/servicios | veryHidden |
| `DetTransp` | 134 × 6 | Informe de transporte ("INFORME DE LA EMPRESA METUNAS") | veryHidden |
| `Apoyo` | 226 × 22 | Filtro de apoyo/constantes de año | veryHidden |

## 3. Piezas estructurales

| Tipo | Cantidad | Detalle |
|---|---:|---|
| Conexiones (`xl/connections.xml`) | 23 | 8 OLE DB → SQL Server (objetos `dbo.A*`), 3 Power Query, 8 enlaces a hojas de libros hermanos, 1 modelo, 1 genérica |
| QueryTables (consultas externas clásicas) | 10 | 8 `srvst PacoCabrera A*` + 2 `DatosExternos_1/2` |
| Tablas estructuradas | 15 | Ver `QUERY_CATALOG.md` |
| Caches de tabla dinámica | 44 | Varios sin campos (caches residuales) |
| Tablas dinámicas | 37 | Distribuidas en 15 hojas de tableros/detalle |
| Caches de segmentadores | 35 | Áreas, Año, Mes, Mes Number, C_Costo, Cod/Desc Subelemento, Date |
| Gráficos (`xl/charts`) | 16 | Asociados a tableros |
| Imágenes/media | 40 | Logotipos y decoración |
| definedNames | 78 | 14 áreas de impresión, 12 nombres de conexión de hoja, ~30 segmentadores, filtros |
| customXml | 124 ítems | Personalizaciones de pivote (cabecera `Gemini pivotcustomization`) |
| Modelo Power Pivot | 1 (`xl/model/item.data`, 11,6 MB) | Tablas, calendario y relaciones; binario ABF |
| VBA (`xl/vbaProject.bin`) | 636.928 bytes, 65 procedimientos | Ver `WORKFLOWS.md` |

## 4. Ausencias relevantes (hallazgos negativos)

- ~~**No hay parte `DataMashup`**~~ **CORREGIDO por CONTINUATION-005: la parte DataMashup sí existe** en el paquete (`customXml/item41.xml`, Base64 dentro de XML UTF-16; decodificada). El M define exactamente **tres consultas**, todas `Excel.CurrentWorkbook()` sobre ListObjects del propio libro: `Tabla_srvst_PacoCabrera_AsaldoCtacentro` → produce **solo una dimensión OP de 2 columnas** (elimina todas las columnas de hechos), `CATCC` → dimensión Areas, `CatSubgrupos` → dimensión Subgrupos. Consecuencias demostradas: (a) la tabla de hechos del modelo interno (11,6 MB) **no es derivable del M visible** — quedó congelada respecto a las consultas actuales; (b) los 37 pivotes leen el modelo interno (`ThisWorkbookDataModel`; 44 caches `external`, recordCount=0), no SQL en tiempo real ni la hoja BDCont; refresco de pivotes demostrado: 13/03/2026 13:01–13:04. La transformación `Columna1…Columna18` → campos de negocio sigue **verificada** por DB-REVERSE-002 (mapeo 18/18 — `CLASSIFIER_MAPPING.md` §2).
- No hay hojas `veryHidden` adicionales a las listadas, ni chartsheets separados.
- Ninguna conexión tiene `refreshOnLoad`: **el refresco de datos es manual**, disparado por VBA (`ActTablaHoja` y afines).
- No se detectaron consultas con SQL embebido: las 8 conexiones invocan **objetos del servidor** (`"PacoCabrera"."dbo"."A*"`), no sentencias SQL literales.

## 5. Riesgos y hallazgos de seguridad (sin reproducir valores)

1. **Credenciales SQL embebidas** en las 8 cadenas de conexión OLE DB (`Password=…;User ID=…;Persist Security Info=True`) — el libro es portable y lleva las credenciales dentro.
2. **Hoja `Usuarios` con contraseñas en texto plano** para la "aplicación" Excel (usuario/contraseña/perfil).
3. **`Correos` contiene buzones reales** y el VBA envía automáticamente con `SentOnBehalfOfName` de un buzón corporativo (redactado en estos documentos).
4. **Enlaces externos** a libros hermanos (`02-Areas.xlsm`, `02-Costo.xlsm`, `Costo.xlsx`): son **dependencias de refresco** de los catálogos y del plan — no un requisito para disponer de los datos ya almacenados en este libro (`CATCAreas`, `ClasifCC`, `ClasfSubelementos`, `BDPlan` con valores completos — ver `CONNECTION_ANALYSIS.md` §2.4 y `CLASSIFIER_MAPPING.md` §1).
5. Los datos de negocio completos están embebidos en el archivo (≥ 500.000 filas acumuladas entre hojas BD*): cualquier copia del libro es una exportación real de datos.

**Regla de la misión cumplida:** este repositorio NO incluye el libro original, ni sus exportaciones, ni credenciales; solo esta especificación estructural.
