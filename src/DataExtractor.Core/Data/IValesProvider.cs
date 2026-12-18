using System.Data;
using System.Threading;
using DataExtractor.Core.Data;
using DataExtractor.Core.Models;
using Microsoft.Data.SqlClient;

namespace DataExtractor.Core.Data;

/// <summary>
/// PR #5 — superficie pública de acceso a datos de Vales/Consultas/Diagnóstico,
/// extraída 1:1 de <see cref="ValesRepository"/> (delegación, sin lógica nueva).
/// La app consume ESTA interfaz: el modo Real la sirve ValesRepository (SQL) y el
/// modo Demo la sirven los proveedores sintéticos (Modules.Demo), sin que las
/// vistas distingan el entorno (contratos primero, spec §3.1).
/// </summary>
public interface IValesProvider : IDisposable
{
    Task<List<ValeSalida>> GetValesAsync(ValesFiltros f, CancellationToken ct);
    Task<ValesTotales> GetTotalesAsync(ValesFiltros f, CancellationToken ct);
    Task ReadValesStreamAsync(ValesFiltros f, Action<ValeSalida> onRow, Action<long>? onProgress, CancellationToken ct);
    Task<List<CatalogoItem>> GetCatalogoAsync(string sql, CancellationToken ct);
    Task<(DateTime? min, DateTime? max)> GetRangoFechasAsync(CancellationToken ct);
    Task<EngineInfo> GetEngineInfoAsync(CancellationToken ct);
    Task<List<TablaCheck>> GetEsquemaCheckAsync(CancellationToken ct);
    Task<(List<VistaBRow> rows, string? error)> GetVistaBAsync(DateTime fechaIni, DateTime fechaFin, int skip, int take, CancellationToken ct);
    Task<ComparacionResultado> GetComparacionAsync(DateTime fechaIni, DateTime fechaFin, CancellationToken ct);
}

/// <summary>
/// La implementación SQL REAL es <see cref="ValesRepository"/> (sin cambios
/// funcionales): sus métodos públicos YA satisfacen esta interfaz con la misma
/// firma; basta con añadir «, IValesProvider» a su declaración (véase el archivo).
/// IDisposable: SqlConnection se abre/cierra por operación en el repo real; no
/// hay estado que liberar (comportamiento previo conservado).
/// </summary>
