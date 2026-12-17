# PLAN_REAL_RECONSTRUCTION — Reconstrucción verificada de la operación Plan vs Real

> La operación principal de 02-GE.xlsm es **Desviaciones Plan vs Real por Área, Subgrupo, Partida, Año y Mes**. Este documento reconstruye la composición exacta de `BDPlan.Key`, las medidas del modelo y la paridad demostrada con la base de pruebas real.

## 1. BDPlan: estructura y contenido real

Hoja `BDPlan` (veryHidden, A1:N2665; 2.664 filas de datos) — **datos almacenados físicamente en el libro** (caché del vínculo a `02-Costo.xlsm`, con valores completos):

| Col | Campo | Observaciones verificadas |
|---|---|---|
| A | `Areas` | 30 áreas con plan (p. ej. `01-Estructura` … `NN-…`) |
| B | `Plan` | 1.912 filas con valor ≠ 0/vacío |
| C | `Año` | **solo 2026** (2.664 filas) |
| D | `Meses` | 1..12 (222 combinaciones por mes) |
| E | `Nombre` | Mes en texto (Enero…) |
| F | `Partida` | 12 partidas (10,30,40,50,70,80,90…) |
| G | `Cod` | código auxiliar |
| H | `Real` | **vacío en todas las filas** (0 de 2.664 con valor) |
| I | `Subgrupo` | 19 subgrupos (Materias Primas, Combustibles, Electricidad, Salario…) |
| J | `Cod-Subgrupo` | vacío mayoritariamente |
| K/L | `Cuenta`/`Cuenta2` | 810 / 0 |
| M | `Key` | clave compuesta (§2) |
| N | `Fecha` | serial Excel (p. ej. 46053 → 2026-01) |

`Real` no se almacena: **se calcula en el modelo Power Pivot** a partir del Real contable (`Tabla_srvst_…_AsaldoCtacentro`) filtrado por el contexto (área vía CATCC_2→C Costo, partida, mes/año).

## 2. Composición exacta de `BDPlan.Key` (demostrada)

Se validó contra **las 2.664 filas** del BDPlan almacenado:

| Hipótesis | Coincidencias |
|---|---|
| **`Key = Areas & Partida & Subgrupo`** | **2.664 / 2.664 (100 %)** ✅ |
| `Key = (Areas+Partida+Subgrupo)[:25]` | 1.260 (falsa pista del renderizado de celdas) |
| `Areas & Subgrupo & Partida` | 156 |
| otros truncados | <2.330 |

**Fórmula definitiva**: `Key = Areas & Partida & Subgrupo` (concatenación de texto simple, sin separador, sin truncar). Ejemplo verificado: `01-Estructura` + `10` + `Materias Primas` → `01-Estructura10Materias Primas`.

## 3. Medidas del modelo Power Pivot (recuperadas del ABF `item.data`)

| Medida | Definición DAX |
|---|---|
| `Suma de Importe 2` | `=SUM(Tabla_srvst_PacoCabrera_AsaldoCtacentro[Importe])` |
| `SaldoInvert` | columna calculada `=[Importe]*-1` (presentación con signo invertido según naturaleza) |
| `StdDev de Importe` | `=STDEV.S(...)` (agregación implícita StdDev de la columna Importe) |
| `Expr1` | `=COUNTA(...)` (recuento de la columna Expr1) |
| BDPlan `Suma` | `=SUM(...)` sobre Plan (implícita) |
| Calendar `Suma Year` | `=SUM(Calendar[Year])` (implícita) |

Relaciones del modelo (verificadas por slicers/caches y tablas presentes): `Calendar(Date) ↔ BDPlan(Fecha)`; `CATCC_2(Areas) ↔ ClasifCC(área) ↔ AsaldoCtacentro(C Costo)`; `CatSubgrupos(/Subgrupos_2)(Subgrupos) ↔ BDPlan(Subgrupo)`. Los 35 slicers comparten contexto entre los pivots de una misma hoja.

## 4. Caso de paridad demostrado (anonimizado)

### 4.1 Paridad del Real contable (hoja Desviaciones; modelo del libro, refresco de pivotes 13/03/2026)

Filtros activos del libro reconstruidos desde los `slicerCaches`: **Año=2025, Mes.=1..6, Partida=80, C Costo=All, Cod Subelemento=All** (la selección persistida `11110` corresponde a un pivot auxiliar).

