using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Documents;   // TextElement (herencia de Foreground)
using DataExtractor.App.Themes;
using DataExtractor.Core.Data;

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
    /// <summary>Categorías de resultado de cada par de contraste medido.</summary>
    public enum Categoria
    {
        /// <summary>Contraste realmente medido y aprobado (≥ mínimo).</summary>
        PASS,
        /// <summary>Contraste medido e inferior al mínimo WCAG.</summary>
        FAIL,
        /// <summary>No fue posible resolver el color (fg o bg no resueltos).</summary>
        UNMEASURED,
        /// <summary>Excepción o fallo técnico al medir el elemento.</summary>
        ERROR,
    }

    private sealed record Medicion(string vista, string elemento, string texto, string tema,
        string fg, string bg, double ratio, double req, Categoria categoria, string? nota);

    public static int Ejecutar()
    {
        var app = Application.Current;
        var todo = new List<Medicion>();
        int fallas = 0;
        int noMedidos = 0;
        int errores = 0;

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
                ("ConsultasView", new Views.ConsultasView()),
                ("BibliotecaConsultasView", new Views.BibliotecaConsultasView()),
                ("EspacioConsultaView", new Views.EspacioConsultaView(new ConsultaDefinicion
                {
                    Id = "demo",
                    Nombre = "Consulta de demostración",
                    IconoKey = "Icon.Datos.Tabla",
                    ObjetoSql = "dbo.TablaDemo",
                    TipoOrigen = "Tabla",
                    Disponibilidad = "Demo",
                    Descripcion = "Consulta de demostración para contraste.",
                    Columnas = new List<string> { "Columna1", "Columna2" },
                    CamposFiltrables = new List<string> { "Columna1" },
                    SqlSelect = "SELECT 1 AS Columna1, 2 AS Columna2",
                    SqlCount = "SELECT COUNT_BIG(*) FROM (VALUES (1,2)) t(Columna1, Columna2)",
                    ColumnasOrden = new List<string> { "Columna1" },
                    PaginaPorDefecto = 200,
                })),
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
                    try
                    {
                        var (fg, bg, notaBg) = ResolverPar(tb);
                        if (fg is null || bg is null)
                        {
                            noMedidos++;
                            todo.Add(new Medicion(nombre, Tipo(tb), Texto(tb), tema.ToString(), "?", "?", 0, 0,
                                Categoria.UNMEASURED,
                                (notaBg ?? "sin-color-resoluble") + " — no medido (fg/bg no resueltos)"));
                            continue;
                        }
                        var fgV = fg.Value; var bgV = bg.Value;
                        double r = Ratio(fgV, bgV);
                        double req = EsTextoGrande(tb) ? 3.0 : 4.5;
                        bool okm = r >= req;
                        if (!okm) fallas++;
                        var cat = okm ? Categoria.PASS : Categoria.FAIL;
                        todo.Add(new Medicion(nombre, Tipo(tb), Texto(tb), tema.ToString(), Hex(fgV), Hex(bgV), Math.Round(r, 2), req, cat, notaBg));
                    }
                    catch (Exception ex)
                    {
                        errores++;
                        todo.Add(new Medicion(nombre, Tipo(tb), Texto(tb), tema.ToString(), "?", "?", 0, 0,
                            Categoria.ERROR, ex.GetType().Name + ": " + ex.Message));
                    }
                }
            }
        }

        // El resultado global es PASS solo si no hay fallas, no hay no-medidos y no hay errores.
        bool globalOk = fallas == 0 && noMedidos == 0 && errores == 0;
        var veredicto = globalOk ? "OK" : "FAIL";

        // Artefacto completo para el expediente (todos los pares medidos y su categoría).
        var path = Path.Combine(AppContext.BaseDirectory, "selftest_contraste.json");
        var json = JsonSerializer.Serialize(new
        {
            fecha = DateTime.UtcNow.ToString("o"),
            veredicto = globalOk ? "PASS" : "FAIL",
            checks = todo.Count,
            fallas,
            noMedidos,
            errores,
            detalle = todo.Select(m => new
            {
                m.vista,
                m.elemento,
                m.texto,
                m.tema,
                fg = m.fg,
                bg = m.bg,
                ratio = m.ratio,
                minimo = m.req,
                resultado = m.categoria.ToString(),
                m.nota,
            }),
        }, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(path, json);

        Console.WriteLine($"SELFTEST-CONTRASTE: {(globalOk ? "PASS" : "FAIL")} (medidos={todo.Count - fallas - noMedidos - errores}, fallas={fallas}, no-medidos={noMedidos}, errores={errores}) → {path}");
        foreach (var m in todo.Where(m => m.categoria == Categoria.FAIL).Take(20))
            Console.WriteLine($"  FAIL {m.vista}/{m.elemento} [{m.tema}] '{m.texto}': {m.fg} s/{m.bg} = {m.ratio}:1 (req {m.req}) {m.nota}");
        foreach (var m in todo.Where(m => m.categoria == Categoria.UNMEASURED).Take(20))
            Console.WriteLine($"  UNMEASURED {m.vista}/{m.elemento} [{m.tema}] '{m.texto}': {m.nota}");
        foreach (var m in todo.Where(m => m.categoria == Categoria.ERROR).Take(20))
            Console.WriteLine($"  ERROR {m.vista}/{m.elemento} [{m.tema}] '{m.texto}': {m.nota}");

        return globalOk ? 0 : 1;
    }

    // ─────────── recorrido del árbol visual ───────────
    // MISIÓN 008 (fix CI): WCAG mide el contraste del texto RENDERIZADO. Los
    // elementos con Visibility=Collapsed/Hidden ni se dibujan ni dibujan su
    // subárbol: se excluyen del recorrido completo. Esto corrige un FALSO
    // POSITIVO real del runner de CI — el glifo interno «ControlIcon» de la
    // plantilla Fluent del CheckBox de Microsoft (un TextBlock con el carácter
    // del check, U+E73E, FontFamily de símbolos) está Collapsed en el estado
    // NO marcado, pero su Foreground es TextOnAccentFillColorPrimary (negro en
    // Dark / blanco en Light: el color pensado para el glifo sobre la casilla
    // RELLENA de acento) — medido contra el fondo de la ventana daba 1.23:1 en
    // texto que jamás se muestra en ese estado. Ningún texto visible deja de
    // medirse y los umbrales AA/AAA no cambian. (NOTA: no se usa UIElement
    // .IsVisible porque estas vistas se construyen SIN ventana y sin
    // PresentationSource IsVisible es false para todo — se comprueba la
    // propiedad Visibility del propio árbol visual.)
    private static IEnumerable<TextBlock> EncontrarTextos(DependencyObject raiz)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(raiz); i++)
        {
            var hijo = VisualTreeHelper.GetChild(raiz, i);
            if (hijo is UIElement uie && uie.Visibility != Visibility.Visible) continue;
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

    /// <summary>Fondo EFECTIVO: sube por el árbol visual hasta el primer fondo
    /// opaco. Si no hay fondo explícito en el árbol (vistas medidas fuera de una
    /// Window real), cae al fondo de la aplicación
    /// (<c>ApplicationBackgroundBrush</c> del Fluent nativo), que es el fondo real
    /// sobre el que se dibuja cualquier contenido sin fondo propio.</summary>
    private static (Color?, string?) FondoEfectivo(DependencyObject o)
    {
        DependencyObject cur = o;
        while (cur is not null)
        {
            if (cur is Border b && b.Background is SolidColorBrush sb)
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
        // FALLBACK: fondo de aplicación Fluent (Dark o Light según ThemeMode).
        try
        {
            var appBg = Application.Current.TryFindResource("ApplicationBackgroundBrush");
            if (appBg is SolidColorBrush asb && asb.Color.A > 0)
                return (asb.Color, "fondo-aplicacion");
        }
        catch { }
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
