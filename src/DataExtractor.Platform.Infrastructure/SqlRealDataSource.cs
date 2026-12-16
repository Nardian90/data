using System.Data;
using System.Diagnostics;
using DataExtractor.Platform.Application;
using DataExtractor.Platform.Domain;
using Microsoft.Data.SqlClient;

namespace DataExtractor.Platform.Infrastructure;

/// <summary>
/// Fuente de Real contable sobre la vista validada dbo.AsaldoCtacentro (misión 6.1).
/// Reglas (heredadas del patrón SqlQueries/ValesRepository de Core): consultas FIJAS en
/// constantes, solo SELECT, parámetros tipados, whitelist de orden, OFFSET/FETCH,
/// cancelación con CancellationToken y trazabilidad por IQueryTrace.
/// La vista agrega SUM(Importe) GROUP BY la clave validada en las misiones 002-005.
/// </summary>
public sealed class SqlRealDataSource : IRealDataSource
{
    private readonly string _connectionString;
    private readonly int _commandTimeout;
    private readonly IQueryTrace _trace;
    private static readonly string[] OrdenPermitido = { "importe", "periodo", "cuenta", "cc", "partida", "subelem" };

    public SqlRealDataSource(string connectionString, IQueryTrace trace, int commandTimeoutSeconds = 120)
    {
        _connectionString = connectionString;
        _trace = trace;
        _commandTimeout = commandTimeoutSeconds;
    }

    public string SourceId => "sql.asaldoctacentro";
    public string DisplayName => "SQL Server — dbo.AsaldoCtacentro";
    public bool IsAvailable => true;

    // ─────── Consultas FIJAS: ningún texto del usuario entra en el SQL; orden por whitelist ───────
    private const string RealAgregadoSelect = @"
SELECT ISNULL(Cuenta, '') AS Cuenta, ISNULL([C Costo], '') AS CC, ISNULL([Desc C Costo], '') AS DescCC,
       ISNULL(Partida, '') AS Partida, ISNULL([Cod Subelemento], '') AS CodSub, [Desc Subelemento] AS DescSub,
       Moneda, Mes, Año, [Mes.],
       CAST(SUM(CAST(Importe AS decimal(19,4))) AS decimal(19,4)) AS Importe,
       COUNT_BIG(*) AS Filas
FROM dbo.AsaldoCtacentro
WHERE (@Año IS NULL OR Año = @Año)
  AND (@Partida IS NULL OR Partida = @Partida)
  AND (@CC IS NULL OR [C Costo] = @CC)
  AND (@CodSub IS NULL OR [Cod Subelemento] = @CodSub)
  AND (@MesCsv IS NULL OR [Mes.] IN (SELECT TRY_CONVERT(int, value) FROM STRING_SPLIT(@MesCsv, ',') WHERE value <> ''))
  AND (@ExcluirCierre = 0 OR [Mes.] <> 13)
GROUP BY ISNULL(Cuenta, ''), ISNULL([C Costo], ''), ISNULL([Desc C Costo], ''),
         ISNULL(Partida, ''), ISNULL([Cod Subelemento], ''), [Desc Subelemento], Moneda, Mes, Año, [Mes.]";

    private const string RealAgregadoCount = @"
SELECT COUNT_BIG(*)
FROM (SELECT 1 AS n
      FROM dbo.AsaldoCtacentro
      WHERE (@Año IS NULL OR Año = @Año)
        AND (@Partida IS NULL OR Partida = @Partida)
        AND (@CC IS NULL OR [C Costo] = @CC)
        AND (@CodSub IS NULL OR [Cod Subelemento] = @CodSub)
        AND (@MesCsv IS NULL OR [Mes.] IN (SELECT TRY_CONVERT(int, value) FROM STRING_SPLIT(@MesCsv, ',') WHERE value <> ''))
        AND (@ExcluirCierre = 0 OR [Mes.] <> 13)
      GROUP BY ISNULL(Cuenta, ''), ISNULL([C Costo], ''), ISNULL(Partida, ''), ISNULL([Cod Subelemento], ''), Moneda, Mes, Año, [Mes.]) g";

