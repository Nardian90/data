using System.Data;
using System.Threading;
using DataExtractor.Core.Data;
using DataExtractor.Core.Models;
using Microsoft.Data.SqlClient;

namespace DataExtractor.Core.Data;

/// <summary>
/// Acceso a datos de solo lectura contra Versat (PacoCabrera y compatibles).
/// Todas las consultas son fijas (SqlQueries), parametrizadas y cancelables.
/// </summary>
public sealed class ValesRepository : IValesProvider
{
    /// <summary>IDisposable del contrato: las conexiones se abren/cierran por
    /// operación (behavior PR #4); no hay recursos con vida útil que liberar.</summary>
    public void Dispose() { }

    private readonly string _connectionString;
    private readonly int _timeout;

    public ValesRepository(string connectionString, int commandTimeoutSeconds = 90)
    {
        _connectionString = connectionString;
        _timeout = commandTimeoutSeconds;
    }

    private static void AddFiltros(SqlCommand cmd, ValesFiltros f)
    {
        cmd.Parameters.Add("@FechaIni", SqlDbType.Date).Value = f.FechaIni;
        cmd.Parameters.Add("@FechaFin", SqlDbType.Date).Value = f.FechaFin;
        cmd.Parameters.Add("@RecursoCod", SqlDbType.VarChar, 60).Value = NullOrTrim(f.RecursoCodigo) is string a ? a : DBNull.Value;
        cmd.Parameters.Add("@RecursoDesc", SqlDbType.VarChar, 120).Value = NullOrTrim(f.RecursoDescripcion) is string b ? b : DBNull.Value;
        cmd.Parameters.Add("@AlmacenCod", SqlDbType.VarChar, 40).Value = NullOrTrim(f.AlmacenCodigo) is string c ? c : DBNull.Value;
        cmd.Parameters.Add("@IdEstado", SqlDbType.Int).Value = f.IdEstado is int d ? d : DBNull.Value;
        cmd.Parameters.Add("@IdCentro", SqlDbType.Int).Value = f.IdCentro is int e ? e : DBNull.Value;
        cmd.Parameters.Add("@IdUsuario", SqlDbType.Int).Value = f.IdUsuario is int g ? g : DBNull.Value;
        cmd.Parameters.Add("@ConSep", SqlDbType.VarChar, 4000).Value =
            f.IdConceptos.Count > 0 ? string.Join(',', f.IdConceptos) : DBNull.Value;
    }

    private static string? NullOrTrim(string? s) =>
        string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private static string BuildOrden(ValesFiltros f)
    {
        if (!SqlQueries.OrdenMap.TryGetValue(f.Orden, out var ord))
            ord = SqlQueries.OrdenMap["fecha"];
        return f.OrdenDesc ? ord + " DESC" : ord;
    }

    /// <summary>Página de vales (líneas de recursos).</summary>
    public async Task<List<ValeSalida>> GetValesAsync(ValesFiltros f, CancellationToken ct)
    {
        var sql = SqlQueries.ValesSelect + SqlQueries.ValesFiltros +
                  " ORDER BY " + BuildOrden(f) +
                  " OFFSET (@Pagina - 1) * @PorPagina ROWS FETCH NEXT @PorPagina ROWS ONLY;";
        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync(ct);
        await using var cmd = new SqlCommand(sql, conn) { CommandTimeout = _timeout };
        AddFiltros(cmd, f);
        cmd.Parameters.Add("@Pagina", SqlDbType.Int).Value = Math.Max(1, f.Pagina);
        cmd.Parameters.Add("@PorPagina", SqlDbType.Int).Value = Math.Clamp(f.PorPagina, 1, 5000);

        var list = new List<ValeSalida>(Math.Min(f.PorPagina, 5000));
        await using var rd = await cmd.ExecuteReaderAsync(ct);
        while (await rd.ReadAsync(ct))
        {
            list.Add(new ValeSalida
            {
                IdDocumento   = rd.GetInt32(0),
                IdMovimiento  = rd.GetInt32(1),
                NumeroVale    = rd.GetInt32(2),
                ControlManual = rd.IsDBNull(3) ? "" : rd.GetString(3).Trim(),
                Fecha         = rd.GetDateTime(4),
                Estado        = rd.IsDBNull(5) ? "" : rd.GetString(5).Trim(),
                CodConcepto   = rd.IsDBNull(6) ? "" : rd.GetString(6).Trim(),
                Concepto      = rd.IsDBNull(7) ? "" : rd.GetString(7).Trim(),
                TipoDocumento = rd.IsDBNull(8) ? "" : rd.GetString(8).Trim(),
                CodAlmacen    = rd.IsDBNull(9) ? "" : rd.GetString(9).Trim(),
                Almacen       = rd.IsDBNull(10) ? "" : rd.GetString(10).Trim(),
                CodRecurso    = rd.IsDBNull(11) ? "" : rd.GetString(11).Trim(),
                Recurso       = rd.IsDBNull(12) ? "" : rd.GetString(12).Trim(),
                UM            = rd.IsDBNull(13) ? "" : rd.GetString(13).Trim(),
                Cantidad      = rd.GetDecimal(14),
                Precio        = rd.IsDBNull(15) ? 0m : rd.GetDecimal(15),
                ImporteCUP    = rd.IsDBNull(16) ? 0m : rd.GetDecimal(16),
                ImporteMLC    = rd.IsDBNull(17) ? 0m : rd.GetDecimal(17),
                CodAreaDestino= rd.IsDBNull(18) ? "" : rd.GetString(18).Trim(),
                AreaDestino   = rd.IsDBNull(19) ? "" : rd.GetString(19).Trim(),
                Responsable   = rd.IsDBNull(20) ? "" : rd.GetString(20).Trim(),
                ConfirmadoPor = rd.IsDBNull(21) ? "" : rd.GetString(21).Trim(),
            });
        }
        return list;
    }

