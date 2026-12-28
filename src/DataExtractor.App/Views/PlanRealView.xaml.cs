using System.IO;
using System.Windows;
using System.Windows.Media;
using DataExtractor.Platform.Runtime;
using System.Windows.Controls;
using DataExtractor.App.ViewModels;
using DataExtractor.Modules.PlanReal;
using DataExtractor.Platform.Application;
using DataExtractor.Platform.Infrastructure;

namespace DataExtractor.App.Views;

/// <summary>
/// Vista del módulo Plan vs Real. La composición del módulo (raíz de DI) ocurre aquí.
///
/// REM-002 Fase E:
/// - La ubicación del 02-GE.xlsm es CONFIGURABLE: diálogo de archivos y persistencia
///   local en %LOCALAPPDATA% (JSON, sin secretos — solo la ruta).
/// - Validación REAL del perfil activo antes de construir la conexión SQL.
/// - Si falta conexión o libro, la vista muestra un mensaje claro y un botón
///   REINTENTAR: tras configurar las fuentes, el módulo se recupera sin reiniciar.
/// </summary>
public partial class PlanRealView : UserControl
{
    private PlanRealViewModel? _vm;
    private static readonly string ConfigDir =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DataExtractor");
    private static readonly string ConfigFile = Path.Combine(ConfigDir, "planreal_config.json");

    public PlanRealView()
    {
        InitializeComponent();
        Componer();
    }

    private void Componer()
    {
        // PR #5: en modo Demo la vista se compone con las fuentes SINTÉTICAS del
        // entorno (mismo UseCase real, mismos contratos; sin SQL ni libro 02-GE).
        if (AppState.Instance.Modo == ModoApp.Demo)
        {
            ComponerDemo();
            return;
        }

        // E: validar el perfil activo ANTES de construir la conexión (sin 'PerfilActivo!' inseguro)
        var perfil = AppState.Instance.PerfilActivo;
        if (perfil is null)
        {
            MostrarPendiente(
                "No hay una conexión activa.",
                "Configure una conexión en el módulo «Conexiones» y vuelva aquí.");
            return;
        }
        // Nota: no exigimos conexión PROBADA aquí — la VM reporta el estado real al
        // cargar metadatos; solo validamos que el perfil sea utilizable.
        if (string.IsNullOrWhiteSpace(perfil.Server) || string.IsNullOrWhiteSpace(perfil.Database))
        {
            MostrarPendiente(
                "El perfil de conexión activo está incompleto.",
                $"Perfil «{perfil.Name}»: faltan servidor o base de datos. Configúrelo en «Conexiones».");
            return;
        }

        var workbook = BuscarLibro();
        if (workbook is null)
        {
            MostrarPendiente(
                "Falta el libro del plan (02-GE.xlsm).",
                "Use «Seleccionar libro…» para ubicarlo. La ruta se guarda localmente (sin secretos).",
                conSeleccionLibro: true);
            return;
        }
        if (!ValidarEstructuraLibro(workbook, out var errorEstructura))
        {
            MostrarPendiente(
                $"El libro seleccionado no tiene la estructura esperada: {errorEstructura}",
                "Seleccione el 02-GE.xlsm correcto (debe contener BDPlan, ClasifCC y CATCAreas).",
                conSeleccionLibro: true);
            return;
        }

        // Composición normal
        var real = new SqlRealDataSource(
            Core.Services.ConnectionProfileStore.BuildConnectionString(perfil, AppState.Instance.PasswordActiva),
            new QueryTrace(),
            perfil.CommandTimeoutSeconds);
        var plan = new WorkbookPlanDataSource(workbook);
        var useCase = PlanRealModule.BuildUseCase(plan, real, plan);
        var registry = new ModuleRegistry();
        PlanRealModule.Register(registry, useCase);
        _vm = new PlanRealViewModel(useCase, real, new StreamReportExporter());
        DataContext = _vm;
    }

    /// <summary>
    /// PR #5: composición con las fuentes del Demo (contratos reales; motor REAL).
    /// El UseCase es el MISMO de producción: solo cambian los puertos inyectados.
    /// </summary>
    private void ComponerDemo()
    {
        // REM-001/D2: la ÚNICA puerta de proveedores del entorno (EntornoFactory).
        var (plan, real, clasif) = EntornoFactory.FuentesPlanReal();
        var useCase = PlanRealModule.BuildUseCase(plan, real, clasif);
        var registry = new ModuleRegistry();
        PlanRealModule.Register(registry, useCase);
        DataExtractor.Modules.Demo.DemoModule.Register(registry);
        _vm = new PlanRealViewModel(useCase, real, new StreamReportExporter());
        DataContext = _vm;
    }

