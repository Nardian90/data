using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DataExtractor.Platform.Runtime;
using DataExtractor.App.Views;

namespace DataExtractor.App;

// WPF-NATIVE-FLUENT-002: System.Windows.Window ESTÁNDAR (barra de título nativa
// con minimizar/maximizar/cerrar reales). Se conservan la geometría persistente
// DPI-aware, el aislamiento del modo Demo, las notificaciones y el acceso por
// teclado; la navegación lateral pasa a ser un ListBox WPF estándar con estilos
// Fluent nativos (sin plantillas manuales de RadioButton).

/// <summary>Item de navegación lateral (ListBox estándar, Fluent nativo).</summary>
public sealed class NavItem : INotifyPropertyChanged
{
    public string Nombre { get; init; } = "";
    public string IconoKey { get; init; } = "";
    public Geometry? Icono { get; init; }
    public UIElement? Vista { get; init; }

    private bool _habilitado = true;
    /// <summary>En Demo, «Conexiones» se deshabilita (aislamiento de perfiles reales).</summary>
    public bool Habilitado
    {
        get => _habilitado;
        set { _habilitado = value; PropertyChanged?.Invoke(this, new(nameof(Habilitado))); }
    }

    private string? _toolTipNota;
    /// <summary>Nota del tooltip (solo cuando el item está deshabilitado).</summary>
    public string? ToolTipNota
    {
        get => _toolTipNota;
        set { _toolTipNota = value; PropertyChanged?.Invoke(this, new(nameof(ToolTipNota))); }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}

public partial class MainWindow : Window
{
    private readonly MainWindowViewModel _vm;
    private readonly InicioView _inicio = new();
    private readonly ConexionesView _conexiones = new();
    private readonly ValesView _vales = new();
    private readonly ConsultasView _consultas;
    private readonly DashboardsView _dashboards = new();
    private readonly DiagnosticoView _diag = new();
    private readonly ConfigView _config = new();
    private readonly Views.PlanRealView _planReal = new();

    private readonly ObservableCollection<NavItem> _navItems = new();

    private System.Windows.Threading.DispatcherTimer? _notifTimer;
    private Action? _estadoHandler;   // REM-001/C6: referencia para desuscribir al cerrar
    private bool _sidebarExpandida = true;

    private const string TituloReal = "DataExtractor — Consultas empresariales Versat";
    private const string TituloDemo = "DataExtractor — DEMO";

    /// <summary>Ruta del archivo de persistencia de geometría de ventana.</summary>
    private static readonly string EstadoArchivo =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "DataExtractor", "window-state.json");

    /// <summary>Estado guardado de la ventana (DIPs). Esquema compatible con el
    /// formato previo (PR #5): el mismo archivo sigue sirviendo.</summary>
    private record WindowEstado(double Width, double Height, double Left, double Top, WindowState State);

