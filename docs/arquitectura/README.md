# Expediente de arquitectura — DataExtractor

Documentación de referencia del producto: ingeniería inversa del Excel principal `02-GE.xlsm` (misión PLATFORM-001), ingeniería inversa con base de pruebas real (misión DB-REVERSE-002), visión estratégica del producto (documento rector) y revisión de consistencia documental (misión DOC-CONSISTENCY-003). Rama de trabajo: `docs/expediente-plataforma-001`, creada desde la referencia verificada `fix/arranque-conexiones` @ `78d9931`.

**Documento rector:** [PRODUCT_VISION.md](PRODUCT_VISION.md) (doc. 18). El resto del expediente se interpreta subordinado a la visión; la visión, a su vez, no invalida las restricciones obligatorias de seguridad, integridad, privacidad, permisos y criterios de aceptación (ver PRODUCT_VISION §10.1).

## Índice (18 documentos numerados + este índice = 19 archivos)

| # | Documento | Contenido |
|---|---|---|
| 1 | [WORKBOOK_INVENTORY.md](WORKBOOK_INVENTORY.md) | Inventario íntegro del libro Excel (31 hojas, 23 conexiones, 37 pivotes, modelo Power Pivot, VBA) y determinación de la naturaleza de `Tabla_srvst_PacoCabrera_AsaldoCtacentro` |
| 2 | [QUERY_CATALOG.md](QUERY_CATALOG.md) | Catálogo de las 8 consultas `dbo.A*` (todas VIEW — verificadas) + catálogos + enlaces a libros hermanos (dependencias de refresco), esquemas de salida y dependencias |
| 3 | [FORMULA_CATALOG.md](FORMULA_CATALOG.md) | Reglas empresariales: cálculos en el servidor, medidas del modelo (DAX recuperado), fórmulas de hoja, reglas VBA y estrategia decimal |
| 4 | [DATA_LINEAGE.md](DATA_LINEAGE.md) | Trazabilidad SQL Server → aterrizaje → modelo → pivotes → informes → correo (diagrama Mermaid) |
| 5 | [WORKFLOWS.md](WORKFLOWS.md) | Procesos operativos reales del propietario (W1-W6) y qué debe heredar la plataforma |
| 6 | [CONNECTION_ANALYSIS.md](CONNECTION_ANALYSIS.md) | Cómo conecta realmente el Excel (SQLOLEDB, credenciales embebidas, cadena sin cifrado solicitado — estado del tráfico no comprobado), distinción dependencia de refresco vs datos ya almacenados, y traducción a las modalidades A/B |
| 7 | [CURRENT_ARCHITECTURE.md](CURRENT_ARCHITECTURE.md) | Estado técnico actual de DataExtractor @ `78d9931`, defectos D1-D3 y divergencia de suite |
| 8 | [TARGET_ARCHITECTURE.md](TARGET_ARCHITECTURE.md) | Monolito modular propuesto (4 proyectos, 9 módulos, `PagedResult<T>`/streaming + `ExecutionMetadata`, catálogo de consultas inicial) |
| 9 | [UI_DESIGN_SPEC.md](UI_DESIGN_SPEC.md) | Sistema visual profesional (temas claro/oscuro/sistema, chrome de ventana, componentes) |
| 10 | [ROADMAP.md](ROADMAP.md) | Incrementos R0-R9; MVP = flujo real del Excel de punta a punta (desviaciones Plan vs Real) |
| 11 | [ACCEPTANCE_CRITERIA.md](ACCEPTANCE_CRITERIA.md) | Puertas de calidad por fase, criterios de seguridad (P-SEC), metodología de casos dorados y ruta reproducible en Windows |
| 12 | [DATABASE_REVERSE_ENGINEERING.md](DATABASE_REVERSE_ENGINEERING.md) | Laboratorio SQL 2022 aislado, restauración verificada (HEADERONLY/FILELISTONLY/VERIFYONLY/DBCC), hallazgo refs 3 partes, métricas |
| 13 | [SQL_OBJECT_CATALOG.md](SQL_OBJECT_CATALOG.md) | Los 8 objetos `dbo.A*`: tipo real (VIEW), definiciones, genealogía A1→A2→A3, columnas, riesgos para el QueryCatalog |
| 14 | [CLASSIFIER_MAPPING.md](CLASSIFIER_MAPPING.md) | Estado real de CATCAreas/ClasifCC/ClasfSubelementos (datos en el libro), mapeo Columna1-18 verificado, modelo Calendar y validación masiva con sus cifras exactas |
| 15 | [PLAN_REAL_RECONSTRUCTION.md](PLAN_REAL_RECONSTRUCTION.md) | BDPlan.Key demostrada (2.664/2.664), medidas DAX, paridades exactas (Desviaciones 6/6 y 20/20, ComparacionAB 11.235, Plan vs Real end-to-end), reglas de negocio extraídas |
| 16 | [STACK_EVALUATION.md](STACK_EVALUATION.md) | WPF/.NET 10 vs WinUI 3 vs Avalonia con fuentes oficiales (dic-2026), decisión ratificada: conservar WPF |
| 17 | [TEST_DATABASE_RUNBOOK.md](TEST_DATABASE_RUNBOOK.md) | Guía reproducible del laboratorio + casos dorados de regresión anonimizados (GD-1..GD-4) |
| 18 | [PRODUCT_VISION.md](PRODUCT_VISION.md) | **Documento rector.** Visión estratégica y propuesta de valor: plataforma modular de inteligencia, planificación, análisis y gestión empresarial; jerarquía frente a restricciones obligatorias (§10.1) |

