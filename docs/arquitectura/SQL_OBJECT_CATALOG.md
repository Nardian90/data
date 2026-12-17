# SQL_OBJECT_CATALOG — Catálogo de los objetos empresariales invocados por 02-GE.xlsm

> Tipos verificados contra `sys.objects`/`sys.sql_modules` en `PacoCabrera_TEST`. **Los ocho objetos son VIEW** (no hay procedimientos ni funciones entre ellos). Definiciones completas recuperadas (ninguna cifrada).

## 1. Resumen

| # | Objeto | Tipo | Filas | Creada | Modificada | Columnas |
|---|---|---|---|---|---|---|
| 1 | `dbo.AsaldoCtacentro` | VIEW | 87.142 | 2019-10-08 | 2020-03-17 | 15 |
| 2 | `dbo.AInvGastoCCosto` | VIEW | 106.354 | 2019-10-14 | 2021-01-15 | 24 |
| 3 | `dbo.AnonTodoADconCuenta` | VIEW | 240.175 | 2020-01-22 | 2020-01-23 | 19 |
| 4 | `dbo.Aventas` | VIEW | 21.593 | 2019-08-02 | 2021-01-18 | 27 |
| 5 | `dbo.AactaConcProducc` | VIEW | 19.677 | 2019-08-06 | 2019-11-06 | 25 |
| 6 | `dbo.Afzas80000` | VIEW | 11.116 | 2019-10-17 | 2019-10-17 | 22 |
| 7 | `dbo.Acompras` | VIEW | 8.284 | 2020-04-07 | 2020-04-07 | 24 |
| 8 | `dbo.ADisponta` | VIEW | 6.845 | 2019-08-28 | 2021-01-19 | 14 |

Objetos auxiliares documentados por la misma vía: `AsaldoCtacentro2` (VIEW), `AsaldoCtacentro3` (VIEW), `AInvGastoCCostoAlmacen` (VIEW), `AInvGastoCCostoCustodio` (VIEW), `AFzasEdicion80000` (VIEW), `AfzasNoEdicion80000` (VIEW), `AnomBonTodoAD`, `AnomCPagoTodoAD`, `AnomPAtodoAD`, `AnomRetencionesAD`, `AnomImpsalarialAD` (VIEW, base de `AnonTodoADconCuenta`).

## 2. Genealogía de AsaldoCtacentro (la vista madre de Desviaciones)

```mermaid
graph TD
    subgraph BASE["Tablas base ERP Versat"]
        T1[con_pase]
        T2[con_comprobanteoperacion]
        T3[con_cuenta]
        T4[con_cuentanat]
        T5[con_cuentamoneda]
        T6[con_registroanexo]
        T7[cos_registrogasto]
        T8[cos_pasecentro]
        T9[cos_pasesubelemento]
        T10[cos_subelementogasto]
        T11[cos_partida]
        T12[cos_centro]
        T13[cos_aperturasub]
        T14[gen_moneda]
        T15[gen_periodo]
        T16[gen_ejercicio]
    end
    V3["AsaldoCtacentro3<br/>(clave cuenta + descripcion + naturaleza)"]
    V2["AsaldoCtacentro2<br/>(pase a negocio: 17 JOINs, CASE Moneda, CASE Importe)"]
    V1["AsaldoCtacentro<br/>(GROUP BY + SUM Importe)"]
    T1 & T2 & T3 & T5 & T14 & T15 & T16 --> V2
    T3 & T4 --> V3
    T6 & T7 & T8 & T9 & T10 & T11 & T12 & T13 --> V2
    V2 --> V1
    V3 --> V1
```

**Lógica de importe (V2)**: `CASE WHEN cos_pasecentro.importe IS NULL THEN con_pase.importe ELSE cos_pasecentro.importe END` — el importe del centro de costo prevalece sobre el del pase contable. **Signo**: no se invierte en la vista; `naturaleza` (de `con_cuentanat`) viaja como columna para que el consumidor decida la presentación (el Excel la usa como columna `SaldoInvert = [Importe]*-1`). **Moneda**: `CASE monnac → 'CUP'/'CUC' ELSE gen_moneda.sigla`. **Temporal**: `gen_periodo.nombre` como Mes (texto español, con "Cierre de Ejercicio" como periodo 13) y `gen_ejercicio.nombre` como Año, más `MONTH(fecha)` como `Mes.` numérico.

## 3. Definiciones por objeto (resumen ejecutivo)

### 3.1 `dbo.AsaldoCtacentro` (15 columnas)
`Cuenta, C Costo, Desc C Costo, OP, descripcion, Partida, Cod Subelemento, Desc Subelemento, Moneda, Importe (numeric 38,2), Mes (nvarchar), Año (nvarchar), Mes. (int), Expr1 (varchar, desc. naturaleza), naturaleza (smallint)`. SELECT+GROUP BY sobre `AsaldoCtacentro2 INNER JOIN AsaldoCtacentro3 ON [3cta] = clave`. Dependencias: 17 tablas base (ver genealogía). **Sin parámetros** — la vista entrega todo el histórico; el Excel filtra en el modelo.

