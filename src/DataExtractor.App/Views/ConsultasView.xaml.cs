using System.Windows;
using System.Windows.Controls;

namespace DataExtractor.App.Views;

public partial class ConsultasView : UserControl
{
    public ConsultasView()
    {
        InitializeComponent();
    }

    private void AbrirVales(object sender, RoutedEventArgs e) =>
        ((MainWindow)Application.Current.MainWindow).NavegarVales();

    private void Comparar(object sender, RoutedEventArgs e)
    {
        ((MainWindow)Application.Current.MainWindow).NavegarDiagnostico();
    }
}
