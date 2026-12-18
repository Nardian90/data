using System.IO;
using System.Windows;
using DataExtractor.App.Themes;

namespace DataExtractor.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        // PR #5 diagnóstico de arranque (temporal para el smoke): cada hito escribe
        // boot_trace.txt junto al exe. Si el smoke vuelve a fallar, el artefacto dirá
        // EXACTAMENTE hasta dónde llegó el arranque.
        BootTrace("OnStartup-inicio");
        AppDomain.CurrentDomain.UnhandledException += (_, ex) =>
            BootTrace("AppDomain-unhandled: " + ex.ExceptionObject);
        DispatcherUnhandledException += (_, ex) =>
        {
            BootTrace("Dispatcher-unhandled: " + ex.Exception);
            ex.Handled = true;   // el splash no debe tumbar la sesión por un fallo de render
        };
    {
        base.OnStartup(e);
        // PR #5: captura global de arranque — un fallo de recursos/XAML deja evidencia
        // en disco (crash_log.txt junto al exe) en lugar de un exit mudo; la app muere
        // con el mismo código pero el diagnóstico sobrevive para el smoke.
        try
        {
            Arrancar(e);
            BootTrace("Arrancar-ok");
        }
        catch (Exception ex)
        {
            try
            {
                var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DataExtractor");
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "crash_log.txt"),
                    $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}\n{ex.GetType().FullName}: {ex.Message}\n{ex.StackTrace}\n--- INNER ---\n{ex.InnerException}");
            }
            catch { }
            throw;
        }
    }

    private void Arrancar(StartupEventArgs e)
    {
        // PR #5: tema global ANTES de crear cualquier ventana. La preferencia la
        // fija el splash (que hace trabajo real de carga); si no existe o falla,
        // ThemeSettings.Load es tolerante y cae al defecto oscuro.
        var tema = _splashTema ?? ThemeSettings.Load();
        BootTrace("tema=" + tema);
        ThemeManager.ApplyTheme(tema);
        BootTrace("tema-aplicado");

        if (_arranqueDemo)
        {
            // Entrada directa al Demo desde el splash: sin perfiles, sin SQL, sin libro.
            DataExtractor.App.Services.EntornoFactory.EntradaDemoDesdeSplash();
            var vm = new MainWindowViewModel();
            var win = new MainWindow(vm);
            win.Show();
            return;
        }

        // Arranque con splash de 5 pasos REALES + bienvenida Demo/Real.
        var splash = new Views.SplashWindow();
        BootTrace("splash-ctor-ok");
        splash.Show();
        BootTrace("splash-show-ok");
    }

    // Estado fijado por el splash antes de levantar la ventana principal.
    internal static bool _arranqueDemo;
    internal static ThemeKind? _splashTema;

    /// <summary>Traza de arranque (smoke): apéndice simple junto al exe.</summary>
    internal static void BootTrace(string hito)
    {
        try
        {
            var dir = Path.Combine(AppContext.BaseDirectory, "boot_trace.txt");
            File.AppendAllText(dir, $"{DateTime.Now:HH:mm:ss.fff} {hito}\n");
        }
        catch { }
    }
}
