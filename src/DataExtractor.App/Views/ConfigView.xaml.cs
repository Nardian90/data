using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;

namespace DataExtractor.App.Views;

public partial class ConfigView : UserControl
{
    public ConfigView()
    {
        InitializeComponent();
        TxTimeout.Text = AppSettings.Instance.TimeoutSegundos.ToString();
        TxFilas.Text = AppSettings.Instance.FilasPorPagina.ToString();
        // Tema actual (Oscuro por defecto) — los radios disparan el cambio
        // solo por interacción del usuario (flag para evitar el evento de arranque).
        _temaActual = Themes.ThemeSettings.Load();
        _cargando = true;
        (_temaActual switch
        {
            Themes.ThemeKind.Light => RbTemaClaro,
            Themes.ThemeKind.System => RbTemaSistema,
            _ => RbTemaOscuro,
        }).IsChecked = true;
        _cargando = false;
    }

    private readonly Themes.ThemeKind _temaActual;
    private bool _cargando;

    private Themes.ThemeKind TemaActual => _temaActual;

    private void TemaOscuro(object sender, RoutedEventArgs e) => CambiarTema(Themes.ThemeKind.Dark);
    private void TemaClaro(object sender, RoutedEventArgs e) => CambiarTema(Themes.ThemeKind.Light);
    private void TemaSistema(object sender, RoutedEventArgs e) => CambiarTema(Themes.ThemeKind.System);

    /// <summary>Cambio en caliente del tema Fluent NATIVO (Application.ThemeMode),
    /// persiste la preferencia y notifica. Sin reinicio (spec §3).</summary>
    private void CambiarTema(Themes.ThemeKind tema)
    {
        if (_cargando) return;
        Themes.ThemeManager.Switch(tema);
        Themes.ThemeSettings.Save(tema);
        ((MainWindow)Application.Current.MainWindow).Notificar($"Tema {Themes.ThemeManager.NameOf(tema).ToLower()} aplicado");
    }

    private void Guardar(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(TxTimeout.Text, out var t) || t < 15 || t > 600)
        {
            ((MainWindow)Application.Current.MainWindow).Notificar("El timeout debe estar entre 15 y 600 segundos.", "error");
            return;
        }
        if (!int.TryParse(TxFilas.Text, out var f) || f < 50 || f > 5000)
        {
            ((MainWindow)Application.Current.MainWindow).Notificar("Las filas por página deben estar entre 50 y 5000.", "error");
            return;
        }
        AppSettings.Instance.TimeoutSegundos = t;
        AppSettings.Instance.FilasPorPagina = f;
        AppSettings.Instance.Save();
        ((MainWindow)Application.Current.MainWindow).Notificar("Preferencias guardadas");
    }

    private void AbrirLogs(object sender, RoutedEventArgs e)
    {
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "DataExtractor", "logs");
        Directory.CreateDirectory(dir);
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
        {
            FileName = dir,
            UseShellExecute = true,
        });
    }
}

/// <summary>Preferencias locales (JSON).</summary>
public sealed class AppSettings
{
    public static AppSettings Instance { get; } = Load();

    private static string PathSettings =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "DataExtractor", "settings.json");

    public int TimeoutSegundos { get; set; } = 90;
    public int FilasPorPagina { get; set; } = 200;

    private static AppSettings Load()
    {
        try
        {
            if (File.Exists(PathSettings))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(PathSettings)) ?? new AppSettings();
        }
        catch { }
        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PathSettings)!);
            File.WriteAllText(PathSettings, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { }
    }
}
