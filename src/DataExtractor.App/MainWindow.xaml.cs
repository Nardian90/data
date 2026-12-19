using System.Windows;
using System.Windows.Controls;
using DataExtractor.Platform.Runtime;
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
    private Action? _estadoHandler;   // REM-001/C6: referencía para desuscribir al cerrar
    private bool _sidebarExpandida = true;

    private const string TituloReal = "DataExtractor — Consultas empresariales Versat";
    private const string TituloDemo = "DataExtractor — DEMO";

    public MainWindow(MainWindowViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;

        // Enlaza eventos de las vistas con el estado global
        _conexiones.ConexionCambiada += (_, _) => { _ = _vm.RefrescarEstadoAsync(); };
        Contenido.Content = _inicio;

        // PR #5: identidad de entorno (badge + título) y estado inicial de barra.
        AplicarEntorno();
        _estadoHandler = () => Dispatcher.Invoke(AplicarEntorno);
        AppState.Instance.EstadoCambio += _estadoHandler;
        Closed += (_, _) => { AppState.Instance.EstadoCambio -= _estadoHandler; _vm.Desuscribir(); };   // REM-001/C6
        StatusVersion.Text = $"v{SplashWindow.VersionProducto}";

        // Navegación por teclado (Ctrl+1..7) — foco visible en cada item.
        PreviewKeyDown += NavegacionTeclado;

        _ = _vm.RefrescarEstadoAsync();
    }

    /// <summary>Identidad del entorno activo: título de ventana + badge DEMO permanente.</summary>
    private void AplicarEntorno()
    {
        var demo = AppState.Instance.Modo == ModoApp.Demo;
        Title = demo ? TituloDemo : TituloReal;
        BadgeDemo.Visibility = demo ? Visibility.Visible : Visibility.Collapsed;
        // REM-001/B2: en Demo las Conexiones REALES están deshabilitadas (no se lee ni
        // escribe connections.json, ni DPAPI, ni se prueba SQL — aislamiento visible).
        NavConexiones.IsEnabled = !demo;
        NavConexiones.ToolTip = demo ? "Solo disponible en modo Real (el Demo no toca perfiles ni SQL)" : "Conexiones";
        if (demo)
        {
            _vm.FijarEstadoDemo();
            NavegarConEstado();
        }
    }

    private void NavegacionTeclado(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e is not { Key: >= System.Windows.Input.Key.D1 and <= System.Windows.Input.Key.D7 }
            || (System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Control) == 0)
            return;
        var destino = e.Key switch
        {
            System.Windows.Input.Key.D1 => NavInicio,
            System.Windows.Input.Key.D2 => NavConexiones,
            System.Windows.Input.Key.D3 => NavConsultas,
            System.Windows.Input.Key.D4 => NavPlanReal,
            System.Windows.Input.Key.D5 => NavVales,
            System.Windows.Input.Key.D6 => NavDiagnostico,
            _ => NavConfig,
        };
        // REV-001/DEF-01: IsChecked programático NO respeta IsEnabled (WPF), y en
        // Demo 'Conexiones' está deshabilitado → Ctrl+2 navegaba igualmente a la
        // vista de perfiles reales. Se salta cualquier destino deshabilitado.
        if (destino.IsEnabled == false) { e.Handled = true; return; }
        destino.IsChecked = true;
        destino.Focus();
        e.Handled = true;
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

    /// <summary>Al entrar/salir del Demo las vistas se re-componen: refresco del contenido.</summary>
    private void NavegarConEstado()
    {
        // El contenido actual se recarga para que consuma el proveedor del entorno.
        var actual = Contenido.Content;
        Contenido.Content = null;
        Contenido.Content = actual;
    }

    /// <summary>Contrae/expande la sidebar (Zen compact mode): 232 ↔ 56 px.</summary>
    private void ContraerSidebar(object sender, RoutedEventArgs e)
    {
        _sidebarExpandida = !_sidebarExpandida;
        Sidebar.Width = _sidebarExpandida ? 232 : 56;
        MarcaTexto.Visibility = _sidebarExpandida ? Visibility.Visible : Visibility.Collapsed;
        DetalleEstado.Visibility = _sidebarExpandida ? Visibility.Visible : Visibility.Collapsed;
        // Ocultar el TEXTO de cada item (el icono permanece centrado).
        foreach (var child in ((StackPanel)NavInicio.Parent).Children.OfType<RadioButton>())
        {
            var tx = FindTextBlock(child);
            if (tx is not null) tx.Visibility = _sidebarExpandida ? Visibility.Visible : Visibility.Collapsed;
            if (child.Tag is Controls.Icon ic)
                ic.Margin = _sidebarExpandida ? new Thickness(0) : new Thickness(6, 0, 6, 0);
        }
    }

    private static TextBlock? FindTextBlock(RadioButton nav)
    {
        if (nav.Template?.FindName("tx", nav) is TextBlock tx) return tx;
        return null;
    }

    public void Notificar(string mensaje, string tipo = "ok")
    {
        Dispatcher.Invoke(() =>
        {
            NotifTexto.Text = mensaje;
            NotifIcono.Geometry = tipo switch
            {
                "error" => (System.Windows.Media.Geometry)FindResource("Icon.Estado.Error"),
                "aviso" => (System.Windows.Media.Geometry)FindResource("Icon.Estado.Aviso"),
                _ => (System.Windows.Media.Geometry)FindResource("Icon.Estado.Exito"),
            };
            NotifIcono.Foreground = tipo switch
            {
                "error" => (System.Windows.Media.Brush)FindResource("Brush.Danger"),
                "aviso" => (System.Windows.Media.Brush)FindResource("Brush.Warning"),
                _ => (System.Windows.Media.Brush)FindResource("Brush.Success"),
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