    /// <summary>Indicadores/totales de la consulta (sin duplicar por joins laterales 1:0..1 verificados).</summary>
    public async Task<ValesTotales> GetTotalesAsync(ValesFiltros f, CancellationToken ct)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync(ct);
        await using var cmd = new SqlCommand(SqlQueries.ValesCount + SqlQueries.ValesFiltros, conn) { CommandTimeout = _timeout };
        AddFiltros(cmd, f);
        await using var rd = await cmd.ExecuteReaderAsync(ct);
        await rd.ReadAsync(ct);
        var t = new ValesTotales
        {
            Lineas        = rd.GetInt64(0),
            Vales         = rd.GetInt64(1),
            Recursos      = rd.GetInt64(2),
            TotalCantidad = rd.GetDecimal(3),
            TotalCUP      = rd.GetDecimal(4),
            TotalMLC      = rd.GetDecimal(5),
        };
        sw.Stop();
        t.Duracion = sw.Elapsed;
        return t;
    }

    /// <summary>Lector en flujo para exportar TODAS las filas filtradas sin cargarlas en memoria.</summary>
    public async Task ReadValesStreamAsync(ValesFiltros f, Action<ValeSalida> onRow, Action<long>? onProgress, CancellationToken ct)
    {
        var sql = SqlQueries.ValesSelect + SqlQueries.ValesFiltros + " ORDER BY " + BuildOrden(f) + ";";
        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync(ct);
        await using var cmd = new SqlCommand(sql, conn) { CommandTimeout = 0 }; // exportación: sin timeout por fila
        AddFiltros(cmd, f);
        await using var rd = await cmd.ExecuteReaderAsync(ct);
        long n = 0;
        while (await rd.ReadAsync(ct))
        {
            var v = new ValeSalida
            {
                IdDocumento   = rd.GetInt32(0),
                IdMovimiento  = rd.GetInt32(1),
                NumeroVale    = rd.GetInt32(2),
                ControlManual = rd.IsDBNull(3) ? "" : rd.GetString(3).Trim(),
                Fecha         = rd.GetDateTime(4),
                Estado        = rd.IsDBNull(5) ? "" : rd.GetString(5).Trim(),
                CodConcepto   = rd.IsDBNull(6) ? "" : rd.GetString(6).Trim(),
                Concepto      = rd.IsDBNull(7) ? "" : rd.GetString(7).Trim(),
                TipoDocumento = rd.IsDBNull(8) ? "" : rd.GetString(8).Trim(),
                CodAlmacen    = rd.IsDBNull(9) ? "" : rd.GetString(9).Trim(),
                Almacen       = rd.IsDBNull(10) ? "" : rd.GetString(10).Trim(),
                CodRecurso    = rd.IsDBNull(11) ? "" : rd.GetString(11).Trim(),
                Recurso       = rd.IsDBNull(12) ? "" : rd.GetString(12).Trim(),
                UM            = rd.IsDBNull(13) ? "" : rd.GetString(13).Trim(),
                Cantidad      = rd.GetDecimal(14),
                Precio        = rd.IsDBNull(15) ? 0m : rd.GetDecimal(15),
                ImporteCUP    = rd.IsDBNull(16) ? 0m : rd.GetDecimal(16),
                ImporteMLC    = rd.IsDBNull(17) ? 0m : rd.GetDecimal(17),
                CodAreaDestino= rd.IsDBNull(18) ? "" : rd.GetString(18).Trim(),
                AreaDestino   = rd.IsDBNull(19) ? "" : rd.GetString(19).Trim(),
                Responsable   = rd.IsDBNull(20) ? "" : rd.GetString(20).Trim(),
                ConfirmadoPor = rd.IsDBNull(21) ? "" : rd.GetString(21).Trim(),
            };
            onRow(v);
            n++;
            if (onProgress != null && n % 5000 == 0) onProgress(n);
        }
        onProgress?.Invoke(n);
    }

    // ───────────── Catálogos ─────────────

    public async Task<List<CatalogoItem>> GetCatalogoAsync(string sql, CancellationToken ct)
    {
        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync(ct);
        await using var cmd = new SqlCommand(sql, conn) { CommandTimeout = _timeout };
        var list = new List<CatalogoItem>();
        await using var rd = await cmd.ExecuteReaderAsync(ct);
        while (await rd.ReadAsync(ct))
        {
            list.Add(new CatalogoItem
            {
                Id = rd.GetInt32(0),
                Codigo = rd.IsDBNull(1) ? "" : rd.GetString(1).Trim(),
                Descripcion = rd.IsDBNull(2) ? "" : rd.GetString(2).Trim(),
                Extra = rd.IsDBNull(3) ? null : rd.GetString(3).Trim(),
            });
        }
        return list;
    }

    public async Task<(DateTime? min, DateTime? max)> GetRangoFechasAsync(CancellationToken ct)
    {
        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync(ct);
        await using var cmd = new SqlCommand(SqlQueries.RangoFechas, conn) { CommandTimeout = _timeout };
        await using var rd = await cmd.ExecuteReaderAsync(ct);
        if (await rd.ReadAsync(ct) && !rd.IsDBNull(0))
            return (rd.GetDateTime(0), rd.GetDateTime(1));
        return (null, null);
    }

    // ───────────── Motor / diagnóstico ─────────────

    public async Task<EngineInfo> GetEngineInfoAsync(CancellationToken ct)
    {
        var info = new EngineInfo();
        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync(ct);
        info.ServerName = conn.DataSource;
        info.Database = conn.Database;

        await using (var cmd = new SqlCommand(SqlQueries.VersionMotor, conn) { CommandTimeout = 30 })
        {
            var v = (await cmd.ExecuteScalarAsync(ct))?.ToString() ?? "";
            var lines = v.Split('\n');
            info.Version = lines.Length > 0 ? lines[0].Trim() : v;
            info.Edition = lines.Length > 1 ? lines[1].Trim() : "";
        }
        await using (var cmd = new SqlCommand(
            "SELECT DB_NAME(), SUSER_SNAME(), (SELECT compatibility_level FROM sys.databases WHERE name = DB_NAME()), (SELECT collation_name FROM sys.databases WHERE name = DB_NAME());",
            conn) { CommandTimeout = 30 })
        await using (var rd = await cmd.ExecuteReaderAsync(ct))
        {
            await rd.ReadAsync(ct);
            info.Database = rd.GetString(0);
            info.ConnectedUser = rd.GetString(1);
            info.CompatibilityLevel = Convert.ToInt32(rd.GetByte(2));   // tinyint
            info.Collation = rd.IsDBNull(3) ? "" : rd.GetString(3);
        }
        return info;
    }

    public async Task<List<TablaCheck>> GetEsquemaCheckAsync(CancellationToken ct)
    {
        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync(ct);
        await using var cmd = new SqlCommand(SqlQueries.EsquemaCheck, conn) { CommandTimeout = _timeout };
        var list = new List<TablaCheck>();
        await using var rd = await cmd.ExecuteReaderAsync(ct);
        while (await rd.ReadAsync(ct))
            list.Add(new TablaCheck { Tabla = rd.GetString(0), Existe = true, Filas = rd.GetInt64(1) });
        return list;
    }

    // ───────────── MODO B ─────────────

    public async Task<(List<VistaBRow> rows, string? error)> GetVistaBAsync(
        DateTime fechaIni, DateTime fechaFin, int skip, int take, CancellationToken ct)
    {
        var sql = @"SELECT [Fecha], [Numero], [Cod CC], [Desc CC], [COD OP], [OP], [codigo], [Desc Producto],
       [Cantidad], [Importe CUP], [Importe CUC], [Almacen], [Partida], [Subelemento],
       [descripcion], [Cuenta CUP], [Cuenta CUC], [Cta Inv CUP], [UM], [numctrl], [Estado], [ordenv]
FROM dbo.AInvGastoCCostoAlmacen
WHERE [Fecha] >= @FechaIni AND [Fecha] < DATEADD(day, 1, @FechaFin)
ORDER BY [Fecha], [Numero], [codigo]
OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;";
        try
        {
            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync(ct);
            await using var cmd = new SqlCommand(sql, conn) { CommandTimeout = _timeout };
            cmd.Parameters.Add("@FechaIni", SqlDbType.Date).Value = fechaIni;
            cmd.Parameters.Add("@FechaFin", SqlDbType.Date).Value = fechaFin;
            cmd.Parameters.Add("@Skip", SqlDbType.Int).Value = skip;
            cmd.Parameters.Add("@Take", SqlDbType.Int).Value = take;
            var list = new List<VistaBRow>(take);
            await using var rd = await cmd.ExecuteReaderAsync(ct);
            while (await rd.ReadAsync(ct))
            {
                list.Add(new VistaBRow
                {
                    Fecha = rd.IsDBNull(0) ? DateTime.MinValue : rd.GetDateTime(0),
                    Numero = rd.IsDBNull(1) ? 0 : rd.GetInt32(1),
                    CodCC = S(rd, 2), DescCC = S(rd, 3), CodOP = S(rd, 4), OP = S(rd, 5),
                    Codigo = S(rd, 6), DescProducto = S(rd, 7),
                    Cantidad = D(rd, 8), ImporteCUP = D(rd, 9), ImporteCUC = D(rd, 10),
                    Almacen = S(rd, 11), Partida = S(rd, 12), Subelemento = S(rd, 13), DescSubelemento = S(rd, 14),
                    CuentaCUP = S(rd, 15), CuentaCUC = S(rd, 16), CtaInvCUP = S(rd, 17),
                    UM = S(rd, 18), NumCtrl = S(rd, 19), Estado = S(rd, 20), OrdenTrabajo = S(rd, 21),
                });
            }
            return (list, null);
        }
        catch (Exception ex)
        {
            return (new List<VistaBRow>(), ex.Message);
        }
    }

    private static string S(SqlDataReader rd, int i) => rd.IsDBNull(i) ? "" : rd.GetString(i).Trim();
    private static decimal D(SqlDataReader rd, int i) => rd.IsDBNull(i) ? 0m : rd.GetDecimal(i);
    private static long L(SqlDataReader rd, int i) => Convert.ToInt64(rd.GetValue(i));

    /// <summary>Comparación A↔B (clave: fecha+numero+codigo+cantidad).</summary>
    public async Task<ComparacionResultado> GetComparacionAsync(DateTime fechaIni, DateTime fechaFin, CancellationToken ct)
    {
        var res = new ComparacionResultado();
        try
        {
            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync(ct);
            await using var cmd = new SqlCommand(SqlQueries.ComparacionAB, conn) { CommandTimeout = _timeout * 2 };
            cmd.Parameters.Add("@FechaIni", SqlDbType.Date).Value = fechaIni;
            cmd.Parameters.Add("@FechaFin", SqlDbType.Date).Value = fechaFin;
            await using (var rd = await cmd.ExecuteReaderAsync(ct))
            {
                await rd.ReadAsync(ct);
                res.LineasExterna = L(rd, 0);
                res.LineasVista = L(rd, 1);
                res.ClavesCoincidentes = L(rd, 2);
                res.SoloEnExterna = L(rd, 3);
                res.SoloEnVista = L(rd, 4);
                res.SumCantidadExterna = D(rd, 5);
                res.SumCantidadVista = D(rd, 6);
                res.SumImporteExterna = D(rd, 7);
                res.SumImporteVista = D(rd, 8);
            } // cerrar el reader antes de reutilizar la conexión

            await using var cmd2 = new SqlCommand(SqlQueries.ComparacionDiferencias, conn) { CommandTimeout = _timeout * 2 };
            cmd2.Parameters.Add("@FechaIni", SqlDbType.Date).Value = fechaIni;
            cmd2.Parameters.Add("@FechaFin", SqlDbType.Date).Value = fechaFin;
            await using var rd2 = await cmd2.ExecuteReaderAsync(ct);
            while (await rd2.ReadAsync(ct))
            {
                res.Diferencias.Add(new DiferenciaClave
                {
                    Fecha = rd2.GetString(0),
                    Numero = rd2.GetInt32(1),
                    Codigo = rd2.GetString(2),
                    Tipo = rd2.GetString(3),
                    NExterna = rd2.GetInt32(4),
                    NVista = rd2.GetInt32(5),
                });
            }
        }
        catch (Exception ex)
        {
            res.ErrorVista = ex.Message;
        }
        return res;
    }
}
