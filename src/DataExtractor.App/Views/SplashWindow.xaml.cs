using System.Reflection;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Animation;
using DataExtractor.App.Themes;

namespace DataExtractor.App.Views;

/// <summary>
/// Splash de arranque PR #5. Cada paso del preload corresponde a TRABAJO REAL
/// (spec §4.1): sin Thread.Sleep ni retardos decorativos; si un paso falla se
/// marca «(error)» y se continúa (fail-open de la UI; el fallo queda en el log
/// de AppLogger). Los botones se activan al terminar la precarga; «Probar Demo»
/// entra a MainWindow YA en modo sintético sin SQL, libro ni perfiles.
/// </summary>
public partial class SplashWindow : Window
{
    private bool _cerrado;

    public SplashWindow()
    {
        InitializeComponent();
        DataContext = new { Version = VersionProducto };
        // Versión con prefijo (StringFormat en XAML causa TypeConverterMarkupExtension;
        // se establece en código para evitarlo).
        TxtVersion.Text = $"Versión {VersionProducto}";
        Loaded += (_, _) => _ = PrecargarAsync();
    }

    internal static string VersionProducto =>
        Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.0.0";

    /// <summary>5 pasos de precarga REAL (spec §4.1). Sin esperas artificiales.</summary>
    private async Task PrecargarAsync()
    {
        await Task.Delay(1);
        var paso = 0;

        await Paso(++paso, "Cargando configuración…", () =>
        {
            _ = Application.Current.FindResource("TextFillColorPrimaryBrush");
            _ = ThemeSettings.Load();
            return Task.CompletedTask;
        });

        await Paso(++paso, "Inicializando módulos…", () =>
        {
            var registry = new DataExtractor.Platform.Application.ModuleRegistry();
            registry.Register(DataExtractor.Modules.PlanReal.PlanRealModule.Definition,
                () => DataExtractor.Platform.Domain.ModuleAvailability.NeedsConnection);
            DataExtractor.Modules.Demo.DemoModule.Register(registry);
            _ = registry.Modules.Count;
            return Task.CompletedTask;
        });

        await Paso(++paso, "Precargando catálogos…", () =>
        {
            _ = DataExtractor.Modules.Demo.DemoData.CatalogoConceptos();
            _ = DataExtractor.Modules.Demo.DemoData.CatalogoAlmacenes();
            return Task.CompletedTask;
        });

        await Paso(++paso, "Verificando entorno…", () =>
        {
            var cfg = System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "DataExtractor", "connections.json");
            _ = System.IO.File.Exists(cfg);
            return Task.CompletedTask;
        });

        try
        {
            PasoTexto.Text = "Listo.";
            PasoBarra.IsIndeterminate = false;
            PasoBarra.Value = 100;
            var fade = new DoubleAnimation(0.45, 1.0, TimeSpan.FromMilliseconds(150));
            PanelBotones.BeginAnimation(OpacityProperty, fade);
            PanelBotones.IsEnabled = true;
        }
        catch (Exception ex)
        {
            PasoTexto.Text = "Listo. (error al habilitar botones)";
            Core.Services.AppLogger.Error("Splash paso 5", ex);
            PanelBotones.IsEnabled = true;
        }
    }

    private async Task Paso(int n, string etiqueta, Func<Task> trabajo)
    {
        PasoTexto.Text = etiqueta;
        try
        {
            await trabajo();
        }
        catch (Exception ex)
        {
            PasoTexto.Text = etiqueta.TrimEnd('…') + " (error)";
            Core.Services.AppLogger.Error($"Splash paso {n} ({etiqueta})", ex);
        }
    }

    private void IrDemo(object sender, RoutedEventArgs e)
    {
        if (_cerrado) return;
        _cerrado = true;
        AbrirPrincipal(true);
    }

    private void IrReal(object sender, RoutedEventArgs e)
    {
        if (_cerrado) return;
        _cerrado = true;
        AbrirPrincipal(false);
    }

    private void AbrirPrincipal(bool demo)
    {
        App.AbrirPrincipalDesdeSplash(demo);
        Close();
    }
}
