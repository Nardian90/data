# Modelo de datos empresarial del núcleo

**Misión:** DATAEXTRACTOR-IMPLEMENTATION-001 · **Implementación:** `PlatformDomain.cs` + `ApplicationContracts.cs`

## 1. Entidades conceptuales → decisión de persistencia

| Concepto | Implementación | Persistencia | Justificación |
|---|---|---|---|
| DataSource | `IDataSourceProvider` (puerto) | No | Los orígenes viven fuera (SQL, libro); el núcleo solo los abstrae |
| Dataset | `RealQueryFilters` + `PagedResult<T>` | No | Consulta con parámetros, no almacén |
| Dimension | `Dimension` (registro) | No (catálogo) | Año, Mes, Área, CC, Partida, Subgrupo, Cuenta, Moneda, Subelemento |
| Measure | `MeasureDefinition` + `Measures` | No (catálogo) | Declara definición, unidad, precisión y origen |
| Period | `Periodo` (record struct) | No | Mes 1..12 + 13=cierre; `IsCierre` protegido por contrato |
| Currency | `Moneda` | No | CUP/CUC/MLC; sin mezcla (guardas en `Money`) |
| Classifier | `Classifier` | Runtime (del libro) | CC→Área (`ClasifCC`, 56→18) y subelemento→subgrupo (`CATCAreas`, 86) |
| ClassificationMapping | `Classifier.Mapeo` | Runtime | Claves ausentes ⇒ estado pendiente visible |
| CalculationDefinition | `DesviacionEngine` + `Measures` | Código | Una regla: Desviación = Plan − Real; redondeo único |
| ValidationRule / ValidationResult | `ValidationRule`/`ValidationResult` | No | Reutilizable por Auditoría/Cuadres |
| Evidence | `Evidence` | Embebida en resultados | Trazabilidad por fila (fuente, proceso, parámetros, regla, fecha) |
| QueryExecution | `QueryExecution` + `IQueryTrace` | Memoria (últimas 200) | Diagnóstico; sin credenciales |
| ModuleDefinition | `ModuleDefinition` + `IModuleRegistry` | No | Registro estático por DI |

**Decisión:** ninguna entidad nueva requiere tablas SQL propias. La única base de datos existente es la contable Versat (solo lectura). El Plan y los clasificadores se leen del libro en cada ejecución (son del propietario; nada se copia al repo).

## 2. Dimensiones por módulo (no hay entidad universal con propiedades fijas)

| Dimensión | Origen | PlanReal | KPI | Auditoría | Cuadres |
|---|---|---|---|---|---|
| Año/Mes | `Año`,`Mes.`,`Mes` de la vista; `Año`,`Meses` de BDPlan | ✔ | ✔ | ✔ | ✔ |
| Área | `Classifier("clasifcc")` sobre `C Costo` | ✔ | ✔ | ✔ | ✔ |
| Centro de costo | `C Costo` de la vista | ✔ | ✔ | ✔ | ✔ |
| Partida | `Partida` | ✔ | ✔ | ✔ | ✔ |
| Subgrupo | `Classifier("catsubgrupos")` sobre `Cod Subelemento` | ✔ | ✔ | ✔ | ✔ |
| Subelemento | `Cod Subelemento` | ✔ (GD-2) | ✔ | ✔ | ✔ |
| Cuenta | `Cuenta` | ✔ (agregado) | ✔ | ✔ | ✔ |
| Moneda | `Moneda` (100 % CUP en la vista) | ✔ | ✔ | ✔ | ✔ |
| Documento/Producto | No en esta vista; existirán en módulos futuros | — | — | ✔ | ✔ |

## 3. Medidas (catálogo `Measures`)

| Id | Nombre | Tipo | Unidad | Precisión | Origen |
|---|---|---|---|---|---|
| `plan.importe` | Plan | Plan | CUP | 2 | `02-GE.xlsm!BDPlan.Plan` |
| `real.importe` | Real | Real | CUP | 2 | `dbo.AsaldoCtacentro.Importe` (SUM por clave) |
| `desviacion.abs` | Desviación | Diferencia | CUP | 2 | calculada: Plan − Real |
| `desviacion.pct` | % Desviación | Porcentaje | % | 2 | calculada: Desviación/Plan×100 (Plan≠0) |

Extensible por módulos futuros (Cantidad, Saldo, Promedio, Conteo, Indicadores) registrando `MeasureDefinition` — sin tocar las existentes.

## 4. Trazabilidad (contrato `Evidence`)

Cada `PlanRealRow` lleva: fuente (`02-GE.xlsm!BDPlan + dbo.AsaldoCtacentro`), proceso (`planreal.cruce`), parámetros (año, mes, partida, área, subgrupo), período, clasificadores aplicados, regla (`desviacion = plan - real`) y fecha de ejecución. **Nunca** credenciales ni datos sensibles (verificado por la suite I7).

## 5. Precisión financiera (reglas verificadas por pruebas)

1. `decimal` end-to-end; `double` prohibido en cálculo contable (solo `StdDev` como estadístico descriptivo de GD-2, nunca usado en cálculo).
2. Redondeo único: `Money.Redondear` = 2 decimales, `MidpointRounding.AwayFromZero` (prueba U1).
3. Tolerancia de comparación: 0,005 (constante `DesviacionEngine.ToleranciaCero`, pruebas GD al céntimo).
4. Sin mezcla de monedas: guardas en operadores `Money` (prueba U1).
5. Signo contable: los importes se toman tal cual los entrega la vista (agregación contable estándar); el Plan no lleva signo.
6. Período 13: excluido por defecto en TODAS las consultas del núcleo (`ExcluirCierre=true`); consultable solo en modo explícito; la API de meses jamás lo devuelve (pruebas I3). Nota verificada: la vista actual no contiene filas Mes.=13.
7. Datos faltantes: Plan=0 ⇒ fila con plan presente e importe 0; Real sin plan ⇒ fila propia `HayPlan=false` visible (prueba U5); subelemento sin clasificar ⇒ bucket visible (I2b).
