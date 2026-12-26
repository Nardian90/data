using System.IO;
using System.Text.Json;
using System.Windows;

namespace DataExtractor.App.Themes;

/// <summary>Temas disponibles de DataExtractor (PR #5).</summary>
public enum ThemeKind
{
    Dark,
    Light,
}

/// <summary>
/// Preferencia de tema persistida en <c>%LOCALAPPDATA%\DataExtractor\appsettings.json</c>
/// (clave "theme": "dark"|"light"). Lectura tolerante a fallos: archivo ausente,
/// corrupto o valor desconocido ⇒ <see cref="ThemeKind.Dark"/> (defecto de trabajo),
/// sin excepción (patrón fail-open SOLO para preferencias estéticas; jamás para
/// credenciales). Escritura best-effort con escritura atómica (temporal + reemplazo).
/// </summary>
public static class ThemeSettings
{
    private static readonly string Dir =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DataExtractor");
    private static readonly string File = Path.Combine(Dir, "appsettings.json");

    /// <summary>Tema por defecto: oscuro (trabajo contable prolongado).</summary>
    public const ThemeKind Default = ThemeKind.Dark;

    public static ThemeKind Load()
    {
        try
        {
            if (!System.IO.File.Exists(File)) return Default;
            using var doc = JsonDocument.Parse(System.IO.File.ReadAllText(File));
            if (doc.RootElement.TryGetProperty("theme", out var t) && t.GetString() is { } s)
                return s.Equals("light", StringComparison.OrdinalIgnoreCase) ? ThemeKind.Light : ThemeKind.Dark;
        }
        catch { /* preferencia estética: fallar abierto al defecto */ }
        return Default;
    }

    public static void Save(ThemeKind theme)
    {
        try
        {
            Directory.CreateDirectory(Dir);
            var json = JsonSerializer.Serialize(new { theme = theme == ThemeKind.Light ? "light" : "dark" });
            // Escritura atómica (mismo patrón que ConnectionProfileStore 010): nunca
            // quedar un appsettings.json a medias si el proceso muere a mitad de escritura.
            var tmp = Path.Combine(Dir, ".appsettings.tmp_" + Guid.NewGuid().ToString("N"));
            System.IO.File.WriteAllText(tmp, json);
            if (System.IO.File.Exists(File)) System.IO.File.Replace(tmp, File, null);
            else System.IO.File.Move(tmp, File);
        }
        catch { /* best-effort: la app no se rompe por no persistir el tema */ }
    }
}

/// <summary>
/// Aplicación GLOBAL e INSTANTÁNEA del tema: intercambia el diccionario de
/// VALORES (Dark/Light) en la RAÍZ de <see cref="Application.Current.Resources"/>,
/// debajo de Theme.Base. Cualquier ventana, diálogo o control abierto hereda el
/// cambio sin reinicio (los recursos se resuelven dinámicamente).
/// </summary>
public static class ThemeManager
{
    private const string BaseUri = "Themes/Theme.Base.xaml";
    private const string DarkUri = "Themes/Theme.Dark.xaml";
    private const string LightUri = "Themes/Theme.Light.xaml";

    /// <summary>URI del diccionario de VALORES del tema indicado.</summary>
    public static string UriOf(ThemeKind theme) => theme == ThemeKind.Light ? LightUri : DarkUri;

    /// <summary>Nombre legible (para la vista de Configuración).</summary>
    public static string NameOf(ThemeKind theme) => theme == ThemeKind.Light ? "Claro" : "Oscuro";

    // ─────────── Integración Fluent (WPF UI, misión WPF-FLUENT-001) ───────────
    // La paleta Fluent del paquete (Dark/Light) y sus estilos de control se
    // combinan con los tokens propios en UNA sola fuente de verdad: los tokens
    // de alto impacto (fondos, textos, bordes, foco) se SOBREESCRIBEN con los
    // valores Brush.* verificados (contraste U14), de modo que los controles
    // Fluent (ventana, diálogos, listas) armonizan sin duplicar literales ni
    // convivir dos paletas incompatibles.

    /// <summary>Paleta Fluent del paquete WPF UI correspondiente al tema.</summary>
    private static string FluentPaletteUri(ThemeKind theme) =>
        "pack://application:,,,/Wpf.Ui;component/Resources/Theme/"
        + (theme == ThemeKind.Light ? "Light" : "Dark") + ".xaml";

    /// <summary>Estilos de control Fluent (botones, listas, diálogos, título…).</summary>
    private const string FluentControlsUri = "pack://application:,,,/Wpf.Ui;component/Resources/Wpf.Ui.xaml";

