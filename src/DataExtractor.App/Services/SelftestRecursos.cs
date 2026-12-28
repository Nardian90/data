using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DataExtractor.App.Themes;

namespace DataExtractor.App.Services;

/// <summary>
/// REM-001 Fase B/U17 — autoprueba REAL de recursos WPF y construcción de ventanas.
/// Se invoca con `DataExtractor.exe --selftest-resources` (STA real, SDK 10.0.405).
///
/// WPF-NATIVE-FLUENT-002: la autoprueba valida el nuevo esquema de tema Fluent
/// NATIVO de Microsoft: Application.ThemeMode aplicado antes de crear ventanas,
/// recursos Fluent presentes (SystemFillColor*/TextFillColor*/Accent*),
/// iconografía propia intacta, construcción REAL de SplashWindow y MainWindow
/// (ventana estándar con barra de título nativa), cambio en caliente
/// Dark→Light→Dark REAL, persistencia de la preferencia (dark|light|system) y
/// reconstrucción post-cambio. Escribe selftest_resources.json junto al
/// ejecutable y devuelve exit 0/1. El smoke de Windows lo ejecuta ANTES del
/// arranque GUI: un fallo de recursos es FAIL inmediato con evidencia.
/// </summary>
public static class SelftestRecursos
{
    public static int Ejecutar()
    {
        // WPF0001: esta autoprueba LEE Application.ThemeMode en código (API
        // experimental, igual que ThemeManager): supresión acotada a este método.
#pragma warning disable WPF0001
        var resultados = new List<(string id, bool ok, string detalle)>();
        void Check(string id, bool ok, string detalle = "") => resultados.Add((id, ok, detalle));

        try
        {
            // El tema Fluent NATIVO debe aplicarse aquí: la rama --selftest-resources
            // no pasa por Arrancar(). ThemeManager.ApplyTheme fija Application.ThemeMode.
            ThemeManager.ApplyTheme(ThemeSettings.Load());

            // 1) Tema Fluent nativo activo (ThemeMode ≠ None) y sus recursos presentes.
            Check("tema:thememode-aplicado", Application.Current.ThemeMode != System.Windows.ThemeMode.None,
                  Application.Current.ThemeMode.ToString());
            string[] fluentBrushes =
            {
                "ApplicationBackgroundBrush", "TextFillColorPrimaryBrush", "TextFillColorSecondaryBrush",
                "ControlFillColorDefaultBrush", "ControlStrokeColorDefaultBrush",
                "AccentFillColorDefaultBrush", "TextOnAccentFillColorPrimaryBrush",
                "SystemFillColorSuccessBrush", "SystemFillColorCautionBrush", "SystemFillColorCriticalBrush",
                "SystemFillColorNeutralBrush", "SystemFillColorAttentionBrush",
            };
            foreach (var b in fluentBrushes)
            {
                var v = Application.Current.TryFindResource(b);
                Check($"fluent:{b}", v is SolidColorBrush sb && sb.Color != default,
                      v is SolidColorBrush sb2 ? sb2.Color.ToString() : v?.ToString() ?? "AUSENTE");
            }

            // 2) Acento del sistema accesible (SystemColors.AccentColor, .NET 9+).
            Check("acento:del-sistema",
                  Application.Current.TryFindResource(SystemColors.AccentColorKey) is Color,
                  "SystemColors.AccentColorKey");

            // 3) Iconografía propia: TODAS las geometrías del catálogo resuelven.
            foreach (var key in new[]
                     {
                         "Icon.Nav.Inicio", "Icon.Nav.Conexiones", "Icon.Nav.Consultas", "Icon.Nav.PlanReal",
                         "Icon.Nav.Vales", "Icon.Nav.Diagnostico", "Icon.Nav.Config", "Icon.Action.Buscar",
                         "Icon.Action.Exportar", "Icon.Action.Refrescar", "Icon.Action.Guardar",
                         "Icon.Action.Borrar", "Icon.Action.Conectar", "Icon.Action.Anterior",
                         "Icon.Action.Siguiente", "Icon.Action.Contraer", "Icon.Action.Cerrar",
                         "Icon.Tema.Luna", "Icon.Tema.Sol", "Icon.Demo.Pill", "Icon.Estado.Exito",
                         "Icon.Estado.Aviso", "Icon.Estado.Error", "Icon.Estado.Info", "Icon.Estado.Vacio",
                         "Icon.Datos.BaseDatos", "Icon.Datos.Tabla", "Icon.Datos.Filtro",
                         "Icon.Datos.Calendario", "Icon.Datos.Anio",
                     })
            {
                var g = Application.Current.TryFindResource(key);
                Check($"icono:{key}", g is Geometry geo && !geo.IsEmpty(),
                      g is Geometry ? "Geometry ok" : $"tipo={g?.GetType().Name ?? "AUSENTE"}");
            }

            // 4) Construcción REAL de las ventanas del producto (sin Show).
            var splash = new Views.SplashWindow();   // InitializeComponent REAL: aquí reventaba el crash
            Check("construye:SplashWindow", splash is Window && !string.IsNullOrEmpty(splash.Title));
            Check("splash:estandar", splash.WindowStyle == WindowStyle.SingleBorderWindow,
                  $"WindowStyle={splash.WindowStyle} (barra de título nativa)");

            var vm = new MainWindowViewModel();
            var main = new MainWindow(vm);            // InitializeComponent REAL + navegación
            Check("construye:MainWindow", main is Window && main.Title.Contains("DataExtractor"));
            Check("main:ventana-estandar", main.WindowStyle == WindowStyle.SingleBorderWindow,
                  $"WindowStyle={main.WindowStyle}");
            // MISIÓN 012: 7 módulos — se añadió «Dashboards» tras «Consultas».
            Check("main:navegacion-presente", main.NavModulos is { Items.Count: 7 });
            Check("main:indicador-demo-discreto-oculto-en-real",
                  main.EstadoDemo.Visibility == Visibility.Collapsed);

            // 5) Cambio en caliente REAL: el recurso Fluent de fondo cambia de color
            // Dark→Light sin reconstruir ventanas (ThemeMode re-aplica el tema).
            System.Windows.Media.Color ColorFondo() =>
                ((SolidColorBrush)Application.Current.FindResource("ApplicationBackgroundBrush")).Color;
            ThemeManager.Switch(ThemeKind.Dark);
            var bgDark = ColorFondo();
            ThemeManager.Switch(ThemeKind.Light);
            var bgLight = ColorFondo();
            Check("switch:dark≠light", bgDark != bgLight, $"dark={bgDark} light={bgLight}");
            ThemeManager.Switch(ThemeKind.Dark);
            var bgDark2 = ColorFondo();
            Check("switch:vuelta-a-dark", bgDark2 == bgDark);
            Check("switch:thememode-final-dark", Application.Current.ThemeMode == System.Windows.ThemeMode.Dark);

            // 6) Persistencia REAL de preferencia (escritura + lectura, tres valores).
            ThemeSettings.Save(ThemeKind.Light);
            Check("persist:light", ThemeSettings.Load() == ThemeKind.Light);
            ThemeSettings.Save(ThemeKind.System);
            Check("persist:system", ThemeSettings.Load() == ThemeKind.System);
            ThemeSettings.Save(ThemeKind.Dark);
            Check("persist:dark", ThemeSettings.Load() == ThemeKind.Dark);

            // 7) Ventanas siguen construibles tras los cambios (sin diferencia arranque/post-switch).
            var splash2 = new Views.SplashWindow();
            var main2 = new MainWindow(new MainWindowViewModel());
            Check("reconstruccion:post-switch", splash2 is Window && main2 is Window);

            splash.Close();
            splash2.Close();
            main.Close();
            main2.Close();
        }
        catch (Exception ex)
        {
            Check("EXCEPCION-GLOBAL", false, $"{ex.GetType().FullName}: {ex.Message}\n{ex.StackTrace}");
        }

        // Escritura de evidencia + veredicto.
        var fallas = resultados.Where(r => !r.ok).ToList();
        var veredicto = fallas.Count == 0 ? "PASS" : "FAIL";
        var json = "{" +
            "\"veredicto\":\"" + veredicto + "\",\"verdict\":\"" + veredicto + "\"," +
            "\"total\":" + resultados.Count + ",\"fallas\":" + fallas.Count + "," +
            "\"checks\":[" + string.Join(",",
                resultados.Select(r => $"{{\"id\":\"{Escape(r.id)}\",\"ok\":{(r.ok ? "true" : "false")},\"detalle\":\"{Escape(r.detalle)}\"}}")) +
            "]}";
        // REM-001: con PublishSingleFile, AppContext.BaseDirectory es el directorio de
        // EXTRACCIÓN temporal, no el del exe: la evidencia se escribe en la RUTA que el
        // smoke pasa por argumento (fallback: junto al proceso real, luego BaseDirectory).
        var outPath = Environment.GetCommandLineArgs()
            .SkipWhile(a => a != "--selftest-resources-evidencia")
            .Skip(1).FirstOrDefault();
        if (string.IsNullOrWhiteSpace(outPath))
            outPath = Path.Combine(Path.GetDirectoryName(Environment.ProcessPath) ?? AppContext.BaseDirectory, "selftest_resources.json");
        try { File.WriteAllText(outPath, json); }
        catch (Exception exw)
        {
            Console.WriteLine("SELFTEST-RESOURCES: no se pudo escribir evidencia en " + outPath + ": " + exw.Message);
        }
        Console.WriteLine("SELFTEST-RESOURCES: " + (fallas.Count == 0 ? "PASS" : "FAIL") +
                          $" ({resultados.Count - fallas.Count}/{resultados.Count}) → {outPath}");
        foreach (var f in fallas) Console.WriteLine("  FAIL " + f.id + ": " + f.detalle);
        return fallas.Count == 0 ? 0 : 1;
#pragma warning restore WPF0001
    }

    private static string Escape(string s) =>
        (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", " ").Replace("\r", "");
}
