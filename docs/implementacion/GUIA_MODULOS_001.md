# Guía de incorporación de nuevos módulos

**Misión:** DATAEXTRACTOR-IMPLEMENTATION-001 · **Público:** desarrolladores futuros del núcleo y módulos

## 1. Reglas previas (resumen)

1. Sin abstracciones sin ≥ 2 consumidores reales.
2. El núcleo (Domain/Application/Infrastructure) nunca referencia `Modules.*` ni `App`.
3. Un módulo solo depende de Domain + Application; las implementaciones se inyectan.
4. `decimal` siempre; redondeo solo en `Money`; período 13 jamás mezclado; sin clasificar siempre visible.
5. Sin dependencias nuevas sin ADR.

## 2. Receta paso a paso (con el ejemplo real de PlanReal)

1. **Proyecto:** `src/DataExtractor.Modules.<Nombre>` (net10.0, referencias a `Platform.Domain` + `Platform.Application`).
2. **Definición y registro:**
   ```csharp
   public static class <Nombre>Module
   {
       public const string ModuleId = "<id>";
       public static ModuleDefinition Definition => new()
       {
           Id = ModuleId, Name = "<Nombre>", Description = "…",
           Version = new Version(1, 0, 0),
           RequiredCapabilities = new[] { "sql.real", /* … */ }
       };
       public static void Register(IModuleRegistry registry, <UseCase> useCase) =>
           registry.Register(Definition, useCase.Disponibilidad);
   }
   ```
3. **Caso de uso:** en `Application` (si es compartible) o dentro del módulo si es específico; constructores con puertos (`IRealDataSource`, `IClassifierProvider`, …) — nunca `new` de implementaciones.
4. **Pruebas:** suite nueva o sección `[X]` en `DataExtractor.Platform.Tests`: unitarias con fakes (patrón [U]) + integración con laboratorio (patrón [I]) + casos de aceptación con valores públicos.
5. **UI:** `Views/<Nombre>View.xaml(.cs)` + `ViewModels/<Nombre>ViewModel.cs` en `App`; composición en `Componer()`; navegación con un `RadioButton` en `MainWindow.xaml` y su handler.
6. **Documentación:** sección en este documento + actualización del `README` del repo y del roadmap.

## 3. Mapa de reutilización previsto (por etapa del roadmap)

| Módulo futuro | Reutiliza del núcleo | Añade |
|---|---|---|
| **KPI (Etapa 2)** | `IRealDataSource`, `Measures`, `Periodo`, `PagedResult` | catálogo de indicadores, umbrales, vistas de tendencia |
| **Auditoría (Etapa 3)** | `IRealDataSource` (agregado por clave), `Classifier`, `ValidationRule/Result`, `Evidence` | reglas de auditoría, muestreo, informes de hallazgos |
| **Cuadres (Etapa 4)** | `DesviacionEngine.Cruzar` (patrón de comparación), `ValidationRule` (tolerancias), `PagedResult` | pares de conjuntos, diferencias explicadas, estados de conciliación |
| **Costos (Etapa 5)** | `IPlanDataSource` (presupuestos), `IRealDataSource`, `Classifier` | fichas de costo, absorción, estructuras de producto |
| **Automatización (Etapa 6)** | contratos de trazabilidad (`Evidence`, `IQueryTrace`) | puerto de escritura autorizada (ADR nuevo obligatorio) |

## 4. Pruebas: qué exige el núcleo

- **Unitarias sin DB** para toda regla de dominio/cálculo (fakes de puertos).
- **Integración** contra laboratorio aislado (`DATAEXTRACTOR_TEST_CS` + `DATAEXTRACTOR_TEST_WORKBOOK`); nunca contra producción; sin escrituras.
- **Casos de aceptación con valores públicos** (GD-1/GD-2 del PR #3) como regresión permanente.
- **Cancelación, paginación determinista, redondeo y evidencia** verificados por cada módulo que consulte datos.

## 5. Seguridad: checklist por módulo

- [ ] Sin credenciales/secretos en código ni configuración versionada (DPAPI/entornos).
- [ ] Consultas SELECT fijas; parámetros; whitelist de orden; sin SQL del usuario.
- [ ] Cancelable; con timeout; con límites de página.
- [ ] Sin escrituras en bases contables; solo lectura (laboratorio para pruebas).
- [ ] Trazabilidad sin datos sensibles.
- [ ] Sin datos reales identificables en el repositorio (oráculos en `oracle.local.json`, gitignored).
