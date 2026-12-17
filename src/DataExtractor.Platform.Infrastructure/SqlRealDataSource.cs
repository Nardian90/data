using System.Data;
using System.Diagnostics;
using DataExtractor.Platform.Application;
using DataExtractor.Platform.Domain;
using Microsoft.Data.SqlClient;

namespace DataExtractor.Platform.Infrastructure;

/// <summary>
/// Fuente de Real contable sobre la vista validada dbo.AsaldoCtacentro (misión 6.1).
///
/// REM-002:
/// - B1 MONEDA: la columna Moneda se LEE y VALIDA por grupo; el mapeo respeta la moneda
///   real de la fuente; todas las consultas (agregado, por mes, por subelemento) filtran
///   por la moneda solicitada (CUP por defecto) y NUNCA suman monedas distintas. Una
///   moneda desconocida en la fuente lanza excepción explícita (sin conversión silenciosa).
/// - B2 GRANULARIDAD: clave del hecho Real documentada y SIN descripciones textuales
///   (Cuenta, CC, Partida, CodSub, Moneda, Año, MesNum): las descripciones no dividen
///   claves de negocio. El COUNT usa EXACTAMENTE la misma granularidad que el SELECT.
///   ORDER BY determinista con TODAS las columnas de la clave. PorPagina devuelto =
///   PorPagina aplicado (acotado a PagedResult.MaxPorPagina).
/// - B3 PRECISIÓN: los importes se mapean SIN redondear (Money.SinRedondear, precisión
///   decimal(19,4) de la SUMA SQL); el redondeo contable ocurre UNA sola vez en el
///   nivel de agregación final (DesviacionEngine.Cruzar / totales del caso de uso).
///
/// Reglas heredadas (patrón SqlQueries/ValesRepository de Core): consultas FIJAS en
/// constantes, solo SELECT, parámetros tipados, whitelist de orden, OFFSET/FETCH,
/// cancelación con CancellationToken y trazabilidad por IQueryTrace.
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

    // ─────────────────────────────────────────────────────────────────────────────
    // B2 — CLAVE DEL HECHO REAL (documentación formal):
    //   (Cuenta, C Costo, Partida, Cod Subelemento, Moneda, Año, MesNum)
    // La vista ya agrega a esta granularidad con SUM(Importe). Las columnas de
    // DESCRIPCIÓN ([Desc C Costo], [Desc Subelemento], Mes) son atributos informativos:
    // se toman con MAX() y NUNCA forman parte de la clave (una descripción distinta no
    // puede dividir una misma clave de negocio). COUNT y SELECT comparten exactamente
    // esta granularidad, garantizando TotalItems correcto.
    // ─────────────────────────────────────────────────────────────────────────────
    private const string RealAgregadoSelect = @"
SELECT ISNULL(Cuenta, '') AS Cuenta, ISNULL([C Costo], '') AS CC,
       ISNULL(Partida, '') AS Partida, ISNULL([Cod Subelemento], '') AS CodSub,
       Moneda,
       MAX(ISNULL([Desc C Costo], '')) AS DescCC, MAX(ISNULL([Desc Subelemento], '')) AS DescSub,
       ISNULL(Año, '0') AS Año, MAX(ISNULL([Mes.], 0)) AS MesNum,
       CAST(SUM(CAST(Importe AS decimal(19,4))) AS decimal(19,4)) AS Importe,
       COUNT_BIG(*) AS Filas
FROM dbo.AsaldoCtacentro
WHERE (@Año IS NULL OR Año = @Año)
  AND (@Partida IS NULL OR Partida = @Partida)
  AND (@CC IS NULL OR [C Costo] = @CC)
  AND (@CodSub IS NULL OR [Cod Subelemento] = @CodSub)
  AND (@MesCsv IS NULL OR [Mes.] IN (SELECT TRY_CONVERT(int, value) FROM STRING_SPLIT(@MesCsv, ',') WHERE value <> ''))
  AND (@ExcluirCierre = 0 OR [Mes.] <> 13)
  AND Moneda = @Moneda
GROUP BY ISNULL(Cuenta, ''), ISNULL([C Costo], ''), ISNULL(Partida, ''),
         ISNULL([Cod Subelemento], ''), Moneda, ISNULL(Año, '0')";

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
        AND Moneda = @Moneda
      GROUP BY ISNULL(Cuenta, ''), ISNULL([C Costo], ''), ISNULL(Partida, ''),
               ISNULL([Cod Subelemento], ''), Moneda, ISNULL(Año, '0')) g";

    private const string RealPorMesSql = @"
SELECT [Mes.] AS MesNum,
       CAST(SUM(CAST(Importe AS decimal(19,4))) AS decimal(19,4)) AS Importe,
       COUNT_BIG(*) AS Filas
