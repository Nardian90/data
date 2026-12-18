using System.Windows;
using DataExtractor.App.Themes;

namespace DataExtractor.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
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
