using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DataExtractor.Core.Models;
using DataExtractor.Core.Services;

namespace DataExtractor.App.Views;

public partial class ConexionesView : UserControl
{
    public event EventHandler? ConexionCambiada;

    public ConexionesView()
    {
        InitializeComponent();
        CargarLista();
        if (AppState.Instance.Perfiles.Count == 0)
            AppState.Instance.CargarPerfiles();
        CargarEnEditor(AppState.Instance.PerfilActivo ?? AppState.Instance.Perfiles.FirstOrDefault());
    }

    private void CargarLista()
    {
        AppState.Instance.CargarPerfiles();
        ListaPerfiles.ItemsSource = null;
        ListaPerfiles.ItemsSource = AppState.Instance.Perfiles;
    }

    private void CargarEnEditor(ConnectionProfile? p)
    {
        if (p is null) return;
        TxNombre.Text = p.Name;
        TxServidor.Text = p.Server;
        TxBase.Text = p.Database;
        if (p.WindowsAuth) RbWin.IsChecked = true; else RbSql.IsChecked = true;
        TxUsuario.Text = p.SqlUser ?? "";
        PbPass.Password = "";
        CkTrust.IsChecked = p.TrustServerCertificate;
        AuthCambio(this, null!);
    }

    private ConnectionProfile LeerEditor()
    {
        var p = (ListaPerfiles.SelectedItem as ConnectionProfile) ?? new ConnectionProfile();
        p.Name = string.IsNullOrWhiteSpace(TxNombre.Text) ? "Sin nombre" : TxNombre.Text.Trim();
        p.Server = TxServidor.Text.Trim();
        p.Database = TxBase.Text.Trim();
        p.WindowsAuth = RbWin.IsChecked == true;
        p.SqlUser = TxUsuario.Text.Trim();
        p.TrustServerCertificate = CkTrust.IsChecked == true;
        if (!p.WindowsAuth && PbPass.Password.Length > 0)
        {
            // FINAL REVIEW 007: fail closed — si DPAPI falla, Protect lanza y NO se
            // guarda la contraseña. El usuario debe ver un error claro (y puede usar
            // autenticación de Windows). Nunca Base64 de texto claro.
            p.EncryptedPassword = PasswordProtector.Protect(PbPass.Password);
            p.IsProtected = true;
        }
        return p;
    }

    private void AuthCambio(object sender, RoutedEventArgs e)
    {
        // RbWin tiene IsChecked="True" en el XAML: el evento Checked se dispara
        // durante InitializeComponent, cuando PanelSql todavía no existe.
        // CargarEnEditor invoca este método tras InitializeComponent y fija el estado real.
        if (PanelSql is null) return;
        PanelSql.Visibility = RbSql.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void Probar(object sender, RoutedEventArgs e)
    {
        string? pass;
        try
        {
            pass = CapturarPasswordTemporal();
        }
        catch (PasswordProtector.PasswordLegacyInsecureException)
        {
            // FINAL REVIEW 007: legado isProtected=false — no se lee en claro; se pide reintroducir.
            Mostrar(false, "La contraseña guardada usa un formato antiguo inseguro. Reintrodúzcala y guarde el perfil para cifrarla con DPAPI.");
            PbPass.Password = "";
            return;
        }
        var p = LeerEditor();
        SetBusy(true, "Probando conexión…");
        var (ok, msg) = await AppState.Instance.ProbarYActivarAsync(p, pass);
        SetBusy(false, "");
        Mostrar(ok, ok ? $"Conexión correcta · {msg}" : msg);
        BtnDesconectar.Visibility = ok ? Visibility.Visible : Visibility.Collapsed;
        if (ok)
        {
            ConexionCambiada?.Invoke(this, EventArgs.Empty);
            ((MainWindow)Application.Current.MainWindow).Notificar("Conexión establecida correctamente");
        }
    }

    /// <summary>
    /// Contraseña para probar: la escrita, o la guardada (solo si es DPAPI válido).
    /// FINAL REVIEW 007: los legados isProtected=false lanzan y se manejan arriba;
    /// el resto de errores de des cifrado también se muestran sin exponer secretos.
    /// </summary>
    private string? CapturarPasswordTemporal()
    {
        if (PbPass.Password.Length > 0) return PbPass.Password;
        var p = (ListaPerfiles.SelectedItem as ConnectionProfile);
        if (p is { WindowsAuth: false, IsProtected: true, EncryptedPassword: not null })
            return PasswordProtector.Unprotect(p.EncryptedPassword, p.IsProtected);
        return null;
    }

    private void Guardar(object sender, RoutedEventArgs e)
    {
        ConnectionProfile p;
        try
        {
            p = LeerEditor();   // fail closed: lanza si DPAPI falla y no guarda la contraseña
        }
        catch (Exception ex)
        {
            Mostrar(false, ex.Message);
            return;
        }
        var lista = AppState.Instance.Perfiles;
        var ix = lista.FindIndex(x => x.Name == p.Name);
        if (ix >= 0) lista[ix] = p; else lista.Add(p);
        AppState.Instance.Store.Save(lista);
        CargarLista();
        ListaPerfiles.SelectedItem = p;
        ((MainWindow)Application.Current.MainWindow).Notificar(
            p.WindowsAuth || string.IsNullOrEmpty(p.EncryptedPassword)
                ? $"Perfil «{p.Name}» guardado"
                : $"Perfil «{p.Name}» guardado (contraseña cifrada con DPAPI)");
    }

    private void Desconectar(object sender, RoutedEventArgs e)
    {
        AppState.Instance.Desactivar();
        BtnDesconectar.Visibility = Visibility.Collapsed;
        Mostrar(true, "Conexión cerrada. Las consultas dejarán de funcionar hasta reconectar.");
        ConexionCambiada?.Invoke(this, EventArgs.Empty);
    }

    private void NuevoPerfil(object sender, RoutedEventArgs e)
    {
        ListaPerfiles.SelectedItem = null;
        TxNombre.Text = "Nueva conexión";
        TxServidor.Text = @".\SQLEXPRESS";
        TxBase.Text = "PacoCabrera_ANALISIS";
        RbWin.IsChecked = true;
        TxUsuario.Text = "";
        PbPass.Password = "";
        CkTrust.IsChecked = false;
    }

    private void BorrarPerfil(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: ConnectionProfile p })
        {
            AppState.Instance.Perfiles.RemoveAll(x => x.Name == p.Name);
            AppState.Instance.Store.Save(AppState.Instance.Perfiles);
            CargarLista();
        }
    }

    private void Lista_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ListaPerfiles.SelectedItem is ConnectionProfile p)
            CargarEnEditor(p);
    }

    private void SetBusy(bool on, string msg)
    {
        Progreso.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        IsEnabled = !on;
    }

    private void Mostrar(bool ok, string msg)
    {
        Resultado.Visibility = Visibility.Visible;
        ResultadoTxt.Text = msg;
        Resultado.Background = ok ? new SolidColorBrush(Color.FromRgb(0xEC, 0xFD, 0xF5)) : new SolidColorBrush(Color.FromRgb(0xFE, 0xF2, 0xF2));
        ResultadoTxt.Foreground = ok ? new SolidColorBrush(Color.FromRgb(0x06, 0x5F, 0x46)) : new SolidColorBrush(Color.FromRgb(0x99, 0x1B, 0x1B));
    }
}
