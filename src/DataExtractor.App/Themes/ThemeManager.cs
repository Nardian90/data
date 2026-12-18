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

    /// <summary>URI del diccionario de valores del tema indicado.</summary>
    public static string UriOf(ThemeKind theme) => theme == ThemeKind.Light ? LightUri : DarkUri;

    /// <summary>Nombre legible (para la vista de Configuración).</summary>
    public static string NameOf(ThemeKind theme) => theme == ThemeKind.Light ? "Claro" : "Oscuro";

    /// <summary>
    /// Carga la estructura Base + el diccionario de valores pedido en la raíz de
    /// la aplicación. Se llama UNA vez en el arranque (antes de crear ventanas).
    /// </summary>
    public static void ApplyTheme(ThemeKind theme)
    {
        var res = Application.Current.Resources;
        res.MergedDictionaries.Clear();
        res.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri(BaseUri, UriKind.Relative) });
        res.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri(UriOf(theme), UriKind.Relative) });
    }

    /// <summary>
    /// Cambio en caliente: sustituye SOLO el diccionario de valores (índice 1);
    /// la estructura (Base, índice 0) permanece. Sin fugas: los dos diccionarios
    /// son inmutables por tema y se reutilizan (la prueba U14 hace 100 cambios).
    /// </summary>
    public static void Switch(ThemeKind theme)
    {
        var dicts = Application.Current.Resources.MergedDictionaries;
        if (dicts.Count >= 2)
            dicts[1] = new ResourceDictionary { Source = new Uri(UriOf(theme), UriKind.Relative) };
        else
            ApplyTheme(theme);
    }
}
