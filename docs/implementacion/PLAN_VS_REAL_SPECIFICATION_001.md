# Especificación funcional del módulo Plan vs Real

**Misión:** DATAEXTRACTOR-IMPLEMENTATION-001 · **Versión:** 1.0.0 · **Estado:** implementado y probado (55/55)

## 1. Objetivo

Comparar el plan mensual del libro (`BDPlan`, 2.664 filas, año 2026, clave `Areas & Partida & Subgrupo`) contra el Real contable (`dbo.AsaldoCtacentro`, 87.142 filas, 100 % CUP), por área, partida y subgrupo, con desviaciones, clasificación pendiente **visible** y exportación.

## 2. Fuentes (misión 6.1/6.2 — verificadas)

| Fuente | Implementación | Reglas |
|---|---|---|
| Real | `SqlRealDataSource` → `dbo.AsaldoCtacentro` | SELECT fijos; parámetros; whitelist de orden con desempate completo; OFFSET/FETCH; cancelación; agregación `SUM(Importe)` por la clave validada (Cuenta, CC, Partida, CodSub, Moneda, Mes, Año). **No** BDCont; **no** Power Pivot; **no** cachés del Excel |
| Plan | `WorkbookPlanDataSource` → hoja `BDPlan` del libro vía OpenXML | Solo lectura; sin macros ni conexiones; `Key` verificada 2.664/2.664; moneda implícita CUP documentada |
| Clasificadores | `ClasifCC` (56 CC→18 áreas) y `CATCAreas` (86 subelemento→subgrupo) del mismo libro | Claves ausentes ⇒ bucket visible; **el 81047 nunca se oculta** |

## 3. Cálculo (misión 6.3)

- **Regla:** `Desviación = Plan − Real` (única, en `DesviacionEngine`); `% = Desviación/Plan×100` solo si Plan≠0.
- **Granularidad de cruce:** (Área, Partida, Subgrupo, Mes) — la clave del Excel validada en las misiones 002/005.
- **Mapeos:** área por `ClasifCC(C Costo)`; subgrupo por `CATCAreas(Cod Subelemento)`.
- **Sin clasificar:** CC sin mapeo o NULL ⇒ «Sin clasificar» (visible); subelemento sin mapeo ⇒ «Subgrupo pendiente» (visible).
- **Moneda:** CUP única (la vista es 100 % CUP; BDPlan no declara moneda — implícita, documentado).
- **Período:** meses seleccionables 1..12; el 13 (cierre) jamás se mezcla (contrato del núcleo; la vista actual no contiene filas 13).
- **Precisión:** decimal; redondeo 2 decimales AwayFromZero; tolerancia 0,005.
- **Signo:** importes tal cual la vista; el Plan sin signo.
- **Datos faltantes:** Plan=0 y Real sin plan generan filas propias visibles; nada se descarta.

Una sola implementación alimenta dashboard, tabla, reporte y exportación (`PlanVsRealUseCase`).

## 4. Casos de aceptación (misión 6.4/6.5 — suite [I], evidencia)

| Caso | Descripción | Prueba | Resultado |
|---|---|---|---|
| GD-1 | Real por mes P80/2025/M1-6 vs valores públicos del PR#3 | I1 (8 checks) | 6/6 + total 3.876.910,84 exactos |
| GD-2 | Población SQL P80/2025/M1-6 por subelemento | I2 (4 checks) | 20 grupos; 81047=45.563,01 n=32; los 19 del render=3.831.347,83; 81001=78.831,11 |
| Visibilidad 81047 | El subelemento sin clasificar no se oculta | U4/U5/I2b | Estado `SubgroupPending` visible; buckets con aviso |
| Período 13 | Cierre nunca mezclado | U2/I3 | API jamás lo devuelve; agregado lo excluye por defecto |
| Paginación | Páginas sin solapes con ORDER BY determinista | I4 | 100 filas/página; clave completa sin intersección |
| Cancelación | Consulta cancelable | I5 | `OperationCanceledException` respetada |
| Trazabilidad | Evidencia por fila | I7 | fuente+proceso+regla en el 100 % de filas |
| Coherencia | Desviación=Plan−Real interno | I7 | ✔ al céntimo |
| Integridad | Sin escrituras en la base | I9 + suite Core T13 | total estable 57.298 grupos |

**Clasificación de resultados** (misión 6.4): `ExactMatch` / `WithinTolerance` / `ExplainedByClassification` / `UnexplainedDifference` / `InsufficientSource` (enum `ValidationState`, usado por el validador U8).

## 5. Condiciones de aceptación del READINESS_005 → cumplimiento

| Condición (doc. misión 005) | Estado |
|---|---|
| 1. Fuente SQL identificada | ✔ `dbo.AsaldoCtacentro` (login de solo lectura del usuario; sin credenciales en código) |
| 2. Consultas de lectura controladas | ✔ SELECT fijos, columnas explícitas, sin `SELECT *` productivo |
| 3. Filtros definidos | ✔ Partida, Año, Meses, Área, CC, Subelemento (por parámetros) |
| 4. Granularidad consistente | ✔ clave de 7 campos, decimal, umbral 0,005 |
| 5. Signo/moneda | ✔ tal cual la vista; CUP única; sin conversión |
| 6. Período 13 | ✔ excluido por defecto; modo explícito documentado |
| 7. Mapeo áreas/CC | ✔ ClasifCC + bucket «Sin clasificar» visible |
| 8. Reproducibilidad | ✔ suite completa contra laboratorio; GD como regresión permanente |
| 9. Casos dorados conservados | ✔ GD-1/GD-2 integrados en la suite con valores públicos |
| 10. Trazabilidad | ✔ `Evidence` por fila + `IQueryTrace` |

## 6. UX (misión Fase E)

- Nivel básico: módulo en la barra lateral («📊 Plan vs Real»), filtros comprensibles (año, partida, área, meses marcables), tarjetas de resumen (Plan/Real/Desviación/Grupos), tabla con columnas de negocio, aviso de pendientes de clasificación, mensajes de estado claros, exportación Excel/CSV.
- Nivel avanzado (futuro): configuración de dimensiones/medidas sobre el mismo caso de uso (el contrato ya lo permite); exploración de evidencia por fila (pendiente de UI, los datos ya viajan en `PlanRealRow.Evidencia`).
- Async con cancelación: la UI nunca se bloquea (comandos deshabilitados durante consultas; `CancellationToken`).
- **Limitación declarada:** compilación y enlaces verificados en Linux (`EnableWindowsTargeting`); la ejecución visual requiere Windows (pendiente de verificación del propietario).
