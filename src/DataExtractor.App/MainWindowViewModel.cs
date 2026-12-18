using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using DataExtractor.Core.Data;
using DataExtractor.Core.Models;
using DataExtractor.Core.Services;
using DataExtractor.App.Services;
using DataExtractor.Modules.Demo;
using Microsoft.Data.SqlClient;

namespace DataExtractor.App;

/// <summary>Estado global de la aplicación (conexión activa).</summary>
public sealed class AppState
{
    public static AppState Instance { get; } = new();
    public ConnectionProfileStore Store { get; } = new();

    /// <summary>PR #5: entorno activo (Real SQL / Demo sintético). Real por defecto.</summary>
    public ModoApp Modo { get; internal set; } = ModoApp.Real;

    /// <summary>Proveedor sintético del modo Demo (null en Real). Aislado por construcción.</summary>
    public DemoValesProvider? RepoDemo { get; internal set; }

    public List<ConnectionProfile> Perfiles { get; internal set; } = new();
    public ConnectionProfile? PerfilActivo { get; private set; }
    public string? PasswordActiva { get; set; }
    private IValesProvider? _repo;
    public EngineInfo? Motor { get; private set; }

    public void SetMotor(EngineInfo m) => Motor = m;

    public event Action? EstadoCambio;

    private AppState() { }

    public void CargarPerfiles()
    {
        Perfiles = Store.Load();
        PerfilActivo ??= Perfiles.FirstOrDefault();
    }

    /// <summary>
    /// REMEDIACIÓN 010 — desactiva el perfil activo y lo OLVIDA (PerfilActivo=null).
    /// Se usa al eliminar de forma transaccional el perfil que estaba activo: tras
    /// el borrado confirmado en disco, el objeto eliminado ya no puede seguir
    /// referenciado como activo (ni por la barra de estado ni por PlanRealView).
    /// </summary>
    public void DesactivarYOlvidar()
    {
        PerfilActivo = null;
        _repo = null;
        Motor = null;
        EstadoCambio?.Invoke();
    }

    public void Activar(ConnectionProfile p, string? plainPassword)
    {
        PerfilActivo = p;
        PasswordActiva = plainPassword;
        var cs = ConnectionProfileStore.BuildConnectionString(p, plainPassword);
        _repo = new ValesRepository(cs, p.CommandTimeoutSeconds);
        EstadoCambio?.Invoke();
    }

    /// <summary>PR #5: el Repo SQL solo es accesible en modo Real (fail-closed).</summary>
    public IValesProvider? Repo => Modo == ModoApp.Demo ? null : _repo;

    public void Desactivar()
    {
        _repo = null;
        Motor = null;
        EstadoCambio?.Invoke();
    }

    public async Task<(bool ok, string msg)> ProbarYActivarAsync(ConnectionProfile p, string? plainPassword)
    {
        try
        {
            var cs = ConnectionProfileStore.BuildConnectionString(p, plainPassword);
            var repo = new ValesRepository(cs, p.CommandTimeoutSeconds);
            var motor = await repo.GetEngineInfoAsync(CancellationToken.None);
            PerfilActivo = p;
            PasswordActiva = plainPassword;
            _repo = repo;
            Motor = motor;
            EstadoCambio?.Invoke();
            return (true, motor.Version);
        }
        catch (Exception ex)
        {
            AppLogger.Error("Prueba de conexión", ex);
            return (false, TraducirError(ex));
        }
    }

    public static string TraducirError(Exception ex) => ex switch
    {
        SqlException s => s.Number switch
        {
            2 => "No se encontró el servidor SQL o no está accesible. Verifique el nombre de la instancia (p. ej. .\\SQLEXPRESS) y que el servicio SQL Server esté iniciado.",
            53 => "Ruta de red no encontrada. El servidor no responde (nombre o firewall).",
            18456 => "Error de autenticación: usuario o contraseña incorrectos.",
            4060 => "No se puede abrir la base de datos indicada. Compruebe el nombre y los permisos.",
            10060 => "Tiempo de espera agotado al conectar. El servidor no responde o hay un firewall bloqueando el puerto 1433.",
            10061 => "Conexión rechazada. El servicio SQL Server probablemente está detenido.",
            -2146232060 => "No se pudo conectar (ver log).",
            _ => $"Error SQL {s.Number}: {s.Message}",
        },
        _ => ex.Message,
    };
}

public sealed class MainWindowViewModel : INotifyPropertyChanged
{
    private string _estado = "Sin conexión";
    private string _detalle = "Configure una conexión en el módulo Conexiones";

    public string EstadoConexion
    {
        get => _estado;
        private set { _estado = value; OnPropertyChanged(); }
    }

    public string ConexionDetalle
    {
        get => _detalle;
        private set { _detalle = value; OnPropertyChanged(); }
    }

    public MainWindowViewModel()
    {
        // PR #5: los perfiles reales SOLO se cargan en modo Real (en Demo el Store
        // ni se toca: aislamiento fail-closed de la spec §3.2).
        if (AppState.Instance.Modo != ModoApp.Demo)
            AppState.Instance.CargarPerfiles();
        AppState.Instance.EstadoCambio += () => _ = RefrescarEstadoAsync();
    }

    /// <summary>PR #5: estado fijo del entorno Demo (chip permanente de la sidebar).</summary>
    public void FijarEstadoDemo()
    {
        EstadoConexion = "DEMO — datos sintéticos";
        ConexionDetalle = "Dataset sintético determinista (sin SQL Server)";
        OnPropertyChanged(nameof(EstadoBarra));
    }

    /// <summary>PR #5: texto de la barra de estado inferior (entorno/versión).</summary>
    public string EstadoBarra =>
        AppState.Instance.Modo == ModoApp.Demo
            ? "Entorno: DEMO — datos sintéticos no productivos · Sin conexión SQL"
            : $"Entorno: Real · {EstadoConexion}";

    public async Task RefrescarEstadoAsync()
    {
        var st = AppState.Instance;
        if (st.Modo == ModoApp.Demo) { FijarEstadoDemo(); OnPropertyChanged(nameof(EstadoBarra)); return; }
        if (st.Repo is null)
        {
            EstadoConexion = "Sin conexión";
            ConexionDetalle = "Configure una conexión en el módulo Conexiones";
            return;
        }
        EstadoConexion = "Probando…";
        try
        {
            var motor = await st.Repo.GetEngineInfoAsync(CancellationToken.None);
            st.SetMotor(motor);
            EstadoConexion = "Conectado";
            ConexionDetalle = $"{motor.Database} · {motor.ConnectedUser}";
        }
        catch (Exception)
        {
            EstadoConexion = "Error de conexión";
            ConexionDetalle = $"{st.PerfilActivo?.Server} · {st.PerfilActivo?.Database}";
        }
        OnPropertyChanged(nameof(EstadoBarra));
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name ?? ""));
}
