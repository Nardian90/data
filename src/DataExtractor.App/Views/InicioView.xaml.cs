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
}

public sealed class InicioVm
{
    public string Servidor { get; private set; } = "—";
    public string Base { get; private set; } = "—";
    public string Motor { get; private set; } = "—";
    public string Usuario { get; private set; } = "—";
    public string Collation { get; private set; } = "—";
    public string Compat { get; private set; } = "—";

    public void Refrescar()
    {
        var m = AppState.Instance.Motor;
        if (m is null)
        {
            Servidor = Base = Motor = Usuario = Collation = Compat = "—";
        }
        else
        {
            Servidor = m.ServerName;
            Base = m.Database;
            Motor = m.Version;
            Usuario = m.ConnectedUser;
            Collation = m.Collation;
            Compat = "Nivel " + m.CompatibilityLevel;
        }
    }
}
