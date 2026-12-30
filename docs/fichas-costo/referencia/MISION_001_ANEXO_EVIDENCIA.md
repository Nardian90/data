# ANEXO DE EVIDENCIA — MISIÓN 001 (informes de los cuatro frentes de auditoría)

Informe de solo lectura sobre clones aislados: `/tmp/audit/Costpro` (main @ `4c3915f4fca4`) y `/tmp/audit/data` (main @ `893afef7dba7`). Nada se compiló ni ejecutó. Rutas relativas a la raíz de cada repo. **[HV]** verificado en código · **[DNV]** documentado, no verificado · **[H]** hipótesis. Este anexo conserva la evidencia detallada (ruta:línea) que el informe principal resume.

---

## A. DataExtractor — inventario de la solución

| Proyecto | TFM | NuGet | ProjectReferences |
|---|---|---|---|
| `DataExtractor.App` | `net10.0-windows`, WinExe | ninguno directo | Core, Platform.Infrastructure, Modules.PlanReal, Modules.Demo, Platform.Runtime (`App.csproj:3-7`) |
| `DataExtractor.Core` | `net10.0` | `Microsoft.Data.SqlClient 6.1.1`, `DocumentFormat.OpenXml 3.3.0` (+Framework), `System.Security.Cryptography.Pkcs 11.0.1` (sin uso en código), `ProtectedData 9.0.9` (`Core.csproj:12-16`) | ninguno |
| `DataExtractor.Platform.Domain` | `net10.0` | ninguno | ninguno |
| `DataExtractor.Platform.Application` | `net10.0` | ninguno | Domain (`Application.csproj:9`) |
| `DataExtractor.Platform.Infrastructure` | `net10.0` | SqlClient, OpenXml, Pkcs | Application (`:9`) |
| `DataExtractor.Platform.Runtime` | `net10.0`, sin WPF | ninguno | Core, Application, **Modules.Demo** (`Runtime.csproj:11-13`) |
| `DataExtractor.Modules.PlanReal` | `net10.0` | ninguno | Domain, Application (`PlanReal.csproj:12-13`) |
| `DataExtractor.Modules.Demo` | `net10.0` | ninguno | Core, Application (`Demo.csproj:14-15`) |
| `tests/DataExtractor.Platform.Tests` | Exe | ninguno | los 8 de `src/` (`Platform.Tests.csproj:12-21`) |
| `tests/DataExtractor.SqlValidation` | Exe | ninguno | Core |
| `tests/DataExtractor.Tests` | Exe | ninguno | Core |

Grafo: `Domain → ∅`, `Core → ∅`, `Application → Domain`, `Infrastructure → Application`, `PlanReal → Domain+Application`, `Demo → Core+Application`, `Runtime → Core+Application+Demo`, `App → Core+Infrastructure+PlanReal+Demo+Runtime`. Sin ciclos hoy.

Composición (sin contenedor DI): inyección manual en la vista (`Views/PlanRealView.xaml.cs:84-92`, Demo `:103-108`); singleton `AppState.Instance` (`MainWindowViewModel.cs:34-35,61`, `PlanRealView.xaml.cs:40,47`, `DashboardsView.xaml.cs:85`, `EspacioConsultaView.xaml.cs:204`); 42 llamadas `((MainWindow)Application.Current.MainWindow).Notificar(...)`; vistas instanciadas en el constructor de `MainWindow` (`MainWindow.xaml.cs:49-56`).

