namespace DataExtractor.Platform.Runtime;

using DataExtractor.Core.Data;
using DataExtractor.Core.Models;
using DataExtractor.Core.Services;
using DataExtractor.Modules.Demo;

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
    private ConsultaEjecutor? _consultaEjecutor;
    private string? _cadenaActiva;
    public EngineInfo? Motor { get; private set; }

    public void SetMotor(EngineInfo m) => Motor = m;

    public event Action? EstadoCambio;

    private AppState() { }

    /// <summary>REM-001: reemplazo explícito de la lista en memoria tras guardar/borrar
    /// en disco (mismo efecto que el `internal set` original, ahora con nombre).</summary>
    public void ReemplazarPerfiles(List<ConnectionProfile> lista)
    {
        Perfiles = lista;
        EstadoCambio?.Invoke();
    }

    public void CargarPerfiles()
    {
        // REV-001/DEF-01: fail-closed en Demo — NUNCA se lee connections.json dentro
        // del modo Demo (aislamiento documentado en SEGURIDAD.md; antes este método
        // leía el perfil real sin guard y ConexionesView lo invocaba en su ctor).
        if (Modo == ModoApp.Demo)
        {
            Perfiles = new System.Collections.Generic.List<ConnectionProfile>();
            PerfilActivo = null;
            return;
        }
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
        _consultaEjecutor = null;
        _cadenaActiva = null;
        Motor = null;
        EstadoCambio?.Invoke();
    }

    /// <summary>REM-001/B2: el Real NUNCA se activa desde el modo Demo (aislamiento
    /// por construcción; la transición la hace EntornoFactory.ActivarDesdeSplash).</summary>
    private void GarantizarModoReal()
    {
        if (Modo == ModoApp.Demo)
            throw new InvalidOperationException("Operación de Real denegada en modo Demo (aislamiento fail-closed).");
    }

    public void Activar(ConnectionProfile p, string? plainPassword)
    {
        GarantizarModoReal();
        PerfilActivo = p;
        PasswordActiva = plainPassword;
        var cs = ConnectionProfileStore.BuildConnectionString(p, plainPassword);
        _repo = new ValesRepository(cs, p.CommandTimeoutSeconds);
        _consultaEjecutor = new ConsultaEjecutor(cs, p.CommandTimeoutSeconds);
        _cadenaActiva = cs;
        EstadoCambio?.Invoke();
    }

    /// <summary>PR #5: el Repo SQL solo es accesible en modo Real (fail-closed).</summary>
    public IValesProvider? Repo => Modo == ModoApp.Demo ? null : _repo;

    /// <summary>Ejecutor de consultas SQL genéricas, solo modo Real (fail-closed).</summary>
    public IConsultaEjecutor? ConsultaEjecutor => Modo == ModoApp.Demo ? null : _consultaEjecutor;

    /// <summary>MISIÓN 012: cadena de conexión activa para la capa analítica (proveedor SQL).
    /// Solo modo Real (fail-closed); nunca se muestra en la UI ni se registra en logs.</summary>
    public string? CadenaConexionActiva => Modo == ModoApp.Demo ? null : _cadenaActiva;

    public void Desactivar()
    {
        _repo = null;
        _consultaEjecutor = null;
        _cadenaActiva = null;
        Motor = null;
        EstadoCambio?.Invoke();
    }

    public async Task<(bool ok, string msg)> ProbarYActivarAsync(ConnectionProfile p, string? plainPassword)
    {
        GarantizarModoReal();
        try
        {
            var cs = ConnectionProfileStore.BuildConnectionString(p, plainPassword);
            var repo = new ValesRepository(cs, p.CommandTimeoutSeconds);
            var motor = await repo.GetEngineInfoAsync(CancellationToken.None);
            PerfilActivo = p;
            PasswordActiva = plainPassword;
            _repo = repo;
            _consultaEjecutor = new ConsultaEjecutor(cs, p.CommandTimeoutSeconds);
            _cadenaActiva = cs;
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

    /// <summary>Traducción de errores SQL: el Runtime no conoce SqlClient; la
    /// implementación concreta la registra la capa de UI/Infrastructure
    /// (App.ThTraducirError). Por defecto: mensaje técnico.</summary>
    public static Func<Exception, string> TraductorErrores { get; set; } = ex => ex.Message;

    public static string TraducirError(Exception ex) => TraductorErrores(ex);
}

