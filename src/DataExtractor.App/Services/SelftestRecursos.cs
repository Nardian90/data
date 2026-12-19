using System.IO;
using System.Windows;
using System.Windows.Media;
using DataExtractor.App.Themes;

namespace DataExtractor.App.Services;

/// <summary>
/// REM-001 Fase B/U17 — autoprueba REAL de recursos WPF y construcción de ventanas.
/// Se invoca con `DataExtractor.exe --selftest-resources` (STA real, SDK 10.0.405):
/// construye SplashWindow y MainWindow SIN mostrarlas, verifica la resolución de
/// TODOS los tokens semánticos, aplica estilos reales, alterna Dark→Light→Dark con
/// Switch() y comprueba la persistencia de preferencia. Escribe
/// selftest_resources.json junto al ejecutable y devuelve exit 0/1.
/// El smoke de Windows lo ejecuta ANTES del arranque GUI: un fallo de recursos es
/// FAIL inmediato con evidencia, no un timeout.
/// </summary>
public static class SelftestRecursos
{
    public static int Ejecutar()
    {
        var resultados = new List<(string id, bool ok, string detalle)>();
        void Check(string id, bool ok, string detalle = "") => resultados.Add((id, ok, detalle));

        try
        {
            // REM-001/A3: el tema DEBE aplicarse aquí — la rama --selftest-resources no
            // pasa por Arrancar(), y App.xaml solo carga la FORMA (Theme.Base sin pinceles).
            ThemeManager.ApplyTheme(ThemeSettings.Load());
            Check("tema:aplicado-antes-de-ventanas", true,
                  Application.Current.FindResource("Brush.Background").ToString());

            // 1) Todos los tokens semánticos presentes y con SolidColorBrush real.
            string[] brushes =
            {
                "Brush.Background", "Brush.Surface", "Brush.SurfaceElevated", "Brush.SurfaceAlt",
                "Brush.SurfaceHover", "Brush.Text", "Brush.TextSecondary", "Brush.Accent",
                "Brush.OnAccent", "Brush.AccentSurface", "Brush.Border", "Brush.Success",
                "Brush.Warning", "Brush.OnWarning", "Brush.Danger", "Brush.Disabled", "Brush.Focus",
            };
            foreach (var b in brushes)
            {
                var v = Application.Current.TryFindResource(b);
                Check($"token:{b}", v is SolidColorBrush sb && sb.Color != default,
                      v is SolidColorBrush sb2 ? sb2.Color.ToString() : v?.ToString() ?? "AUSENTE");
            }
            // REM-003/B: Font.Body y Font.Heading son <FontFamily> reales desde REM-001
            // (un sys:String aplicado a TextElement.FontFamily lanza InvalidCastException
            // en GetTypeface al medir). Se verifica el tipo CORRECTO y SU CONTENIDO.
            var fb = Application.Current.TryFindResource("Font.Body") as System.Windows.Media.FontFamily;
            Check("token:Font.Body", fb is not null && !string.IsNullOrEmpty(fb.Source),
                  fb?.Source ?? "AUSENTE");
            var fh = Application.Current.TryFindResource("Font.Heading") as System.Windows.Media.FontFamily;
            Check("token:Font.Heading", fh is not null && !string.IsNullOrEmpty(fh.Source),
                  fh?.Source ?? "AUSENTE");
            Check("token:Space.S", Application.Current.TryFindResource("Space.S") is double);
            Check("token:Radius.Card", Application.Current.TryFindResource("Radius.Card") is CornerRadius);

            // 2) Iconografía: TODAS las geometrías del catálogo resuelven a Geometry real.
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

            // REM-003/B: medición REAL de TextBlock con los tokens tipográficos
            // aplicados por los estilos (reproduce el camino que lanzaba
            // InvalidCastException en GetTypeface: FontFamily inválida → aquí fallaría).
            {
                var tbBody = new System.Windows.Controls.TextBlock { Text = "Prueba de render tipográfico 123" };
                tbBody.SetResourceReference(System.Windows.Controls.TextBlock.FontFamilyProperty, "Font.Body");
                tbBody.Measure(new System.Windows.Size(400, 200));
                Check("render:textblock-body-medible",
                      tbBody.DesiredSize.Width > 0 && tbBody.DesiredSize.Height > 0,
                      $"{tbBody.DesiredSize.Width:F1}x{tbBody.DesiredSize.Height:F1}px");

                var tbHead = new System.Windows.Controls.TextBlock { Text = "Título de prueba" };
                tbHead.SetResourceReference(System.Windows.Controls.TextBlock.FontFamilyProperty, "Font.Heading");
                tbHead.Measure(new System.Windows.Size(400, 200));
                Check("render:textblock-heading-medible",
                      tbHead.DesiredSize.Width > 0 && tbHead.DesiredSize.Height > 0,
                      $"{tbHead.DesiredSize.Width:F1}x{tbHead.DesiredSize.Height:F1}px");

                // Estilo de vista (TxtTitulo): aplicación por estilo + medición real — el
                // camino EXACTO que lanzaba InvalidCastException con sys:String.
                var tbEstilo = new System.Windows.Controls.TextBlock { Text = "Estilo TxtTitulo" };
                tbEstilo.Style = (Style)Application.Current.FindResource("TxtTitulo");
                tbEstilo.Measure(new System.Windows.Size(400, 200));
                var ffEstilo = tbEstilo.GetValue(System.Windows.Documents.TextElement.FontFamilyProperty) as System.Windows.Media.FontFamily;
                Check("render:textblock-estilo-txttitulo",
                      tbEstilo.DesiredSize.Width > 0 && ffEstilo is not null && !string.IsNullOrEmpty(ffEstilo.Source),
                      $"medida={tbEstilo.DesiredSize.Width:F1}x{tbEstilo.DesiredSize.Height:F1}px familia={ffEstilo?.Source}");
            }

            // 3) Construcción REAL de las ventanas del producto (sin Show).
            DataExtractor.App.Themes.ThemeManager.ApplyTheme(ThemeKind.Dark);
            var splash = new Views.SplashWindow();   // InitializeComponent REAL: aquí reventaba el crash
            Check("construye:SplashWindow", splash is Window && !string.IsNullOrEmpty(splash.Title));
            Check("splash:estilos-aplicados",
                  splash.FontSize > 0
                  && ((SolidColorBrush)Application.Current.FindResource("Brush.Background")).Color != default);

            var vm = new MainWindowViewModel();
            var main = new MainWindow(vm);            // InitializeComponent REAL + navegación
            Check("construye:MainWindow", main is Window && main.Title.Contains("DataExtractor"));
            Check("main:navegacion-presente", main.NavInicio is not null && main.NavConfig is not null);
            Check("main:badge-demo-oculto-en-real", main.BadgeDemo.Visibility == Visibility.Collapsed);

            // 4) Cambio en caliente REAL: los pinceles cambian de color sin reconstruir.
            var bgDark = ((SolidColorBrush)Application.Current.FindResource("Brush.Background")).Color;
            ThemeManager.Switch(ThemeKind.Light);
            var bgLight = ((SolidColorBrush)Application.Current.FindResource("Brush.Background")).Color;
            Check("switch:dark≠light", bgDark != bgLight, $"dark={bgDark} light={bgLight}");
            ThemeManager.Switch(ThemeKind.Dark);
            var bgDark2 = ((SolidColorBrush)Application.Current.FindResource("Brush.Background")).Color;
            Check("switch:vuelta-a-dark", bgDark2 == bgDark);
            Check("switch:estilos-siguen", Application.Current.TryFindResource("TxtTitulo") is Style);

            // 5) Persistencia REAL de preferencia (escritura + lectura).
            ThemeSettings.Save(ThemeKind.Light);
            Check("persist:light", ThemeSettings.Load() == ThemeKind.Light);
            ThemeSettings.Save(ThemeKind.Dark);
            Check("persist:dark", ThemeSettings.Load() == ThemeKind.Dark);

            // 6) Ventanas siguen construibles tras los cambios (sin diferencia arranque/post-switch).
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
    }

    private static string Escape(string s) =>
        (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", " ").Replace("\r", "");
}