    public MainWindow(MainWindowViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;

        // Posición manual: controlamos Left/Top exactamente para garantizar que la
        // ventana restaurada quede dentro del área de trabajo (sin depender de CenterScreen).
        WindowStartupLocation = WindowStartupLocation.Manual;

        // Enlaza eventos de las vistas con el estado global
        _conexiones.ConexionCambiada += (_, _) => { _ = _vm.RefrescarEstadoAsync(); };

        _consultas = new ConsultasView();

        // Navegación lateral estándar (spec §5.B): los seis módulos del producto.
        // «Vales de salida» ya no es un módulo de navegación: es la consulta del
        // catálogo dentro de «Consultas» (spec §7, sin duplicar operaciones).
        var iconos = Application.Current.Resources;
        Geometry Icono(string key) => (Geometry)iconos[key];
        _navItems.Add(new NavItem { Nombre = "Inicio", IconoKey = "Icon.Nav.Inicio", Icono = Icono("Icon.Nav.Inicio"), Vista = _inicio });
        _navItems.Add(new NavItem { Nombre = "Conexiones", IconoKey = "Icon.Nav.Conexiones", Icono = Icono("Icon.Nav.Conexiones"), Vista = _conexiones });
        _navItems.Add(new NavItem { Nombre = "Consultas", IconoKey = "Icon.Nav.Consultas", Icono = Icono("Icon.Nav.Consultas"), Vista = _consultas });
        // MISIÓN 012: módulo Dashboards (galería de plantillas + visor + editor + drill-down)
        _navItems.Add(new NavItem { Nombre = "Dashboards", IconoKey = "Icon.Nav.Dashboards", Icono = Icono("Icon.Nav.Dashboards"), Vista = _dashboards });
        _navItems.Add(new NavItem { Nombre = "Plan vs Real", IconoKey = "Icon.Nav.PlanReal", Icono = Icono("Icon.Nav.PlanReal"), Vista = _planReal });
        _navItems.Add(new NavItem { Nombre = "Diagnóstico", IconoKey = "Icon.Nav.Diagnostico", Icono = Icono("Icon.Nav.Diagnostico"), Vista = _diag });
        _navItems.Add(new NavItem { Nombre = "Configuración", IconoKey = "Icon.Nav.Config", Icono = Icono("Icon.Nav.Config"), Vista = _config });
        NavModulos.ItemsSource = _navItems;
        NavModulos.SelectedIndex = 0;
        Contenido.Content = _inicio;

        // PR #5: identidad de entorno (título + indicador DEMO discreto) y estado inicial.
        AplicarEntorno();
        _estadoHandler = () => Dispatcher.Invoke(AplicarEntorno);
        AppState.Instance.EstadoCambio += _estadoHandler;
        Closed += (_, _) =>
        {
            AppState.Instance.EstadoCambio -= _estadoHandler;
            _vm.Desuscribir();
            GuardarGeometria();
        };
        StatusVersion.Text = $"v{SplashWindow.VersionProducto}";

        // Navegación por teclado (Ctrl+1..6) — foco visible en cada item.
        PreviewKeyDown += NavegacionTeclado;

        // Al inicializarse el handle: geometría restaurable (bounds normales) y
        // arranque MAXIMIZADO por defecto (spec §4), aprovechando el escritorio.
        SourceInitialized += (_, _) => PosicionarVentana();

        _ = _vm.RefrescarEstadoAsync();
    }

    #region Geometría de ventana (persistente, autocorrectiva, DPI-aware)

    /// <summary>Factor de escala DPI (píxeles físicos por DIP).</summary>
    private double FactorEscala => PresentationSource.FromVisual(this)?.CompositionTarget?.TransformToDevice.M11 ?? 1.0;

    /// <summary>
    /// Fija los LÍMITES NORMALES de la ventana (los que WPF usa al restaurar) a
    /// partir de la geometría guardada — o a un tamaño razonable centrado — y
    /// arranca MAXIMIZADA (spec §4). Así la ventana abre aprovechando el
    /// escritorio y, al restaurar, el usuario recupera exactamente el tamaño y
    /// la posición que dejó la última vez.
    /// </summary>
    private void PosicionarVentana()
    {
        var areaTrabajo = SystemParameters.WorkArea;
        var escala = FactorEscala;
        var maxAnchoDips = areaTrabajo.Width / escala;
        var maxAltoDips = areaTrabajo.Height / escala;

        var estado = CargarEstadoGuardado();
        if (estado is not null && GeometriaValida(estado, maxAnchoDips, maxAltoDips))
        {
            // Bounds normales restaurables (clampeados al área de trabajo actual).
            Width = Math.Min(estado.Width, maxAnchoDips);
            Height = Math.Min(estado.Height, maxAltoDips);
            Left = Math.Clamp(estado.Left, 0, Math.Max(0, maxAnchoDips - Width));
            Top = Math.Clamp(estado.Top, 0, Math.Max(0, maxAltoDips - Height));
        }
        else
        {
            // Defecto razonable: 1200×700 (o el 92 % del área), centrado.
            Width = Math.Max(MinWidth, Math.Min(1200, maxAnchoDips * 0.92));
            Height = Math.Max(MinHeight, Math.Min(700, maxAltoDips * 0.92));
            Left = Math.Max(0, (maxAnchoDips - Width) / 2);
            Top = Math.Max(0, (maxAltoDips - Height) / 2);
        }

        // Abrir maximizada por defecto: los bounds normales quedan como geometría
        // de restauración (mover/redimensionar normal tras restaurar).
        WindowState = WindowState.Maximized;
    }