## Reglas respetadas

- **No** se incluye el libro Excel original, ni exportaciones reales, ni credenciales, ni buzones reales en el repositorio (valores redactados como `[REDACTADO]`).
- No se inventó SQL de los objetos `dbo.A*` ni arquitectura no verificable; lo pendiente está registrado como tal.
- Ninguna misión de documentación ejecuta refactorización ni toca `main`; los cambios de código van en ramas propias (R0+).

## Correcciones aplicadas por la misión DB-REVERSE-002 (docs 1-17, histórico)

Dirección de dependencias (Domain aislada), `PagedResult<T>`/streaming + `ExecutionMetadata` + caché explícita, QueryCatalog solo consultas aprobadas, suite de consola documentada con comando real y exit code, eliminación del fallback Base64 **como decisión y requisito** (implementación pendiente, P-SEC-1..3), clasificadores declarados presentes en el libro.

## Revisión DATAEXTRACTOR-CONTINUATION-005 (estado actual)

Auditoría de procedencia Power Pivot, reconciliación residual y cierre técnico. Sin cambios de código. Hallazgos integrados:

1. **Procedencia demostrada**: los 37 pivotes del libro leen el **modelo de datos interno** (`ThisWorkbookDataModel`; 44 caches `external` con recordCount=0), no SQL en tiempo real ni la hoja `BDCont`. Refresco de pivotes demostrado: **13/03/2026 13:01–13:04**. La fecha de importación de la tabla de hechos al modelo **no es demostrable** con la evidencia disponible.
2. **DataMashup recuperado** (corrige a 002/003): la parte existe en `customXml/item41.xml`; el M visible define 3 consultas de dimensiones (OP, Areas, Subgrupos) sobre ListObjects del propio libro — la tabla de hechos del modelo quedó **congelada** respecto al M actual.
3. **Dimensiones de BDCont verificadas**: ListObject A1:R83635 (18 col) ≠ nombre definido `BDCont!$A$1:$O$83634` (15 col); 50.196 filas materializadas; **25.904 filas de cola contiguas** (r57731–r83634) de un aterrizaje antiguo de 83.634; no una «muestra del 31 %»; vista 100 % CUP; fecha de instantánea no demostrable (el «feb-2026» era una inferencia).
4. **GD-2 con denominadores inequívocos**: render del pivote **19 grupos, 19/19 exactos** (importe y StdDev) frente a SQL; **población SQL del bloque: 20 grupos** — el 81047 (CONTINGENCIA, 45.563,01, n=32) no aparece en el render porque la dimensión CatSubgrupos del libro no lo mapea. Bloque mensual GD-1 6/6 y total 3.876.910,84 exactos.
5. **Estado de las 433 residuales**: estructura demostrada (importes ausentes de las 87.142 filas SQL actuales; 583 importes únicos; grupos ausentes de todo el SQL), **causa operativa NO DETERMINADA** — las tablas de traza del respaldo están vacías (gen_traza_History=0, gen_acc_system_History=0). No se atribuyen a ediciones de asientos sin evidencia.
6. **Dictamen Plan vs Real actualizado** (doc 15 §7): fuente Real VALIDADA CON LIMITACIONES; MVP contra la vista SQL; bloqueados los agregados del histórico desde la hoja del libro y la atribución de las 433.
7. **Seguridad**: credenciales de producción del libro documentadas como redactadas en el expediente (valores nunca publicados); scripts de reproducción saneados (variables de entorno, sin secretos) en la carpeta de la misión 005; laboratorio SQL detenido de forma limpia y verificada al cierre.

