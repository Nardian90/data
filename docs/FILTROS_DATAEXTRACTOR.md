# Matriz de filtros de DataExtractor

> **MISIÓN 012 · ETAPA A (auditoría).** Todos los valores de este documento fueron
> medidos contra la base real restaurada `PacoCabrera` (SQL Server 2019 → 2022,
> 1429 tablas, 187 vistas, collation `SQL_Latin1_General_Pref_CP850_CI_AS`)
> el 2026-12-28 con el usuario de solo lectura `dataextractor_ro`.
> Ningún nombre de campo ni cardinalidad es supuesto: proceden de
> `sys.columns`/`sys.types` y de consultas `COUNT(DISTINCT …)` reales.

## 1. Convenciones

- **Origen de valores** — prioridad aplicada (misión §10):
  1. `con_cuenta` (catálogo oficial de cuentas, 2080 claves) y vistas de referencia;
  2. la propia vista analítica;
  3. `DISTINCT` sobre la fuente real.
- **Clasificación de catálogos** por cardinalidad medida:
  - *Baja* (≤ 60): carga asíncrona directa.
  - *Media* (61–1000): carga bajo demanda con caché.
  - *Alta* (> 1000): búsqueda incremental limitada.
- **Estado UI** — estado del control en la MISIÓN 011 (HEAD `0704c5a`):
  - `ComboBox (todos)` — ComboBox que solo ofrece «(todos)» (catálogo no poblado;
    observación P3 del informe 011 §16).
  - `Texto libre` — TextBox sin catálogo.
  - `Rango fechas` — dos DatePicker Desde/Hasta.

## 2. Matriz por consulta

### 2.1 Saldo de cuenta y centro (`saldocuentacentro`) — `dbo.AsaldoCtacentro` (vista, 15 col., 87 142 filas)

| Campo | Parámetro SQL | Tipo SQL real | Cardinalidad medida | Origen de valores propuesto | Estado UI en 011 | Estado en 012 |
|---|---|---|---|---|---|---|
| Cuenta | `@Cuenta` | `varchar` (códigos de 3 a 11 dígitos; min `03400100111`, max `999`) | 559 (2080 en `con_cuenta`) | Búsqueda por prefijo contra `con_cuenta.clave` (catálogo oficial) | `Texto libre` | Búsqueda incremental (dashboard §11) |
| CentroCosto (`C Costo`) | `@CentroCosto` | `varchar`, NULL | 59 | `DISTINCT` de la vista (baja) | `Texto libre` | ComboBox (dashboard) |
| Moneda | `@Moneda` | `nvarchar(6)`, NULL | 1 (solo `CUP`) | `DISTINCT` de la vista (baja) | `ComboBox (todos)` | **Poblado** (catálogo SQL) |
| Año | `@Ano` | `nvarchar(60)` (texto: `'2019'`…`'2026'`) | 8 (2019–2026) | `DISTINCT` de la vista (baja) | `Texto libre` | ComboBox de ejercicio (dashboard) |

Notas de datos: `Mes` es **nombre de mes en español** (`nvarchar`) y existe una
columna adicional `Mes.` (`int`, 1–12) con el número; **`Cierre de Ejercicio`
se codifica como `Mes. = 12`** junto a `Diciembre` — convención de la fuente.
`Importe` es `numeric(17,2)` con NULL posibles. `Moneda` solo contiene `CUP`
(87 142 filas). La vista expone además `Cod Subelemento`/`Desc Subelemento`
(161 códigos distintos; prefijos medidos: 11,12,30,32,40,50,70,72,81,82,90,92).

### 2.2 Actas de conciliación de producción (`actaconcproducc`) — `dbo.AactaConcProducc` (vista, 25 col., 19 677 filas)

| Campo | Parámetro SQL | Tipo SQL real | Cardinalidad medida | Origen propuesto | Estado UI 011 | Estado 012 |
|---|---|---|---|---|---|---|
| Acta | `@Acta` | `varchar` | 1414 | `DISTINCT` (media) | `Texto libre` | Documentado (roadmap F1) |
| Fecha | `@FechaIni`/`@FechaFin` | `datetime` | rango real 2019-07-19 → 2026-11-30 | Rango DatePicker | `Rango fechas` | Sin cambios (correcto) |
| CodAlmacen (`CodAlm`) | `@CodAlmacen` | `varchar` | 3 | `DISTINCT` (baja) | `Texto libre` | ComboBox poblado |

### 2.3 Inventario y gastos por CC (`invgastoccosto`) — `dbo.AInvGastoCCosto` (vista, 24 col., 106 354 filas)