Tipos del núcleo (`Platform.Domain/PlatformDomain.cs`): `ModuleDefinition` (:16-26), `ModuleAvailability` (:29-35), `Periodo` (:85), `Moneda` (:93), `Money` (:101-122), `MeasureDefinition`/`CalculatedMeasure` (:128-140), `Dimension` (:143-154), `ValidationState/Rule/Result` (:160-196), `Evidence` (:175-190), `PagedResult<T>` (:199-210), `Classifier` (:213-226), `QueryExecution` (:229-238). Puertos (`Platform.Application/ApplicationContracts.cs`): `IModuleRegistry/ModuleRegistry` (:13-36), `IDataSourceProvider` (:41), `CeldaExport` (:203-216), `IReportExporter` (:221-225), `IQueryTrace` (:228-243). Estado (`Platform.Runtime/AppState.cs`): `Store` (:12), `Modo` (:15), `Perfiles/PerfilActivo` (:20-21), `PasswordActiva` (:22), `Motor` (:26), `EstadoCambio` (:30), `Activar` (:81-91), `CadenaConexionActiva` (:101), `TraductorErrores` (:139). `Core/Services/AppServices.cs` contiene `ConnectionProfileStore` (:9-329), `PasswordProtector` (:342-431), `AppLogger` (:434-467): no es un localizador de servicios.

Navegación (`MainWindow.xaml.cs:96-103`): Inicio :96, Conexiones :97, Consultas :98, Dashboards :100, Plan vs Real :101, Diagnóstico :102, Configuración :103. `ListBox NavModulos` (`MainWindow.xaml:60-93`), lateral 220↔56 px (:294-305), `Ctrl+1..6` (:246), `Contenido.Content` (:257-261), navegación por índice (:234, 267, 271-273, 281). Aserciones que dependen del número de ítems: `Services/SelftestRecursos.cs:93` (`Items.Count: 7`), `ci/wpf-ui-smoke.ps1:453`.