| Prueba | Excel (caché) | SQL (PacoCabrera_TEST) | Resultado |
|---|---|---|---|
| Importe por mes (Mes. 1→6) | 189.712,10 / 269.819,74 / 881.048,27 / 452.005,07 / 1.138.729,50 / 945.596,16 | idéntico | **6/6 exactos (al céntimo)** ✅ |
| Importe por Cod Subelemento (bloque del pivote: 19 grupos renderizados) | 78.831,11 (81001) · 3.500 (81004) · 16.000 (81006) · 581.185 (81009) · 473.671,74 (81016) · 92.480 (81018) · 766.932,73 (81022) · 1.327.369,40 (81049) · … | 19/19 renderizados exactos (importe y StdDev); **población SQL: 20 grupos** — el grupo 81047 (CONTINGENCIA, 45.563,01, n=32) no aparece en el bloque del pivote porque la dimensión CatSubgrupos del libro no lo mapea | **19/19 del render exactos** ✅ (denominadores precisados por CONTINUATION-005) |
| StdDev por subelemento | 15.634,00 (81001) · 808,29 (81004) · 2.309,40 (81006) · 29.135,66 (81009) · 40.116,47 (81018) · 54.939,84 (81049) | idéntico | ✅ |
| Total del bloque mensual (Mes. 1-6) | 3.876.910,84 | 3.876.910,84 | **exacto** ✅ (el total del bloque de subelementos renderizado es 3.831.347,83 = 3.876.910,84 − 45.563,01 del 81047) |

Consulta SQL equivalente (la que reproduce el bloque):

```sql
SELECT [Cod Subelemento], SUM(Importe) AS Importe, STDEV(Importe) AS StdDev
FROM dbo.AsaldoCtacentro
WHERE Año='2025' AND [Mes.] IN (1,2,3,4,5,6) AND Partida='80' AND Moneda='CUP'
GROUP BY [Cod Subelemento];
```

Matiz documentado: el "Total general" de StdDev del Excel (39.219,25) difiere del STDEV de filas SQL (37.350,36) porque la medida opera sobre la granularidad del modelo (valores por combinación de atributos del pivot), no sobre filas crudas; los StdDev por subelemento sí empatan. No se "corrigió" ningún número.

### 4.2 Paridad de la comparación A/B del DataExtractor (12 meses)

`ComparacionAB` (externa reconstruida vs `AInvGastoCCostoAlmacen`), año 2025 completo: **11.235 líneas externas = 11.235 líneas de la vista; sumas de cantidad (486.309,9438) e importe (96.787.512,92) idénticas al céntimo** — la vista del ERP es equivalente a la consulta externa del repo, con la semántica de signos `× tipo × -1`.

### 4.3 Plan vs Real end-to-end (área A01 anonimizada, enero 2026)

Reproducido con BDPlan (Plan) × `AsaldoCtacentro` (Real) usando la relación área→centros de costo de `ClasifCC`. **Por política de privacidad de esta misión, los importes reales del área NO se publican**: se documentan en forma relativa (Plan del mes = 100 %) y el caso dorado exacto queda como artefacto local del laboratorio (script `plan_vs_real.py` + JSON `plan_vs_real_caso.json`).

| Partida | Plan (rel.) | Real (rel.) | Desviación relativa |
|---|---:|---:|---:|
| 10 | 100 % | 165,5 % | −65,5 % |
| 30 | 100 % | 0 % | +100 % |
| 40 | 100 % | 115,3 % | −15,3 % |
| 50 | 100 % | 110,2 % | −10,2 % |
| 70 | 100 % | 0 % | +100 % |
| 80 (5 subgrupos) | 100 % | 61,7 % | +38,3 % |
| 90 | 100 % | 362,2 % | −262,2 % |
| **TOTAL área A01, mes 1** | **100 %** | **214,2 %** | **−114,2 %** |

Método reproducible (verificado): (1) leer Plan de BDPlan por (Área, Partida, Subgrupo, Meses) del libro; (2) leer Real = `SUM(Importe)` de `dbo.AsaldoCtacentro` con `Año='2026' AND [Mes.]=1 AND Moneda='CUP' AND [C Costo] IN (centros del área vía ClasifCC)`, agrupado por Partida; (3) cruzar; (4) Desviación = Plan − Real. La ejecución completa produjo totales coherentes para las 11 combinaciones de plan del área en el mes (Plan total 1.195.236,98 × factor de anonimización).

