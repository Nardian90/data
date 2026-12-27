using System.IO;
using System.Windows;
using DataExtractor.Platform.Runtime;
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
        // REM-001 B2: el manejador global REGISTRA pero NO marca Handled: un fallo
        // de construcción de ventana es FATAL y debe terminar el proceso con un
        // estado de error verificable (crash_log + boot_trace + exit != 0). Dejar
        // Handled=true creaba procesos vivos sin interfaz (zombies del smoke).
        DispatcherUnhandledException += (_, ex) =>
        {
            BootTrace("Dispatcher-fatal: " + ex.Exception);
            try
            {
                var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DataExtractor");
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "crash_log.txt"),
                    $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}\nFATAL (dispatcher)\n{ex.Exception}");
            }
            catch { }
            // ex.Handled queda false: el proceso termina con error verificable.
        };

        base.OnStartup(e);

        // REM-001: la traducción de errores SQL vive en la capa con SqlClient.
        AppState.TraductorErrores = TraducirErrorSql;

        // REM-001/U17: autoprueba REAL de recursos y construcción de ventanas
        // (la ejecuta el smoke de Windows antes del arranque GUI).
        if (e.Args.Contains("--selftest-resources"))
        {
            Environment.Exit(Services.SelftestRecursos.Ejecutar());
            return;
        }
        // REV-001 Fase E: autoprueba de CONTRASTE WCAG sobre el árbol visual real
        // (aplica ambos temas, mide fg/bg efectivos de las vistas y falla si AA se incumple).
        if (e.Args.Contains("--selftest-contraste"))
        {
            Environment.Exit(Services.SelftestContraste.Ejecutar());
            return;
        }
        // MISIÓN 010 (D-009-1): autoprueba de accesibilidad UI Automation del módulo
        // Consultas — reproduce abrir consulta, desacople/reacople del módulo y vuelta,
        // y exige 8/8 tarjetas accesibles (nombre, tipo ListItem, botón Invoke) antes
        // y después de navegar, en tres ciclos, más foco de teclado real.
        if (e.Args.Contains("--selftest-uia-consultas"))
        {
            Environment.Exit(Services.SelftestUiaBiblioteca.Ejecutar());
            return;
        }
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
        var tema = ThemeSettings.Load();
        BootTrace("tema=" + tema);
        ThemeManager.ApplyTheme(tema);
        BootTrace("tema-aplicado");

        // Arranque con splash de 5 pasos REALES + bienvenida Demo/Real.
        // REM-001 Fase C: la SELECCIÓN del entorno la ejecuta el splash vía
        // EntornoFactory.ActivarDesdeSplash ANTES de construir MainWindow —
        // App no decide modos por banderas.
        var splash = new Views.SplashWindow();
        BootTrace("splash-ctor-ok");
        splash.Show();
        BootTrace("splash-show-ok");
    }

    /// <summary>
    /// REM-001 Fase C: apertura centralizada de la ventana principal tras la
    /// selección del usuario. ActivarDesdeSplash ejecuta la transición de entorno
    /// ANTES de construir el ViewModel y las vistas (orden exigido: selección →
    /// activación → estado coherente → proveedores → ViewModel → MainWindow → Show).
    /// </summary>
    public static void AbrirPrincipalDesdeSplash(bool demo)
    {
        BootTrace("activar-entorno demo=" + demo);
        EntornoFactory.ActivarDesdeSplash(demo);
        BootTrace("entorno-activado modo=" + (AppState.Instance.Modo == ModoApp.Demo ? "DEMO" : "REAL"));

        var vm = new MainWindowViewModel();
        var win = new MainWindow(vm);
        Application.Current.MainWindow = win;   // ShutdownMode: titularidad antes de cerrar el splash
        win.Show();
        BootTrace("mainwindow-show-ok");
    }


    /// <summary>Traducción de errores SQL (SqlException) — capa con Microsoft.Data.SqlClient.</summary>
    private static string TraducirErrorSql(Exception ex) => ex switch
    {
        Microsoft.Data.SqlClient.SqlException s2 => s2.Number switch
        {
            2 => "No se encontró el servidor SQL o no está accesible. Verifique el nombre de la instancia (p. ej. .\\SQLEXPRESS) y que el servicio SQL Server esté iniciado.",
            53 => "Ruta de red no encontrada. El servidor no responde (nombre o firewall).",
            18456 => "Error de autenticación: usuario o contraseña incorrectos.",
            4060 => "No se puede abrir la base de datos indicada. Compruebe el nombre y los permisos.",
            10060 => "Tiempo de espera agotado al conectar. El servidor no responde o hay un firewall bloqueando el puerto 1433.",
            10061 => "Conexión rechazada. El servicio SQL Server probablemente está detenido.",
            -2146232060 => "No se pudo conectar (ver log).",
            _ => $"Error SQL {s2.Number}: {s2.Message}",
        },
        _ => ex.Message,
    };

    /// <summary>Traza de arranque (smoke): apéndice simple junto al exe.</summary>
    internal static void BootTrace(string hito)
    {
        // REM-001: en single-file AppContext.BaseDirectory es la EXTRACCIÓN temporal;
        // también se escribe junto al EJECUTABLE real (publish/) para que el smoke
        // encuentre la traza sin buscar el bundle.
        var line = $"{DateTime.Now:HH:mm:ss.fff} {hito}\n";
        try { File.AppendAllText(Path.Combine(AppContext.BaseDirectory, "boot_trace.txt"), line); } catch { }
        try
        {
            var exeDir = Path.GetDirectoryName(Environment.ProcessPath);
            if (!string.IsNullOrEmpty(exeDir))
                File.AppendAllText(Path.Combine(exeDir, "boot_trace.txt"), line);
        }
        catch { }
    }
}
