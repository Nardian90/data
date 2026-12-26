using System.IO;
using System.Text.Json;
using System.Windows;

namespace DataExtractor.App.Themes;

/// <summary>
/// Temas disponibles de DataExtractor sobre el Fluent NATIVO de WPF
/// (misión WPF-NATIVE-FLUENT-002). La apariencia tiene una ÚNICA fuente de
/// verdad: el tema Fluent de Microsoft incluido en el propio WPF
/// (PresentationFramework.Fluent), gestionado por <c>Application.ThemeMode</c>.
/// Ya no existen paletas manuales ni diccionarios propios de color.
/// </summary>
public enum ThemeKind
{
    Dark,
    Light,
    /// <summary>Sigue el tema claro/oscuro configurado en Windows.</summary>
    System,
}

/// <summary>
/// Preferencia de tema persistida en <c>%LOCALAPPDATA%\DataExtractor\appsettings.json</c>
/// (clave "theme": "dark"|"light"|"system"). Lectura tolerante a fallos: archivo
/// ausente, corrupto o valor desconocido ⇒ <see cref="ThemeKind.Dark"/> (defecto
/// de trabajo), sin excepción (patrón fail-open SOLO para preferencias estéticas;
/// jamás para credenciales). Escritura best-effort con escritura atómica
/// (temporal + reemplazo). Compatible con el formato anterior (dark|light).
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
            {
                if (s.Equals("light", StringComparison.OrdinalIgnoreCase)) return ThemeKind.Light;
                if (s.Equals("system", StringComparison.OrdinalIgnoreCase)) return ThemeKind.System;
                return ThemeKind.Dark;
            }
        }
        catch { /* preferencia estética: fallar abierto al defecto */ }
        return Default;
    }

    public static void Save(ThemeKind theme)
    {
        try
        {
            Directory.CreateDirectory(Dir);
            var valor = theme switch
            {
                ThemeKind.Light => "light",
                ThemeKind.System => "system",
                _ => "dark",
            };
            var json = JsonSerializer.Serialize(new { theme = valor });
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
/// Gestor del tema Fluent NATIVO de WPF (misión WPF-NATIVE-FLUENT-002).
///
/// Estrategia: <see cref="System.Windows.Application.ThemeMode"/> carga el tema
/// Fluent de Microsoft (Light/Dark/System) y estila TODOS los controles WPF
/// estándar. No se fusionan manualmente diccionarios Fluent (eso duplicaría lo
/// que ya carga ThemeMode) y no queda ninguna paleta propia: los colores que la
/// interfaz necesita puntualmente (éxito/caución/crítico/acento) se consumen de
/// los recursos del propio Fluent (SystemFillColor*Brush, AccentFillColor*Brush,
/// TextFillColor*Brush…), que ya existen en ambos temas.
///
/// ACCESO EN CÓDIGO = EXPERIMENTAL (diagnóstico WPF0001, documentado por
/// Microsoft en learn.microsoft.com/dotnet/desktop/wpf/whats-new/net90):
/// la supresión se limita con #pragma a ESTE método — nunca a nivel de
/// proyecto — y la decisión queda documentada aquí y en el informe. En XAML
/// (App.xaml) el uso de ThemeMode NO es experimental.
/// </summary>
public static class ThemeManager
{
    /// <summary>Nombre legible (para la vista de Configuración y notificaciones).</summary>
    public static string NameOf(ThemeKind theme) => theme switch
    {
        ThemeKind.Light => "Claro",
        ThemeKind.System => "Del sistema",
        _ => "Oscuro",
    };

    /// <summary>
    /// Aplica el tema Fluent NATIVO a toda la aplicación, antes de crear cualquier
    /// ventana (arranque) o en caliente (cambio de preferencia). Es la única vía
    /// de aplicación del tema: no hay diccionarios de valores que intercambiar.
    /// </summary>
    public static void ApplyTheme(ThemeKind theme)
    {
        // WPF0001: acceso en código a Application.ThemeMode (API experimental de
        // .NET 9+; en .NET 10 sigue marcada). Supresión ACOTADA a este bloque.
#pragma warning disable WPF0001
        Application.Current.ThemeMode = theme switch
        {
            ThemeKind.Light => System.Windows.ThemeMode.Light,
            ThemeKind.System => System.Windows.ThemeMode.System,
            _ => System.Windows.ThemeMode.Dark,
        };
#pragma warning restore WPF0001
    }

    /// <summary>
    /// Cambio en caliente: con el tema nativo, Switch y ApplyTheme son la misma
    /// operación (ThemeMode re-aplica el Fluent Dark/Light correspondiente y las
    /// ventanas abiertas lo heredan al instante por DynamicResource). Se conserva
    /// el nombre por compatibilidad con ConfigView.
    /// </summary>
    public static void Switch(ThemeKind theme) => ApplyTheme(theme);
}