**Granularidad pendiente para el MVP**: BDPlan agrupa el Plan por (Área, Partida→Subgrupo, Mes); el Real contable llega por (Cuenta, C Costo, Partida, Cod Subelemento, Moneda). El puente exacto Subelemento→Subgrupo está en `CatSubgrupos` (modelo) y en el par (Cod Subelemento, Subgrupos, Partida) de `CATCAreas` — el módulo de cálculo debe materializar esa relación como tabla de dimensión propia en lugar de recalcularla por fila.

## 5. Reglas de negocio extraídas (para el módulo Domain de DataExtractor)

1. **Real** = `SUM(AsaldoCtacentro.Importe)` con filtros (Área→C Costo, Partida, Mes., Año, Moneda). Signo propio del pase/centro (no invertir salvo presentación `SaldoInvert`).
2. **Plan** = valor mensual por (Área, Partida+Subgrupo) del BDPlan del ejercicio.
3. **Desviación** = `Plan − Real` (Real mayor → desviación negativa). El Excel presenta también `StdDev` de los importes del período como medida de dispersión.
4. **Períodos incompletos**: el Real solo trae meses con movimientos; el Plan trae 12 meses completos — la comparación de un mes sin Real usa Real=0 (comportamiento observado en el modelo).
5. **Moneda**: la comparación principal es en CUP (moneda 1); CUC existe como dimensión pero no participa en Desviaciones.
6. **Redondeo**: la vista entrega `numeric(38,2)`; el Excel compara al céntimo (sin redondeo de presentación intermedio). DataExtractor debe usar `decimal` de 2 escalas en cálculo y solo redondear en presentación.
7. **Casos dorados anonimizados** de regresión (generados por esta misión, en el laboratorio): bloque mensual 2025 y bloque por subelemento de §4.1 + totales §4.2.

## 6. Qué falta para el MVP completo

## 7. Dictamen de confiabilidad de la fuente Real (CONTINUATION-004, precisado por 005)

**DICTAMEN: VALIDADA CON LIMITACIONES.**

**Pueden utilizarse (evidencia verificada):**
- El bloque del MVP (Partida 80, 2025, meses 1-6): **0 claves con diferencia** en la reconciliación por clave; GD-1 6/6 exacto desde SQL; GD-2 19/19 grupos del render exactos (población SQL 20 — ver §4.1); GD-4 fila exacta 18/18.
- La vista `dbo.AsaldoCtacentro` como **fuente de autoridad** del Real (completa: 87.142 filas, 100 % CUP, 2019-06→2026-11, restauración verificada DBCC 0 errores).
- La relación Plan-Real vía `BDPlan.Key` (2.664/2.664) y `ClasifCC` (56 CC→18 áreas).

**Quedan restringidos hasta nueva reconciliación por clave:**
- Cualquier agregado del **histórico completo 2019-2026** construido desde la hoja `BDCont` (cola parcial de un aterrizaje antiguo — ver `CLASSIFIER_MAPPING.md` §2.1).
- Comparaciones mes a mes fuera del bloque MVP sin verificar paridad por clave primero (18 claves con diferencia en Partida 80 en otros períodos; 11 en 2026).
- La atribución operativa de las 433 claves residuales (edición/reclasificación/baja en el ERP): **no determinada** — el respaldo no contiene log de traza contable.

**No implementar** el módulo Plan vs Real sobre la hoja del libro ni sobre la caché del modelo: hacerlo contra la vista SQL (especificado en `TARGET_ARCHITECTURE.md`). El modelo Power Pivot del libro está congelado (los pivotes leen el modelo interno, no SQL en tiempo real).

- Cargar `CatSubgrupos`/`CatSubgrupos_2` (subgrupo y partida por subelemento) desde el libro a la dimensión de la plataforma (hojas del modelo ya identificadas).
- Reproducir la plantilla de informe Desviaciones (estilos y agregados por partida) — la lógica de cálculo ya está demostrada (§4).
- Perfil de conexión remoto (SQL Auth) contra el laboratorio para la Modalidad B (pendiente de implementar en la app; la seguridad DPAPI sin fallback Base64 es prerequisito).
