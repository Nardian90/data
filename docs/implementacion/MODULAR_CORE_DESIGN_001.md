# Núcleo modular — diseño y contrato de incorporación de módulos

**Misión:** DATAEXTRACTOR-IMPLEMENTATION-001 · **Estado:** implementado (v1.0.0) · **Verificación:** suite `tests/DataExtractor.Platform.Tests` (55 OK)

## 1. Estructura física

```
src/
  DataExtractor.Platform.Domain/            PlatformDomain.cs        (dominio puro)
  DataExtractor.Platform.Application/      ApplicationContracts.cs  (puertos + registro)
                                           PlanVsRealUseCase.cs      (motor + caso de uso)
  DataExtractor.Platform.Infrastructure/   SqlRealDataSource.cs     (Real por SQL)
                                           WorkbookPlanDataSource.cs(Plan/clasificadores por OpenXML)
                                           StreamReportExporter.cs  (CSV/XLSX en flujo)
  DataExtractor.Modules.PlanReal/          PlanRealModule.cs         (definición + registro)
  DataExtractor.App/                       Views/PlanRealView.xaml(.cs)
                                           ViewModels/PlanRealViewModel.cs
  DataExtractor.Core/                      (módulo Vales — intacto, hermano del nuevo)
tests/
  DataExtractor.Platform.Tests/            (21 unitarias + 7 libro + 27 integración)
  DataExtractor.Tests/                     (suite Core original — intacta, 52)
```

## 2. Regla de dependencias (verificada por la estructura de proyectos)

```
Domain ← Application ← Infrastructure
Domain ← Application ← Modules.PlanReal
Infrastructure ← App ; Modules.PlanReal ← App ; Core ← App
```

- El núcleo (Domain/Application/Infrastructure) **jamás** referencia a `Modules.*` ni a `App`.
- Un módulo solo ve Domain + Application (puertos). Las implementaciones concretas (SQL/OpenXML) se **inyectan** desde la raíz de composición.
- `Modules.PlanReal` no contiene UI: la VM vive en `App` (patrón MVVM del proyecto existente).

## 3. Contratos compartidos (consumidores actuales entre paréntesis)

| Puerto | Implementación | Consumidores |
|---|---|---|
| `IRealDataSource` | `SqlRealDataSource` | PlanReal, suite [I], futuro KPI/Auditoría |
| `IPlanDataSource` | `WorkbookPlanDataSource` | PlanReal, suite [I] |
| `IClassifierProvider` | `WorkbookPlanDataSource` | PlanReal, suite [I], futuros Cuadres |
| `IReportExporter` | `StreamReportExporter` | PlanReal (exportar), suite U9 |
| `IModuleRegistry` | `ModuleRegistry` | App (composición), suite U6 |
| `IQueryTrace` | `QueryTrace` | SqlRealDataSource, suite I6 |

Objetos de dominio reutilizable: `Money` (decimal + redondeo único), `Periodo` (mes 13 protegido), `Moneda`, `Classifier`, `ClassificationStatus`, `Evidence`, `PagedResult<T>`, `ValidationRule/Result`, `Measures` (catálogo de medidas), `ModuleDefinition`.

## 4. Registro de módulos

```csharp
var registry = new ModuleRegistry();
PlanRealModule.Register(registry, useCase);          // declara definición + disponibilidad
var estado = registry.AvailabilityOf("planreal");     // Available | NeedsConnection | NeedsPlanSource | Unavailable
```

Sin plugins dinámicos ni DLL externas: composición estática por DI en la raíz (`PlanRealView.Componer()`). Cuando existan 2+ módulos, mover la raíz a `CompositionRoot` en `App` (nota en ADR-001).

## 5. Cómo incorporar los módulos futuros (receta, sin código nuevo del núcleo)

### KPI e indicadores (Etapa 2)
1. Crear `DataExtractor.Modules.Kpi` (→ Domain+Application).
2. Reutilizar `IRealDataSource` (nuevas consultas: añadir método al puerto **solo** si KPI lo necesita y PlanReal lo comparte; si no, definir `IKpiDataSource` propio).
3. Medidas: registrarlas en `Measures`/`MeasureDefinition` (id, unidad, precisión, origen).
4. Definir `KpiModule.Definition` + `Register` y añadir la vista/VM en `App`.
5. Pruebas: unitarias con fakes (patrón U1-U9) + integración con GD existentes.

### Auditoría contable (Etapa 3)
1. `DataExtractor.Modules.Auditoria` reutiliza `IRealDataSource` (agregado por clave), `Classifier` (área/subgrupo), `DesviacionEngine.Validar` (tolerancias) y `Evidence` (trazabilidad).
2. Sus validaciones emiten `ValidationResult` con `ValidationState` (los 5 estados ya existen).
3. Sin tocar PlanReal: el núcleo es quien les da los contratos.

### Cuadres y conciliaciones (Etapa 4)
- `DesviacionEngine.Cruce` demuestra el patrón de comparación de conjuntos con diferencias explicables; Cuadres generaliza con `ValidationRule` (tolerancia absoluta/porcentual) y `PagedResult` para los pares.

### Costos, presupuestos, automatización (Etapas 5-6)
- Reutilizar `IPlanDataSource` (presupuestos) e `IRealDataSource`; la automatización exigirá un nuevo puerto de escritura **con autorización y trazabilidad** (fuera del alcance actual; el núcleo no lo bloquea).

## 6. Qué NO hacer (reglas del núcleo)

- No añadir abstracciones sin ≥ 2 consumidores reales.
- No referenciar `Modules.*` o `App` desde el núcleo.
- No usar `double` para importes; redondeo solo vía `Money`.
- No mezclar el período 13 con meses 1..12 (contrato de `RealQueryFilters`/`Periodo`).
- No ocultar filas sin clasificar: siempre bucket visible + estado.
- No introducir ORMs/DB nueva sin ADR.
