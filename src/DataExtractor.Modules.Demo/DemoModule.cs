using DataExtractor.Modules.Demo;

namespace DataExtractor.Modules.Demo;

/// <summary>
/// Registro del módulo Demo en el <see cref="DataExtractor.Platform.Application.IModuleRegistry"/>
/// existente (NO un segundo registro): declara el módulo sintético y su
/// disponibilidad (siempre disponible: no requiere infraestructura).
/// </summary>
public static class DemoModule
{
    public const string ModuleId = "demo";

    /// <summary>Definición del módulo sintético (misma forma que PlanRealModule).</summary>
    public static DataExtractor.Platform.Domain.ModuleDefinition Definition => new()
    {
        Id = ModuleId,
        Name = "Modo Demo (dataset sintético)",
        Version = new Version(1, 0, 0),
        IsAvailable = true,
        Description = "Exploración completa del producto sin SQL Server ni libro real: "
                    + "Plan vs Real, Vales, Consultas y Diagnóstico sobre datos sintéticos deterministas.",
    };

    public static void Register(DataExtractor.Platform.Application.IModuleRegistry registry) =>
        registry.Register(Definition, () => DataExtractor.Platform.Domain.ModuleAvailability.Available);
}
