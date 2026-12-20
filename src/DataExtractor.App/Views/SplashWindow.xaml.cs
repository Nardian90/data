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
        Loaded += (_, _) => _ = PrecargarAsync();
    }

    internal static string VersionProducto =>
        Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.0.0";

    /// <summary>5 pasos de precarga REAL (spec §4.1). Sin esperas artificiales.</summary>
    private async Task PrecargarAsync()
    {
        await Task.Delay(1);   // ceder el despachador para que la ventana pinte primero
        var paso = 0;

        // 1) Cargando configuración — preferencia de tema (appsettings.json). El tema
        //    ya se aplicó en OnStartup; aquí se valida que el recurso raíz responde.
        await Paso(++paso, "Cargando configuración…", () =>
        {
            _ = Application.Current.FindResource("Brush.Background");   // resuelve tokens
            _ = ThemeSettings.Load();   // REM-001/D5: la preferencia ya se aplicó en OnStartup
            return Task.CompletedTask;
        });

        // 2) Inicializando módulos — registro de módulos del núcleo (PlanReal + Demo).
        await Paso(++paso, "Inicializando módulos…", () =>
        {
            var registry = new DataExtractor.Platform.Application.ModuleRegistry();
            registry.Register(DataExtractor.Modules.PlanReal.PlanRealModule.Definition,
                () => DataExtractor.Platform.Domain.ModuleAvailability.NeedsConnection);
            DataExtractor.Modules.Demo.DemoModule.Register(registry);
            _ = registry.Modules.Count;
            return Task.CompletedTask;
        });

        // 3) Precargando catálogos — dataset sintético del Demo (determinista; la
        //    primera generación materializa las listas para que la entrada sea
        //    inmediata). En modo Real este paso es no-op (los catálogos son SQL).
        await Paso(++paso, "Precargando catálogos…", () =>
        {
            _ = DataExtractor.Modules.Demo.DemoData.CatalogoConceptos();
            _ = DataExtractor.Modules.Demo.DemoData.CatalogoAlmacenes();
            return Task.CompletedTask;
        });

        // 4) Verificando entorno — presencia de perfiles LOCALES (solo comprobar
        //    existencia del archivo de configuración, sin abrir conexiones).
        await Paso(++paso, "Verificando entorno…", () =>
        {
            var cfg = System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "DataExtractor", "connections.json");
            _ = System.IO.File.Exists(cfg);   // informativo; la vista de Conexiones decide
            return Task.CompletedTask;
        });

        // 5) Listo — activar botones.
        try
        {
            PasoTexto.Text = "Listo.";
            PasoBarra.IsIndeterminate = false;
            PasoBarra.Value = 100;
            var fade = new DoubleAnimation(0.45, 1.0, TimeSpan.FromMilliseconds(150));
            PanelBotones.BeginAnimation(OpacityProperty, fade);
            PanelBotones.IsEnabled = true;   // REM-001/C8: habilitar SOLO al terminar
        }
        catch (Exception ex)
        {
            PasoTexto.Text = "Listo. (error al habilitar botones)";
            Core.Services.AppLogger.Error("Splash paso 5", ex);
            PanelBotones.IsEnabled = true;
        }
    }

    /// <summary>Ejecuta un paso con trabajo real; marca «(error)» y continúa si falla.</summary>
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
        // Sin Sleep: el paso avanza con el trabajo hecho (aunque dure <30 ms).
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

    /// <summary>
    /// REM-001 Fase C: activa el ENTORNO elegido ANTES de construir MainWindow y sus
    /// vistas (App.AbrirPrincipalDesdeSplash → EntornoFactory.ActivarDesdeSplash).
    /// En Demo el proveedor sintético queda activo y las credenciales descartadas
    /// antes de que exista cualquier vista que consuma proveedores.
    /// </summary>
    private void AbrirPrincipal(bool demo)
    {
        App.AbrirPrincipalDesdeSplash(demo);
        Close();   // tras traspasar la titularidad (Application.MainWindow ya es MainWindow)
    }

    private void Arrastrar(object sender, MouseButtonEventArgs e) => DragMove();

    private void CerrarSplash(object sender, RoutedEventArgs e)
    {
        _cerrado = true;
        Close();
    }
}