    /// <summary>Verifica que una geometría guardada cabe en el área de trabajo actual.</summary>
    private static bool GeometriaValida(WindowEstado e, double maxAnchoDips, double maxAltoDips)
    {
        // La barra de título debe quedar visible.
        if (e.Top < 0 || e.Top + 30 > maxAltoDips) return false;
        // La ventana no puede salir del área de trabajo.
        if (e.Left < 0 || e.Top < 0) return false;
        if (e.Left + e.Width > maxAnchoDips || e.Top + e.Height > maxAltoDips) return false;
        // Tamaños razonables.
        if (e.Width < 100 || e.Height < 100) return false;
        return true;
    }

    /// <summary>
    /// Guarda la geometría (best-effort). Si se cierra maximizada, se persisten los
    /// bounds de RESTAURACIÓN (RestoreBounds) para que la próxima restauración
    /// recupere el tamaño que el usuario tenía antes de maximizar.
    /// </summary>
    private void GuardarGeometria()
    {
        try
        {
            var dir = Path.GetDirectoryName(EstadoArchivo);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            var maximizada = WindowState == WindowState.Maximized;
            var r = maximizada ? RestoreBounds : new Rect(Left, Top, Width, Height);
            var estado = new WindowEstado(r.Width, r.Height, r.Left, r.Top, WindowState);
            var json = JsonSerializer.Serialize(estado);
            File.WriteAllText(EstadoArchivo, json);
        }
        catch
        {
            // Preferencia de ventana: no romper la aplicación si no se puede persistir.
        }
    }

    private WindowEstado? CargarEstadoGuardado()
    {
        try
        {
            if (!File.Exists(EstadoArchivo)) return null;
            var json = File.ReadAllText(EstadoArchivo);
            return JsonSerializer.Deserialize<WindowEstado>(json);
        }
        catch
        {
            return null;
        }
    }

    #endregion

    /// <summary>Identidad del entorno activo: título + indicador DEMO discreto + aislamiento.</summary>
    private void AplicarEntorno()
    {
        var demo = AppState.Instance.Modo == ModoApp.Demo;
        Title = demo ? TituloDemo : TituloReal;
        EstadoDemo.Visibility = demo ? Visibility.Visible : Visibility.Collapsed;
        // REM-001/B2: en Demo las Conexiones REALES están deshabilitadas (no se lee ni
        // escribe connections.json, ni DPAPI, ni se prueba SQL — aislamiento visible).
        var conexiones = _navItems[1];
        conexiones.Habilitado = !demo;
        conexiones.ToolTipNota = demo ? "Solo disponible en modo Real (el Demo no toca perfiles ni SQL)" : null;
        if (demo)
        {
            _vm.FijarEstadoDemo();
            NavegarConEstado();
        }
    }