    private const string RealPorMesSql = @"
SELECT [Mes.] AS MesNum,
       CAST(SUM(CAST(Importe AS decimal(19,4))) AS decimal(19,4)) AS Importe,
       COUNT_BIG(*) AS Filas
FROM dbo.AsaldoCtacentro
WHERE Año = @Año AND (@Partida IS NULL OR Partida = @Partida)
  AND [Mes.] IN (SELECT TRY_CONVERT(int, value) FROM STRING_SPLIT(@MesCsv, ',') WHERE value <> '')
  AND [Mes.] <> 13
GROUP BY [Mes.] ORDER BY [Mes.]";

    private const string RealPorSubelementoSql = @"
SELECT [Cod Subelemento] AS CodSub, MAX([Desc Subelemento]) AS DescSub,
       CAST(SUM(CAST(Importe AS decimal(19,4))) AS decimal(19,4)) AS Importe,
       CASE WHEN COUNT_BIG(*) > 1 THEN STDEV(CAST(Importe AS decimal(19,4))) ELSE NULL END AS StdDev,
       COUNT_BIG(*) AS Filas
FROM dbo.AsaldoCtacentro
WHERE Año = @Año AND (@Partida IS NULL OR Partida = @Partida)
  AND [Mes.] IN (SELECT TRY_CONVERT(int, value) FROM STRING_SPLIT(@MesCsv, ',') WHERE value <> '')
  AND [Mes.] <> 13
GROUP BY [Cod Subelemento] ORDER BY [Cod Subelemento]";

    private const string RangoFechasSql = "SELECT MIN(fecha), MAX(fecha) FROM dbo.AsaldoCtacentro";