    /// <summary>
    /// Carga en la RAÍZ de la aplicación, EN ESE ORDEN: [0]=valores propios,
    /// [1]=Base (forma), [2]=paleta Fluent con overrides propios, [3]=estilos
    /// de control Fluent. Se llama UNA vez en el arranque (antes de crear
    /// cualquier ventana). La paleta Fluent [2] lleva los tokens de alto
    /// impacto como claves DIRECTAS del wrapper (ganan a su MergedDictionary
    /// interno), así un único conjunto de valores gobierna ambos sistemas.
    /// </summary>
    public static void ApplyTheme(ThemeKind theme)
    {
        var res = Application.Current.Resources;
        res.MergedDictionaries.Clear();
        res.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri(UriOf(theme), UriKind.Relative) });      // [0] valores
        res.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri(BaseUri, UriKind.Relative) });             // [1] forma
        res.MergedDictionaries.Add(CrearPaletaFluent(theme));                                                          // [2] Fluent
        res.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri(FluentControlsUri, UriKind.Absolute) }); // [3] controles
    }

    /// <summary>
    /// Cambio en caliente: sustituye SOLO los diccionarios que dependen del
    /// tema — el de VALORES propios (índice 0) y la paleta Fluent con sus
    /// overrides (índice 2); la forma (Base, índice 1) y los estilos de control
    /// Fluent (índice 3) permanecen y sus DynamicResource re-evalúan
    /// automáticamente. Sin fugas: los diccionarios por tema son instancias
    /// nuevas, sin estado.
    /// </summary>
    public static void Switch(ThemeKind theme)
    {
        var dicts = Application.Current.Resources.MergedDictionaries;
        if (dicts.Count >= 4)
        {
            dicts[0] = new ResourceDictionary { Source = new Uri(UriOf(theme), UriKind.Relative) };
            dicts[2] = CrearPaletaFluent(theme);
        }
        else
            ApplyTheme(theme);
    }

    /// <summary>
    /// Paleta Fluent (Dark/Light del paquete WPF UI) con los tokens de alto
    /// impacto reemplazados por los <c>Brush.*</c> propios del MISMO tema:
    /// fondos, superficies, bordes, textos, acento y foco. Los controles
    /// Fluent consumen esta paleta vía DynamicResource, por lo que heredan la
    /// identidad de color verificada (WCAG AA, prueba U14) sin duplicar
    /// literales: la fuente de verdad sigue siendo Theme.Dark/Light.xaml.
    /// </summary>
    private static ResourceDictionary CrearPaletaFluent(ThemeKind theme)
    {
        var fluent = new ResourceDictionary { Source = new Uri(FluentPaletteUri(theme), UriKind.Absolute) };
        var propios = new ResourceDictionary { Source = new Uri(UriOf(theme), UriKind.Relative) };

        // (clave de PINCEL Fluent, clave de COLOR Fluent, token propio)
        void Alias(string claveBrush, string claveColor, string token)
        {
            if (propios[token] is System.Windows.Media.SolidColorBrush p)
            {
                var alias = new System.Windows.Media.SolidColorBrush(p.Color);
                alias.Freeze();
                fluent[claveColor] = p.Color;
                fluent[claveBrush] = alias;
            }
        }

        // Fondos y superficies
        Alias("ApplicationBackgroundBrush", "ApplicationBackgroundColor", "Brush.Background");
        Alias("ControlFillColorDefaultBrush", "ControlFillColorDefault", "Brush.SurfaceElevated");
        Alias("ControlFillColorSecondaryBrush", "ControlFillColorSecondary", "Brush.SurfaceAlt");
        Alias("ControlFillColorTertiaryBrush", "ControlFillColorTertiary", "Brush.Surface");
        Alias("ControlFillColorInputActiveBrush", "ControlFillColorInputActive", "Brush.SurfaceElevated");
        Alias("ControlSolidFillColorDefaultBrush", "ControlSolidFillColorDefault", "Brush.SurfaceElevated");
        Alias("ControlStrokeColorDefaultBrush", "ControlStrokeColorDefault", "Brush.Border");
        Alias("ControlStrokeColorSecondaryBrush", "ControlStrokeColorSecondary", "Brush.Border");
        // Textos
        Alias("TextFillColorPrimaryBrush", "TextFillColorPrimary", "Brush.Text");
        Alias("TextFillColorSecondaryBrush", "TextFillColorSecondary", "Brush.TextSecondary");
        Alias("TextFillColorTertiaryBrush", "TextFillColorTertiary", "Brush.TextSecondary");
        // Texto sobre acento y foco
        Alias("TextOnAccentFillColorPrimaryBrush", "TextOnAccentFillColorPrimary", "Brush.OnAccent");
        Alias("AccentTextFillColorPrimaryBrush", "AccentTextFillColorPrimary", "Brush.Accent");
        Alias("KeyboardFocusBorderColorBrush", "KeyboardFocusBorderColor", "Brush.Focus");
        return fluent;
    }
}