Persistencia (`%LOCALAPPDATA%\DataExtractor\`): `connections.json` (`AppServices.cs:9-329`, atómico :157-214, sin versión), `appsettings.json` (`ThemeManager.cs:30-77`), `settings.json` (`ConfigView.xaml.cs:79-110`, sin consumidores), `planreal_config.json` (`PlanRealView.xaml.cs:28,157-178`), `window-state.json` (`MainWindow.xaml.cs:68-74,190-222`), `Dashboards/*.json` (`SistemaPlantillas.cs:271-421`, `EsquemaActual = 2` :143, migración :392-421, `.invalido` :383), `logs/` (`AppServices.cs:437-459`), `crash_log.txt` (`App.xaml.cs:29,78`). Contraseñas: DPAPI `CurrentUser` (`AppServices.cs:352-361, 364-380`), `ProfilePasswordPolicy.Apply` (`ProfilePasswordPolicy.cs:55-82`), cadena con `SqlConnectionStringBuilder`, `Encrypt=true`, `ConnectTimeout=15`, `MaxPoolSize=5` (:306-328).

Exportación: `Core/Services/Exporters.cs` (CSV `;` :40-66; XLSX OpenXML SAX con `InlineString` :70-134), `Platform.Infrastructure/StreamReportExporter.cs` (`<T>`, CSV :38, XLSX :40, atómico `.partial` :42-58, fórmulas neutralizadas :107-113), `Core/Analytics/ExportadorCsv.cs`. Sin PDF ni impresión.

Pruebas: tres consolas `Exe` con `Check/CheckEq/Skip` (`Platform.Tests/Program.cs:41-52`, `SqlValidation/Program.cs:39-41`, `Tests/Program.cs:23-28`); `dotnet run --project tests/...` (`tests/README.md:34,58`); abortan sin `DATAEXTRACTOR_TEST_CS` (`Tests/Program.cs:79-85`). Restricciones textuales en `Platform.Tests/Program.cs`: sin hex en `Views/*.xaml` (1709-1721), sin emoji (1723-1729), sin `Brush.` en vistas ni `MainWindow` (1731-1742), `App.xaml` sin `Theme.`/`Fluent.xaml` (1968-1970), sin `WPF-UI`/`WPF0001` en csproj (1973-1978).

CI: `.github/workflows/ci.yml` (`windows-latest`, SDK 10.0.405 exacto :32-46, build :47-50, `Platform.Tests` :52, `DataExtractor.Tests` con secreto :53-57); `.github/workflows/windows-wpf-ui-smoke.yml` (`ci/wpf-ui-smoke.ps1`, publish :103, 7 ítems :453-458). Publicación: `App.csproj:34-38` (`win-x64`, autocontenido, archivo único comprimido); `global.json` SDK 10.0.405; `Directory.Build.props:7` `EnableWindowsTargeting`; `app.manifest:19` PerMonitorV2.

Seguridad: sin transacciones ni validador de solo-SELECT (`ConsultaEjecutor.cs:59,62,101,107,159`); SQL constante con parámetros (`SqlQueries.cs`, `ConsultaDefinicion.cs:40-43`, `ConsultaEjecutor.cs:179-203`); un único `Process.Start` con ruta fija (`ConfigView.xaml.cs:70-74`); sin `Assembly.Load`/`Reflection.Emit`/`dynamic`/Roslyn/`XamlReader.Load`; `Path.Combine(_directorio, plantilla.Id + ".json")` (`SistemaPlantillas.cs:317`); exportaciones sin cifrar.

Ramas remotas relevantes: `rebuild/electron-typescript-v1` (tip `ce4094a`, 22 commits sobre `main`, elimina los proyectos .NET; sin rastro en `main`), `feat/motor-contable-014` (añade `Core/Contabilidad/*`, ~3 013 líneas; PR #9 fusionado solo en la rama 013), `audit/015-adversarial-hardening` (PR #10 abierto; añade `Core/Services/PersistenciaJsonAtomica.cs`).

Contradicciones documentación ↔ código: `CURRENT_ARCHITECTURE.md:3-13` (3 proyectos), `:27` (`AppServices` con `AppSettings/Credencial`), `:18` (paleta propia), `:48` (Linux en CI); `TARGET_ARCHITECTURE.md:17-32` (DI con `Microsoft.Extensions.DependencyInjection`), `:137-142` (fallback Base64); `GUIA_MODULOS_001.md:33` (`RadioButton`), `:15`; `MODULAR_CORE_DESIGN_001.md:57` y `ADR_001:60` (`CompositionRoot` inexistente); `src/README.md:9,32`; `README.md:59,65-66`; `CHANGELOG.md:8-35`; `COMPILACION.md:8-11,61`; `tests/README.md:3`; comentarios `MainWindow.xaml.cs:91`, `MainWindow.xaml:17-18`.

---

## B. ADNegocio — esquema de base de datos y API

`product_cost_sheets` (`supabase/migrations/20260615000002_…sql:13-26`): `id UUID`, `product_id UUID FK`, `store_id UUID FK`, `template_id TEXT`, `modalidad TEXT CHECK ('produccion','servicios','comercializacion')`, `calculated_data JSONB NOT NULL DEFAULT '{}'`, `cost_price NUMERIC(12,2) NOT NULL DEFAULT 0`, `cost_price_updated_at TIMESTAMPTZ`, `sync_status TEXT CHECK ('pending','synced','conflict')`, timestamps, `deleted_at`. Índice único parcial por producto (`20260615000003_…sql:14-16`). RLS :35-74 (INSERT/UPDATE roles `admin, manager, encargado, costo`; DELETE solo admin global). RPCs `get_or_create_product_cost_sheet` (:99-181) y `save_product_cost_sheet` (:185-252), sin uso por la API (`src/app/api/product-cost-sheets/route.ts:212-217`).

`store_cost_templates` (`20260615000001_…sql:12-26`): `template_data JSONB`, `modalidad`, `pdf_format TEXT DEFAULT 'res148'`, `is_active`, `UNIQUE(store_id)` (:25). RLS :34-74 (sin rol `costo`). RPC :88-147 sin uso (`src/app/api/store-cost-templates/route.ts:96-108`).

`cost_sheets` (terminal) y `cost_sheet_templates`: **sin `CREATE TABLE` en el repositorio** (`audit-evidence/REM-INV-4/10-drift-register.md:15`; `20261110120000_cp_plantillas_privadas_propietario.sql:68,75`); columnas escritas por la app `id, name, description, category, data, created_by, created_at, updated_at` (`save/route.ts:183-184, 233-244, 265-275`); tabla global sin `store_id`; RLS `cost_sheets_selective_read` y `cost_sheets_owner_manage` (`20260326_multi_tenant_hardening.sql:27-50`); RLS de plantillas `20261110120000_…sql:107-190`. Toda la ficha se guarda como JSON (`number` de JavaScript) en una sola columna; solo `cost_price` es `NUMERIC(12,2)`.

Rutas: `cost-sheets/save` (auth+CSRF, 30/min; `costSheetSaveSchema` `src/validation/api-schemas.ts:119-124` sin validación estructural; recalcula :157-162; escribe :233-275), `calculate` (60/min; `FichaJSONSchema`+`validateFicha` :32-46), `import-json` (:37), `import-anexo` (CSV/XLSX :60-72; `anexoId` sin validar), `export-pdf` (`z.unknown()+passthrough()` :39-49; solo `application/pdf` :70), `ai/chat` (10/min; Gemini/GLM :115-134), `cost-sheet-templates` (+`[id]`, `duplicate`, `publish`, `unpublish`, `store`), `product-cost-sheets` (+`auto-generate`, `generate-from-template`, `invalidate`, `recalculate`, `quick-pdf`), `store-cost-templates`.

Pruebas del módulo: `src/__tests__/lib/cost-engine-formulas.test.ts` (24 casos), `cost-sheets-save.test.ts`, `fc-schemas`, `fc-generator-service`, `fc-automation`, gateway de plantillas, contratos; E2E `e2e/cost-sheet-flow.spec.ts`, `fc-automation`, `fc-template-picker`, `fc-vistazo-pdf`, `fc-accessibility`. Umbral de cobertura del motor 40 % (`vitest.config.ts:58`). El test «RLS Database-Level» usa mocks (`fc-rls-database.test.ts:44-56, 183`); el bloque live es un `expect(true)` bajo `skipIf` (:728-739).

Auditorías previas: `docs/fc-mvp/fc-mvp-integration.md` (2026-09-16, «MVP READY»), `audit-evidence/GATE1.4/02-ficha-costo-audit.md` (2026-09-21), `docs/audits/FICHAS_COSTO_FLUJO_INTEGRAL_2026-11-13.md` (9 problemas corregidos, sin migraciones :66), `docs/audits/fc-producto-plantilla-inventario-20261110.md` y `docs/audits/2026-12-01-fichas-costo-experto-ux/INFORME.md` (no leídos).

`public/fc/FC.html`: blob 542 503 bytes, con `index.html`, `sw.js`, `manifest.webmanifest`, `release-manifest.json` e `src/app/fc/route.ts`; monolito externo `Nardian90/fichascosto` v12.10.0, motor `computeFicha` propio, cuentas locales `usuario`/`admin` (PBKDF2) según `fc-mvp-integration.md:109`. Contenido interno no inspeccionado.

---

## C. ADNegocio — inventario de componentes de `cost_sheet/` (65 archivos, 22 373 líneas)

Alcanzables desde `CostSheetView`: `CostSheetModuleNav` (295), `CostSheetModeDropdown` (109), `CostSheetMainTabs` (216), `CostSheetFichaIdBar` (78), `CostSheetNav` (222), `CostSheetOptionsDropdown` (82), `CostSheetHeaderEditor` (530), `CostSheetFlatTable` (1 408), `CostSheetCardView` (446), `CostSheetSectionActionsPanel` (118), `cost-sheet-view-shared.ts` (94), `FormulaEditor` (284), `CalculationEditorModal` (638), `FormulaBuilder` (367), `CostSheetAnnexEditor` (673), `ProductInventoryPicker` (160), `CostSheetSignatureEditor` (122), `CostSheetSummary` (641), `CostSheetAuditView` (849), `CostSheetAuditLog` (83), `ErrorDetailModal` (456), `UnifiedTabs` (181), `CostSheetProblemsPanel` (154), `CostSheetExportModal` (514), `CostSheetPdfPreview` (221), `CostSheetWizard` (304), `CostSheetInteractiveTable` (787, solo vía `assisted/ContextualPanel.tsx:178`), `CostSheetNarrative` (1 133), `CostSheetQuickMode` (242), `CostSheetMassiveGenerator` (235) + `MassiveGeneratorForm/Preview/Progress/utils/types`, `GenEasyView` (234), `SteelStructureCalculator` (551), `CostAnalyticsView` (286), `ArenaFC` (1 194), `DarianEditor` (307), `CostSheetTemplateExplorer` (1 689), `CostSheetSaveAsTemplateDialog` (510), `ConfirmDialog` (8). Subdirectorio `assisted/` (13 archivos, 3 686 líneas, todos alcanzables vía `CostSheetWizard.tsx:11-22`): `constants` (818), `SmartSidebar` (775), `InteractiveCostMap` (392), `ContextualPanel` (375), `useSimulation` (308), `SvgNode` (277), `SvgLayer` (223), `map-layout` (170), `MapControls` (95), `Confetti` (82), `ModeTabs` (54), `FinancialOverview` (68), `types` (49). Ninguno escribe en el store ni llama API.

Huérfanos (21): `CostSheetFormulaGuide`, `CostSheetHelpPanel`, `CostSheetCalculator`, `CostSheetAnnexes`, `CostSheetBody`, `CostSheetHeader`, `CostSheetSignature`, `CostSheetPreview`, `CostSheetForm`, `CostSheetActionsPanel`, `CostSheetBanner`, `CostSheetComparisonTable`, `CostSheetMasterRing`, `CostSheetParallelExpert`, `CostSheetSidebarNav`, `CostSheetSidePanel`, `ExpertModeAccordion`, `CostSheetFCDropdown`, `CostSheetGenerateDropdown`, `CostSheetHelpDropdown`, `HealthBattery`, `CircularProgress`.

Herramientas verificadas: Importar/Exportar JSON (`useCostSheetActions.ts:205-246`, sin API), Exportar Excel = CSV (`src/services/export-service.ts:57-147`), XLSX real por partes (`src/services/excel-service.ts:9, 86, 123, 249, 292, 39`), PDF con jsPDF (`src/lib/export/pdf-generator.ts`, 10 formatos `pdf-export-types.ts:67-78`), plantillas (`src/services/cost-sheet-template-service.ts:80-108, 162-199`), generación masiva (no persiste, `MassiveGenerator.utils.ts:392-424`), calculadora estructural (`SteelStructureCalculator.tsx:57-62, 116-136`), auditoría (`CostSheetAuditView.tsx:394-463, 486-490`), analítica (`CostAnalyticsView.tsx:126-140, 176, 209`), IA (`DarianEditor.tsx:92, 123, 169-188`), informe `.docx` (`CostSheetNarrative.tsx:453-625`), Arena FC (`ArenaFC.tsx:263, 535, 1174, 1181`), fórmulas (`CalculationEditorModal.tsx:50, 165, 521-571`; `FormulaBuilder.tsx:42-48`).

---

## D. Limitaciones declaradas por los frentes
- No se compiló ni ejecutó nada (WPF, selftests, smoke, vitest); el comportamiento en pantalla es lectura estática.
- No leídos a fondo: `ProveedorAnaliticoSql.cs`, `ValesRepository.cs`, `SqlRealDataSource.cs`, `ConsultaDefinicion.cs`, `WorkbookPlanDataSource.cs`, bloques 15-17 del smoke, `artifacts/` de `data`; `src/lib/ipv/costEngine.ts`, `src/services/cost-sheet-template-service.ts` completo, `docs/arquitectura/FORMULA_CATALOG.md`.
- Tipos exactos de `cost_sheets`/`cost_sheet_templates`, definiciones `is_global_admin`/`has_store_role`/`is_store_member`, límites de tamaño de body: no verificados.