    /// <summary>Pantalla de estado con reintento (E: la vista nunca queda inutilizable en silencio).</summary>
    private void MostrarPendiente(string titulo, string detalle, bool conSeleccionLibro = false)
    {
        var fgTexto = (Brush)FindResource("TextFillColorPrimaryBrush");
        var fgSecundario = (Brush)FindResource("TextFillColorSecondaryBrush");
        var panel = new StackPanel { Margin = new Thickness(24) };
        panel.Children.Add(new TextBlock { Text = titulo, FontSize = 15, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Foreground = fgTexto });
        panel.Children.Add(new TextBlock { Text = detalle, FontSize = 12.5, Margin = new Thickness(0, 8, 0, 0), TextWrapping = TextWrapping.Wrap, Foreground = fgSecundario });
        var botones = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 14, 0, 0) };
        var reintento = new Button { Content = "Reintentar", Style = (Style)FindResource("BtnPrimario"), Margin = new Thickness(0, 0, 8, 0) };
        reintento.Click += (_, _) => Componer();
        botones.Children.Add(reintento);
        if (conSeleccionLibro)
        {
            var seleccion = new Button { Content = "Seleccionar libro…", Style = (Style)FindResource("BtnSecundario") };
            seleccion.Click += (_, _) => { SeleccionarLibro(); Componer(); };
            botones.Children.Add(seleccion);
        }
        panel.Children.Add(botones);
        Content = panel;
    }

    /// <summary>Diálogo para elegir el 02-GE.xlsm; la ruta se persiste localmente (sin secretos).</summary>
    private void SeleccionarLibro()
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Seleccionar el libro del plan (02-GE.xlsm)",
            Filter = "Libro de Excel con macros (*.xlsm)|*.xlsm|Libro de Excel (*.xlsx)|*.xlsx",
            FileName = "02-GE.xlsm",
        };
        if (dlg.ShowDialog() != true) return;
        if (!ValidarEstructuraLibro(dlg.FileName, out var error))
        {
            // PR #5: diálogo propio con tema (sin MessageBox nativo: no sigue el tema).
            Controls.AlertDialog.Mostrar(
                "El libro no tiene la estructura esperada",
                error,
                Controls.AlertDialog.Nivel.Aviso);
            return;
        }
        GuardarRutaLibro(dlg.FileName);
    }

    // ─────────── configuración local (sin secretos: solo rutas) ───────────
    private static string? LeerRutaLibro()
    {
        try
        {
            if (!File.Exists(ConfigFile)) return null;
            var json = System.Text.Json.JsonDocument.Parse(File.ReadAllText(ConfigFile));
            if (json.RootElement.TryGetProperty("workbookPath", out var p) && p.GetString() is { } s)
                return s;
            return null;
        }
        catch { return null; }
    }

    private static void GuardarRutaLibro(string ruta)
    {
        try
        {
            Directory.CreateDirectory(ConfigDir);
            File.WriteAllText(ConfigFile, System.Text.Json.JsonSerializer.Serialize(new { workbookPath = ruta }));
        }
        catch { /* la configuración local es best-effort; el módulo sigue pidiendo el libro */ }
    }

    /// <summary>Busca el libro: primero la ruta configurada, luego las rutas habituales.</summary>
    private static string? BuscarLibro()
    {
        var configurada = LeerRutaLibro();
        if (!string.IsNullOrWhiteSpace(configurada) && File.Exists(configurada)) return configurada;
        string[] candidatos =
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Documents", "02-GE.xlsm"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Documents", "DataExtractor", "02-GE.xlsm"),
            "C:\\DataExtractor\\02-GE.xlsm",
        };
        return candidatos.FirstOrDefault(File.Exists);
    }

    /// <summary>Valida que el libro contenga las hojas que el módulo necesita (sin cargarlo entero).</summary>
    private static bool ValidarEstructuraLibro(string ruta, out string error)
    {
        error = "";
        try
        {
            using var doc = DocumentFormat.OpenXml.Packaging.SpreadsheetDocument.Open(ruta, isEditable: false);
            var wb = doc.WorkbookPart!.Workbook;
            var nombres = wb.Descendants<DocumentFormat.OpenXml.Spreadsheet.Sheet>()
                           .Select(s => s.Name?.Value ?? "").ToList();
            foreach (var requerida in new[] { "BDPlan", "ClasifCC", "CATCAreas" })
            {
                if (!nombres.Any(n => string.Equals(n, requerida, StringComparison.OrdinalIgnoreCase)))
                {
                    error = $"falta la hoja «{requerida}» (hojas: {string.Join(", ", nombres.Take(8))}…)";
                    return false;
                }
            }
            return true;
        }
        catch (Exception ex)
        {
            error = $"no se pudo abrir ({ex.GetType().Name}: {ex.Message})";
            return false;
        }
    }
}
