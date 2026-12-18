using System.IO;
using System.Windows;
using DataExtractor.App.Themes;

namespace DataExtractor.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        // PR #5: captura global de arranque — un fallo de recursos/XAML deja evidencia
        // en disco (crash_log.txt junto al exe) en lugar de un exit mudo; la app muere
        // con el mismo código pero el diagnóstico sobrevive para el smoke.
        try
        {
            Arrancar(e);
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
        ThemeManager.ApplyTheme(tema);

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
        splash.Show();
    }

    // Estado fijado por el splash antes de levantar la ventana principal.
    internal static bool _arranqueDemo;
    internal static ThemeKind? _splashTema;
}
