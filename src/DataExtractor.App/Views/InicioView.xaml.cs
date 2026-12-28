using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using DataExtractor.Platform.Runtime;
using System.Windows.Controls;

namespace DataExtractor.App.Views;

public partial class InicioView : UserControl
{
    public InicioView()
    {
        InitializeComponent();
        DataContext = new InicioVm();
        AppState.Instance.EstadoCambio += () => Dispatcher.Invoke(() => ((InicioVm)DataContext).Refrescar());
        ((InicioVm)DataContext).Refrescar();
    }

    private void IrVales(object sender, RoutedEventArgs e) =>
        ((MainWindow)Application.Current.MainWindow).NavegarVales();

    private void IrConexiones(object sender, RoutedEventArgs e) =>
        ((MainWindow)Application.Current.MainWindow).NavegarConexiones();

    private void IrPlanReal(object sender, RoutedEventArgs e) =>
        ((MainWindow)Application.Current.MainWindow).NavegarPlanReal();
}

/// <summary>
/// Estado del inicio. WPF-NATIVE-FLUENT-002 (spec §6): la semántica se corrige —
/// «Conectado» SOLO con conexión SQL real; el modo Demo se identifica como
/// «Modo DEMO — datos sintéticos» y aclara que no hay conexión SQL ni datos
/// empresariales. INPC añadido para que el chip actualice en caliente.
/// </summary>
public sealed class InicioVm : INotifyPropertyChanged
{
    public string Servidor { get; private set; } = "—";
    public string Base { get; private set; } = "—";
    public string Motor { get; private set; } = "—";
    public string Usuario { get; private set; } = "—";
    public string Collation { get; private set; } = "—";
    public string Compat { get; private set; } = "—";

    /// <summary>Estado del entorno: «Conectado» (SQL real), «Sin conexión»,
    /// «Error de conexión» o «Modo DEMO — datos sintéticos».</summary>
    public string Estado { get; private set; } = "Sin conexión";

    /// <summary>Nota que acompaña al estado (qué implica el entorno activo).</summary>
    public string NotaModo { get; private set; } =
        "Configure una conexión en el módulo Conexiones";

    public void Refrescar()
    {
        var st = AppState.Instance;
        if (st.Modo == ModoApp.Demo)
        {
            // Demo: motor sintético, sin SQL Server, sin datos empresariales.
            Estado = "Modo DEMO — datos sintéticos";
            NotaModo = "Dataset sintético determinista — no se consultan datos empresariales";
            Servidor = "sin SQL Server";
            Base = "DemoData (sintético)";
            Motor = st.Motor?.Version ?? "—";
            Usuario = st.Motor?.ConnectedUser ?? "—";
            Collation = st.Motor?.Collation ?? "—";
            Compat = st.Motor is null ? "—" : "Nivel " + st.Motor.CompatibilityLevel;
        }
        else if (st.Motor is null)
        {
            Estado = "Sin conexión";
            NotaModo = "Configure una conexión en el módulo Conexiones";
            Servidor = Base = Motor = Usuario = Collation = Compat = "—";
        }
        else
        {
            Estado = "Conectado";
            NotaModo = "Conexión SQL activa";
            var m = st.Motor;
            Servidor = m.ServerName;
            Base = m.Database;
            Motor = m.Version;
            Usuario = m.ConnectedUser;
            Collation = m.Collation;
            Compat = "Nivel " + m.CompatibilityLevel;
        }
        OnPropertyChanged(null);
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name ?? ""));
}
