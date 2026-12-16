using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DataExtractor.App.ViewModels;
using DataExtractor.Modules.PlanReal;
using DataExtractor.Platform.Application;
using DataExtractor.Platform.Infrastructure;

namespace DataExtractor.App.Views;

/// <summary>
/// Vista del módulo Plan vs Real. La composición del módulo (raíz de DI) ocurre aquí:
/// el núcleo (Application/Infrastructure) se construye una vez y se inyecta en el
/// módulo; el registro funcional queda en ModuleRegistry para la futura lista de módulos.
/// </summary>
public partial class PlanRealView : UserControl
{
    private PlanRealViewModel? _vm;

    public PlanRealView()
    {
        InitializeComponent();
        Componer();
    }

    private void Componer()
    {
        // Raíz de composición (misiones futuras: mover a un CompositionRoot central si crece).
        var workbookPath = BuscarLibro();
        var real = AppState.Instance.Repo is null
            ? null
            : new SqlRealDataSource(Core.Services.ConnectionProfileStore.BuildConnectionString(
                    AppState.Instance.PerfilActivo!, AppState.Instance.PasswordActiva),
                new QueryTrace(),
                AppState.Instance.PerfilActivo!.CommandTimeoutSeconds);
        if (real is null || workbookPath is null)
        {
            // Estado visible: el módulo no está disponible sin conexión o sin libro del plan.
            Content = new TextBlock
            {
                Text = "El módulo Plan vs Real necesita: (1) una conexión activa (módulo Conexiones) y "
                     + "(2) el libro del plan (02-GE.xlsm). Configure la conexión y vuelva a entrar al módulo.",
                TextWrapping = TextWrapping.Wrap, Margin = new System.Windows.Thickness(20), FontSize = 13
            };
            return;
        }
        var plan = new WorkbookPlanDataSource(workbookPath);
        var useCase = PlanRealModule.BuildUseCase(plan, real, plan);
        var registry = new ModuleRegistry();
        PlanRealModule.Register(registry, useCase);
        _vm = new PlanRealViewModel(useCase, real, new StreamReportExporter());
        DataContext = _vm;
    }

    /// <summary>Busca el libro del plan en las rutas habituales (sin datos embebidos, solo ruta).</summary>
    private static string? BuscarLibro()
    {
        string[] candidatos =
        {
            System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Documents", "02-GE.xlsm"),
            System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Documents", "DataExtractor", "02-GE.xlsm"),
            "C:\\DataExtractor\\02-GE.xlsm",
        };
        return candidatos.FirstOrDefault(System.IO.File.Exists);
    }
}
