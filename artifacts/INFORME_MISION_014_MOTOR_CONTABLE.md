# INFORME MISIÓN 014 — Motor contable, clasificador jerárquico y catálogo unificado de KPI/Cuadres

- **Rama:** `feat/motor-contable-014` · **SHA base:** `dc8b871`
  (extremo del **PR #8, que sigue ABIERTO** → rama derivada de su estado
  actual, dependencia documentada; el PR de esta misión se abre APILADO
  sobre esa rama y GitHub lo reorientará a `main` al fusionarse el PR #8).
- **Veredicto: MISIÓN 014 — COMPLETADA** en motor, catálogo, integración y
  pruebas (incluidas las Pruebas A–F contra SQL directo). Sin fusionar nada.

## 1. Estado inicial del repositorio

| Comprobación | Resultado |
|---|---|
| PR #8 | open, merged=False, head `dc8b871` (API) |
| Base de la rama | `feat/motor-contable-014` desde `dc8b871` (013) |
| Entorno cloud | reciclado otra vez; reconstruido (SQL Server 2022 sin root, backup SHA-256 idéntico, `PacoCabrera` 1429 tablas, `dataextractor_ro` solo lectura) |

## 2. Inspección de la fuente (antes de programar, misión §10)

- **Años 2019–2026**; `Cierre de Ejercicio` presente en 2019–2025 (**2026
  abierto: 0 cierres** — correcto).
- **Códigos de longitud variable**: 3 a 20 dígitos (medido), con espacios
  finales en algunos (p. ej. `6992␣␣␣␣9`) → se tratan como TEXTO y se
  recortan sin perder dígitos.
- **Semántica de los cierres (hallazgo documentado)**: `cierre(N) =
  −Σ ordinarios(N)` — verificado con exactitud decimal en 7000050
  (cierre 2021 = +91 782 423,24 = −ordinarios 2021) y 9000020 (cierre 2019 =
  +23 613 195,42). Con la regla 5.1 confirmada por el usuario, los saldos
  coinciden exactamente con el cálculo de Excel/SQL.
- `con_cuentanat` interna: naturaleza ∈ {1, −1} mezclada por prefijo
  (referencia adicional disponible, no usada como regla).

## 3. Arquitectura implementada

`src/DataExtractor.Core/Contabilidad/` (independiente de SQL, UI y Dashboard):

| Componente | Archivo | Responsabilidad |
|---|---|---|
| NomencladorOficial | `NomencladorOficial.cs` | 234 rangos + 264 subcuentas de la Resolución 494/2016 (OCR de la Gaceta, 64 págs), versión "494/2016", solo lectura |
| AccountingClassificationEngine + ClasificadorEmpresarial | `Clasificador.cs` | clasificación/naturaleza/tipo por capas: empresarial (JSON) > oficial > prefijo configurable |
| ConstructorJerarquia + NavegacionJerarquia | `Jerarquia.cs` | padres virtuales, niveles intermedios configurables, agregación de registros UNA vez |
| MotorSaldos + DatosContables | `MotorSaldos.cs` | reglas 5.1/5.2/5.3, inicio histórico dinámico y corregible, series mensuales |
| CatalogoComponentes + EvaluadorComponentes | `Componentes.cs` | catálogo unificado KPI/Cuadre, expresión CONTROLADA tipada, estados/tolerancia/severidad/frecuencia, evaluación individual §7.2, persistencia JSON versionada |
| MotorContableSql | `MotorContableSql.cs` | UNA consulta agregada (15 722 filas medidas) + detalle paginado; solo lectura |

UI (App): `CatalogoComponentesView` (crear/editar/duplicar/desactivar/
eliminar/restaurar/previsualizar/añadir), widgets de componente en
`DashboardsView` (tarjeta KPI con variación; cuadre con estado agregado y
detalle individual), `DetalleComponenteView` (drill-down por cuenta →
registros paginados → CSV), sección de componentes en el editor,
`InstanciaWidget.ComponenteId` (compatible con plantillas v2 de la 013).

## 4. Reglas contables implementadas (confirmadas por el usuario)

| Regla | Implementación | Verificación |
|---|---|---|
| 5.1 Reales 1–7: cierres históricos anteriores + ordinarios del ejercicio | `MotorSaldos.SaldoReal` | Prueba B: 7/7 cuentas exactas a 2022/09 vs SQL |
| 5.2 Nominales 8–9: ordinarios del ejercicio SIN cierre | `AcumuladoNominal` | Prueba A: 900·2022 = −175 931 098,07 ≡ SQL (signo conservado) |
| 5.3 Memorándum: neto = 0 configurable | cuadre `cuadre-memorandum` con tolerancia | Prueba D: 2022 cumple (0,00); 2026/11 INCUMPLE −1 357,08 (incidencia real del año abierto) |
| Inicio histórico dinámico | min(ejercicio) de los datos, corregible | Prueba F: base que empieza en 2022 (y sintético 2027) calcula sin años fijos |
| Signos originales | nunca invertidos | Prueba A + sintético (−100,50 permanece) |
| Jerarquía §4 | padres virtuales, agregación única | Prueba C: 700/725/731 ≡ SQL; total árbol ≡ Σ registros (sin doble contabilización) |
| 710–799 individual §7.2 | `ModoCuentaIndividual` | Prueba E: 6 cuentas por separado ≡ SQL (sintético: 731 cumple y 725 incumple separados) |

**Clasificación** (misión §3.1): 0 memorandum (configurable), 1–7 reales,
8 deudoras, 9 acreedoras — con el nomenclador oficial como referencia de
naturaleza (la 900 = Ventas 50.2 = Acreedora; naturaleza ≠ signo).

## 5. Plantillas disponibles (misión §7)

| Tipo | Nombre | Contenido |
|---|---|---|
| Cuadre | Cuadre general de cuentas de memorándum | SUM(0*) = 0, mensual, detalle por cuenta/subcuenta |
| Cuadre | Control de saldo mensual de cuentas 710–799 | individual por cuenta, severidad crítica |
| KPI | Evolución de cuenta 900 | acumulado + mensual + variación (regla nominal) |
| KPI | Evolución de saldos reales | histórico (regla 5.1), navegable por jerarquía |
| KPI | Resultado acumulado de cuentas nominales | 8/9 sin cierre |

Todas duplicables; los componentes derivados no cambian al modificarse la
plantilla (copias independientes, versión propia).

## 6. Pruebas ejecutadas y resultados exactos

| Suite | Resultado |
|---|---|
| `motor` (Pruebas A–F + clasificación + KPI) | **14 OK · 0 FALLOS** |
| `sintetico` (signos, jerarquía, niveles, inicio 2027, tolerancias, estados, capas, catálogo) | **15 OK · 0 FALLOS** |
| **Regresión completa 011+012+013+014 (`todo`)** | **395 OK · 0 FALLOS** (exit 0) |
| Plataforma / T1–T13 | **213 OK** / **52 OK** |
| Build Linux Debug+Release | **0 errores** |
| **CI Windows del PR (SHA `4b13b57`)** | **build SUCCESS** (run 52394532638) · **smoke SUCCESS exit 0** (run 52394532626) — §17 completa: 6 aserciones 014-AV OK con 3 capturas PNG reales |

## 7. Comparación con Excel (misión §10, §ENTREGA 8)

El «Excel» de referencia se materializa como SQL directo independiente (el
mismo procedimiento validado en las misiones 011–013):

- **Prueba A**: 900·2022 = **−175 931 098,07** (sistema ≡ SQL; el signo
  negativo se conserva, misión §5.2).
- **Prueba B**: a 2022/09, siete cuentas (034, 101, 700, 810, 900, 999, 600)
  coinciden CIERRES+ORDINARIOS componente a componente (`CierresAnteriores`
  y `OrdinariosDelEjercicio` del motor ≡ las dos subconsultas SQL).
- **Prueba C**: 700 = −103 147,26 · 725 = +267 319,51 · 731 = +2 006 131,25
  (agregando descendientes) ≡ SQL; total general ≡ Σ registros.

## 8. Rendimiento (misión §13)

Carga del modelo **1 486 ms** (una consulta, 15 722 filas — nunca los 87 142
registros); evaluación de componentes **2–16 ms**; jerarquía completa **19 ms**
(154 generales, 688 nodos); serie mensual **11 ms**; cancelación observada;
errores SQL controlados. Estrategia: una consulta compartida + evaluación en
memoria + reutilización del modelo en toda la sesión de dashboard.

## 9. Evidencias visuales (misión §ENTREGA 10)

- CI Windows (smoke §17): capturas REALES del catálogo de componentes y del
  editor controlado en Dark (ver §10 tras el push; PNG validados).
- Capturas con datos (componentes evaluando contra la base) requieren SQL
  Server en el equipo: el mismo procedimiento reproducible de la 013
  (INFORME_MISION_013 §11) aplica — declarado, no simulado.

## 10. CI Windows del PR (verificado, verde)

Build (Debug+Release) + smoke con la sección [17] nueva: catálogo visible con
las **5 plantillas confirmadas por UIA**, editor controlado de componentes que
abre (crear Cuadre desde cero, guardar/cancelar), vuelta a la galería y 3
capturas PNG reales en Dark. Evidencia: `ci_windows_smoke_014.txt`. Nota de
calidad: la primera corrida del smoke detectó una ambigüedad UIA (dos botones
«Abrir dashboard…» con nombres prefijo tras el guardado de la copia en §16);
resuelta moviendo el acceso al catálogo a la cabecera de la galería — mejora
de UX y prueba más simple (commits `94a970f` y `4b13b57`).

## 11. Archivos principales

**Core:** `Contabilidad/{NomencladorOficial, Clasificador, Jerarquia,
MotorSaldos, Componentes, MotorContableSql}.cs` (nuevo).
**App:** `Views/{CatalogoComponentesView, DetalleComponenteView}.cs` (nuevos),
`Views/DashboardsView.xaml.cs`, `Views/DashboardEditorView.cs`,
`Dashboards/SistemaPlantillas.cs` (ComponenteId).
**CI:** `ci/wpf-ui-smoke.ps1` (§17). **Tests:** `SqlValidation/Program.cs`
(fases motor/sintetico). **Docs:** `docs/MOTOR_CONTABLE.md`,
`docs/decisions/ADR-006-MOTOR-CONTABLE-CLASIFICADOR.md`, roadmap, historial,
READMEs, este informe.

## 12. Limitaciones pendientes y riesgos

1. **Nomenclador por OCR**: acentos simplificados y erratas posibles en los
   234 rangos/264 subcuentas; validación con el documento original pendiente
   del propietario (misión §3.3 — no se convierten supuestos en reglas).
2. Interpretación contable de todos los resultados: responsabilidad del
   propietario; las pruebas demuestran coincidencia con las reglas
   confirmadas, no significado contable.
3. El cuadre de memorándum usa la regla real (saldo a año/mes); una lectura
   de «neto histórico bruto» requeriría un componente personalizado
   (documentado en MOTOR_CONTABLE.md §9.4).
4. La edición de componentes desde el propio editor de dashboards y la
   importación/exportación de componentes quedan para la 015 (roadmap).
5. Dependencia apilada: el PR contiene los commits de la 013 hasta que el
   PR #8 se fusione (reorientación automática de GitHub).

## 13. Commits

1. `ea3d672` — feat(014): motor contable completo (Core + UI + fases de prueba).
2. `d7e4c7c` — docs+ci(014): smoke §17, MOTOR_CONTABLE, ADR-006, roadmap,
   historial, READMEs, evidencias y este informe.
3. `94a970f` — fix(ci-014): §17 abre la copia persistida (ambigüedad UIA).
4. `4b13b57` — fix(ci-014): §17 abre el catálogo desde la galería (botón
   nuevo en su cabecera; mejora de UX + VolverADescribeDetalle corregido).
5. cierre — informe con el CI verificado.

## 14. Riesgos identificados

- OCR del nomenclador (mitigado: procedencia documentada y validación
  pendiente explícita).
- Doble contabilización (mitigado por diseño: agregación solo en hojas +
  Prueba C que compara el total del árbol con Σ registros).
- Regresión (mitigada: suites completas re-ejecutadas en verde).
