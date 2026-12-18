using DataExtractor.Core.Data;
using DataExtractor.Core.Models;
using DataExtractor.Modules.Demo;

namespace DataExtractor.Platform.Runtime;

/// <summary>Entorno de ejecución de la aplicación (Real con SQL / Demo sintético).</summary>
public enum ModoApp
{
    Real,
    Demo,
}

/// <summary>
/// Factoría de selección de entorno (spec §3.1, ~40 líneas): decide QUÉ proveedor
/// sirve los contratos según <see cref="AppState.Modo"/>. Es el ÚNICO punto de la
/// app donde se instancian proveedores Demo; el resto consume interfaces.
/// </summary>
public static class EntornoFactory
{
    /// <summary>
    /// Entrada al modo Demo desde el splash: desconecta el entorno Real ACTIVO
    /// (si lo había), descarta credenciales en memoria y activa el proveedor
    /// sintético. Fail-closed (spec §3.7): nunca queda estado mixto Real+Demo.
    /// </summary>
    public static void EntradaDemoDesdeSplash()
    {
        var st = AppState.Instance;
        // Sin escrituras: el estado Real activo se OLVIDA (no se persisten cambios).
        // DesactivarYOlvidar interna: PerfilActivo=null, _repo=null, Motor=null + EstadoCambio.
        st.DesactivarYOlvidar();
        st.PasswordActiva = null;          // la credencial activa jamás sobrevive al cambio de entorno
        st.Modo = ModoApp.Demo;
        st.RepoDemo = new DemoValesProvider(DemoData.AñoBase);
        st.SetMotor(new Core.Models.EngineInfo
        {
            Version = "Demo Engine 2026.1 (dataset sintético en memoria)",
            Edition = "DEMO",
            Database = "DemoData (sintético)",
            ConnectedUser = "usuario-demo",
            ServerName = "(sin SQL Server)",
            CompatibilityLevel = 160,
            Collation = "—",
        });
    }

    /// <summary>
    /// REM-001 Fase C: transición de entorno ÚNICA y centralizada desde el splash.
    /// El splash la invoca ANTES de construir MainWindowViewModel/MainWindow. En Demo
    /// activa el proveedor sintético y descarta credenciales; en Real restablece el
    /// modo con el estado limpio (la conexión la activa después ConexionesView).
    /// No existen banderas redundantes: Modo + proveedores son la única verdad.
    /// </summary>
    public static void ActivarDesdeSplash(bool demo)
    {
        if (demo)
        {
            EntradaDemoDesdeSplash();
            return;
        }
        // Real: limpiar cualquier residuo de entorno previo y volver al estado base
        // (sin proveedor sintético; sin conexión hasta que el usuario conecte).
        var st = AppState.Instance;
        st.RepoDemo?.Dispose();
        st.RepoDemo = null;
        st.DesactivarYOlvidar();   // PerfilActivo=null, repo SQL=null, Motor=null + EstadoCambio
        st.PasswordActiva = null;
        st.Modo = ModoApp.Real;
    }

    /// <summary>Salida del modo Demo: sin escrituras pendientes, se vuelve a Real.</summary>
    public static void SalirDeDemo()
    {
        var st = AppState.Instance;
        st.RepoDemo?.Dispose();
        st.RepoDemo = null;
        st.DesactivarYOlvidar();           // limpia Motor y notifica EstadoCambio (mismo canal)
        st.Modo = ModoApp.Real;
    }

    /// <summary>REM-001/D3: selección null-safe centralizada (las vistas piden AQUÍ;
    /// sin duplicación de la regla fail-closed en cada vista).</summary>
    public static IValesProvider? TryProveedorVales()
    {
        var st = AppState.Instance;
        return st.Modo == ModoApp.Demo ? st.RepoDemo : st.Repo;
    }

    /// <summary>
    /// Proveedor activo de Vales/Consultas/Diagnóstico según el modo. Las vistas
    /// piden SIEMPRE el contrato IValesProvider aquí; nunca instancian repos.
    /// </summary>
    public static IValesProvider ProveedorVales()
    {
        var st = AppState.Instance;
        if (st.Modo == ModoApp.Demo)
            return st.RepoDemo ?? throw new InvalidOperationException("Modo Demo sin proveedor sintético activo.");
        return st.Repo ?? throw new InvalidOperationException("Sin conexión SQL activa (modo Real).");
    }

    /// <summary>Fuentes del módulo Plan vs Real para el modo indicado.</summary>
    public static (DataExtractor.Platform.Application.IPlanDataSource plan,
                   DataExtractor.Platform.Application.IRealDataSource real,
                   DataExtractor.Platform.Application.IClassifierProvider clasif) FuentesPlanReal()
    {
        if (AppState.Instance.Modo == ModoApp.Demo)
        {
            var real = new DemoRealDataSource(DemoData.AñoBase);
            var plan = new DemoPlanDataSource();
            return (plan, real, new DemoClassifierProvider());
        }
        throw new InvalidOperationException("El modo Real construye sus fuentes en PlanRealView (SQL + libro).");
    }
}
