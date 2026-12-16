using DataExtractor.Platform.Application;
using DataExtractor.Platform.Domain;

namespace DataExtractor.Modules.PlanReal;

/// <summary>
/// Definición del módulo Plan vs Real (primer módulo funcional de la plataforma).
/// Este ensamblado SOLO depende de Domain y Application: nunca del núcleo inverso
/// (el núcleo no referencia este proyecto). La composición ocurre en la raíz (App/tests).
/// </summary>
public static class PlanRealModule
{
    public const string ModuleId = "planreal";

    public static ModuleDefinition Definition => new()
    {
        Id = ModuleId,
        Name = "Plan vs Real",
        Description = "Comparación del plan mensual (BDPlan del libro) contra el Real contable (dbo.AsaldoCtacentro) "
                    + "por área, partida y subgrupo, con desviaciones, clasificación pendiente visible y exportación.",
        Version = new Version(1, 0, 0),
        RequiredCapabilities = new[] { "sql.real", "workbook.plan", "workbook.clasificadores", "export.stream" }
    };

    /// <summary>Registra el módulo en el núcleo con su verificación de disponibilidad.</summary>
    public static void Register(IModuleRegistry registry, PlanVsRealUseCase useCase) =>
        registry.Register(Definition, useCase.Disponibilidad);

    /// <summary>Construye el caso de uso a partir de los puertos (composición externa, sin service locator).</summary>
    public static PlanVsRealUseCase BuildUseCase(IPlanDataSource plan, IRealDataSource real, IClassifierProvider clasif) =>
        new(plan, real, clasif);
}
