# Expediente de arquitectura — DataExtractor

Documentos generados en la FASE 0 (ingeniería inversa del Excel principal `02-GE.xlsm`) y FASE 1 (auditoría de DataExtractor) más la propuesta de arquitectura (FASES 2-8), la misión DB-REVERSE-002 (base de pruebas real) y el documento rector de visión del producto. Rama de trabajo: `docs/expediente-plataforma-001`, creada desde la referencia verificada `fix/arranque-conexiones` @ `78d9931`.

**Documento rector: [PRODUCT_VISION.md](PRODUCT_VISION.md)** — visión estratégica y propuesta de valor del producto. Los documentos 1-17 de este expediente se interpretan subordinados a esa visión.

## Índice

| # | Documento | Contenido |
|---|---|---|
| 1 | [WORKBOOK_INVENTORY.md](WORKBOOK_INVENTORY.md) | Inventario íntegro del libro Excel (31 hojas, 23 conexiones, 37 pivotes, modelo Power Pivot, VBA) y determinación de la naturaleza de `Tabla_srvst_PacoCabrera_AsaldoCtacentro` |
| 2 | [QUERY_CATALOG.md](QUERY_CATALOG.md) | Catálogo de las 8 consultas `dbo.A*` + catálogos + enlaces a libros hermanos, esquemas de salida y dependencias |
| 3 | [FORMULA_CATALOG.md](FORMULA_CATALOG.md) | Reglas empresariales: cálculos en el servidor, medidas del modelo, fórmulas de hoja, reglas VBA y estrategia decimal |
| 4 | [DATA_LINEAGE.md](DATA_LINEAGE.md) | Trazabilidad SQL Server → aterrizaje → modelo → pivotes → informes → correo (diagrama Mermaid) |
| 5 | [WORKFLOWS.md](WORKFLOWS.md) | Procesos operativos reales del propietario (W1-W6) y qué debe heredar la plataforma |
| 6 | [CONNECTION_ANALYSIS.md](CONNECTION_ANALYSIS.md) | Cómo conecta realmente el Excel (SQLOLEDB, credenciales embebidas, sin TLS) y traducción a las modalidades A/B de DataExtractor |
| 7 | [CURRENT_ARCHITECTURE.md](CURRENT_ARCHITECTURE.md) | Estado técnico actual de DataExtractor @ `78d9931`, defectos D1-D3 y divergencia de suite |
| 8 | [TARGET_ARCHITECTURE.md](TARGET_ARCHITECTURE.md) | Monolito modular propuesto (4 proyectos, 8 módulos, `DataSet<T>`, catálogo de consultas inicial) |
| 9 | [UI_DESIGN_SPEC.md](UI_DESIGN_SPEC.md) | Sistema visual profesional (temas claro/oscuro/sistema, chrome de ventana, componentes) |
| 10 | [ROADMAP.md](ROADMAP.md) | Incrementos R0-R9; MVP = flujo real del Excel de punta a punta (desviaciones Plan vs Real) |
| 11 | [ACCEPTANCE_CRITERIA.md](ACCEPTANCE_CRITERIA.md) | Puertas de calidad por fase, metodología de casos dorados y ruta reproducible en Windows |

## Reglas respetadas

- **No** se incluye el libro Excel original, ni exportaciones reales, ni credenciales, ni buzones reales en el repositorio (valores redactados como `[REDACTADO]`).
- No se inventó SQL de los objetos `dbo.A*` ni arquitectura no verificable; lo pendiente está registrado como tal.
- Las misiones documentadas no ejecutan refactorización: solo documentación y diagramas, sin modificar `main`.

## Documentos añadidos por la Misión DATAEXTRACTOR-DB-REVERSE-002 (base de pruebas real)

12. `DATABASE_REVERSE_ENGINEERING.md` — laboratorio SQL 2022 aislado, restauración verificada (HEADERONLY/FILELISTONLY/VERIFYONLY/DBCC), hallazgo refs 3 partes, métricas.
13. `SQL_OBJECT_CATALOG.md` — los 8 objetos `dbo.A*`: tipo real (VIEW), definiciones, genealogía A1→A2→A3, columnas, riesgos para el QueryCatalog.
14. `CLASSIFIER_MAPPING.md` — estado real de CATCAreas/ClasifCC/ClasfSubelementos (datos en el libro), mapeo Columna1-18 verificado, modelo Calendar.
15. `PLAN_REAL_RECONSTRUCTION.md` — BDPlan.Key demostrada (2664/2664), medidas DAX, paridades exactas (Desviaciones, ComparacionAB, Plan vs Real end-to-end), reglas de negocio extraídas.
16. `STACK_EVALUATION.md` — WPF/.NET 10 vs WinUI 3 vs Avalonia con fuentes oficiales (dic-2026), decisión ratificada: conservar WPF.
17. `TEST_DATABASE_RUNBOOK.md` — guía reproducible del laboratorio + casos dorados de regresión anonimizados.

Correcciones aplicadas a los documentos 1-11: dirección de dependencias (Domain aislada), PagedResult/streaming + metadatos + caché explícita, QueryCatalog solo consultas aprobadas, suite de consola documentada con comando real y exit code, eliminación del fallback Base64 (regla + pruebas P-SEC), clasificadores declarados presentes en el libro.

## Documento rector: visión estratégica del producto

18. `PRODUCT_VISION.md` — visión estratégica y propuesta de valor de DataExtractor: propósito del producto (plataforma modular de inteligencia, planificación, análisis y gestión empresarial que complementa a VERSAT), principio «los datos deben generar valor», planificación empresarial flexible, analítica/KPI/dashboards/reportes, extensión hacia costos y contabilidad (gestión de costos, motor de validaciones contables, operaciones contables asistidas), dos niveles de experiencia (modo guiado y modo avanzado sobre el mismo motor), principios arquitectónicos obligatorios, desarrollo por etapas y criterio definitivo de éxito. Incluye la correspondencia entre cada área de la visión y los documentos 1-17 del expediente (§10). Todo el expediente se interpreta subordinado a esta visión.