| Campo | Parámetro SQL | Tipo real | Cardinalidad | Origen propuesto | Estado 011 | Estado 012 |
|---|---|---|---|---|---|---|
| Fecha | `@FechaIni/@FechaFin` | `datetime` | 2019-07-01 → 2026-11-30 | Rango DatePicker | `Rango fechas` | Sin cambios |
| CodCentroCosto (`Cod CC`) | `@CodCentroCosto` | `varchar`, NULL | 43 | `DISTINCT` (baja) | `Texto libre` | ComboBox poblado |
| Producto (`Desc Producto`) | `@Producto` | `LIKE '%' + @Producto + '%'` | alta | Búsqueda textual parametrizada | `Texto libre` | Sin cambios (correcto) |
| Almacen | `@Almacen` | `varchar` | 13 | `DISTINCT` (baja) | `Texto libre` | ComboBox poblado |

### 2.4 Finanzas 80000 (`afzas80000`) — `dbo.Afzas80000` (vista, 22 col., 11 116 filas)

| Campo | Parámetro SQL | Tipo real | Cardinalidad | Origen propuesto | Estado 011 | Estado 012 |
|---|---|---|---|---|---|---|
| Cuenta | `@Cuenta` | `varchar` | 23 | `DISTINCT` (baja) | `Texto libre` | ComboBox poblado |
| Fecha | `@FechaIni/@FechaFin` | `datetime` (`fechaprocesam`) | 2019-06-30 → 2026-11-30 | Rango DatePicker | `Rango fechas` | Sin cambios |
| Moneda (`MONEDA`) | `@Moneda` | `varchar` | 1 | `DISTINCT` (baja) | `ComboBox (todos)` | **Poblado** |
| Estado (`Estado Dcto`) | `@Estado` | `varchar`, NULL | 4 (`Ajustado` 2765, `Cancelado` 186, …) | `DISTINCT` (baja) | `ComboBox (todos)` | **Poblado** |

### 2.5 Ventas (`ventas`) — `dbo.Aventas` (vista, 27 col., 21 593 filas)

| Campo | Parámetro SQL | Tipo real | Cardinalidad | Origen propuesto | Estado 011 | Estado 012 |
|---|---|---|---|---|---|---|
| Fecha | `@FechaIni/@FechaFin` | `datetime` | 2019-07-19 → 2026-11-30 | Rango DatePicker | `Rango fechas` | Sin cambios |
| NumeroVenta (`NumCons`) | `@NumeroVenta` | `TRY_CONVERT(int, @NumeroVenta) = [NumCons]` | 3283 | Búsqueda incremental (alta) | `Texto libre` | Documentado (roadmap F1) |
| Cliente (`nombre`) | `@Cliente` | `LIKE` | 340 | Búsqueda textual parametrizada (media) | `Texto libre` | Sin cambios (correcto) |
| Producto (`Descripcion`) | `@Producto` | `LIKE` | alta | Búsqueda textual | `Texto libre` | Sin cambios |
| Almacen (`ALMAC`) | `@Almacen` | `varchar` | 8 | `DISTINCT` (baja) | `Texto libre` | ComboBox poblado |

### 2.6 Disponibilidad (`disponibilidad`) — `dbo.ADisponta` (vista, 14 col.)

Foto actual sin columna de fecha (documentado en 011): **no admite rango temporal**.

| Campo | Parámetro SQL | Tipo real | Cardinalidad | Origen propuesto | Estado 011 | Estado 012 |
|---|---|---|---|---|---|---|
| Recurso (`descripcion`) | `@Recurso` | `LIKE` | alta | Búsqueda textual | `Texto libre` | Sin cambios |
| Almacen (`NombAlm`) | `@Almacen` | `varchar` | 15 | `DISTINCT` (baja) | `Texto libre` | ComboBox poblado |

### 2.7 Compras (`compras`) — `dbo.Acompras` (vista, 24 col., 8284 filas)

| Campo | Parámetro SQL | Tipo real | Cardinalidad | Origen propuesto | Estado 011 | Estado 012 |
|---|---|---|---|---|---|---|
| Fecha | `@FechaIni/@FechaFin` | `datetime` | 2019-07-01 → 2026-11-30 | Rango DatePicker | `Rango fechas` | Sin cambios |
| NumeroCompra (`NroDoc`) | `@NumeroCompra` | `TRY_CONVERT(int, …)` | alta | Búsqueda incremental | `Texto libre` | Documentado (roadmap F1) |
| Proveedor (`NombEntidad`) | `@Proveedor` | `LIKE` | media | Búsqueda textual | `Texto libre` | Sin cambios |
| Producto (`NombreProducto`) | `@Producto` | `LIKE` | alta | Búsqueda textual | `Texto libre` | Sin cambios |
| Almacen (`NombAlmacen`) | `@Almacen` | `varchar` | 11 | `DISTINCT` (baja) | `Texto libre` | ComboBox poblado |

