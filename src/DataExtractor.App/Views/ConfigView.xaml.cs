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
