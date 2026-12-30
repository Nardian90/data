# MISIÓN 001 — AUDITORÍA FORENSE Y ESPECIFICACIÓN DE PORTABILIDAD
## Fichas de Costo: ADNegocio (Costpro) → DataExtractor

**Fecha:** 2026-12-29 · **Modalidad:** READ-ONLY / AUDIT ONLY (ningún repositorio modificado, sin commits, sin ramas, sin PR) · **Modelo:** GLM 5.4

> Leyenda: **[HV]** HECHO VERIFICADO en código · **[DNV]** DOCUMENTADO PERO NO VERIFICADO · **[HIP]** HIPÓTESIS · **[REC]** RECOMENDACIÓN · **[DP]** DECISIÓN PENDIENTE DEL PROPIETARIO · **[PVN]** PENDIENTE DE VALIDACIÓN CONTABLE Y NORMATIVA.

---

## 1. RESUMEN EJECUTIVO

**Qué existe.** ADNegocio contiene un módulo de Fichas de Costo real y operativo en el terminal (`src/components/views/terminal/views/cost_sheet/`, ~55 archivos, ~26 000 líneas) sobre un motor declarativo propio (`src/lib/cost-engine/`, 3 584 líneas), 13 plantillas de sistema en código, 5 anexos (I–V), exportación PDF en varios formatos (uno llamado `res148`), importación CSV/XLSX de anexos, generación masiva, solver de objetivo, IA y tres implementaciones paralelas que comparten motor pero no contrato (`cost-sheets` del terminal, `product-cost-sheets` de inventario y la demo `public/fc/FC.html`).

**Qué se ha descubierto.** El motor es reproducible, pero su precisión decimal es solo parcial (todo valor pasa por `double`; la aritmética de fórmulas la ejecuta mathjs en doble precisión), las referencias son posicionales, los errores de fórmula se convierten en 0 sin bloquear, los ciclos se «resuelven» por amortiguación, el tipo semántico y las tasas (14 %, 5 %, 9,09 %, 30 %, 10 %) están cableados a los ids de la plantilla estándar, la generación masiva usa un segundo mapeo divergente, y **no existe en el repositorio ninguna cita al texto de la Resolución 148/2023**: todo lo «normativo» son afirmaciones internas. En DataExtractor (WPF/.NET 10, 11 proyectos, ~21 500 líneas) no hay contenedor DI, el registro de módulos es ceremonial, la navegación se construye a mano con índices frágiles, un test exige exactamente 7 ítems de navegación, no existe ningún grid editable ni librería PDF, y la sola lectura de SQL es por convención.

**Viabilidad.** La portabilidad es **VIABLE CON CONDICIONES**: el valor funcional (métodos de cálculo, lenguaje de fórmulas controlado, anexos, plantillas, validaciones, exportación) es trasladable con una reimplementación nativa en C# (`decimal`, parser de lista blanca, referencias por id estable), pero **no deben copiarse** el mapeo UI→motor actual, el resumen por tipo semántico, el mapeo de la generación masiva ni las reglas cableadas a ids; y las tasas/coeficientes deben quedar como parámetros configurables marcados **PENDIENTE DE VALIDACIÓN CONTABLE Y NORMATIVA** hasta que el propietario aporte el texto de la resolución.

**Límites de esta auditoría.** La capa de interfaz de ADNegocio (modos de trabajo, teclado, copiar/pegar, accesibilidad) quedó **solo parcialmente verificada** (ver §3.7–3.8); el contenido interno de `FC.html` y el texto de la Resolución 148/2023 no se inspeccionaron.

---

## 2. ESTADO REAL DE AMBOS REPOSITORIOS

### 2.1 Entorno de trabajo (preflight)
- **[HV]** El entorno SÍ fue reciclado respecto a la sesión anterior: no existe `/home/z/my-project/Costpro`, PM2 no está instalado (`pm2: command not found`), uptime del contenedor 4 h 41 min. Bun 1.3.14, Node 24, git 2.47.3 y ripgrep sí están; dotnet no.
- **[HV]** Disco disponible al inicio: 526 MB (97 % ocupado) → obligó a un clon parcial de Costpro.
- **[HV]** Copias de trabajo aisladas y de solo lectura: `/tmp/audit/Costpro` (clon `--depth 1 --filter=blob:none` con sparse-checkout de `src/ supabase/ e2e/ knowledge/ scripts/ .github/` y `*.md` de `docs/` y `audit-evidence/`; 6 548 archivos, 136 MB) y `/tmp/audit/data` (clon completo, 263 archivos). Ambos con `git status` limpio y **cero tokens en `.git/config`** (se clonó sin credenciales porque ambos repos son públicos).
- **[HV]** No se ejecutó ningún código de los repositorios (ni node/bun/dotnet); toda la evidencia es estática (lectura de código, `rg`, API de GitHub).

