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
        // REMEDIACIÓN 008: aquí NO se decide ninguna persistencia de credenciales.
        // La política (ProfilePasswordPolicy.Apply) es el único punto que determina
        // qué contraseña puede escribirse en connections.json — ver Guardar()/Probar().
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
        // REMEDIACIÓN 008: async void SIN rutas de excepción no controladas. La
        // validación de credenciales se hace ANTES de tocar SQL: si falla, no se
        // conecta. El estado de los controles se restaura siempre (finally).
        string? pass = null;
        ConnectionProfile? p = null;
        var ocupado = false;
        try
        {
            p = LeerEditor();
            // Política de credenciales (fail closed): legado inseguro => lanza y pide
            // reintroducción; blob inválido/DPAPI roto => lanza controlado; DPAPI ok =>
            // contraseña en claro solo en memoria para esta prueba.
            ProfilePasswordPolicy.Apply(p, PbPass.Password.Length > 0 ? PbPass.Password : null);
            pass = CapturarPasswordTemporal();
            SetBusy(true, "Probando conexión…");
            ocupado = true;
            var (ok, msg) = await AppState.Instance.ProbarYActivarAsync(p, pass);
            SetBusy(false, "");
            ocupado = false;
            Mostrar(ok, ok ? $"Conexión correcta · {msg}" : msg);
            BtnDesconectar.Visibility = ok ? Visibility.Visible : Visibility.Collapsed;
            if (ok)
            {
                ConexionCambiada?.Invoke(this, EventArgs.Empty);
                ((MainWindow)Application.Current.MainWindow).Notificar("Conexión establecida correctamente");
            }
        }
        catch (PasswordProtector.PasswordLegacyInsecureException)
        {
            Mostrar(false, "La contraseña guardada usa un formato antiguo inseguro. Reintrodúzcala y guarde el perfil para cifrarla con DPAPI.");
        }
        catch (ProfilePasswordPolicy.LegacyPasswordRejectException ex)
        {
            Mostrar(false, ex.Message);
        }
        catch (InvalidOperationException ex) // DPAPI roto o blob inválido (mensajes sin secretos)
        {
            Mostrar(false, ex.Message);
        }
        catch (PlatformNotSupportedException ex) // no-Windows: no se simula seguridad
        {
            Mostrar(false, ex.Message);
        }
        finally
        {
            if (ocupado) SetBusy(false, "");
            PbPass.Password = "";   // nunca queda la contraseña escrita en el editor
        }
    }

    /// <summary>
    /// Contraseña para probar: la escrita, o la guardada (solo si es DPAPI válido y la
    /// política no la ha rechazado). Los legados isProtected=false ya fueron rechazados
    /// por ProfilePasswordPolicy.Apply antes de llegar aquí; Unprotect solo devuelve
    /// valores realmente cifrados con DPAPI del usuario actual.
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
        // REMEDIACIÓN 008: la política de credenciales decide QUÉ se persiste; si
        // lanza (legado sin reintroducir, DPAPI roto), NADA se escribe en
        // connections.json y el mensaje jamás comunica un éxito falso.
        ConnectionProfile p;
        try
        {
            p = LeerEditor();
            ProfilePasswordPolicy.Apply(p, PbPass.Password.Length > 0 ? PbPass.Password : null);
        }
        catch (ProfilePasswordPolicy.LegacyPasswordRejectException ex)
        {
            Mostrar(false, ex.Message);
            return;
        }
        catch (Exception ex) when (ex is InvalidOperationException or PlatformNotSupportedException)
        {
            Mostrar(false, ex.Message);   // fallo de cifrado: mensaje sin secretos, guardado abortado
            return;
        }
        if (!AppState.Instance.Store.TrySave(AppState.Instance.Perfiles, out var listaNueva, out var persistError, p))
        {
            // El perfil rechazado NUNCA llegó a escribirse: la lista persistida sigue intacta.
            Mostrar(false, $"No se pudo guardar el perfil: {persistError}");
            return;
        }
        AppState.Instance.Perfiles = listaNueva;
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
