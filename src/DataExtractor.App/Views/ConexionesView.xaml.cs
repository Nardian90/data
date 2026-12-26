using System.Windows;
using DataExtractor.Platform.Runtime;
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
        // REV-001/DEF-01: en Demo NO se cargan perfiles reales (fail-closed; el ctor
        // ya no toca connections.json ni en lectura — antes CargarLista leía el
        // perfil real aunque el usuario nunca navegara aquí).
        if (AppState.Instance.Modo == ModoApp.Demo)
        {
            CargarEnEditor(null);
            return;
        }
        CargarLista();
        if (AppState.Instance.Perfiles.Count == 0)
            AppState.Instance.CargarPerfiles();
        CargarEnEditor(AppState.Instance.PerfilActivo ?? AppState.Instance.Perfiles.FirstOrDefault());
    }

    /// <summary>REV-001/DEF-01: cualquier operación de persistencia dentro de Demo se
    /// deniega de forma visible (fail-closed con feedback, nunca silenciosa).</summary>
    private bool DenegarEnDemo(string operacion)
    {
        if (AppState.Instance.Modo != ModoApp.Demo) return false;
        Mostrar(ok: false, $"Operación denegada: {operacion} no está disponible en modo Demo (datos sintéticos, sin persistencia real).");
        return true;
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
        // REMEDIACIÓN 009: la vista trabaja SOBRE UN CLON del perfil seleccionado.
        // La política y el cifrado se aplican a la copia; el objeto vivo de
        // AppState.Perfiles solo se sustituye cuando la escritura en disco se ha
        // confirmado (consistencia transaccional memoria+disco: un rechazo o un fallo
        // de escritura deja memoria y archivo con el estado anterior exacto).
        var p = (ListaPerfiles.SelectedItem as ConnectionProfile)?.Clone() ?? new ConnectionProfile();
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
        // REMEDIACIÓN 009: frontera de errores COMPLETA para el async void. Ninguna
        // excepción de validación, descifrado, conexión o actualización de interfaz
        // escapa sin control (catch final); los controles se restauran SIEMPRE
        // (finally); la contraseña escrita no se conserva al terminar; si la
        // validación de credenciales falla NO se toca SQL; y jamás se comunica una
        // conexión correcta si la operación falló. Sin capturas vacías.
        string? pass = null;
        var ocupado = false;
        try
        {
            var p = LeerEditor();   // clon: el objeto vivo de AppState nunca se toca aquí
            // Política de credenciales (fail closed), ANTES de construir cualquier
            // conexión SQL: legado inseguro => LegacyPasswordRejectException; blob
            // inválido o DPAPI roto => InvalidOperationException controlada.
            ProfilePasswordPolicy.Apply(p, PbPass.Password.Length > 0 ? PbPass.Password : null);
            pass = CapturarPasswordTemporal();
            SetBusy(true, "Probando conexión…");
            ocupado = true;
            var (ok, msg) = await AppState.Instance.ProbarYActivarAsync(p, pass);
            ocupado = false;
            SetBusy(false, "");
            // ok solo puede ser true si la conexión REAL se estableció; cualquier
            // fallo llega como (false, TraducirError(...)) o excepción capturada abajo.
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
        catch (InvalidOperationException ex) // blob inválido, DPAPI criptográfico o de cifrado
        {
            Mostrar(false, ex.Message);
        }
        catch (PlatformNotSupportedException ex) // no-Windows: no se simula seguridad
        {
            Mostrar(false, ex.Message);
        }
        catch (Exception ex) // frontera final: ningún error de conexión/UI escapa del async void
        {
            AppLogger.Error("Probar conexión", ex);
            Mostrar(false, "No se pudo probar la conexión. Revise el registro para más detalles.");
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
    /// valores realmente cifrados con DPAPI del usuario actual y traduce TODAS sus
    /// categorías de error (REMEDIACIÓN 009) sin exponer secretos.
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
        if (DenegarEnDemo("Guardar perfil")) return;   // REV-001/DEF-01: sin escrituras reales en Demo

        // REMEDIACIÓN 009: transaccionalidad memoria+disco. El editor produce un CLON
        // (LeerEditor); la política se aplica a la copia; TrySave construye la lista
        // resultante SIN tocar la lista viva; el archivo se escribe; y SOLO tras
        // confirmar la escritura se sustituye AppState.Perfiles y la selección de la
        // interfaz. Cualquier fallo (rechazo de legado, cifrado, escritura) deja el
        // archivo Y la memoria con el estado anterior exacto; los demás perfiles y los
        // heredados rechazados se conservan intactos. El mensaje nunca comunica éxito
        // si no hubo persistencia real.
        ConnectionProfile p;
        try
        {
            p = LeerEditor();   // clon del perfil seleccionado (o nuevo)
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
            // El perfil NUNCA llegó a escribirse: la lista persistida sigue intacta y
            // AppState.Perfiles NO se toca (sigue siendo la lista anterior).
            Mostrar(false, $"No se pudo guardar el perfil: {persistError}");
            return;
        }
        // Escritura confirmada: ahora sí se actualiza el estado en memoria y la UI.
        AppState.Instance.ReemplazarPerfiles(listaNueva);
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
        if (DenegarEnDemo("Eliminar perfil")) return;   // REV-001/DEF-01

        // REMEDIACIÓN 010 — eliminación TRANSACCIONAL memoria+disco: primero se
        // persiste (vía TryDelete, que construye la lista nueva SIN tocar la viva y
        // usa la sustitución atómica del Store); SOLO tras confirmar el reemplazo
        // del archivo se actualizan AppState.Perfiles y la interfaz. Ante cualquier
        // fallo: perfil intacto en memoria Y en disco, mensaje controlado y NUNCA
        // se comunica éxito. (Antes: RemoveAll mutaba la lista viva ANTES de
        // guardar → un fallo de Save dejaba memoria y disco divergentes.)
        if (sender is not Button { Tag: ConnectionProfile p }) return;
        if (!AppState.Instance.Store.TryDelete(AppState.Instance.Perfiles, out var listaNueva, out var error, p.Name))
        {
            Mostrar(false, $"No se pudo eliminar el perfil «{p.Name}»: {error}. Inténtelo de nuevo.");
            return;
        }
        // Reemplazo del archivo confirmado: ahora sí se actualiza el estado vivo.
        AppState.Instance.ReemplazarPerfiles(listaNueva);
        if (ReferenceEquals(AppState.Instance.PerfilActivo, p))
            AppState.Instance.DesactivarYOlvidar();   // el eliminado ya no puede seguir activo
        CargarLista();
        CargarEnEditor(listaNueva.FirstOrDefault());
        ((MainWindow)Application.Current.MainWindow).Notificar($"Perfil «{p.Name}» eliminado");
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
        // WPF-NATIVE-FLUENT-002: colores semánticos del tema Fluent NATIVO
        // (SystemFillColor*, se adaptan solos a Dark y Light; una sola fuente
        // de verdad de apariencia: la de Microsoft).
        var app = Application.Current;
        Resultado.Background = (System.Windows.Media.Brush)app.FindResource(
            ok ? "SystemFillColorSuccessBackgroundBrush" : "SystemFillColorCriticalBackgroundBrush");
        ResultadoTxt.Foreground = (System.Windows.Media.Brush)app.FindResource(
            ok ? "SystemFillColorSuccessBrush" : "SystemFillColorCriticalBrush");
    }
}