### 2.8 No todo adeudo con cuenta (`nontodoadeudocuenta`) — `dbo.AnonTodoADconCuenta` (vista, 19 col., 240 175 filas)

| Campo | Parámetro SQL | Tipo real | Cardinalidad | Origen propuesto | Estado 011 | Estado 012 |
|---|---|---|---|---|---|---|
| Cuenta | `@Cuenta` | `varchar` (con espacios finales, p. ej. `6991␣␣␣␣4`) | 40 | `DISTINCT` (baja) | `Texto libre` | ComboBox poblado |
| CentroCosto (`DescCentro`) | `@CentroCosto` | `LIKE` | media | Búsqueda textual | `Texto libre` | Sin cambios |
| Nomina | `@Nomina` | `varchar` | 320 | `DISTINCT` (media, bajo demanda) | `Texto libre` | ComboBox bajo demanda |
| Año | `@Ano` | `int` (`TRY_CONVERT(int, @Ano) = [Año]`) | 2019–2026 | `DISTINCT` (baja) | `Texto libre` | ComboBox poblado |

Notas de datos: `Subelemento` admite `NULL` y el valor literal `'""'`;
los códigos reales con prefijo `50` presentes son 4 (50100, 50300, 50400, 50600).
El ejemplo de la regla funcional (`50500`) **existe en `AsaldoCtacentro`,
no en esta vista** — ver §4.

## 3. Correcciones de contrato técnico verificadas (misión §12)

La MISIÓN 011 ya validó y corrigió el contrato; la 012 lo re-verifica sin cambios:

- Todos los parámetros se declaran siempre (fix D-011-1b: `ParametrosNulos()`).
- `SELECT` y `COUNT` comparten exactamente los mismos predicados.
- Paginación y exportación respetan los filtros (suite 011: 303 OK).
- Valores de usuario nunca se concatenan: solo `LIKE '%' + @p + '%'` sobre
  parámetros declarados (el concatenado es dentro del motor sobre el parámetro,
  no sobre texto libre sin tipar).
- Los numéricos escritos por el usuario usan `TRY_CONVERT` (degradación controlada).
- Operaciones asíncronas y cancelables (`CancellationToken` en ejecutor y flujo).

## 4. Fuentes para el dashboard (reglas funcionales de la misión)

Determinadas con datos reales (documentadas también en
`artifacts/INFORME_MISION_012_BI_DASHBOARDS.md` §4):

| Regla funcional | Fuente real elegida | Evidencia |
|---|---|---|
| Ventas cuenta 900 | `dbo.AsaldoCtacentro`, `LEFT(Cuenta,3) = '900'`, `SUM(CAST(Importe AS decimal(19,2)))` por `Año`/`Mes.` | 4 subcuentas `900…`; total 2026 = −174 355 417,78 (signo de la fuente, no alterado) |
| Salarios subelementos `50*` | `dbo.AsaldoCtacentro`, `[Cod Subelemento] LIKE '50%'` | 5 códigos reales: 50100, 50300, 50400, **50500** (el ejemplo de la regla), 50600; en `AnonTodoADconCuenta` faltaba 50500 |
| Control 700–731 | `dbo.AsaldoCtacentro`, `LEFT(Cuenta,3) BETWEEN '700' AND '731'`, por `Mes.` | 16 agrupadoras reales: 700–709, 724, 725, 726, 728, 729, 731 |
| Saldo acumulado 731 | Igual fuente, **sin filtro de año** (acumulación desde el inicio) | 8 subcuentas `731…` |
| Nominales 800–900 | Igual fuente, filtro `Año` (reinicio anual) | 2026: 805, 810, 819, 822, 835, 840, 845, 855, 865, 900 |

Ambigüedades detectadas y **no resuelvas inventando** (quedan documentadas):

1. **Medida de salarios**: en `AnonTodoADconCuenta` coexisten `[A Cobrar]`
   (numeric(17)) e `importeAcumulado` (numeric(9)); la vista elegida
   (`AsaldoCtacentro`) solo expone `Importe`, que es la cifra contable del
   gasto — decisión pendiente de validación del responsable.
2. **Signo de la cuenta 900**: los importes llegan negados (naturaleza acreedora);
   el KPI muestra el valor agregado tal cual, sin invertir el signo.
3. **Período sin datos vs. cero**: la vista solo tiene filas cuando hay
   movimiento; los meses futuros al último con datos se marcan «sin información
   disponible» y los meses con ausencia de filas de una cuenta, «sin registros».

## 5. Catálogos del dashboard (todos poblados desde SQL Server)

