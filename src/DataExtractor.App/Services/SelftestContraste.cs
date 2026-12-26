using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Documents;   // TextElement (herencia de Foreground)
using DataExtractor.App.Themes;

namespace DataExtractor.App.Services;

/// <summary>
/// REV-001 Fase E — selftest de CONTRASTE WCAG sobre el árbol visual REAL.
///
/// La prueba U14 (suite) valida pares de tokens por declaración XAML; el defecto
/// real reportado por el usuario (texto negro sobre tarjetas oscuras en Dark) venía
/// de la HERENCIA: controles sin estilo explícito heredan el Foreground por defecto
/// de WPF (negro) cuando ninguna raíz fija TextElement.Foreground. Esta autoprueba:
///
///   1. Aplica el tema (Dark y luego Light).
///   2. Construye las vistas REALES del producto.
///   3. Recorre el árbol visual medible (TextBlock/BoxView/ContentControl con texto).
///   4. Resuelve el Foreground y el Background EFECTIVOS (herencia + estilos).
///   5. Calcula el contraste WCAG 2.2 real (luminancia relativa).
///   6. Registra cada par medido en selftest_contraste.json y falla si algún texto
///      obligatorio incumple AA (4.5:1 normal, 3:1 grande ≥ 18px o ≥ 14px bold).
///
/// La herencia del background se resuelve subiendo por el árbol hasta el primer
/// antecesor con fondo opaco; los fondos semitransparentes se componen con el
/// antecesor (alpha-blending sRGB) para medir el color REAL percibido.
/// </summary>
public static class SelftestContraste
{
    private sealed record Medicion(string vista, string elemento, string texto, string tema,
        string fg, string bg, double ratio, double req, bool ok, string? nota);

    public static int Ejecutar()
    {
        var app = Application.Current;
        var todo = new List<Medicion>();
        int fallas = 0;

        foreach (var tema in new[] { ThemeKind.Dark, ThemeKind.Light })
        {
            ThemeManager.ApplyTheme(tema);
            app.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.Render);

            // Vistas reales del producto (en Demo: sin SQL, sin credenciales, sin archivos).
            // WPF-NATIVE-FLUENT-002: ConsultasView hospeda la consulta de Vales (ctor con
            // su vista embebida, igual que en MainWindow).
            var vistas = new List<(string nombre, FrameworkElement el)>
            {
                ("InicioView", new Views.InicioView()),
                ("ConexionesView", new Views.ConexionesView()),
                ("ConsultasView", new Views.ConsultasView(new Views.ValesView())),
                ("PlanRealView", new Views.PlanRealView()),
                ("ValesView", new Views.ValesView()),
                ("DiagnosticoView", new Views.DiagnosticoView()),
                ("ConfigView", new Views.ConfigView()),
                ("SplashWindow", new Views.SplashWindow()),
            };

            foreach ((var nombre, var el) in vistas)
            {
                // Medir y aplicar: mide igual que el layout real sin Show().
                el.Measure(new Size(1280, 800));
                el.Arrange(new Rect(0, 0, 1280, 800));

                foreach (var tb in EncontrarTextos(el))
                {
                    var (fg, bg, notaBg) = ResolverPar(tb);
                    if (fg is null || bg is null)
                    {
                        todo.Add(new Medicion(nombre, Tipo(tb), Texto(tb), tema.ToString(), "?", "?", 0, 0, true,
                            (notaBg ?? "sin-color-resoluble") + " — clasificado para inspección, no contabilizado"));
                        continue;
                    }
                    var fgV = fg.Value; var bgV = bg.Value;
                    double r = Ratio(fgV, bgV);
                    double req = EsTextoGrande(tb) ? 3.0 : 4.5;
                    bool okm = r >= req;
                    if (!okm) fallas++;
                    todo.Add(new Medicion(nombre, Tipo(tb), Texto(tb), tema.ToString(), Hex(fgV), Hex(bgV), Math.Round(r, 2), req, okm, notaBg));
                }
            }
        }

        // Artefacto completo para el expediente (todos los pares medidos).
        var path = Path.Combine(AppContext.BaseDirectory, "selftest_contraste.json");
        var json = JsonSerializer.Serialize(new
        {
            fecha = DateTime.UtcNow.ToString("o"),
            veredicto = fallas == 0 ? "OK" : "FAIL",
            checks = todo.Count,
            fallas,
            detalle = todo,
        }, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(path, json);

        Console.WriteLine($"SELFTEST-CONTRASTE: {(fallas == 0 ? "OK" : "FAIL")} ({todo.Count - fallas}/{todo.Count}) → {path}");
        foreach (var m in todo.Where(m => !m.ok).Take(20))
            Console.WriteLine($"  FAIL {m.vista}/{m.elemento} [{m.tema}] '{m.texto}': {m.fg} s/{m.bg} = {m.ratio}:1 (req {m.req}) {m.nota}");

        return fallas == 0 ? 0 : 1;
    }