FROM dbo.AsaldoCtacentro
WHERE Año = @Año AND (@Partida IS NULL OR Partida = @Partida)
  AND [Mes.] IN (SELECT TRY_CONVERT(int, value) FROM STRING_SPLIT(@MesCsv, ',') WHERE value <> '')
  AND [Mes.] <> 13
  AND Moneda = @Moneda
GROUP BY [Mes.] ORDER BY [Mes.]";

    private const string RealPorSubelementoSql = @"
SELECT [Cod Subelemento] AS CodSub, MAX(ISNULL([Desc Subelemento], '')) AS DescSub,
       CAST(SUM(CAST(Importe AS decimal(19,4))) AS decimal(19,4)) AS Importe,
       CASE WHEN COUNT_BIG(*) > 1 THEN STDEV(CAST(Importe AS decimal(19,4))) ELSE NULL END AS StdDev,
       COUNT_BIG(*) AS Filas
FROM dbo.AsaldoCtacentro
WHERE Año = @Año AND (@Partida IS NULL OR Partida = @Partida)
  AND [Mes.] IN (SELECT TRY_CONVERT(int, value) FROM STRING_SPLIT(@MesCsv, ',') WHERE value <> '')
  AND [Mes.] <> 13
  AND Moneda = @Moneda
GROUP BY [Cod Subelemento] ORDER BY [Cod Subelemento]";

    private const string RangoFechasSql = "SELECT MIN(fecha), MAX(fecha) FROM dbo.AsaldoCtacentro";

    // B1: monedas reconocidas por el núcleo. Una moneda fuera de esta lista lanza
    // excepción explícita en el mapeo — nunca se etiqueta como CUP ni se convierte.
    private static Moneda ParseMoneda(string? texto)
    {
        var m = (texto ?? "").Trim().ToUpperInvariant();
        return m switch
        {
            "CUP" => Moneda.CUP,
            "CUC" => Moneda.CUC,
            "MLC" => Moneda.MLC,
            _ => throw new InvalidOperationException(
                $"La fuente dbo.AsaldoCtacentro contiene una moneda no soportada por el núcleo: '{texto}'. " +
                "No se convierte ni se etiqueta como CUP (política REM-002 B1)."),
        };
    }

    public async Task<PagedResult<RealRow>> GetRealAgregadoAsync(RealQueryFilters f, CancellationToken ct)
    {
        // B2: whitelist de orden + desempate con TODAS las columnas de la clave del hecho
        var orden = OrdenPermitido.Contains(f.Orden) ? f.Orden : "importe";
        var ordenSql = orden switch
        {
            "periodo" => "Año, MesNum, Cuenta, CC, Partida, CodSub",
            "cuenta" => "Cuenta, CC, Partida, CodSub, Año, MesNum",
            "cc" => "CC, Cuenta, Partida, CodSub, Año, MesNum",
            "partida" => "Partida, Cuenta, CC, CodSub, Año, MesNum",
            "subelem" => "CodSub, Cuenta, CC, Partida, Año, MesNum",
            _ => "Importe, Cuenta, CC, Partida, CodSub, Año, MesNum",
        };  // desempate = clave completa del hecho: OFFSET/FETCH determinista, sin solapes ni pérdidas
        var dir = f.OrdenDesc ? "DESC" : "ASC";
        var sql = RealAgregadoSelect + $" ORDER BY {ordenSql} {dir} OFFSET (@Pagina-1)*@PorPagina ROWS FETCH NEXT @PorPagina ROWS ONLY";

        // B2: tamaño efectivo acotado y DEVUELTO tal como se aplicó
        var porPagina = Math.Min(Math.Max(f.PorPagina, 1), PagedResult<RealRow>.MaxPorPagina);
        var sw = Stopwatch.StartNew();
        try
        {
            await using var con = new SqlConnection(_connectionString);
            await con.OpenAsync(ct);
            long total;
            await using (var cmdTotal = new SqlCommand(RealAgregadoCount, con))
            {
                AddFiltros(cmdTotal, f);
                total = (long)(await cmdTotal.ExecuteScalarAsync(ct))!;
            }

            await using var cmd = new SqlCommand(sql, con);
            AddFiltros(cmd, f);
            cmd.Parameters.AddWithValue("@Pagina", f.Pagina);
            cmd.Parameters.AddWithValue("@PorPagina", porPagina);
            cmd.CommandTimeout = _commandTimeout;
            var items = new List<RealRow>();
            await using var rd = await cmd.ExecuteReaderAsync(ct);
            while (await rd.ReadAsync(ct))
                items.Add(MapRow(rd));
            _trace.Registrar(new QueryExecution
            {
                QueryId = "real.agregado", Fuente = "dbo.AsaldoCtacentro",
                Inicio = DateTime.Now, Duracion = sw.Elapsed, Filas = items.Count
            });
            // B2: PorPagina devuelto = aplicado
            return new PagedResult<RealRow> { Items = items, TotalItems = total, Pagina = f.Pagina, PorPagina = porPagina };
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
        => await GetRealPorMesMonedaAsync(año, meses, partida, Moneda.CUP, ct);

    /// <summary>B1: variante explícita de moneda para consultas por mes (nunca mezcla monedas).</summary>
    public async Task<IReadOnlyList<RealMes>> GetRealPorMesMonedaAsync(int año, IReadOnlyCollection<int> meses, string? partida, Moneda moneda, CancellationToken ct)
    {
        await using var con = new SqlConnection(_connectionString);
        await con.OpenAsync(ct);
        await using var cmd = new SqlCommand(RealPorMesSql, con);
        cmd.Parameters.AddWithValue("@Año", año);
        cmd.Parameters.AddWithValue("@Partida", (object?)partida ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@MesCsv", string.Join(",", meses));
        cmd.Parameters.AddWithValue("@Moneda", MonedaTexto(moneda));
        cmd.CommandTimeout = _commandTimeout;
        var list = new List<RealMes>();
        await using var rd = await cmd.ExecuteReaderAsync(ct);
        while (await rd.ReadAsync(ct))
            list.Add(new RealMes
            {
                Periodo = new Periodo(año, rd.GetInt32(0)),
                // B3: sin redondeo por fila; redondeo único en el nivel de comparación
                Importe = Money.SinRedondear(rd.GetDecimal(1), moneda),
                FilasOrigen = rd.GetInt64(2)
            });
        return list;
    }

    public async Task<IReadOnlyList<RealSubelemento>> GetRealPorSubelementoAsync(int año, IReadOnlyCollection<int> meses, string? partida, CancellationToken ct)
        => await GetRealPorSubelementoMonedaAsync(año, meses, partida, Moneda.CUP, ct);

    /// <summary>B1: variante explícita de moneda para consultas por subelemento (nunca mezcla monedas).</summary>
    public async Task<IReadOnlyList<RealSubelemento>> GetRealPorSubelementoMonedaAsync(int año, IReadOnlyCollection<int> meses, string? partida, Moneda moneda, CancellationToken ct)
    {
        await using var con = new SqlConnection(_connectionString);
        await con.OpenAsync(ct);
        await using var cmd = new SqlCommand(RealPorSubelementoSql, con);
        cmd.Parameters.AddWithValue("@Año", año);
        cmd.Parameters.AddWithValue("@Partida", (object?)partida ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@MesCsv", string.Join(",", meses));
        cmd.Parameters.AddWithValue("@Moneda", MonedaTexto(moneda));
        cmd.CommandTimeout = _commandTimeout;
        var list = new List<RealSubelemento>();
        await using var rd = await cmd.ExecuteReaderAsync(ct);
        while (await rd.ReadAsync(ct))
            list.Add(new RealSubelemento
            {
                CodSubelemento = rd.GetString(0),
                DescSubelemento = rd.IsDBNull(1) ? null : rd.GetString(1),
                Importe = Money.SinRedondear(rd.GetDecimal(2), moneda),   // B3
                StdDev = rd.IsDBNull(3) ? null : rd.GetDouble(3),         // estadístico descriptivo GD-2, nunca contable
                FilasOrigen = rd.GetInt64(4)
            });
        return list;
    }

    public async Task<(DateTime? minFecha, DateTime? maxFecha)> GetRangoFechasAsync(CancellationToken ct)
    {
        await using var con = new SqlConnection(_connectionString);
        await con.OpenAsync(ct);
        await using var cmd = new SqlCommand(RangoFechasSql, con);
        cmd.CommandTimeout = _commandTimeout;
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
        cmd.Parameters.AddWithValue("@Moneda", MonedaTexto(f.Moneda));   // B1
    }

    private static string MonedaTexto(Moneda m) => m switch
    {
        Moneda.CUP => "CUP",
        Moneda.CUC => "CUC",
        Moneda.MLC => "MLC",
        _ => throw new InvalidOperationException($"Moneda no soportada por la fuente: {m}"),
    };

    private static RealRow MapRow(SqlDataReader r)
    {
        // B1: moneda REAL de la fila, validada; B3: importe SIN redondear (precisión de la SUMA SQL)
        var moneda = ParseMoneda(r.GetString(4));
        return new RealRow
        {
            Cuenta = r.GetString(0),
            CentroCosto = r.GetString(1),
            Partida = r.GetString(2),
            CodSubelemento = r.GetString(3),
            Moneda = moneda,
            DescCentroCosto = r.GetString(5),
            DescSubelemento = r.GetString(6),
            Periodo = new Periodo(int.TryParse(r.GetString(7), out var año) ? año : 0, r.GetInt32(8)),
            Importe = Money.SinRedondear(r.GetDecimal(9), moneda),
            FilasOrigen = r.GetInt64(10),
        };
    }
}