### 2.2 ADNegocio / Costpro (origen)
- **[HV]** `Nardian90/Costpro`, rama por defecto `main`, HEAD **`4c3915f4fca4`** (2026-12-29T01:08:48Z, «Merge pull request #1918 … ADNEGOCIO-ARCH-GW-F8-SERVICEROL»). Lenguaje TypeScript. Últimos commits centrados en arquitectura «gateway F8» (comisiones/pagos), no en Fichas de Costo.
- **[HV]** Árbol HEAD: 10 857 archivos, 440 MB, de los cuales `audit-evidence/` 224,8 MB y `docs/` 146,7 MB (evidencias PNG/WebM); `src/` 24,8 MB (2 291 archivos); `supabase/` 10,6 MB.
- **[HV]** Más de 100 ramas remotas; varias históricas del módulo: `feat/cost-engine-declarative-…`, `fix/cost-engine-logic-and-references-…`, `fix/annex-shorthand-total-zero-…`, `feature/cost-sheet-auto-adjustment-coefficient-…`, `feature/pdf-export-formats-res148-…`, `feat-cost-sheet-massive-gen-…`, `bug-en-plantillas-secciones-a864b`.
- **[HV]** Workflows activos: CI, Daily AI System Audit, E2E Aislado (CostproE2E), Exchange rates capture, Security CI Gate, SQL Security Gate, Test Coverage.
- **[HV] Hallazgo de seguridad (fuera del alcance del módulo pero relevante):** el repositorio es **público** (`private: false` en la API). Existe una rama cuyo nombre tiene el formato de una clave de API de Google (clave enmascarada) y otra con un identificador numérico de 19 cifras. **[REC]** Revisar y eliminar esas ramas; rotar cualquier credencial que haya circulado (incluido el archivo de prompt de inicio, que contiene credenciales vivas y que NO se ha copiado a este informe).

### 2.3 DataExtractor (destino)
- **[HV]** `Nardian90/data`, rama por defecto `main`, HEAD **`893afef7dba7`** (2026-12-28T22:28:10Z, «Merge pull request #8 from feat/dashboard-functional-maturity-013»). Lenguaje C#.
- **[HV]** El repositorio es **público**, no privado como afirma la misión (`private: false` en la API).
- **[HV]** Árbol HEAD: 263 archivos, 8 MB. Solución `src/DataExtractor.slnx` con 8 proyectos: `DataExtractor.App` (WPF, 6 677 líneas), `DataExtractor.Core` (3 589), `DataExtractor.Modules.Demo` (851), `DataExtractor.Modules.PlanReal` (126), `DataExtractor.Platform.Application` (678), `DataExtractor.Platform.Domain` (251), `DataExtractor.Platform.Infrastructure` (758), `DataExtractor.Platform.Runtime` (257). Tests: `DataExtractor.Tests` (361), `DataExtractor.Platform.Tests` (2 569, un único `Program.cs`), `DataExtractor.SqlValidation` (1 481). Total ≈ 17 000 líneas de C#.
- **[HV]** PR abierto **#10** «MISIÓN 015 — Auditoría adversarial, validación contable y hardening» (`audit/015-adversarial-hardening` → `feat/dashboard-functional-maturity-013`): su contenido NO está en `main` y puede cambiar la capa analítica antes de la MISIÓN 002.
- **[HV]** Ramas remotas: `audit/015-adversarial-hardening`, `docs/expediente-plataforma-001`, `feat/dashboard-functional-maturity-013`, `feat/motor-contable-014`, `feat/wpf-fluent-net10`, `feature/importar-codigo-dataextractor-20261211`, `feature/nucleo-modular-plan-vs-real`, `feature/ux-demo-theme-20261218`, `fix/arranque-conexiones`, `main`, **`rebuild/electron-typescript-v1`**.
- **[HV]** Documentación existente en el repo: `docs/arquitectura/*` (CURRENT/TARGET_ARCHITECTURE, STACK_EVALUATION, ROADMAP, ADR-001…005), `docs/implementacion/*` (ADR_001_NUCLEO_MODULAR, GUIA_MODULOS_001, MODULAR_CORE_DESIGN_001…), `docs/SEGURIDAD.md`, `docs/COMPILACION.md`, `docs/INSTALACION.md`.
- **[HIP]** La existencia de `rebuild/electron-typescript-v1` sugiere un intento de reescritura; la arquitectura autorizada debe confirmarse con los ADR (ver §6 y §12). **[REC]** Que el propietario confirme explícitamente que WPF/.NET es la arquitectura vigente y que la rama Electron está descartada.

---

## 3. ARQUITECTURA FUNCIONAL DE ADNEGOCIO (FICHAS DE COSTO)

### 3.1 Tres implementaciones conviven
| | A. `cost-sheets` (terminal) | B. `product-cost-sheets` (inventario) | C. `FC.html` (MVP demo) |
|---|---|---|---|
| Tabla | `cost_sheets` (global, sin `store_id`; columna `data` JSON) **[HV]** | `product_cost_sheets` (por tienda/producto; `calculated_data` JSONB + `cost_price NUMERIC(12,2)`) **[HV]** | `cost_sheets`, modelo `FC_RES148_2023_V1` |
| Motor | `src/lib/cost-engine` **[HV]** | el mismo motor vía `src/lib/integration/fc-generator-service.ts` **[HV]** | `computeFicha` propio del monolito **[DNV]** |
| Cliente BD | JWT del usuario + RLS **[HV]** | service role + autorización manual **[HV]** | localStorage / propietario **[DNV]** |
| Naturaleza | Módulo operativo real | Fichas por producto | Demo, **no es la aplicación** **[DNV: audit-evidence/GATE1.4/02-ficha-costo-audit.md:7]** |

- **[HV]** `public/fc/FC.html` existe en HEAD (542 503 bytes; monolito externo `Nardian90/fichascosto` v12.10.0 servido byte-exacto, offline-first, con su propio motor). A y C comparten tabla con contratos incompatibles (`src/lib/cost-sheets/document-compatibility.ts:4-40`). A y B no comparten tabla ni contrato.
- **[HV]** El análisis de esta misión se centra en A (módulo operativo), tal como exige la misión.

### 3.2 Inventario de componentes del terminal (evidencia por importaciones)
- **[HV]** Directory `src/components/views/terminal/views/cost_sheet/`: 55 archivos. Uso verificado del motor por importación:
  - `CostSheetView.tsx` (857 l.) → `cost-engine/types`; `CostSheetSummary.tsx` (641) → `solver`, `build-ficha`, `calculateFicha`; `CostSheetAnnexEditor.tsx` (673) → `solver`; `CalculationEditorModal.tsx` (638) → `formula-preview`, `cell-updates`; `ArenaFC.tsx` (1 194) → `shared-mapping`, `build-ficha`; `CostSheetAuditView.tsx` (849) y `CostSheetWizard.tsx` (304) y `assisted/SmartSidebar.tsx` (775) → `validations`; `CostSheetHelpPanel.tsx` → `help-provider`; `FormulaEditor.tsx` (284) → `formula-utils`; `CostSheetCalculator.tsx` → `parser-factory`; `MassiveGenerator.utils.ts` (425) → `calculateFicha`; `CostSheetProblemsPanel`, `ErrorDetailModal`, `CostSheetPdfPreview`, `CostSheetAuditLog` → `types`.
  - Hooks: `src/hooks/logic/useCostSheetCalculator.ts` (305 l.), `useCostSheetActions.ts`, `useCostEngine.ts`, `useCellEditor.ts`, `useScenarioCalculator.ts`.
- **[HIP]** Roles de los demás archivos (por nombre, **no verificados**): `CostSheetTemplateExplorer.tsx` (1 689), `CostSheetFlatTable.tsx` (1 408), `CostSheetNarrative.tsx` (1 133), `CostSheetInteractiveTable.tsx` (787), `CostSheetParallelExpert.tsx` (643), `CostSheetHeaderEditor.tsx`, `CostSheetForm.tsx`, `CostSheetSignatureEditor.tsx`, `CostSheetAnnexes.tsx`, `CostSheetComparisonTable.tsx`, `CostAnalyticsView.tsx`, `CostSheetExportModal.tsx`, `CostSheetSaveAsTemplateDialog.tsx`, `CostSheetMassiveGenerator.tsx`, `MassiveGeneratorForm/Preview`, `CostSheetWizard.tsx`, `GenEasyView.tsx`, `DarianEditor.tsx`, `SteelStructureCalculator.tsx`, `ProductInventoryPicker.tsx`, `CostSheetModeDropdown.tsx`, `UnifiedTabs.tsx`, `CostSheetMainTabs.tsx`, `CostSheetModuleNav.tsx`, `CostSheetSidebarNav.tsx`, `CostSheetNav.tsx`, `CostSheetMasterRing.tsx`, `CostSheetCardView.tsx`, `CostSheetBody.tsx`, `CostSheetQuickMode.tsx`, `ExpertModeAccordion.tsx`, `assisted/{InteractiveCostMap,SvgLayer,SvgNode,ContextualPanel,useSimulation,map-layout,constants}`.
- **[DNV]** Auditoría previa `audit-evidence/GATE1.4/02-ficha-costo-audit.md:66` (2026-09-21): «Arena FC huérfana; Asistido/Informe/Plantillas/Masiva/Estructural ocultos». **[HV]** `ArenaFC.tsx` sigue importando el motor en HEAD; su alcance de navegación no se verificó en esta misión.

### 3.3 Modelo de documento del terminal (`src/types/cost-sheet.ts`) **[HV]**
- `CostSheetData{ id?, name?, version?, metadata?, header, sections[], annexes[], signature, indirectConfig?, footer?, scenarioConfig?, scenarios? }`.
- `header`: `code, name, date, quantity, currency, exchangeRate, targetCurrency, rateDate, rateSource, rateType ('Spot'|'Promedio'|'Cierre'), category, type, resolution, unit, client, elaboratedBy, revisedBy, approvedBy, signature, logo, product_code, production_level, capacity_utilization, sale_price` + campos libres (`[key:string]: any`). Campos de plantilla Reinicio: además `company, organism, union, destination ('servicios')`.
- `sections[{id, label?, rows[]}]`; `rows` anidadas por `children`: `id, label, valorHistorico, vhFormula, value, baseDeCalculoRef|base_ref|baseRef, calculationMethod ('Prorrateo'|'ValorFijo'|'FORMULA'|'ANEXO'|'ANEXO_REF'|'FIJO'|'MANUAL'), totalFormula, formula, isPercent, helpText, note, fuente, unit, metadata, classification, type, coeficiente, um, total`.
- `annexes[{id, title, coefficient, adjustmentColumn, isAdjustmentActive, columns[{key,label,title,formula,type}], data[]}]`; `signature{prepared_by, approved_by}`; `indirectConfig{mode:'coefficient'|'fixed', selectedSections[], baseSection, coefficient, fixedAmount, isSimulation}`; `scenarios` v1–v3 con `values` por fila y `header` parcial; `scenarioConfig{primaryScenarioId, comparisonBaseId}`.
- **[HV]** Identificación: `header.code` (puede ser fórmula `=GET_ANEXO_FILA_DATO("I",1,"code")`), `meta.id = header.code || 'default'` en el motor. Estados de trabajo (borrador/publicada) **no existen** en el modelo del terminal; las plantillas sí tienen `type ∈ system|public|private`.

### 3.4 Flujo de datos, guardado y API **[HV]**
- Cálculo 100 % en cliente con debounce 150 ms (`useCostSheetCalculator.ts:276-289`); store persistido en navegador con hidratación (`cost-sheet-store`, `_hasHydrated`, fallback 800 ms). `isBlocked` = existe algún error CRITICAL (`:212-214`), pero los totales se siguen mostrando.
- `POST /api/cost-sheets/save` (auth + CSRF, 30/min): `costSheetSaveSchema` acepta `updateData: z.record(string, unknown)` **sin validación estructural** (`src/validation/api-schemas.ts:119-124`); recalcula en servidor (`buildEngineFicha` + `calculateFicha`) y guarda el JSON completo en `cost_sheets.data` por propietario (`save/route.ts:157-162, 233-275`). Los anexos se normalizan antes de guardar (`:81-142`).
- `POST /calculate` valida con `FichaJSONSchema` + `validateFicha`; `POST /import-json` solo valida (no persiste); `POST /import-anexo` parsea CSV (papaparse) o XLSX/XLS (`@e965/xlsx`) sin validar `anexoId` contra I–V ni límite visible de tamaño; `POST /export-pdf` usa `z.unknown()+passthrough()`; `POST /ai/chat` depende de nube externa (Gemini `gemini-2.5-flash` o GLM `glm-4.5-flash`, BYOK).
- Plantillas: `cost-sheet-templates` (crear/editar/duplicar cualquier autenticado; publicar/despublicar/cambio de tienda solo `admin|superadmin`), `store-cost-templates` (una plantilla activa por tienda, `pdf_format` por defecto `res148`), 13 plantillas de sistema en código (`src/lib/data/*.ts`, registro `TEMPLATE_REGISTRY` en `fc-generator-service.ts`).
- Permisos **[HV]**: cualquier autenticado crea/edita sus fichas; un admin no edita fichas ajenas. En inventario, el rol `costo` está admitido por RLS y handlers pero **[HIP]** bloqueado por el wrapper `withRole('encargado')` (`src/lib/roles.ts:49, 91-115`).

### 3.5 Anexos — motor **[HV]** (`shared-mapping.ts:300-419`)
- Coeficiente de simulación (`isAdjustmentActive`) aplicado a la columna de ajuste: `PRECIO UNITARIO`, `NORMA DE CONSUMO`, `HORAS MENSUALES` (por defecto para el anexo `II`), `TARIFA $/H`, `CANT. OBREROS`, `VALOR`, `IMPORTE`, `AMBOS` (raíz cuadrada repartida entre precio y norma); por defecto `PRECIO UNITARIO`.
- Total automático `norma × precio` (Decimal, 2 decimales) cuando el coeficiente ≠ 1 o el total es 0; fórmulas por columna y fórmulas manuales `=…` evaluadas por sustitución de texto (claves de fila, `header('x')`, `cantidad`, `Anexo<romano>`/`TotalAnexo<romano>`) y mathjs; «red de seguridad» que fuerza `norma×precio` si el total sigue en 0.
- Detección de columnas **por nombre de clave** (`isPrice/isNorm/isNumericColumn`: contiene `norm`, `price`, `rate`, `total`, `cost`, `amount`, `value`, `count`) — convención frágil.
- Al pasar al motor: `importe` = primer definido entre `total, amount, depreciation_cost, price_total, importe`; clasificación = texto antes de ` - ` (p. ej. `'1.1.1 - Harina'` → `'1.1.1'`).
- Plantilla Reinicio: Anexo I (materias primas: norma de consumo × precio), II (salarios: horas mensuales × tarifa × obreros), III (depreciación: `(valor × %/100) / tiempo`), IV (otros gastos directos: importe), V (dietas: gasto diario × días).

### 3.6 Herramientas — estado verificado
| Herramienta | Estado | Evidencia |
|---|---|---|
| Exportación PDF | Implementada; 4 formatos (`pdf-format-res148.ts`, `-standard.ts`, `-special.ts`, `-bilingual.ts`), `generate-fc-pdf.ts`, `fc-quick-pdf-body.ts`; conversión de moneda por `exchangeRate` | **[HV]** archivos y ruta `export-pdf`; comportamiento **[DNV]** |
| Importación de anexos CSV/XLSX | Implementada | **[HV]** `import-anexo/route.ts:60-72` |
| Importación/exportación JSON | Importación validada por `FichaJSONSchema`; exportación JSON **no localizada** en las rutas | **[HV]** / **[HIP]** |
| Excel (exportación) | La guía afirma que `/export-pdf` exporta Excel **[DNV]**; la ruta solo emite `application/pdf` **[HV]** → **no existe exportación Excel de fichas** **[HV]** |
| Plantillas | 13 de sistema en código + privadas/públicas en BD + plantilla activa por tienda | **[HV]** |
| Generación masiva | Implementada con `calculateFicha` + `export-pdf` + JSZip; usa el mapeo divergente `prepareFichaForProduct` | **[HV]** (ver §4.4-5) |
| Solver (objetivo / coeficiente de anexo) | `solveForTarget` (bisección, tolerancia 0,005, ≤500 simulaciones) y `solveCoefficient` (tolerancia 0,0001) | **[HV]** `solver.ts` |
| Calculadora estructural | `SteelStructureCalculator.tsx` formatea en `es-MX`/`MXN` | **[HV]** archivo; utilidad en contexto cubano **[HIP]** baja |
| Auditoría / problemas | `CostSheetAuditView` (validaciones + auditoría), `CostSheetProblemsPanel`, `ErrorDetailModal` | **[HV]** imports |
| Comparación / analítica / narrativa / IA / escenario | Archivos y ruta de IA existen; cableado de navegación **no verificado** | **[HIP]** |
| Editor de cálculo con vista previa | `CalculationEditorModal` → `previewCellFormula` (misma tubería del motor) | **[HV]** |


> **Nota:** §3.7–§3.8 se redactaron antes de que terminara el frente de interfaz; donde difieran, prevalece §3.9–§3.10.
### 3.7 Modos de trabajo (versión preliminar; ver §3.9)
**[HV]** No hay rutas separadas por modo: una única página `src/app/cost-sheets/page.tsx` y un único componente raíz `CostSheetView.tsx`. **[HIP]** Por tanto Experto, Asistido, Informe/Lectura, Vistazo y Generación (Fácil/Experta) son **modos o acciones contextuales dentro de la misma ficha**, conmutados por estado (archivos `CostSheetModeDropdown`, `UnifiedTabs`, `CostSheetMainTabs`, `CostSheetModuleNav`, `CostSheetSidebarNav`, `CostSheetNav`; vistas `GenEasyView.tsx`, `CostSheetWizard.tsx`, `CostSheetParallelExpert.tsx`, `assisted/*` con mapa interactivo y simulación). **[REC]** No duplicar pantallas en DataExtractor: un editor con «niveles de asistencia» (Asistido = asistente paso a paso sobre la misma ficha; Experto = tabla completa; Informe = vista de solo lectura/exportación; Vistazo = previsualización contextual). **Pendiente de verificación**: qué componente queda alcanzable desde la navegación real del terminal en HEAD (frente de interfaz no concluido).

### 3.8 Experiencia de usuario
- **[HV]** Fuente única de cambios de celda (`cell-updates.ts`) compartida por el guardado y la vista previa; aritmética implícita `10+20` promovida a fórmula (antes se perdía como 10); identificación de fórmula trivial/inválida y nombres reservados (`formula-utils.ts:17-54`).
- **[DNV]** Guía `knowledge/help/02-gestion/crear-ficha-costo.md` describe flujo de 16 secciones y editor de cálculo, pero **[HV]** contradice al motor en varios puntos (fila 10 «otros gastos directos» vs. aportes 14 %/5 %; fila 3 «materiales indirectos» vs. anexos III–V; «Excel» inexistente; «8 validaciones» vs. 9 códigos).
- **No verificado**: teclado, copiar/pegar, redimensionado de columnas, selección, `aria-*`, adaptabilidad móvil, y si la tabla es editable en línea o por diálogo (`CostSheetFlatTable` 1 408 l., `CostSheetInteractiveTable` 787 l.).

---


## 4. MOTOR DE CÁLCULO (ADNegocio) — RECONSTRUCCIÓN FORENSE

Fuente: `src/lib/cost-engine/` (17 archivos, 3 584 líneas) + `src/lib/data/costpro-reinicio.ts` (plantilla estándar). Lectura completa de: `index.ts`, `shared-mapping.ts`, `validations.ts`, `solver.ts`, `parser-factory.ts`, `safe-parser.ts`, `formula-utils.ts`, `formula-classifier.ts`, `cell-updates.ts`, `formula-preview.ts`, `build-ficha.ts`, `types.ts`, `schemas.ts`, `constants.ts`, `README.md`, `fixtures/*`.

### 4.1 Arquitectura del motor
- **[HV]** **Dos modelos de datos coexisten.** El de la interfaz (`src/types/cost-sheet.ts`) es jerárquico (`CostSheetData{header, sections[{id,rows[]}], annexes[], signature, indirectConfig, scenarios}` con filas anidadas por `children` y métodos `'Prorrateo'|'ValorFijo'|'FORMULA'|'ANEXO'|'ANEXO_REF'|'FIJO'|'MANUAL'`). El del motor (`cost-engine/types.ts`) es plano (`FichaJSON{meta, rows: CostRow[], anexos[], rules[]}`) con `FormaCalculo = 'FIJO'|'IMPORTAR_ANEXO'|'PRORRATEO'|'COEFICIENTE'|'FORMULA'|'ANEXO'` y `type: 'COST'|'MARGIN'|'TAX'|'TOTAL'|'INFO'`.
- **[HV]** Pipeline del cliente (`src/hooks/logic/useCostSheetCalculator.ts:130-259`): cabecera temprana → `calculateAnnexesPure` (anexos) → `buildEngineFichaWithAnnexes` (`buildVHSums` → `buildEngineRows` → `assembleFichaJSON`) → `calculateFicha(ficha,{actor:'ui-hook'})` → mapa `calculatedValues` por id de fila → `calculateCostSheetHealth`. Cálculo en el navegador con debounce de 150 ms. Existe además la ruta `POST /api/cost-sheets/calculate` para consumidores por API.
- **[HV]** `decimals` se fija en **2** y `settings.allowFormulas` en **true** de forma incondicional en `shared-mapping.ts:647-649`; el interruptor de seguridad «FORMULA restringida por defecto» declarado en `types.ts:101` nunca se activa desde la interfaz.
- **[HV]** El README del motor (`cost-engine/README.md:43`) cita `npx vitest src/lib/cost-engine/index.test.ts`, pero **ese archivo no existe**. Solo dos suites tocan el motor: `src/__tests__/lib/cost-engine-formulas.test.ts` y `src/__tests__/api/cost-sheets-save.test.ts` (contradicción documentación ↔ código).

### 4.2 Métodos de cálculo — comportamiento real (`index.ts:564-811`)
Regla previa que afecta a todos: **[HV]** toda fila con hijos cuya forma de cálculo no sea `FIJO` se fuerza a `FORMULA` con `sum(children)` (`index.ts:611-617`), con independencia de lo configurado.

| Método | Definición funcional | Fórmula efectiva | Entradas | Nulos / cero | Errores |
|---|---|---|---|---|---|
| **FIJO** | Total = Valor Histórico | `total = VH` (`L631-634`) | `valorHistorico` | `null`→0 | Sin validación adicional |
| **ANEXO** y **IMPORTAR_ANEXO** | Importan del anexo la suma de las filas cuya clasificación sea igual a la de la fila o empiece por `clasificación + '.'` | `total = Σ importe(anexo, class == c ∨ class startsWith c+'.')` (`L636-656`, `L581-595`) | `baseCalculo{type:'ANEXO'}` | Sin coincidencia → **0** sin aviso (solo nota); base ausente → WARNING y 0 | **[HV]** Ambos nombres ejecutan la **misma rama de código** (`case 'ANEXO': case 'IMPORTAR_ANEXO':`). La diferencia solo existe en el mapeo UI (`shared-mapping.ts:552-558`) |
| **PRORRATEO** | Reparte el VH proporcionalmente entre base histórica y base calculada | `total = (VH / baseHist) × baseTotal` (`L691-701`) | `baseCalculo` FILA o ANEXO; `valorHistorico` | `|baseHist| ≤ 10^-(decimals+4)` → **0** + WARNING (`L692-697`) | — |
| **COEFICIENTE** | Aplica un coeficiente a la base | `total = coeficiente × baseTotal` (`L702-706`) | `coeficiente`, `baseCalculo` | `coeficiente` null → 0 | — |
| **FORMULA** | Evalúa una expresión en el lenguaje de fórmulas | `total = eval(smartTranslate(formula))` (`L709-807`) | `formula`, contexto | NaN/Infinity → **0** + WARNING; excepción → **0** + ERROR | **[HV]** El error nunca bloquea el cálculo: la ficha se completa con 0 y la incidencia queda solo en la auditoría de la fila |

- **[HV]** Base de PRORRATEO/COEFICIENTE: si `baseCalculo` es ANEXO usa la suma por prefijo y, si no coincide, **cae al total del anexo** (`L669-672`); si es FILA suma los `total` de todas las filas con esa clasificación (o id) y, para la base histórica, sus `valorHistorico` (`L676-688`).
- **[HV]** Resolución de referencias en todas partes: primero por **clasificación**, luego por **id**; si hay varias coincidencias **se suman** (`L499-528`, `L583-586`). Una referencia inexistente devuelve **0**.
- **[HV]** Reglas declarativas (`ficha.rules`): solo se aplican por prefijo de clasificación y tipo; gana la de mayor prioridad y su `formulaOverride` reemplaza la fórmula (`L597-626`). El campo `condition` del tipo (`types.ts:24`) **no se evalúa en ningún sitio** del motor.
- **[HV]** Solver iterativo (`L812-907`): orden topológico + re-cálculo hasta estabilizar a `decimals`; `maxIter` por defecto 10, `damping` 0,6. **Tras la mitad de las iteraciones aplica amortiguación** `next = 0,6·actual + 0,4·objetivo`, de modo que las dependencias circulares **no se bloquean**: producen un valor amortiguado dependiente de `maxIter/damping`, marcado como `CYCLE_DETECTED` solo en la auditoría.
- **[HV]** Redondeo: `Decimal.toDecimalPlaces(decimals)` con la configuración por defecto de decimal.js 10.6.0 (no hay ningún `Decimal.set/config` en `src`): **20 dígitos y ROUND_HALF_UP**. En C# el equivalente es `Math.Round(x, 2, MidpointRounding.AwayFromZero)`; el default de .NET (`ToEven`, redondeo bancario) **no** reproduce el comportamiento.

### 4.3 Lenguaje de fórmulas
- **[HV]** Evaluador: **mathjs 15.3.0** a través del envoltorio `safe-parser.ts` (sustituyó a expr-eval por GHSA-8gw3-rxh4-v6jx y GHSA-jc85-fpwf-qm7x). La «seguridad» consiste en rechazar cadenas que contengan `__proto__`, `constructor` o `prototype` (`safe-parser.ts:45-48`). No se desactivan `import`, `evaluate`, `parse`, `simplify`, `derivative`, `reviver` ni `createUnit`, que la documentación de mathjs recomienda deshabilitar para entradas no confiables (https://mathjs.org/docs/expressions/security.html), ni existe límite de tiempo de evaluación real: el chequeo de `timeoutMs` en `parser-factory.ts:29` es **posterior** a la evaluación. **[DNV]** mathjs documenta además que una expresión pesada puede agotar memoria o congelar el proceso.
- **[HV]** Traducción previa (`formula-utils.ts:56-171`): `SUMA/SUM→sum`, `PROMEDIO→average`, `MAX→max`, `MIN→min`, `PCT→pct`, `ROUND2→round2`, `HIJOS→children`, `VALOR→valor`, `PROR→pror`; normaliza `ref(x)`/`vh("x")` a comillas simples; macro **`pror(vh('X'))` → `(VH / vh('X')) * ref('X')`**; los identificadores de dos o más puntos (`1.1.1`) que existan se envuelven en `ref('…')`, mientras que `1.1` se trata **siempre como literal numérico** (hay que escribir `ref('14.1')` explícito).
- **[HV]** Funciones registradas: `ref(id)`, `vh(id)`, `SUM_ANEXO(anexo, clasif)`, `GET_ANEXO_DATO(anexo, clasif, campo)`, `GET_ANEXO_FILA_DATO(anexo, fila1Based, campo)`, `GET_FILA_DATO(busqueda, campo)`, `pct(v,p)`, `REDONDEO(v,d=2)`/`round`, `ROUND2`, `SUMA(…)`, `average`, `SI(cond,v,f)`/`IF`, `round2`, `header('decimals')`; más **todas** las funciones matemáticas de mathjs (sin, cos, sqrt, log, pow, floor, ceil, abs…).
- **[HV]** Variables de contexto en fórmulas de Total: `VH`, `BASE_TOTAL`, `COEF`, `QUANTITY`, `cantidad`, `quantity`, `children`/`hijos` (array), `header` (objeto meta; por ello `header.decimals` funciona por propiedad) y, por anexo: `<id>`, `Anexo<id>`, `ANEXO<id>`, `AnexoI…` (suma por prefijo de la clasificación de la fila), `TotalAnexo<id>`, `Total<id>`, `TotalAnexoI…` (total del anexo). En fórmulas de VH solo: `VH`, `QUANTITY/cantidad/quantity`, `header`, `children/hijos`, `TotalAnexo<id>`, `<id>`.
- **[HV]** Clasificación de la entrada del usuario (`formula-classifier.ts:55-96`): `=…`→EQUATION; `AnexoI`/`TotalAnexoIV` sin `=`→ANNEX_REF; función del motor sin `=`→ENGINE_FUNC; aritmética implícita `10+20`→EQUATION; resto→NUMERIC. `cell-updates.ts:31-77` decide qué campos se escriben (fórmula ↔ valor fijo FIJO).
- **[HV]** Validaciones (`index.ts:91-353`): id duplicado (CRITICAL), clasificación duplicada (solo texto, no invalida), ciclos (DFS: jerarquía→WARNING `HIERARCHY`; ciclo directo→CRITICAL `CYCLE`), enlace externo entre secciones (INFO), `baseCalculo` inexistente (CRITICAL `MISSING_REF`), `ref()/vh()` inexistentes en fórmulas (**solo INFO**, `L301-329`), fila `13.2` con base imponible 0 (WARNING, regla cableada al id). `valid` = no hay CRITICAL.
- **[HV]** Validación «de salud» (`validations.ts:47-504`): integridad padre/hijos (umbral 0,001), utilidad/costo ≤ 30 %, coeficiente de gastos indirectos `(4+6+7)/2` ≤ 1,0 (servicios) o 1,5 (producción), negatividad, cantidad 0, referencias a anexos inexistentes, y 13 reglas de «certificación de formato estándar» cableadas a los ids 1…16 (`2.1.1 = 2.1×1/11`, `10.1 = 14 %`, `10.2 = 5 %` de `(2.1+4.1.1+6.1.1+7.1.1)`, `5.1 = 1+2+3+4`, `11.1 = 6+7+8+9+10`, `12.1 = 5.1+11.1`, `13.2 = 12.1+13.1`, `13.3 = 13.2/0.9×0.1`, `14.1 = 13.2+13.3`, `15.1 = 12.1/cantidad`, `16.1 = 14.1/cantidad`). Solo emiten WARNING; `healthPercent` = SUCCESS/total.

### 4.4 Precisión y comportamiento contable — hallazgos críticos
1. **[HV] Decimal «decorativo».** `safeDecimal` (`index.ts:43-46`) hace `parseFloat(String(val))` antes de construir el `Decimal`: todo valor entra ya como doble IEEE-754. Las funciones `ref/vh/sum/SUMA/pct` devuelven `.toNumber()` y **la aritmética entre ellas la ejecuta mathjs en doble precisión**. decimal.js solo se usa en sumas parciales, prorrateos y el redondeo final. **[REC]** En C#: `decimal` de principio a fin, sin pasar por `double`.
2. **[HV] Redondeo acumulado en anexos:** cada suma parcial de anexo se redondea a `decimals` (`index.ts:377`), y `SUMA` redondea a doble tras cada sumando (`parser-factory.ts:15`).
3. **[HV] Referencias posicionales frágiles:** `classification` es la numeración posicional `sección.fila[.hijo]` (`shared-mapping.ts:492-494, 607`), no el id. Insertar o eliminar una fila desplaza todas las referencias `ref('x.y.z')`. **[REC]** Referencias por id estable (GUID) con numeración solo visual.
4. **[HV] Tipo semántico cableado a ids:** `buildEngineRows` asigna `MARGIN` a `'13','13.1'`, `TAX` a `'13.2','13.3'`, `TOTAL` a `'14','14.1','12','12.1','5'` y `COST` al resto (`shared-mapping.ts:496-500`). El resumen del motor suma **todas** las filas por tipo (`index.ts:924-936`), incluidos los agregados (`1`,`2`,`3`,`4`,`6`…`11`) y sus hijos.
5. **[HV]+[HIP] Generación masiva con segundo mapeo divergente:** `MassiveGenerator.utils.ts:10-120` (`prepareFichaForProduct`) reconstruye las filas con reglas distintas: `classification = id` (no posicional), prioridad de `formula` sobre `totalFormula`, `TOTAL` para `'11'`, `13.3` no es TAX. Usa `summary.grandTotal` como precio de venta y `totalCost`/`totalMargin` como costo/utilidad (`L286-368`). **[HIP]** Con la plantilla Reinicio (ids `1.1`, `4.1.1` referenciados por posición) muchas `ref()` no resuelven y los agregados se suman dos veces: el resultado de la generación masiva no coincide con el editor. Debe confirmarse con un fixture antes de portar; **no trasladar** este mapeo.
6. **[HV] Advertencias de anexos perdidas:** `_annexWarnings` se declara en `shared-mapping.ts:305` y nunca se devuelve; un error de fórmula de anexo devuelve 0.
7. **[HV] Divergencia de semanticas de `GET_ANEXO_DATO`:** suma las coincidencias en anexos (`shared-mapping.ts:103-107`) y toma la primera en cabeceras (`L217`).
8. **[HV] Ceros/negativos:** NaN→0 en `safeDecimal`; Infinity→0 + WARNING; negativos permitidos (solo aviso CRÍTICO de salud). División por cero → 0 silencioso en anexos.
9. **[HV] Formato:** exportación PDF con `toLocaleString('en-US')` (`pdf-shared.ts:245-262`) y conversión de moneda `valor / exchangeRate` con ROUND_HALF_UP (`L78`). Moneda de plantilla `CUP`; `decimals` fijo en 2.

### 4.5 Trazabilidad
- **[HV]** Cada fila lleva `audit[]` (`ts`, `actor`, `type`, `prev`, `now`, `note`) con la fórmula cruda y traducida (`index.ts:891-899, 800`); retención configurable `maxAuditEntries` (100). `actor` es `'ui-hook'` o `'system'`; **no se registra el usuario** en el motor. No hay hash de integridad ni sellado de tiempo del documento.

### 4.6 Pruebas existentes (base para fixtures de paridad)
- **[HV]** `src/__tests__/lib/cost-engine-formulas.test.ts` (vitest) cubre: `=10+20→30`, `=10*20→200`, `=(10+20)*2→60`, `=1.1+2→3.1`, `=2*3.5→7`, `PCT(ref('2.1'),9.09)` literal, `ref()`/`vh()` entre filas (p. ej. `=ref('8.1.1')+ref('9.1')→150`), auto-referencia de `1.1.1`, `TotalAnexoI = 80` (2×25+3×10), `SUM_ANEXO('I','1.1.1') = 50`, `GET_ANEXO_DATO('I','1.1.1','price') = 25`, ruta ANEXO por prefijo `→50`, dependencias reactivas, VH fijo `123.45`, `vhFormula =10+10→20`, `computeCellUpdates`, `classifyFormula`, `previewCellFormula`. Fixture: `src/lib/data/costpro-reinicio.ts` + Anexo I con `{consumption_norm:2, price:25}` y `{3, 10}`.
- **[HV]** `fixtures/FC-DEMO-243.json` (ficha plana con PRORRATEO, IMPORTAR_ANEXO y COEFICIENTE 0,20) y `fixtures/fp-formula-001-verify.ts`.
- **[HV] No hay pruebas de:** COEFICIENTE desde la interfaz, ciclos y amortiguación, redondeo half-up, valores negativos, PRORRATEO con base cero, reglas declarativas, `indirectConfig`, solver, certificación de formato estándar, ni del resumen por tipo semántico.

## 5. CONTEXTO CONTABLE Y NORMATIVO CUBANO

**[HV]** En el repositorio **no existe ninguna cita al texto de la Resolución 148/2023 ni al MFP como fuente normativa**; las 12 menciones en `docs/` y 16 en `audit-evidence/` son afirmaciones internas (ninguna en `knowledge/`). Por tanto **ninguna tasa, coeficiente o estructura puede darse por fundado normativamente** a partir de este repositorio.

| Elemento | Dónde vive | Clasificación |
|---|---|---|
| Modalidades A=Producción, B=Servicios, C=Comercialización «según Res. 148/2023» | `src/contracts/store-cost-template.ts:13-24`; `docs/audits/FICHAS_COSTO_FLUJO_INTEGRAL_2026-11-13.md:37` | **[PVN]** |
| Formato PDF `res148` (10 formatos, por defecto) | `store-cost-template.ts:30-58`; RPC `p_pdf_format DEFAULT 'res148'` | Parámetro configurable; el nombre «Res. 148/2023» **[PVN]**; «cumplimiento 10/10» autoevaluado **[DNV]** |
| Estructura de 16 secciones (1 Gasto material … 16 Venta unitaria) | `src/lib/data/costpro-reinicio.ts` v5.7.25, `header.resolution = "Res 148/2023"` | Decisión de diseño de ADNegocio; como obligación legal **[PVN]** |
| Vacaciones = 9,09 % de salarios (fila 2.2) | plantilla Reinicio `:94-98` | Supuesto de plantilla **[PVN]** |
| Aportes 10.1 = 14 % y 10.2 = 5 % sobre salarios de secciones 2, 4, 6 y 7 | plantilla `:384-393` **y** cableado en `validations.ts:18-21, 334-362` | Regla contable cableada **[PVN]** |
| Utilidad = 30 % «por defecto según Res 148/2023» | plantilla `:434-436` (helpText); `validations.ts:25` (límite prudencial) | Parámetro editable + regla de aviso **[PVN]** |
| Impuesto s/ventas y servicios = 13.2 / 0,9 × 0,1 (equivale al 10 % del precio final) | plantilla `:451`; `validations.ts:22-23, 429`; guía «IVA 10 %» | **[PVN]** |
| Contribución 2.1.1 = 1/11 (9,09 %) de 2.1 | `validations.ts:16-17` (solo en certificación; sin fila equivalente en Reinicio) | Regla cableada **[PVN]** |
| Coeficiente de gastos indirectos (4+6+7)/2 ≤ 1,5 producción / ≤ 1,0 servicios | `validations.ts:26-28, 131-158` | Regla de aviso **[PVN]** |
| Materialidad 0,001 / 0,05 «ISA 540» | `validations.ts:5-12` | Parámetro técnico **[HIP]** |
| 13 reglas de cuadre del formato estándar | `validations.ts:230-467` | Regla contable cableada a ids **[PVN]** |
| Prorrateo por VH `vh(X)/vh('1.1.1')*ref('1.1.1')` en secciones 4, 6, 7, 8, 9 | plantilla `:221-365` | Decisión de diseño (método de prorrateo) **[PVN]** |

**Separación exigida por la misión**
1. **Reglas técnicas** (trasladables tal cual): numeración jerárquica, `sum(children)` en padres, resolución clasificación→id con suma, redondeo half-up a N decimales, detección de ciclos, validación de referencias.
2. **Reglas contables** (trasladar como reglas **configurables por plantilla**, nunca en código): cuadres 5.1/11.1/12.1/13.2/14.1/15.1/16.1, aportes sobre salarios, utilidad sobre costo, impuesto incluido en precio, coeficiente de gastos indirectos, integridad padre/hijos.
3. **Reglas normativas**: **ninguna documentada con fundamento en el repositorio.**
4. **Parámetros configurables**: tasas (9,09 %, 14 %, 5 %, 30 %, 10 %), límites (30 %, 1,0/1,5), modalidad, formato de PDF, moneda y tipo de cambio, columnas de ajuste de anexos.
5. **Supuestos ilustrativos**: ejemplos de la guía (utilidad $1 187,65; coeficiente 1,15; moneda `USD/BOB`, incoherente con CUBA/CUP).

---

## 6. ARQUITECTURA ACTUAL DE DATAEXTRACTOR (main @ 893afef7)

### 6.1 Solución y grafo **[HV]**
- `src/DataExtractor.slnx`: 11 proyectos (8 en `src/`, 3 en `tests/`), TFM `net10.0` / `net10.0-windows`, SDK **10.0.405** fijado (`global.json`), sin `Directory.Packages.props`.
- Grafo: `Domain → ∅`; `Core → ∅` (NuGet: `Microsoft.Data.SqlClient 6.1.1`, `DocumentFormat.OpenXml 3.3.0`, `System.Security.Cryptography.Pkcs 11.0.1` **sin uso**, `ProtectedData 9.0.9`); `Application → Domain`; `Infrastructure → Application`; `Modules.PlanReal → Domain, Application`; `Modules.Demo → Core, Application`; `Runtime → Core, Application, Modules.Demo` (única arista núcleo→módulo, contraria a `GUIA_MODULOS_001.md:8`); `App → Core, Infrastructure, PlanReal, Demo, Runtime`; `Platform.Tests → los 8`. Hoy es un DAG sin ciclos.
- Arquitectura autorizada: **C# / WPF / .NET 10** monolito modular de escritorio (`App.csproj:17-18`, `README.md:3`, `docs/arquitectura/STACK_EVALUATION.md:57`, `TARGET_ARCHITECTURE.md:3,132`). La rama `rebuild/electron-typescript-v1` (22 commits, elimina todos los proyectos .NET) **no tiene ningún rastro en `main`** **[HV]**.

### 6.2 Núcleo, módulos y composición **[HV]**
- `Platform.Domain/PlatformDomain.cs`: genérico reutilizable — `ModuleDefinition`, `ModuleAvailability`, `Moneda`, **`Money` con redondeo único AwayFromZero y guardas de moneda** (`:101-122`), `ValidationState/Rule/Result` (`:160-196`), `Evidence`, `PagedResult<T>`; específico de Plan vs Real: `ClassificationStatus`, catálogo `Measures`.
- `Platform.Application/ApplicationContracts.cs`: genérico — `IModuleRegistry/ModuleRegistry` (`:13-36`), `IDataSourceProvider`, `CeldaExport`, `IReportExporter`, `IQueryTrace`; específico de Plan vs Real: `IRealDataSource`, `IPlanDataSource`, `IClassifierProvider`, filtros y filas. `PlanVsRealUseCase.cs` es 100 % Plan vs Real (incluye `DesviacionEngine`).
- **Sin contenedor de dependencias**: composición manual en las vistas (`PlanRealView.Componer()` construye con `new`, `Views/PlanRealView.xaml.cs:84-92`), singleton global `AppState.Instance` (`Platform.Runtime/AppState.cs`), y 42 llamadas `((MainWindow)Application.Current.MainWindow).Notificar(...)`.
- **Registro de módulos ceremonial**: `ModuleRegistry` solo se instancia como variable local descartada (`PlanRealView.xaml.cs:90,105`; `SplashWindow.xaml.cs:48-52`); solo existen 2 `ModuleDefinition` (`planreal`, `demo`). «Módulo» significa tres cosas: 7 ítems de navegación, 2 definiciones de registro, 2 proyectos `Modules.*`. Consultas, Vales, Dashboards y Diagnóstico no tienen definición.
- **Navegación**: `MainWindow.xaml.cs:96-103` construye a mano 7 `NavItem` (Inicio, Conexiones, Consultas, Dashboards, Plan vs Real, Diagnóstico, Configuración) en un `ListBox`; activación `Contenido.Content = item.Vista` (`:257-261`); vistas instanciadas en el constructor y reutilizadas; sin persistencia de la vista activa; navegación programática **por índice** (`:234, 267, 271-273, 281`); atajos `Ctrl+1..6` (`:246`). «Vales de salida» es una consulta dentro de Consultas, no un ítem propio.

### 6.3 Persistencia, configuración y logs **[HV]**
- Todo en `%LOCALAPPDATA%\DataExtractor\` con `System.Text.Json`: `connections.json` (perfiles; escritura atómica temporal + `File.Replace`; sin versión de esquema; corrupto → perfil por defecto y posterior sobrescritura), `appsettings.json` (tema), `settings.json` (**huérfano**: nadie lee `TimeoutSegundos/FilasPorPagina`), `planreal_config.json`, `window-state.json`, `Dashboards/*.json` (único almacén **versionado**: envoltorio `{Esquema, Plantilla}`, `EsquemaActual = 2`, migración v1→v2, corruptos renombrados `.invalido`, `Core/Dashboards/SistemaPlantillas.cs:271-421`; guardado no atómico `:319`), `logs/` (`AppLogger`, archivo por día, borrado a 2 MB, sin estructura), `crash_log.txt`.
- No existe el concepto «empresa»: el equivalente es `AppState.PerfilActivo`. Contraseñas de conexión cifradas con **DPAPI CurrentUser** (fail-closed; `Core/Services/AppServices.cs:342-431`, `ProfilePasswordPolicy.cs:55-82`), en claro en memoria durante la sesión (`AppState.PasswordActiva`). Cadena con `SqlConnectionStringBuilder`, `Encrypt=true`.
- **No existe concepto de tienda/usuario**: el módulo nuevo deberá separar sus datos por perfil de conexión si dependen de la base, o mantenerse independientes de ella.

### 6.4 Interfaz WPF **[HV salvo indicación**
- Tema: **Fluent nativo de WPF** mediante `Application.Current.ThemeMode` (`Themes/ThemeManager.cs:111-123`, API experimental `#pragma WPF0001`); prohibidos por tests los diccionarios `Theme.Dark/Light.xaml`, los hex `#RRGGBB` en `Views/*.xaml`, los emoji en XAML, la subcadena `Brush.` en vistas, `WPF-UI` (`tests/DataExtractor.Platform.Tests/Program.cs:1697-1778`). Claves Fluent consumidas con `{DynamicResource}` (`TextFillColor*`, `SystemFillColor*`, `Accent*`). 7 literales ARGB en C# (rojo `(196,43,28)`, `MatrizControlGrid.cs:135-137`).
- Controles propios: `AlertDialog`, `BusquedaIncrementalBox`, `FiltroMultiSeleccionControl`, `GraficoSerieControl`, `Icon` (40 geometrías en `Assets/Icons.xaml`), `MatrizControlGrid`. `DataGrid` en 4 vistas, todas de solo visualización, **ninguna declara `IsReadOnly`**; virtualización `Recycling` en 3.
- Notificaciones: banner `MainWindow.Notificar(mensaje, "ok"|"aviso"|"error")` (`MainWindow.xaml.cs:337-364`); un `MessageBox` nativo (`DashboardEditorView.cs:338`); confirmaciones de borrado ausentes en plantillas/widgets.
- DPI `PerMonitorV2` en `app.manifest`; sin `UseLayoutRounding`; ventana `MinWidth 960`, lateral 220↔56 px; `AutomationProperties.Name` en navegación y ~50 controles; selftests `--selftest-resources|-contraste|-uia-consultas`; el selftest de contraste **no cubre Dashboards**.
- Publicación: `win-x64`, autocontenido, archivo único comprimido (`App.csproj:34-38`); versión siempre `1.0.0`.

### 6.5 Exportación, pruebas y CI **[HV]**
- Exportación: **CSV y XLSX reales** (OpenXML 3.3.0) — `Core/Services/Exporters.cs` (XLSX con celdas como texto), `Platform.Infrastructure/StreamReportExporter.cs` (genérico `<T>`, celdas tipadas `CeldaExport`, atómico `.partial`, neutraliza fórmulas), `Core/Analytics/ExportadorCsv.cs`. **No hay PDF, ni impresión (`PrintDialog`/`FixedDocument`), ni ClosedXML/EPPlus, ni motor de fórmulas, ni toolkit MVVM.** Cualquier dependencia nueva exige ADR (`GUIA_MODULOS_001.md:11`).
- Pruebas: **sin framework** — tres consolas `Exe` con `Program.cs`, `Check*` y código de salida (`dotnet run --project tests/...`), ~270 comprobaciones en `Platform.Tests`, suites de integración que abortan sin `DATAEXTRACTOR_TEST_CS`; bloque de «pruebas» que leen fuentes como texto (`Tests/Program.cs:19-70`).
- CI: `ci-windows` (SDK exacto, build Debug/Release, `Platform.Tests`, `DataExtractor.Tests` solo con secreto) y `windows-wpf-ui-smoke` (`ci/wpf-ui-smoke.ps1`, 1 596 líneas: publica, autotests, UIA, **exige 7 ítems de navegación** `:453`). Sin CD ni instalador.

### 6.6 Seguridad **[HV]**
- La solo-lectura de SQL es **por convención**: no hay transacciones, `ApplicationIntent` ni validador de solo-SELECT; `ConsultaEjecutor` ejecuta el string que recibe (`ConsultaEjecutor.cs:59-159`), con SQL constante y parámetros tipados. Ninguna entrada de usuario debe llegar a `EjecutarAsync`.
- Un único `Process.Start` (carpeta de logs, ruta fija); sin `Assembly.Load`, `Reflection.Emit`, `dynamic`, Roslyn ni `XamlReader.Load`. Exportaciones sin cifrar. `Path.Combine(dir, plantilla.Id + ".json")` con `Id` del JSON importado (`SistemaPlantillas.cs:317`) — riesgo bajo de recorrido de ruta.
- Garantías que el módulo nuevo debe respetar: no escribir en bases conectadas, no almacenar contraseñas en documentos, validar todo documento importado, sin `eval`, controlar rutas, evitar sobrescrituras, recuperación segura.

### 6.7 Contradicciones documentación ↔ código (resumen) **[HV]**
`CURRENT_ARCHITECTURE.md` (3 proyectos / paleta propia / Linux en CI), `TARGET_ARCHITECTURE.md` (proyectos `DataExtractor.Application/Domain/Infrastructure`, DI con `Microsoft.Extensions.DependencyInjection`, fallback Base64 de contraseñas), `GUIA_MODULOS_001.md` y `ADR_001` (navegación con `RadioButton`, sin `Runtime`/`Demo`, `CompositionRoot` pendiente), `README.md`, `CHANGELOG.md`, `COMPILACION.md` (3 proyectos), `tests/README.md` (52 comprobaciones): todos desactualizados respecto de `main`. **[REC]** Tratar la documentación de DataExtractor como referencia histórica; la fuente de verdad es el código.

### 6.8 Trabajo remoto no fusionado que afecta al destino **[HV]**
- `feat/motor-contable-014` (PR #9, fusionado solo en la rama 013): añade `Core/Contabilidad/{Clasificador, Componentes, Jerarquia, MotorContableSql, MotorSaldos, NomencladorOficial}.cs` (~3 013 líneas) — **[HIP]** solapa funcionalmente con un módulo de costos y sienta el precedente de poner motores en `Core/`.
- `audit/015-adversarial-hardening` (PR #10 abierto): añade `Core/Services/PersistenciaJsonAtomica.cs`. **[DP]** Definir la relación entre «motor contable 014/015» y «Fichas de Costo» antes de la MISIÓN 002.

### 3.9 Modos de trabajo — clasificación VERIFICADA (frente de interfaz)
- **[HV]** Punto de montaje único: `CostSheetView` se renderiza en el terminal (`src/components/views/TerminalShell.tsx:141, 632`) y en la ruta `/cost-sheets` (`src/app/cost-sheets/page.tsx:9-18`). Menú «Costo › Fichas de Costo» con roles `admin, manager, encargado, costo` (`src/config/navigation/navigation-definition.ts:553-565`). **No existe una ruta por modo.**
- **[HV]** `viewMode ∈ 'kpis' | 'expert' | 'assisted' | 'reading' | 'preview' | 'audit' | 'quick'` es **estado del mismo componente** (`src/hooks/logic/useCostSheetViewState.ts:62`; `CostSheetModeDropdown.tsx:15`). El desplegable ofrece 6: Resumen (`kpis`), Completo (`expert`), Asistido, Informe, Vistazo, Auditoría (`CostSheetModeDropdown.tsx:43-50`). El deep-link `?view=cost-sheets&tab=X` solo fija la sección (`navigation-map.ts:88-107`).

| Modo | Naturaleza real | Activación | Renderiza |
|---|---|---|---|
| Experto | (a) pestaña «Experto» del rail = sección `main`; (b) «Completo» = `viewMode 'expert'` con 4 pestañas (Plantillas, Datos Generales, Estructura, Anexos) | rail / desplegable | `CostSheetView.tsx:558-754` |
| Asistido | `viewMode='assisted'` — **solo lectura** | desplegable / paleta `view-assisted` | `CostSheetWizard.tsx` (mapa de costos SVG + lateral + panel contextual) |
| Informe / Lectura | `viewMode='reading'` | desplegable | `CostSheetNarrative.tsx` (gráficos, exportación `.docx`) |
| Vistazo | `viewMode='preview'` | desplegable | `CostSheetPdfPreview.tsx` (PDF real en iframe) |
| Auditoría / Resumen | híbridos: `viewMode` que fuerzan sección | desplegable / Opciones | `CostSheetAuditView` / `CostSheetSummary` |
| Generación Fácil | sección `gen-easy` dentro del mismo componente | pestaña «Generar» | `GenEasyView.tsx` (Rápida + Masiva) |
| Generación Experta | **no existe como modo**: la pestaña interna de Generar con id `'expert'` se etiquetó «Generación Masiva» | deep-link `gen-expert` → `viewMode 'quick'` | `CostSheetMassiveGenerator` |

- **[HV]** El Modo Asistido no escribe en el store ni llama API; su botón «Guardar y Finalizar» llama `onFinish?.()` pero `CostSheetView` no pasa esa prop → **no guarda nada** (`CostSheetWizard.tsx:160-168`; `CostSheetView.tsx:757-765`).
- **[HV]** «Experto» alberga además `kpis`, `audit`, `ai-chat` (Darian), `massive-gen`, `steel-calculator` y `cost-analytics` (retorno anticipado `CostSheetView.tsx:479-491`).

### 3.10 Experiencia de usuario — VERIFICADA
- **[HV]** Editor real: `CostSheetFlatTable.tsx` (1 408 l.): columnas No., Concepto, UM, Valor Histórico y Total (solo las cuatro últimas editables, `:93-99`); contenedor `role="grid"` con `tabIndex=0` (`:1235-1238`); clic selecciona, doble clic edita; **teclado** (`:1153-1186`): flechas (con Shift amplían rango), Home/End, Tab/Shift+Tab, Enter/F2 editan, Escape deselecciona, **Ctrl+C / Ctrl+V** copian y pegan bloques (`:1060-1120`, texto tabulado); filas con subfilas no se editan («calculan por sumatoria»); **redimensionado de columnas** por arrastre con anchos persistidos en `localStorage` (`costpro-fc-col-widths-v1`, `:101-104, 842-881`); subir/bajar/añadir subfila/eliminar fila (`:622-676`); sin ordenación por columna. Las celdas **no** llevan `role="gridcell"`/`row`/`columnheader` (accesibilidad parcial).
- **[HV]** Editor de fórmulas: `FormulaEditor.tsx` en línea (Enter guarda, Escape cancela, autoguardado al perder foco) → `CalculationEditorModal.tsx` (texto o constructor `FormulaBuilder` con SUMA, PROMEDIO, MAX, MIN, PCT, ROUND2 e inserción de `ref()`, `vh()`, `AnexoI`, `TotalAnexoI`; vista previa con el motor real).
- **[HV]** Cabecera (`CostSheetHeaderEditor.tsx:43-141`, 5 grupos): Identificación (Resolución: «Res 148/2023» u «Otra», Código, Nombre), Parámetros de operación (UM, cantidad base > 0, nivel de producción, % capacidad instalada solo lectura), Financiera (moneda CUP/USD/EUR/MLC, tasa de cambio con botón `GET /api/exchange-rates?...&source=BCC`, moneda destino, tipo/fecha/fuente de tasa), Entorno organizativo (empresa, organismo, unión, destino: produccion/servicios/comercializacion), Comercialización (cliente, categoría, tipo de costo, precio de venta sugerido). Ningún editor vivo edita la **fecha** de la ficha.
- **[HV]** Firmas: dos textos obligatorios «Elaborado por»/«Aprobado por» (`CostSheetSignatureEditor.tsx:62-104`). Anexos (`CostSheetAnnexEditor.tsx`): columnas con fórmula de solo lectura, coeficiente solo en anexos I y II, selector de columna ajustada, «Precio objetivo» (`solveCoefficient`), añadir/eliminar filas, importar desde inventario, importar/exportar Excel real (`@e965/xlsx`), enlaces de vuelta a las secciones.
- **[HV]** Validaciones en pantalla: barra de problemas fija con precio de venta, unitario y % utilidad (`CostSheetProblemsPanel.tsx`), banner de diagnóstico (`CostSheetView.tsx:531-545`), `ErrorDetailModal` con pestañas «Fórmula Total»/«Fórmula VH», campos obligatorios marcados al salir, `role="alert"`/`aria-invalid` en firmas. Atajos Alt+E/H/P, Alt+1-9, Ctrl+S, Escape (`useExpertModeKeyboard.ts:30-73`).
- **[HV]** Accesibilidad: `role="tablist"`/`aria-selected`, `menuitemradio`, `radiogroup`, objetivos ≥ 44 px, `aria-live` en auditoría, `prefers-reduced-motion`. **Sin vista móvil específica** (`isMobile` declarado y sin usar, `CostSheetView.tsx:253`); adaptable por CSS (corte 768 px).
- **[HV]** Archivos huérfanos (21 de 65): `CostSheetForm`, `CostSheetPreview/Body/Header/Signature/Annexes`, `CostSheetActionsPanel`, `CostSheetBanner`, **`CostSheetComparisonTable`** (comparación de escenarios **no cableada**), `CostSheetMasterRing`, `CostSheetParallelExpert`, `CostSheetSidebarNav`, `CostSheetSidePanel`, `ExpertModeAccordion`, `CostSheetHelpPanel`, `CostSheetFormulaGuide`, `CostSheetCalculator`, tres desplegables antiguos, `HealthBattery`, `CircularProgress`.
- **[HV]** «Exportar Excel» de la ficha produce **CSV** (`src/services/export-service.ts:57-147`) aunque el menú promete «Excel con fórmulas dinámicas»; el XLSX real existe por partes (sección, anexo, generación masiva, plantilla). PDF con jsPDF en cliente, **10 formatos** (`pdf-export-types.ts:67-78`: standard, pro, res148, ejecutivo, contabilidad, auditoria, simplificado, bilingue, comparativo, exportacion) y opciones (omitir ceros, nota de utilidad, forzar ZIP, consolidar). Las rutas `/api/cost-sheets/calculate`, `/import-json` e `/import-anexo` **no se usan desde la interfaz**.
- **[HV]** Flujo: cálculo en cliente; **autoguardado local** cada 90 s de versiones en `localStorage` (`costpro-autosave-versions`, 15 en memoria/5 persistidas, solo en modo Completo; `useAutoSave.ts`); store `cost-sheet-storage` v4/v5 con `persistedDocId`; guardado en nube **manual** (`POST /api/cost-sheets/save` con `{source, id, updateData, currentData}`); la generación masiva **no persiste** fichas. Estados: solo «Guardada en nube» / «Sin guardar»; sin borrador/publicado.
- **[HV]+[HIP]** El esquema Zod del encabezado (`src/validation/schemas.ts:924-945`) no declara `resolution, exchangeRate, targetCurrency, rateDate, rateSource, rateType`, y el de documento descarta `metadata, id, name, version, footer` → **[HIP]** esos campos se pierden al cargar/restablecer una ficha (inferido del comportamiento por defecto de Zod; no ejecutado).

---

## 7. MATRIZ DE EQUIVALENCIA FUNCIONAL (ADNegocio → DataExtractor)

| Funcionalidad | Implementación ADNegocio | Necesidad en DataExtractor | Estrategia | Complejidad | Riesgo |
|---|---|---|---|---|---|---|
| Editor de fichas (tabla) | `CostSheetFlatTable` React: flechas/Tab/Enter/F2/Ctrl+C/V, redimensionado, anchos en localStorage **[HV]** | Alta (núcleo del módulo) | **REQUIERE REIMPLEMENTACIÓN** en `DataGrid` WPF editable (DataExtractor no tiene hoy ningún grid editable) | Alta (primera celda editable del producto, atajos, portapapeles, validación inline) | Medio |
| Motor de cálculo | `calculateFicha`: 6 métodos, padres = `sum(children)`, solver iterativo con damping, `double` + decimal.js parcial **[HV]** | Alta | **REUTILIZABLE CONCEPTUALMENTE + REIMPLEMENTACIÓN** en C# con `decimal`, orden topológico, ciclos bloqueantes | Alta | Alto (precisión contable) |
| Fórmulas | mathjs completo + traducción española + `ref/vh/pror/TotalAnexo…` **[HV]** | Alta | **REQUIERE REDISEÑO**: parser propio de lista blanca (sin evaluador genérico), misma gramática funcional, referencias por **id estable** en vez de posición | Alta | Alto (seguridad y paridad) |
| Resumen por tipo semántico (`summary`) | Suma todas las filas por `type` cableado a ids; `13.2` = TAX **[HV]** | Baja (solo KPIs) | **NO CONVIENE TRASLADAR**: sustituir por totales declarados en la plantilla (filas marcadas como «total de costo», «precio final») | Baja | Alto si se copia |
| Mapeo UI→motor | `buildEngineRows` (clasificación posicional, tipos por id) **y** copia divergente en generación masiva **[HV]** | — | **NO CONVIENE TRASLADAR**: un único modelo (sin mapeo) en DataExtractor | — | Alto si se copia |
| Anexos | Motor de columnas por nombre de clave, coeficiente por columna de ajuste, `norma×precio`, fórmulas por sustitución de texto **[HV]** | Alta | **REUTILIZABLE CONCEPTUALMENTE**: anexos con columnas tipadas y fórmulas declaradas; detección de columnas **explícita** (no por nombre) | Media | Medio |
| Plantillas | 13 de sistema en código + privadas/públicas en Supabase + activa por tienda **[HV]** | Alta | **REIMPLEMENTACIÓN**: plantillas de sistema embebidas + plantillas de usuario en JSON local; sin publicación en nube (**DP**: ¿se necesita compartir?) | Media | Bajo |
| Modo Experto | Vista «Completo» con 4 pestañas **[HV]** | Alta | **REUTILIZABLE CONCEPTUALMENTE**: editor completo | Media | Bajo |
| Modo Asistido | Mapa SVG de solo lectura; «Guardar y Finalizar» no guarda **[HV]** | Media | **REQUIERE REDISEÑO**: asistente guiado que realmente edite la ficha (no portar el mapa decorativo) | Media | Medio |
| Informe / Vistazo | Narrativa con `.docx`; vista previa de PDF en iframe **[HV]** | Media | **REIMPLEMENTACIÓN**: vista de solo lectura + impresión/PDF (**DP** por PDF) | Media | Medio |
| Auditoría y validaciones | `CostSheetAuditView` (flags, cumplimiento, bitácora), barra de problemas **[HV]** | Alta | **REUTILIZABLE CONCEPTUALMENTE**: reglas configurables por plantilla en vez de cableadas; trazabilidad con usuario y hash | Media | Medio |
| Excel | CSV etiquetado como Excel + XLSX por partes **[HV]** | Media | **REIMPLEMENTACIÓN** con OpenXML ya existente (`CeldaExport` tipada): XLSX real de sección/anexo/ficha | Baja | Bajo |
| PDF | jsPDF cliente, 10 formatos, `res148` **[HV]** | Alta | **REIMPLEMENTACIÓN CON REDISEÑO**: DataExtractor no tiene PDF → **DP** (librería con ADR, o impresión WPF `FlowDocument`/«Microsoft Print to PDF») | Alta | Alto |
| Comparación de fichas | Tabla de escenarios huérfana; Arena FC (beta) compara dos fichas **[HV]** | Baja/Media | **REIMPLEMENTACIÓN** diferida (M008): comparación de versiones/escenarios | Media | Bajo |
| Generación masiva | Mapeo divergente, usa `summary.grandTotal`, no persiste **[HV]** | Media | **REQUIERE REDISEÑO** (M008): sobre el motor único, con persistencia y sin `summary` | Media | Alto si se copia |
| Solver (objetivo, coeficiente de anexo) | Bisección sobre el motor **[HV]** | Baja | **REIMPLEMENTACIÓN** diferida | Baja | Bajo |
| IA (Darian) | Nube externa (GLM/Gemini), BYOK **[HV]** | — | **NO CONVIENE TRASLADAR** (rompe el aislamiento sin nube) salvo **DP** | — | Alto |
| Informe narrativo `.docx` | Cliente **[HV]** | Baja | **DEPENDEN DE DECISIÓN DEL PROPIETARIO** | Media | Bajo |
| Analítica / calculadora estructural | Reutiliza centro de análisis de inventario; heurística `es-MX/MXN` **[HV]** | Baja | **NO CONVIENE TRASLADAR** (fuera de dominio) | — | Bajo |
| JSON import/export | Export local con snapshot; importación sin API; `/import-json` sin uso **[HV]** | Alta | **REIMPLEMENTACIÓN** con esquema versionado y validación estricta | Baja | Medio |
| Persistencia | JSONB en Supabase (global, por propietario) + localStorage **[HV]** | Alta | **REIMPLEMENTACIÓN**: almacén local JSON versionado (patrón `JsonDashboardTemplateStore`), independiente de SQL Server | Media | Medio |
| Permisos y roles | Propietario/admin; rol `costo` bloqueado **[HV/HIP]** | — | **DEPENDEN DE DECISIÓN DEL PROPIETARIO** (DataExtractor no tiene usuarios) | — | Bajo |
| Tipo de cambio / moneda | Tasa manual desde API BCC; conversión en PDF **[HV]** | Media | **REIMPLEMENTACIÓN**: tasa manual en cabecera (sin llamada a servicios externos) | Baja | Bajo |
| Reglas declarativas (`rules`) | Solo por prefijo/tipo; `condition` sin evaluar **[HV]** | Baja | **REQUIERE REDISEÑO** como parámetros de plantilla | Baja | Bajo |
| Escenarios / `indirectConfig` | Sin editor vivo; motor los soporta **[HV]** | Baja | **PENDIENTE DE INVESTIGACIÓN** (confirmar necesidad con el propietario) | — | — |
| Fundamento normativo (Res. 148/2023) | Sin cita en el repositorio **[HV]** | Alta | **DEPENDEN DE DECISIÓN DEL PROPIETARIO / [PVN]**: aportar el texto y validar tasas | — | Alto |

---

## 8. ARQUITECTURA PROPUESTA PARA DATAEXTRACTOR (sin implementar)

### 8.1 Delimitación del dominio
- **Responsabilidad exclusiva de Fichas de Costo**: modelo de ficha (cabecera, estructura, anexos), motor de cálculo y su lenguaje de fórmulas, validaciones y trazabilidad, plantillas de ficha, exportación de fichas, almacenamiento local de fichas. **Fuera del dominio**: acceso a SQL Server/Versat, usuarios y permisos, dashboards, IA, inventario.
- **Proyectos** (convenciones reales de `data`):
  1. `src/DataExtractor.Modules.FichasCosto/` (`net10.0`, **sin WPF**, referencias **solo** `DataExtractor.Platform.Domain` y `DataExtractor.Platform.Application`, espejo de `Modules.PlanReal.csproj:12-13`). Namespaces: `DataExtractor.Modules.FichasCosto.Modelo`, `.Motor` (`Tokenizer`, `Parser`, `Expresion`, `GrafoDependencias`, `CalculadoraFichas`, `Redondeo`), `.Validacion`, `.Contratos` (`IFichaCostoStore`, `IExportadorFichasCosto`, `IFuentePlantillasFicha`), `FichasCostoModule` (patrón `PlanRealModule.cs:11-32`). Reutiliza `Money` (redondeo AwayFromZero ya presente en `PlatformDomain.cs:101-122`), `ValidationState/Rule/Result`, `Evidence`.
  2. `src/DataExtractor.App/Views/FichasCostoView.xaml(.cs)` + `ViewModels/FichasCostoViewModel.cs`, composición manual en `Componer()` (patrón `PlanRealView.xaml.cs:36-110`).
  3. Exportadores XLSX/CSV: implementación en `Platform.Infrastructure` (ya tiene OpenXML y `CeldaExport`) o en `App`; nunca en el módulo puro.
  4. Almacén JSON: dentro del módulo (sin dependencias), escritura atómica propia (o reutilizando `PersistenciaJsonAtomica` de la rama 015 si se fusiona).
- **Puntos de registro exactos**: `src/DataExtractor.slnx` (nuevo `<Project Path>`), `DataExtractor.App.csproj:3-7` (referencia), `MainWindow.xaml.cs:56` (campo) y `:96-103` (`NavItem` «Fichas de Costo» **insertado al final, índice 7**, para no desplazar los índices de `:234, 267, 271-273, 281`), `:246` (ampliar `D6`→`D7`), `Assets/Icons.xaml:12-22` (`Icon.Nav.FichasCosto`), `Services/SelftestRecursos.cs:93` (`Items.Count: 7 → 8`), `ci/wpf-ui-smoke.ps1:453` (`$navs`), lista de vistas de `SelftestContraste.cs:66-93`.
- **Regla anti-ciclo**: el módulo nunca referencia `Platform.Runtime`, `Core` ni `App` (precedente de riesgo: `Runtime → Modules.Demo`, `Runtime.csproj:13`). Nada de texto de usuario llega a `ConsultaEjecutor`.

### 8.2 Motor de cálculo nativo (C#, independiente de WPF)
- **Tipo**: `decimal` de principio a fin (sin `double`); división con escala controlada; redondeo **`MidpointRounding.AwayFromZero`** a `Decimales` configurable (2 por defecto) aplicado solo al presentar y en los puntos que la plantilla declare (REDONDEO), no en cada suma parcial.
- **Parser seguro**: analizador léxico + descendente recursivo con **gramática de lista blanca**: números, `+ - * / ^ ( )`, comparadores, funciones `SUMA/SUM, PROMEDIO, MAX, MIN, PCT, REDONDEO, ROUND2, SI/IF, ref, vh, SUM_ANEXO, GET_ANEXO_DATO, GET_ANEXO_FILA_DATO, GET_FILA_DATO`, variables `VH, BASE_TOTAL, COEF, CANTIDAD, children/hijos, AnexoX/TotalAnexoX`; límites de longitud, profundidad y pasos; **sin `eval`, `Assembly.Load`, `dynamic`, Roslyn ni librerías de expresiones**. Errores de sintaxis → `ValidationResult` CRITICAL con posición.
- **Grafo de dependencias** por **id estable (GUID)** de fila; orden topológico; **ciclo → error CRITICAL que bloquea el cálculo** (sin amortiguación); referencia inexistente → CRITICAL (no 0 silencioso); método FIJO/FORMULA/PRORRATEO/ANEXO/COEFICIENTE según §4.2 con padres = suma de hijos salvo FIJO.
- **La interfaz nunca calcula**: la vista solo edita el modelo y muestra `ResultadoCalculo`; el editor de fórmulas usa la misma función `PrevisualizarFormula` del motor.
- **Trazabilidad**: `EntradaAuditoria{ FechaUtc, Usuario/Ambiente, Operacion, FilaId, Antes, Ahora, Regla, FormulaTraducida }`, sellado con hash SHA-256 del documento en cada guardado; retención configurable.
- **Pruebas**: proyecto de consola `tests/DataExtractor.FichasCosto.Tests` con el harness existente (`Check*`, código de salida), fixtures de paridad (§11).

### 8.3 Persistencia (modelo conceptual)
- **Un archivo JSON por ficha** en `%LOCALAPPDATA%\DataExtractor\FichasCosto\{Id}.json` con envoltorio `{ "esquema": 1, "id", "creadoUtc", "modificadoUtc", "hashSha256", "documento": {...} }`; plantillas del sistema embebidas como recursos y plantillas de usuario en `FichasCosto\Plantillas\`; versiones/escenarios como documentos hijos (`FichasCosto\Versiones\{Id}\{n}.json`).
- **Identificadores estables**: GUID de ficha, sección, fila y anexo; numeración visual («4.1.2») solo presentación. **Versionado**: `Esquema` entero + función `Migrar` por versión (patrón `SistemaPlantillas.cs:392-421`); campos desconocidos conservados (`JsonExtensionData`) para no perder información entre versiones (lección de ADNegocio §3.10).
- **Validación de esquema** estricta al importar (tamaños, tipos, referencias, sin credenciales: rechazar claves `password/connectionString/token`); archivo corrupto → cuarentena `*.invalido-{fecha}` y nunca sobrescritura silenciosa; **escritura atómica** (temporal + `File.Replace`), copia de respaldo `.bak` antes de reemplazar; independiente de las bases SQL Server y **sin tablas ni procedimientos en Versat**.

### 8.4 Interfaz (navegación y pantallas)
Ítem «Fichas de Costo» (8.º) en el menú lateral → **una sola vista** con explorador y editor:
1. **Explorador de fichas**: lista (búsqueda incremental con `BusquedaIncrementalBox`, filtros por plantilla/fecha/estado), acciones Nueva, Duplicar, Eliminar (con confirmación), Importar JSON.
2. **Nueva ficha**: diálogo para elegir plantilla (sistema/usuario) y datos mínimos.
3. **Editor** con pestañas (`UnifiedTabs`-like, `role` accesible): **Datos generales** (5 grupos de §3.10, campos obligatorios con validación inline), **Estructura de costos** (`DataGrid` editable: No., Concepto, UM, VH, Total, Método, Base; teclado flechas/Tab/Enter/F2/Esc, Ctrl+C/V, anchos persistidos, filas con hijos bloqueadas, añadir/subfila/eliminar, ordenar), **Anexos** (grid por anexo, coeficiente, importación XLSX/CSV), **Auditoría y validaciones** (lista de problemas con detalle, bitácora), **Vista previa/Exportación**.
4. **Modos como estado de la misma ficha**: Experto (editor completo), Asistido (asistente por pasos que guía y **sí guarda**), Informe (solo lectura con impresión), Vistazo (previsualización del documento). Acciones contextuales (no pantallas): Guardar, Guardar como plantilla, Duplicar, Solver, Exportar XLSX/CSV/PDF, Importar.
- **Reglas de interfaz**: recursos Fluent con `{DynamicResource}` (sin hex, sin emoji, sin la subcadena `Brush.` en `Views/*`), `AutomationProperties.Name` en cada control, objetivos ≥ 44 px, foco visible, `MinWidth 960`, DPI PerMonitorV2, notificaciones por `MainWindow.Notificar` (idealmente mediante interfaz inyectada para no depender del cast a `MainWindow`).

### 8.5 Integración futura con Inteligencia de Negocio (no implementar ahora)
- Datos candidatos: costo unitario planificado, costo total, estructura porcentual por sección, precio de venta y margen cuando existan, comparación entre versiones. **Frontera**: BI solo consume un contrato explícito, validado y versionado (p. ej. `IFichaCostoReadOnlySnapshot { Id, Version, Totales[], Estructura[] }` en `Platform.Application`); Fichas de Costo funciona sin BI; sin referencias de BI al motor ni al almacén.

---

## 9. MODELO DE DATOS Y PERSISTENCIA (detalle)

| Entidad | Campos clave | Relaciones |
|---|---|---|
| `DocumentoFichaCosto` | `Id`, `Esquema`, `Cabecera`, `Secciones[]`, `Anexos[]`, `Firmas`, `Parametros` (tasas configurables, marcadas `[PVN]`), `PlantillaOrigenId`, `ReglasValidacion[]`, `Auditoria[]` | raíz |
| `CabeceraFicha` | código, nombre, fecha, UM, cantidad, nivel de producción, % capacidad, moneda, tasa de cambio (manual), destino/modalidad, empresa/organismo, cliente, categoría, precio de venta sugerido | — |
| `Seccion` / `FilaCosto` | `Id` (GUID), `ParentId`, `Numero` (visual), `Concepto`, `UM`, `ValorHistorico` (decimal?), `FormulaVH`, `FormulaTotal`, `Metodo`, `BaseRef` (IdFila o IdAnexo), `Coeficiente` | jerarquía por `ParentId` |
| `Anexo` / `FilaAnexo` | `Id`, `Titulo`, `Columnas[{Clave, Titulo, Tipo, Formula}]`, `Coeficiente`, `ColumnaAjuste`, `ActivaAjuste`, filas tipadas | referenciado por `BaseRef` |
| `PlantillaFicha` | `Id`, `Nombre`, `Descripción`, `Categoria`, `Modality`, `DocumentoBase`, `Sistema` (bool) | origen de fichas |
| `ResultadoCalculo` | por fila: total, VH calculado, base, coeficiente, auditoría; `Errores[]`; `Resumen` (totales **declarados en la plantilla**) | derivado, no persistido salvo snapshot |
| `EntradaAuditoria` | fecha UTC, usuario/ambiente, operación, fila, antes/después (como texto), regla, fórmula traducida | por fila y por documento |

Almacenamiento, versionado, recuperación, respaldo, importación/exportación e integridad: §8.3.

---

## 10. INTERFAZ PROPUESTA — ver §8.4.

---

## 11. ESTRATEGIA DE PRUEBAS

### 11.1 Motor matemático (proyecto de consola propio)
Casos mínimos por método: FIJO (valor, nulo→0, negativo), FORMULA (aritmética `=10+20→30`, `=10*20→200`, `=(10+20)*2→60`, `=1.1+2→3.1`; referencias `ref/vh`; compuestas; `PCT`, `REDONDEO` half-up; error de sintaxis; referencia inexistente → CRITICAL), PRORRATEO (base histórica 0 → error; base anexo con/sin prefijo), ANEXO/IMPORTAR_ANEXO (suma por prefijo, sin coincidencia → error explícito), COEFICIENTE (coeficiente nulo), dependencias en cadena, **ciclo → bloqueo**, precisión decimal (`0.1+0.2`, importes grandes con 2 decimales, redondeo `2.345→2.35` y `-2.345→-2.35`), negativos, cero.

### 11.2 Integridad documental
Guardar y recuperar idénticos (hash), duplicar (nuevos GUID, referencias reescritas), importar documentos válidos de cada versión de esquema, rechazar corruptos (cuarentena, sin pérdida del original), migración v1→v2, recuperación ante escritura interrumpida (temporal + bak), rechazo de claves de credenciales.

### 11.3 Experiencia de usuario
Edición y teclado (flechas, Tab, Enter, Esc, F2), copiar/pegar, validación inline, cambio de tema Dark/Light en caliente (añadir la vista a `SelftestContraste`), escalado DPI (100/150/200 %), accesibilidad UIA (`AutomationProperties`), resoluciones 1024×720 (runner de CI) y 1920×1080, contraste AA.

### 11.4 Regresión
Actualizar y pasar `SelftestRecursos` (8 ítems), `ci/wpf-ui-smoke.ps1` (`$navs` con «Fichas de Costo»), `DataExtractor.Platform.Tests` completo, `DataExtractor.Tests`/`SqlValidation` (sin cambios en SQL), verificación explícita de que ninguna operación del módulo abre conexiones SQL.

### 11.5 Pruebas de referencia (paridad con ADNegocio)
Fixtures trasladables sin ejecutar código: `src/__tests__/lib/cost-engine-formulas.test.ts` (24 casos con resultados esperados, §4.6), `fixtures/FC-DEMO-243.json`, plantilla `costpro-reinicio.ts` con Anexo I `{2 kg × 25, 3 L × 10}`. **Información que falta y debe aportar el propietario** (no se generó en esta misión por ser read-only): resultados dorados de ADNegocio para (a) la plantilla Reinicio completa con anexos I–V poblados, (b) cada método de cálculo con base cero/nula, (c) un caso de ciclo, (d) los totales que muestran KPIs (precio de venta, unitario, % utilidad). Sin ellos, la paridad solo podrá verificarse en los 24 casos existentes.

---

## 12. RIESGOS Y DECISIONES PENDIENTES DEL PROPIETARIO
1. **[DP] Fundamento normativo**: aportar el texto de la Resolución 148/2023 y validar con un contador las tasas 9,09 %, 14 %, 5 %, 30 %, 10 %, los límites 30 %/1,0/1,5 y la estructura de 16 secciones. Hasta entonces, todo es **[PVN]** y se implementará como parámetro configurable.
2. **[DP] PDF**: DataExtractor no tiene PDF ni impresión. Opciones: librería open-source (requiere ADR, `GUIA_MODULOS_001.md:11`) o impresión WPF. Afecta a la MISIÓN 007.
3. **[DP] Motor contable 014/015**: relación entre `Core/Contabilidad/*` (rama `feat/motor-contable-014`, PR #10 abierto) y Fichas de Costo: ¿base común, consumidor o dominios separados? Debe resolverse antes de la MISIÓN 002.
4. **[DP] Compartir plantillas/fichas entre equipos** (ADNegocio tiene nube): ¿solo local o se requiere exportación/importación de paquetes?
5. **[DP] Escenarios, `indirectConfig`, generación masiva, solver, IA**: confirmar qué capacidades avanzadas se desean.
6. **[DP] Arquitectura Electron**: confirmar que WPF/.NET 10 es la arquitectura vigente y que `rebuild/electron-typescript-v1` está descartada.
7. **[DP] Composición**: ¿crear por fin un `CompositionRoot` y registrar el módulo en `ModuleRegistry`, o mantener el patrón actual?
8. **Riesgos técnicos**: primera celda editable del producto; test `Items.Count == 7`; índices de navegación frágiles; reglas CI textuales (hex/emoji/`Brush.`); documentación de DataExtractor desactualizada; PR #10 puede cambiar `Core` antes de empezar.
9. **Riesgos de seguridad**: ambos repos públicos; rama con nombre tipo clave de API; archivo de prompt con credenciales vivas (rotar). En el módulo: validar imports, parser de lista blanca, rutas controladas.

---

## 13. ROADMAP DE MISIONES (propuesta ajustada)

| Misión | Objetivo | Alcance | Archivos/proyectos | Dependencias | Riesgos | Pruebas | Criterio de aceptación | Evidencias | Cierre |
|---|---|---|---|---|---|---|---|---|---|
| **M002** Diseño técnico y contrato funcional | Cerrar modelo, entidades, interfaces, reglas, persistencia, contratos; parametrizar tasas | Este informe → ADR; esquema JSON v1; gramática; especificación de métodos | `docs/decisions/ADR-006-FICHAS-COSTO.md`, docs de diseño | Decisiones 1, 3, 5, 6, 7 | Solapamiento con 014/015 | Revisión del propietario | ADR aprobado; tasas clasificadas | Documento de diseño | Firmado por el propietario |
| **M003** Motor de cálculo | Implementar motor C# y parser | Proyecto `Modules.FichasCosto` (Motor, Validacion, Modelo) + tests | Nuevos proyectos | M002 | Precisión, paridad | §11.1 + fixtures de paridad | 100 % casos motor; paridad en fixtures disponibles | Salida de la suite | Suite en verde |
| **M004** Gestión documental | Crear, guardar, recuperar, duplicar, plantillas | Almacén JSON versionado, import/export JSON, plantillas de sistema | Módulo + tests | M003 | Pérdida de datos | §11.2 | Round-trip idéntico; corruptos en cuarentena | Suite + inspección de archivos | Verde |
| **M005** Editor Experto | Grid editable tipo Excel | `FichasCostoView`, ViewModel, registro en shell, icono, selftests | App + módulo | M004 | Primera celda editable; CI | §11.3, §11.4 | Edición/teclado/portapapeles; CI Windows verde | Smoke UIA | Verde |
| **M006** Modo Asistido y plantillas | Asistente guiado que guarda | Asistente por pasos, selección de plantillas | App | M005 | UX | Funcionales | Flujo completo asistido → ficha guardada | Grabación/smoke | Verde |
| **M007** Documentos y exportaciones | XLSX/CSV/PDF/impresión | Exportadores, vista de informe | Infrastructure/App | M005; decisión PDF | PDF requiere ADR | Exportación, integridad | XLSX abre en Excel; PDF según decisión | Artefactos | Verde |
| **M008** Capacidades avanzadas | Comparación, escenarios, generación masiva, solver | Solo si el propietario lo confirma | Módulo + App | M007 | Copiar defectos de ADNegocio | Motor | Resultados = editor | Suite | Verde |
| **M009** Validación integral | Pruebas funcionales, contables, visuales y de regresión | Plan completo | Todo | Todas | — | §11 completo | Informe final con evidencias | Informe | Firmado |

Justificación: se mantiene la secuencia propuesta con dos cambios — la **parametrización normativa y el ADR se concentran en M002** (para no implementar tasas sin fundamento) y la **generación masiva se mueve al final** (depende de un motor único ya validado y hoy usa un mapeo defectuoso).

---

## 14. DICTAMEN FINAL

**VIABLE CON CONDICIONES.**

Justificación: la funcionalidad está completamente reconstruida a partir del código y es trasladable con technology nativa (C#/.NET 10/WPF) dentro de las convenciones reales de DataExtractor (módulo `Modules.*` → `Domain`/`Application`, vistas en `App`, almacén JSON versionado, exportación OpenXML existente). Las condiciones son:
1. Reimplementar el motor con `decimal`, parser de lista blanca y referencias por id estable; **no copiar** el resumen por tipo semántico, el mapeo UI→motor ni el mapeo de la generación masiva.
2. Tratar todas las tasas y estructuras «Res. 148/2023» como **parámetros configurables pendientes de validación contable y normativa** hasta que el propietario aporte el texto de la resolución.
3. Resolver antes de M002 las decisiones: motor contable 014/015, PDF, composición, arquitectura vigente.
4. Incorporar fixtures dorados de ADNegocio para la paridad; sin ellos la paridad queda limitada a los 24 casos de prueba existentes.
5. No alterar Plan vs Real, Dashboards, Consultas ni las conexiones SQL: el módulo no referencia `Core`/`Runtime`/`App`, no abre SQL y se registra al final de la navegación.

**No verificado en esta misión**: contenido interno de `public/fc/FC.html`; texto de la Resolución 148/2023; ejecución de cualquier prueba; tipos exactos de `cost_sheets`/`cost_sheet_templates` (sin DDL en el repo); efecto real del descarte de campos del encabezado por Zod; calidad del PDF generado por la generación masiva.