| Catálogo | Consulta (parametrizada, limitada, cancelable) | Clase |
|---|---|---|
| Ejercicio | `DISTINCT [Año]` orden descendente, `TRY_CONVERT(int,·)` | Baja |
| Período | 1–12 (meses calendarizados de la fuente con `Mes.`) | Baja |
| Cuenta por prefijo | `con_cuenta.clave WHERE clave LIKE @prefijo + '%'` TOP 50 | Alta → búsqueda incremental |
| Subelemento por prefijo | `DISTINCT [Cod Subelemento]` `LIKE @p + '%'` TOP 50 | Media |
| Centro de costo | `DISTINCT [C Costo]` | Baja (59) |
| Moneda | `DISTINCT Moneda` | Baja (1: `CUP`) |

---

## 6. MISIÓN 013 — filtros globales del dashboard y compatibilidad por definición

> Actualización con la maduración P1 de la MISIÓN 013. Todo lo medido contra
> la base real `PacoCabrera` el 2026-12-29 con `dataextractor_ro`.

### 6.1 Filtros globales disponibles y su aplicación

| Filtro global | Control | Origen de valores | Nivel de aplicación |
|---|---|---|---|
| Ejercicio | ComboBox (8 valores reales 2019–2026) | `DISTINCT [Año]` | SQL en todas las definiciones nominales; **corte** (no filtro) en la 731 |
| Período | ComboBox (Enero–Diciembre, nombres de la fuente) | constante calendar de la fuente | Presentación (KPI del período) y corte; la matriz muestra los 12 |
| Centro de costo | Multi-selección con búsqueda incremental, debounce 300 ms y cancelación | `BuscarCentrosCostoAsync` (código O descripción; 59 valores) | SQL (`[C Costo] IN (@ccN…)`) en todas las definiciones |
| Moneda | ComboBox deshabilitado con su único valor `CUP` | `DISTINCT Moneda` | SQL (`[Moneda] = @moneda`); sin efecto real mientras la fuente tenga una sola moneda |

Aplicación por pasos (misión 013 §4.2): los cambios dejan el estado «modificado»
y solo consultan al pulsar **Aplicar filtros**; **Descartar cambios** restaura el
último estado aplicado. Chips de filtros activos con limpieza individual.

### 6.2 Filtros NO ofrecidos como globales (decisión documentada, ADR-004)

| Filtro candidato | Motivo de exclusión |
|---|---|
| Cuenta / Subcuenta | Cada definición del dashboard fija su prefijo de cuenta por REGLA APROBADA (900, 731, 700–731, 800–900): un filtro global de cuenta contradiría la regla o la vaciaría. El detalle por subcuenta existe en el drill-down (desglose → registros). |
| Subelemento | El prefijo `50` ES la regla de la definición de salarios; afinar por código es una función del drill-down, no un filtro global. |
| Centro contable | No existe como dimensión distinta en `AsaldoCtacentro` (solo `[C Costo]`): no se inventa. |

### 6.3 Compatibilidad declarada por definición (nunca ignorar en silencio)

| Definición | ejercicio | período | centrocosto | moneda |
|---|---|---|---|---|
| ventas-900 | filtro SQL | presentación | filtro SQL | filtro SQL |
| salarios-50 | filtro SQL | presentación | filtro SQL | filtro SQL |
| control-700-731 | filtro SQL | — (muestra 12) | filtro SQL | filtro SQL |
| saldo-731 | **corte** (acumula desde inicio) | corte | filtro SQL | filtro SQL |
| nominales-800-900 | filtro SQL | presentación | filtro SQL | filtro SQL |

Los widgets que NO heredan los filtros globales muestran el chip «filtros
propios» en su cabecera (centros de costo específicos configurados en el editor).

### 6.4 Búsqueda incremental (misión 013 §4.3)

| Búsqueda | Consulta SQL | Cardinalidad real | Medido |
|---|---|---|---|
| Cuenta | `con_cuenta.clave LIKE @q + '%'` (+ COUNT total) | 2080 | 1 ms ('9' → 20 de 110) |
| Centro de costo | `[C Costo] LIKE @q + '%' OR [Desc C Costo] LIKE '%' + @q + '%'` | 59 | ~1 s (catálogo completo 500) |
| Subelemento | `[Cod Subelemento] LIKE @q + '%'` con descripción | 161 | ~0,5 s |

Debounce 300 ms en la UI; la solicitud anterior se cancela al seguir
escribiendo; los resultados se limitan y se indica «n de N coincidencias»
cuando la página está truncada. Suite: fase `busqueda` (7 OK).

### 6.5 Hallazgo de datos (documentado, no «corregido»)

En 2026, **todas las filas de la cuenta 900 llevan `[C Costo] NULL** (22/22),
mientras que 50\*, 700–731 y 800–900 lo llevan poblado al 100 %. Consecuencia
técnica: al aplicar un filtro de centro de costo, la serie de ventas-900 queda
vacía (aplicación correcta del filtro, sin ceros fabricados). Interpretación
contable: pendiente del responsable (ADR-004).