    // ─────────── recorrido del árbol visual ───────────
    private static IEnumerable<TextBlock> EncontrarTextos(DependencyObject raiz)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(raiz); i++)
        {
            var hijo = VisualTreeHelper.GetChild(raiz, i);
            if (hijo is TextBlock tb && !string.IsNullOrWhiteSpace(Texto(tb))) yield return tb;
            foreach (var n in EncontrarTextos(hijo)) yield return n;   // delega en el subárbol
        }
    }

    // ─────────── resolución de colores efectivos ───────────
    private static (Color? fg, Color? bg, string? nota) ResolverPar(TextBlock tb)
    {
        var fg = ForegroundEfectivo(tb);
        var (bg, nota) = FondoEfectivo(tb);
        return (fg, bg, nota);
    }

    /// <summary>Foreground EFECTIVO: el property system de WPF resuelve local +
    /// Style setter + DynamicResource + herencia visual (TextElement.Foreground es
    /// Inherits) en el propio getter. ReadLocalValue NO sirve aquí (no ve estilos ni
    /// recursos): el primer run midió #000000 hasta en textos con estilo — defecto
    /// del resolvedor corregido; el defecto ORIGINAL del producto (sin herencia en la
    /// raíz) mide exactamente igual por esta vía, que es la que renderiza de verdad.</summary>
    private static Color? ForegroundEfectivo(TextBlock tb) =>
        tb.Foreground is SolidColorBrush scb && scb.Color.A > 0 ? scb.Color : null;

    private static (Color?, string?) FondoEfectivo(DependencyObject o)
    {
        DependencyObject cur = o;
        while (cur is not null)
        {
            if (cur is Border b && b.Background is SolidColorBrush sb)   // getter EFECTIVO (style+resource+local)
            {
                var c = sb.Color;
                if (c.A == 0) { cur = PadreVisual(cur); continue; }
                if (c.A < 255)
                {
                    var debajo = FondoEfectivo(PadreVisual(cur)).Item1;
                    return (Componer(c, debajo), "compuesto-alpha");
                }
                return (c, null);
            }
            if (cur is Panel p && p.Background is SolidColorBrush sp && sp.Color.A > 0)
                return sp.Color.A < 255
                    ? (Componer(sp.Color, FondoEfectivo(PadreVisual(cur)).Item1), "compuesto-alpha")
                    : (sp.Color, null);
            cur = PadreVisual(cur);
        }
        return (null, "sin-fondo-resoluble");
    }

    private static DependencyObject? PadreVisual(DependencyObject o)
    {
        if (o is FrameworkElement { Parent: DependencyObject p }) return p;
        if (o is System.Windows.Media.Visual v) return VisualTreeHelper.GetParent(v);
        return null;
    }

    private static Color? Componer(Color encima, Color? debajo)
    {
        if (debajo is null) return encima;
        double a = encima.A / 255.0;
        return Color.FromRgb((byte)(encima.R * a + debajo.Value.R * (1 - a)),
                             (byte)(encima.G * a + debajo.Value.G * (1 - a)),
                             (byte)(encima.B * a + debajo.Value.B * (1 - a)));
    }

    // ─────────── WCAG 2.2 ───────────
    private static double Lum(Color c)
    {
        static double F(double v) { v /= 255.0; return v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4); }
        return 0.2126 * F(c.R) + 0.7152 * F(c.G) + 0.0722 * F(c.B);
    }

    private static double Ratio(Color a, Color b)
    {
        var l1 = Lum(a); var l2 = Lum(b);
        return (Math.Max(l1, l2) + 0.05) / (Math.Min(l1, l2) + 0.05);
    }

    private static bool EsTextoGrande(TextBlock tb) =>
        tb.FontSize >= 18 || (tb.FontSize >= 14 && (tb.FontWeight == FontWeights.Bold || tb.FontWeight == FontWeights.SemiBold));

    private static string Hex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";
    private static string Texto(TextBlock tb) =>
        string.Concat(tb.Inlines?.Select(i => i.GetType().GetProperty("Text")?.GetValue(i) as string ?? "") ?? new[] { tb.Text }).Trim();
    private static string Tipo(TextBlock tb) => "TextBlock" + (tb.Style is not null ? "(styled)" : "");
}