    private void NavegacionTeclado(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e is not { Key: >= System.Windows.Input.Key.D1 and <= System.Windows.Input.Key.D6 }
            || (System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Control) == 0)
            return;
        var indice = e.Key - System.Windows.Input.Key.D1;
        // REV-001/DEF-01: en Demo 'Conexiones' está deshabilitado → se salta
        // cualquier destino deshabilitado (el ListBox respeta IsEnabled).
        if (_navItems[indice] is { Habilitado: false }) { e.Handled = true; return; }
        NavModulos.SelectedIndex = indice;
        e.Handled = true;
    }

    private void Nav_Cambio(object sender, SelectionChangedEventArgs e)
    {
        if (NavModulos.SelectedItem is NavItem { Vista: UIElement v })
            Contenido.Content = v;
    }

    /// <summary>«Vales de salida» es una consulta del catálogo: se abre en
    /// Consultas con esa entrada seleccionada (spec §7).</summary>
    public void NavegarVales()
    {
        NavModulos.SelectedItem = _navItems[2];
        _consultas.SeleccionarConsultaVales();
    }

    public void NavegarConexiones() => NavModulos.SelectedItem = _navItems[1];
    public void NavegarDiagnostico() => NavModulos.SelectedItem = _navItems[5];
    public void NavegarPlanReal() => NavModulos.SelectedItem = _navItems[4];

    /// <summary>Muestra la biblioteca de consultas (espacio de trabajo de Consultas).</summary>
    public void MostrarBibliotecaConsultas()
    {
        if (Contenido.Content is ConsultasView cv)
            cv.VolverABiblioteca();
        else
            NavModulos.SelectedItem = _navItems[2];
    }

    /// <summary>Al entrar/salir del Demo las vistas se re-componen: refresco del contenido.</summary>
    private void NavegarConEstado()
    {
        // El contenido actual se recarga para que consuma el proveedor del entorno.
        var actual = Contenido.Content;
        Contenido.Content = null;
        Contenido.Content = actual;
    }

    /// <summary>Contrae/expande la navegación lateral: 220 ↔ 56 px.</summary>
    private void ContraerSidebar(object sender, RoutedEventArgs e)
    {
        _sidebarExpandida = !_sidebarExpandida;
        Sidebar.Width = _sidebarExpandida ? 220 : 56;
        MarcaTexto.Visibility = _sidebarExpandida ? Visibility.Visible : Visibility.Collapsed;
        OcultarTextosItems(_sidebarExpandida);
        // Botón siempre visible: cambia icono y tooltip según estado.
        BtnContraer.ToolTip = _sidebarExpandida ? "Contraer panel de navegación" : "Expandir panel de navegación";
        IconoContraer.Geometry = _sidebarExpandida
            ? (Geometry)FindResource("Icon.Action.Contraer")
            : (Geometry)FindResource("Icon.Action.Expandir");
    }

    /// <summary>Alterna la plantilla de items expandida/compacta (icono solo).</summary>
    private void OcultarTextosItems(bool expandida)
    {
        // La plantilla compacta es la misma con el texto colapsado: se recorre el
        // árbol realizado tras el layout y se oculta el TextBlock del nombre.
        NavModulos.Dispatcher.BeginInvoke(() =>
        {
            foreach (var item in NavModulos.Items.OfType<NavItem>())
            {
                if (NavModulos.ItemContainerGenerator.ContainerFromItem(item) is not ListBoxItem lbi) continue;
                if (FindVisual<TextBlock>(lbi) is { } tx)
                    tx.Visibility = expandida ? Visibility.Visible : Visibility.Collapsed;
                if (FindVisual<Controls.Icon>(lbi) is { } ic)
                    ic.Margin = expandida ? new Thickness(0) : new Thickness(4, 0, 4, 0);
            }
        }, System.Windows.Threading.DispatcherPriority.Loaded);
    }

    private static T? FindVisual<T>(System.Windows.DependencyObject raiz) where T : class
    {
        int n = System.Windows.Media.VisualTreeHelper.GetChildrenCount(raiz);
        for (int i = 0; i < n; i++)
        {
            var h = System.Windows.Media.VisualTreeHelper.GetChild(raiz, i);
            if (h is T t) return t;
            if (FindVisual<T>(h) is { } sub) return sub;
        }
        return null;
    }

    public void Notificar(string mensaje, string tipo = "ok")
    {
        Dispatcher.Invoke(() =>
        {
            NotifTexto.Text = mensaje;
            NotifIcono.Geometry = tipo switch
            {
                "error" => (Geometry)FindResource("Icon.Estado.Error"),
                "aviso" => (Geometry)FindResource("Icon.Estado.Aviso"),
                _ => (Geometry)FindResource("Icon.Estado.Exito"),
            };
            // Colores semánticos del tema Fluent NATIVO (SystemFillColor*).
            NotifIcono.Foreground = tipo switch
            {
                "error" => (Brush)FindResource("SystemFillColorCriticalBrush"),
                "aviso" => (Brush)FindResource("SystemFillColorCautionBrush"),
                _ => (Brush)FindResource("SystemFillColorSuccessBrush"),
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
        _notifTimer?.Stop();
        NotifBorder.Visibility = Visibility.Collapsed;
    }
}
