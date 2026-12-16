using System.Windows;
using System.Windows.Controls;
using DataExtractor.App.Views;

namespace DataExtractor.App;

public partial class MainWindow : Window
{
    private readonly MainWindowViewModel _vm;
    private readonly InicioView _inicio = new();
    private readonly ConexionesView _conexiones = new();
    private readonly ConsultasView _consultas = new();
    private readonly ValesView _vales = new();
    private readonly DiagnosticoView _diag = new();
    private readonly ConfigView _config = new();
    private readonly Views.PlanRealView _planReal = new();

    private System.Windows.Threading.DispatcherTimer? _notifTimer;

    public MainWindow(MainWindowViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;

        // Enlaza eventos de las vistas con el estado global
        _conexiones.ConexionCambiada += (_, _) => { _ = _vm.RefrescarEstadoAsync(); };
        Contenido.Content = _inicio;

        _ = _vm.RefrescarEstadoAsync();
    }

    private void Nav_Inicio(object sender, RoutedEventArgs e) => NavA(Contenido, _inicio);
    private void Nav_Conexiones(object sender, RoutedEventArgs e) => NavA(Contenido, _conexiones);
    private void Nav_Consultas(object sender, RoutedEventArgs e) => NavA(Contenido, _consultas);
    private void Nav_Vales(object sender, RoutedEventArgs e) => NavA(Contenido, _vales);
    private void Nav_Diagnostico(object sender, RoutedEventArgs e) => NavA(Contenido, _diag);
    private void Nav_Config(object sender, RoutedEventArgs e) => NavA(Contenido, _config);
    private void Nav_PlanReal(object sender, RoutedEventArgs e) => NavA(Contenido, _planReal);

    public void NavegarVales() { NavA(Contenido, _vales); }
    public void NavegarConexiones() { NavA(Contenido, _conexiones); }
    public void NavegarDiagnostico() { NavA(Contenido, _diag); }

    private static void NavA(System.Windows.Controls.ContentControl? cc, System.Windows.UIElement v)
    {
        if (cc is not null) cc.Content = v;
    }

    public void Notificar(string mensaje, string tipo = "ok")
    {
        Dispatcher.Invoke(() =>
        {
            NotifTexto.Text = mensaje;
            NotifIcono.Text = tipo switch
            {
                "error" => "⚠",
                "aviso" => "ℹ",
                _ => "✔",
            };
            NotifIcono.Foreground = tipo switch
            {
                "error" => System.Windows.Media.Brushes.OrangeRed,
                "aviso" => System.Windows.Media.Brushes.Gold,
                _ => System.Windows.Media.Brushes.MediumSeaGreen,
            };
            NotifBorder.Visibility = Visibility.Visible;
            _notifTimer?.Stop();
            _notifTimer = new System.Windows.Threading.DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(tipo == "error" ? 10 : 5),
            };
            _notifTimer.Tick += (_, _) => { NotifBorder.Visibility = Visibility.Collapsed; _notifTimer.Stop(); };
            _notifTimer.Start();
        });
    }

    private void Notif_Cerrar(object sender, RoutedEventArgs e)
    {
        NotifBorder.Visibility = Visibility.Collapsed;
        _notifTimer?.Stop();
    }
}