## Revisión DATAEXTRACTOR-CONTINUATION-004 (histórico)

Auditoría documental definitiva y reconciliación de las 1.847 diferencias: reproducidas exactamente (6/6 contadores), 1.414 (76,6 %) subconjunto exacto y 433 (23,4 %) con importes ausentes del SQL actual; casos dorados re-verificados desde SQL; dictamen VALIDADA CON LIMITACIONES; defecto residual de 003 (frase Expr1) corregido. *Precisado por 005: la caracterización «caché ~31 % refrescada en feb-2026» fue sustituida por «cola de un aterrizaje antiguo, fecha no demostrable»; «20/20» precisado a 19/19-render (población SQL 20).*

## Revisión DATAEXTRACTOR-DOC-CONSISTENCY-003 (histórico)

Auditoría final de coherencia documental antes de la fusión del PR #3. Sin cambios de código. Correcciones aplicadas:

1. **Puerto SQL Server** (doc 6): no se asume 1433 — instancia/puerto no identificados; a verificar en el servidor o con conexión validada.
2. **TLS** (doc 6 §1.1): la cadena no solicita cifrado; negociación efectiva y `Force Encryption` del servidor no inspeccionados — ningún estado del tráfico real se presenta como hecho.
3. **Libros hermanos** (docs 1, 6): son **dependencia de refresco**, no requisito de disponibilidad — CATCAreas, ClasifCC, ClasfSubelementos y BDPlan están físicamente en 02-GE.xlsm.
4. **Preguntas resueltas retiradas** (docs 2, 6, 10): los 8 `dbo.A*` son VIEW (verificado); mapeo Columna1-18 y BDPlan.Key resueltos; definiciones SQL ya disponibles para R2.
5. **Paridades con cifras alineadas** (docs 12, 15): 6/6 meses (GD-1), 20/20 grupos de subelemento (GD-2), 11.235 líneas ComparacionAB (GD-3), GD-4 fila exacta — «8/8» reservado a los 8 objetos catalogados como VIEW.
6. **Ortografía** (doc 12): `AADisponta` → `ADisponta`.
7. **Estado de las correcciones de seguridad** (docs 6, 8, 11): desglose explícito defecto detectado / decisión de diseño / criterio de aceptación / implementación pendiente / prueba no ejecutada. El fallback Base64 **sigue presente** en el código vigente.
8. **Validación masiva honesta** (doc 14): 13.530 claves emparejadas, 1.847 con importe agregado distinto, 5.006 solo-Excel — los casos dorados cuadran exactos; el histórico completo requiere reconciliación por clave antes de uso analítico.
9. **Vision rectora** (doc 18 §10.1): la visión no invalida restricciones obligatorias; ante tensión, alternativa que preserve ambas y compromiso documentado.
10. **Contratos técnicos** (docs 8): referencias `DataSet<T>` corregidas a `PagedResult<T>`/streaming según las definiciones reales de la corrección B.