### 3.2 `dbo.AInvGastoCCosto` (24 columnas)
`UNION ALL` de `dbo.AInvGastoCCostoCustodio` y **`[PacoCabrera].[dbo].[AInvGastoCCostoAlmacen]`** (referencia 3 partes — ver hallazgo). Conversión `CAST(CodCustodio AS VARCHAR)` para alinear tipos. Salida: centro de costo, OP, producto, fecha, cantidad, importes CUP/CUC, almacén, partida, subelemento, cuentas, unidad de medida, estado, orden de venta.

### 3.3 `dbo.AnonTodoADconCuenta` (19 columnas)
`SELECT * FROM AnomBonTodoAD UNION ALL AnomCPagoTodoAD UNION ALL AnomPAtodoAD UNION ALL AnomRetencionesAD UNION ALL AnomImpsalarialAD` — nómina consolidada (bonos, pagos, tiempo, retenciones, impuesto salarial) con código/nombre de trabajador, tipo de pago, acumulados, mes/año, centro de costo, cuenta y área.

### 3.4 `dbo.Aventas` (27 columnas)
Facturación: `fac_factura` + `Fac_DetalleBS` + productos/servicios (`gen_producto`/`Fac_CodServicios`), precios e importes CUP/CUC (`preciomn`→PrecioCUC, `preciomlc`→PrecioCUP), costo (`inv_movimiento`/`inv_movimientomlc`), transporte (`fac_piefactura`), contrato. Filtros fijos: `Resumen=0`, estados 1/2/3, moneda 1, propiedad 1 o NULL. `ORDER BY NumCons` + `TOP 100 PERCENT` (vestigial de SSMS).

### 3.5 `dbo.AactaConcProducc` (25 columnas)
Actas de conciliación de producción: `inv_documento` (conceptos 51,52,38,39,15,22,40,41,56,57) × movimientos, precio costo CUP/CUC (`inv_movimiento(.mlc)`), precio venta (`ADispon4`/`ADispon6`), centro de costo, pedido/acta.

### 3.6 `dbo.Afzas80000` (22 columnas)
Finanzas (cuentas 80000): `UNION ALL` de **`[PacoCabrera].[dbo].[AFzasEdicion80000]`** y **`[PacoCabrera].[dbo].[AfzasNoEdicion80000]`** (referencias 3 partes). Documento, entidad, trabajador, partida, subelemento, importe, moneda, estados y fechas de emisión/procesamiento/operación.

### 3.7 `dbo.Acompras` (24 columnas)
Entradas por compras: `inv_documento` con conceptos códigos `'202','402','2132','2133','2107','2138','2139'` × movimientos; cantidades e importes multiplicados por `inv_regdocum.tipo` (signo del tipo de registro); cuentas contables de existencia/compra/obligación CUP-CUC vía `inv_existencia`, `fin_obligmn/mlc`.

### 3.8 `dbo.ADisponta` (14 columnas)
Existencias: almacén, producto, unidad, cuentas, existencia, reservada, disponible, precios e importes CUP/CUC.

## 4. Columnas de salida (tipos verificados)

Ejemplo `AsaldoCtacentro`: `Cuenta varchar(50) NOT NULL` · `C Costo varchar NULL` · `Importe numeric(38,2) NULL` · `Mes nvarchar NULL` · `Año nvarchar NULL` · `Mes. int NULL` · `Expr1 varchar NOT NULL` · `naturaleza smallint NOT NULL`. El detalle completo por objeto (nombre, tipo, longitud, nulabilidad) se generó desde `sys.columns`+`sys.types` y acompaña a este expediente en el repositorio de trabajo (JSON `columnas_todas.json`).

## 5. Índices y catálogos usados para la inspección

Inspección vía `sys.objects`, `sys.sql_modules`, `sys.columns`, `sys.types`, `sys.sql_expression_dependencies`, `sys.indexes`, `sys.index_columns`, `sys.parameters`. Todas las vistas dependen exclusivamente de tablas base del ERP (no hay vistas sobre otras vistas salvo la genealogía A1→A2→A3 y los UNION ALL indicados). `sys.parameters` confirma: **ninguna de las 8 vistas tiene parámetros**.

## 6. Permisos necesarios para el futuro módulo

- Conexión al servidor + `CONNECT` a la base de prueba.
- `SELECT` sobre las 8 vistas (implícito en `db_datareader`) + `VIEW DEFINITION` para el catálogo.
- Sin EXECUTE, sin DDL, sin escritura (verificado: `dx_test` recibe denegación al intentar `CREATE TABLE`).

## 7. Riesgos y notas para el QueryCatalog

| Riesgo | Mitigación propuesta |
|---|---|
| Referencias 3 partes en 2 vistas rompen restauraciones con alias | QueryCatalog con nombre lógico + perfil de conexión que resuelve la base real; documentar el alias en el laboratorio |
| Vistas sin parámetros: siempre escanean todo el histórico | Paginación/filtros en servidor mediante queries catalogadas (SELECT con WHERE tipado) sobre las vistas, nunca `SELECT *` completo a memoria |
| `numeric(38,2)` puede desbordar `decimal` de .NET en SUMs intermedias | Agregar en servidor con CAST a `numeric(38,4)` o sumar en `decimal` .NET con chequeo de overflow |
| `TOP 100 PERCENT` + `ORDER BY` en vistas (vestigial) | El orden no está garantizado; el DataExtractor debe ordenar explícitamente |
| Mes como texto español y periodo 13 "Cierre de Ejercicio" | Tabla de meses del catálogo de la app (1..12 + 13 Cierre), no reparsear texto |