    public async Task<PagedResult<RealRow>> GetRealAgregadoAsync(RealQueryFilters f, CancellationToken ct)
    {
        // whitelist: {ordenSql} NO llega del usuario
        var orden = OrdenPermitido.Contains(f.Orden) ? f.Orden : "importe";
        var ordenSql = orden switch
        {
            "periodo" => "Año, [Mes.], Cuenta, CC, CodSub, Moneda, Mes",
            "cuenta" => "Cuenta, CC, CodSub, Año, [Mes.], Moneda, Mes",
            "cc" => "CC, Cuenta, CodSub, Año, [Mes.], Moneda, Mes",
            "partida" => "Partida, Cuenta, CC, CodSub, Año, [Mes.], Moneda, Mes",
            "subelem" => "CodSub, Cuenta, CC, Año, [Mes.], Moneda, Mes",
            _ => "Importe, Cuenta, CC, CodSub, Año, [Mes.], Moneda, Mes",
        };  // desempate único completo (todas las columnas del GROUP BY): sin él,
            // OFFSET/FETCH sobre empates de Importe produce solapes entre páginas
        var dir = f.OrdenDesc ? "DESC" : "ASC";
        var sql = RealAgregadoSelect +
                  $" ORDER BY {ordenSql} {dir} OFFSET (@Pagina-1)*@PorPagina ROWS FETCH NEXT @PorPagina ROWS ONLY";

        var porPagina = Math.Min(Math.Max(f.PorPagina, 1), 200_000);
        var sw = Stopwatch.StartNew();
        try
        {
            await using var con = new SqlConnection(_connectionString);
            await con.OpenAsync(ct);
            await using (var cmdTotal = new SqlCommand(RealAgregadoCount, con))
            {
                AddFiltros(cmdTotal, f);
                var total = (long)(await cmdTotal.ExecuteScalarAsync(ct))!;

                await using var cmd = new SqlCommand(sql, con);
                AddFiltros(cmd, f);
                cmd.Parameters.AddWithValue("@Pagina", f.Pagina);
                cmd.Parameters.AddWithValue("@PorPagina", porPagina);
                var items = new List<RealRow>();
                await using var rd = await cmd.ExecuteReaderAsync(ct);
                while (await rd.ReadAsync(ct))
                    items.Add(MapRow(rd));
                _trace.Registrar(new QueryExecution
                {
                    QueryId = "real.agregado", Fuente = "dbo.AsaldoCtacentro",
                    Inicio = DateTime.Now, Duracion = sw.Elapsed, Filas = items.Count
                });
                return new PagedResult<RealRow> { Items = items, TotalItems = total, Pagina = f.Pagina, PorPagina = f.PorPagina };
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _trace.Registrar(new QueryExecution
            {
                QueryId = "real.agregado", Fuente = "dbo.AsaldoCtacentro",
                Inicio = DateTime.Now, Duracion = sw.Elapsed, Error = ex.GetType().Name
            });
            throw;
        }
    }

    public async Task<IReadOnlyList<RealMes>> GetRealPorMesAsync(int año, IReadOnlyCollection<int> meses, string? partida, CancellationToken ct)
    {
        await using var con = new SqlConnection(_connectionString);
        await con.OpenAsync(ct);
        await using var cmd = new SqlCommand(RealPorMesSql, con);
        cmd.Parameters.AddWithValue("@Año", año);
        cmd.Parameters.AddWithValue("@Partida", (object?)partida ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@MesCsv", string.Join(",", meses));
        var list = new List<RealMes>();
        await using var rd = await cmd.ExecuteReaderAsync(ct);
        while (await rd.ReadAsync(ct))
            list.Add(new RealMes
            {
                Periodo = new Periodo(año, rd.GetInt32(0)),
                Importe = new Money(Money.Redondear(rd.GetDecimal(1)), Moneda.CUP),
                FilasOrigen = rd.GetInt64(2)
            });
        return list;
    }

    public async Task<IReadOnlyList<RealSubelemento>> GetRealPorSubelementoAsync(int año, IReadOnlyCollection<int> meses, string? partida, CancellationToken ct)
    {
        await using var con = new SqlConnection(_connectionString);
        await con.OpenAsync(ct);
        await using var cmd = new SqlCommand(RealPorSubelementoSql, con);
        cmd.Parameters.AddWithValue("@Año", año);
        cmd.Parameters.AddWithValue("@Partida", (object?)partida ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@MesCsv", string.Join(",", meses));
        var list = new List<RealSubelemento>();
        await using var rd = await cmd.ExecuteReaderAsync(ct);
        while (await rd.ReadAsync(ct))
            list.Add(new RealSubelemento
            {
                CodSubelemento = rd.GetString(0),
                DescSubelemento = rd.IsDBNull(1) ? null : rd.GetString(1),
                Importe = new Money(Money.Redondear(rd.GetDecimal(2)), Moneda.CUP),
                StdDev = rd.IsDBNull(3) ? null : rd.GetDouble(3),   // solo estadístico descriptivo, nunca contable
                FilasOrigen = rd.GetInt64(4)
            });
        return list;
    }

    public async Task<(DateTime? minFecha, DateTime? maxFecha)> GetRangoFechasAsync(CancellationToken ct)
    {
        await using var con = new SqlConnection(_connectionString);
        await con.OpenAsync(ct);
        await using var cmd = new SqlCommand(RangoFechasSql, con);
        await using var rd = await cmd.ExecuteReaderAsync(ct);
        await rd.ReadAsync(ct);
        return (rd.IsDBNull(0) ? null : rd.GetDateTime(0), rd.IsDBNull(1) ? null : rd.GetDateTime(1));
    }

    // ─────────── helpers ───────────
    private static void AddFiltros(SqlCommand cmd, RealQueryFilters f)
    {
        cmd.Parameters.AddWithValue("@Año", (object?)f.Año ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Partida", (object?)f.Partida ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@CC", (object?)f.CentroCosto ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@CodSub", (object?)f.CodSubelemento ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@MesCsv", f.Meses.Count == 0 ? (object?)DBNull.Value : string.Join(",", f.Meses));
        cmd.Parameters.AddWithValue("@ExcluirCierre", f.ExcluirCierre ? 1 : 0);
    }

    private static RealRow MapRow(SqlDataReader r) => new()
    {
        Cuenta = r.GetString(0),
        CentroCosto = r.GetString(1),
        DescCentroCosto = r.IsDBNull(2) ? null : r.GetString(2),
        Partida = r.GetString(3),
        CodSubelemento = r.GetString(4),
        DescSubelemento = r.IsDBNull(5) ? null : r.GetString(5),
        Moneda = Moneda.CUP,                                     // la vista es 100 % CUP (verificado, misión 005)
        Periodo = new Periodo(int.TryParse(r.GetString(8), out var año) ? año : 0, r.GetInt32(9)),  // Año nvarchar -> int; Mes. int
        Importe = new Money(Money.Redondear(r.GetDecimal(10)), Moneda.CUP),
        FilasOrigen = r.GetInt64(11),
    };
}
