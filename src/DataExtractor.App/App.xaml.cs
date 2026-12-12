using System.Windows;

namespace DataExtractor.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var vm = new MainWindowViewModel();
        var win = new MainWindow(vm);
        win.Show();
    }
}
