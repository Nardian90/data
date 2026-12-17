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
    // REM-003 Fase B — CLAVE DEL HECHO REAL (corregida):
    //   (Cuenta, C Costo, Partida, Cod Subelemento, Moneda, Año, MES)
    // El MES es una DIMENSIÓN de la clave, nunca un atributo agregado: cada importe
    // pertenece al período contable que realmente le corresponde (REM-003 §principio).
    // Defecto corregido: el GROUP BY omitía [Mes.] y usaba MAX([Mes.]) como MesNum,
    // fusionando meses distintos de una misma clave y colgándolos del mes máximo
    // (56 claves afectadas solo en 2025/P80/meses 1-6 — ver BASELINE_REM_003).
    // Las DESCRIPCIONES ([Desc C Costo], [Desc Subelemento], Mes) siguen siendo
    // atributos informativos con MAX() y jamás sustituyen una dimensión de la clave.
    // COUNT y SELECT comparten EXACTAMENTE esta granularidad (TotalItems correcto).
    // ─────────────────────────────────────────────────────────────────────────────
    private const string RealAgregadoSelect = @"
SELECT ISNULL(Cuenta, '') AS Cuenta, ISNULL([C Costo], '') AS CC,
       ISNULL(Partida, '') AS Partida, ISNULL([Cod Subelemento], '') AS CodSub,
       Moneda,
       MAX(ISNULL([Desc C Costo], '')) AS DescCC, MAX(ISNULL([Desc Subelemento], '')) AS DescSub,
       ISNULL(Año, '0') AS Año, [Mes.] AS MesNum,
       CAST(SUM(CAST(Importe AS decimal(19,4))) AS decimal(19,4)) AS Importe,
       COUNT_BIG(*) AS Filas
FROM dbo.AsaldoCtacentro
WHERE (@Año IS NULL OR Año = @Año)
  AND (@Partida IS NULL OR Partida = @Partida)
  AND (@CC IS NULL OR [C Costo] = @CC)
  AND (@CodSub IS NULL OR [Cod Subelemento] = @CodSub)
  AND (@MesCsv IS NULL OR [Mes.] IN (SELECT TRY_CONVERT(int, value) FROM STRING_SPLIT(@MesCsv, ',') WHERE value <> ''))
  AND (@ExcluirCierre = 0 OR [Mes.] <> 13)
GROUP BY ISNULL(Cuenta, ''), ISNULL([C Costo], ''), ISNULL(Partida, ''),
         ISNULL([Cod Subelemento], ''), Moneda, ISNULL(Año, '0'), [Mes.]";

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
      GROUP BY ISNULL(Cuenta, ''), ISNULL([C Costo], ''), ISNULL(Partida, ''),
               ISNULL([Cod Subelemento], ''), Moneda, ISNULL(Año, '0'), [Mes.]) g";

    private const string RealPorMesSql = @"
SELECT [Mes.] AS MesNum, Moneda,
       CAST(SUM(CAST(Importe AS decimal(19,4))) AS decimal(19,4)) AS Importe,
       COUNT_BIG(*) AS Filas
FROM dbo.AsaldoCtacentro
WHERE Año = @Año AND (@Partida IS NULL OR Partida = @Partida)
  AND [Mes.] IN (SELECT TRY_CONVERT(int, value) FROM STRING_SPLIT(@MesCsv, ',') WHERE value <> '')
  AND [Mes.] <> 13
GROUP BY [Mes.], Moneda ORDER BY [Mes.], Moneda";

    private const string RealPorSubelementoSql = @"
SELECT [Cod Subelemento] AS CodSub, MAX(ISNULL([Desc Subelemento], '')) AS DescSub, Moneda,
       CAST(SUM(CAST(Importe AS decimal(19,4))) AS decimal(19,4)) AS Importe,
       CASE WHEN COUNT_BIG(*) > 1 THEN STDEV(CAST(Importe AS decimal(19,4))) ELSE NULL END AS StdDev,
       COUNT_BIG(*) AS Filas
FROM dbo.AsaldoCtacentro
WHERE Año = @Año AND (@Partida IS NULL OR Partida = @Partida)
  AND [Mes.] IN (SELECT TRY_CONVERT(int, value) FROM STRING_SPLIT(@MesCsv, ',') WHERE value <> '')
  AND [Mes.] <> 13
GROUP BY [Cod Subelemento], Moneda
-- DEF-01 (REPAIR-005): el SELECT conserva el NULL de origen (NO se aplica ISNULL sobre
-- [Cod Subelemento]: NULL≠'' jamás se fusionan). ORDER BY determinista con el grupo NULL
-- AL FINAL (never intercalado): primero los códigos informados/'' en su orden natural,
-- después el grupo NULL. El GROUP BY queda intacto: el grupo NULL es UN grupo (sub, moneda).
ORDER BY CASE WHEN [Cod Subelemento] IS NULL THEN 1 ELSE 0 END, [Cod Subelemento], Moneda";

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
        // REM-003 B: TODAS las ordenaciones terminan en la clave completa CON el mes:
        // determinismo total para OFFSET/FETCH (sin solapes ni pérdidas entre páginas)
        var ordenSql = orden switch
        {
            "periodo" => "Año, MesNum, Cuenta, CC, Partida, CodSub, Moneda",
            "cuenta" => "Cuenta, CC, Partida, CodSub, Moneda, Año, MesNum",
            "cc" => "CC, Cuenta, Partida, CodSub, Moneda, Año, MesNum",
            "partida" => "Partida, Cuenta, CC, CodSub, Moneda, Año, MesNum",
            "subelem" => "CodSub, Cuenta, CC, Partida, Moneda, Año, MesNum",
            _ => "Importe, Cuenta, CC, Partida, CodSub, Moneda, Año, MesNum",
        };  // desempate = clave completa del hecho (incluye MES y MONEDA)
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

    /// <summary>
    /// Real por mes — REM-003 C: devuelve TODAS las monedas presentes (una fila por (mes, moneda)),
    /// nunca filtradas ni mezcladas: cada RealMes lleva su moneda real. El consumidor separa por moneda.
    /// </summary>
    public async Task<IReadOnlyList<RealMes>> GetRealPorMesAsync(int año, IReadOnlyCollection<int> meses, string? partida, CancellationToken ct)
    {
        await using var con = new SqlConnection(_connectionString);
        await con.OpenAsync(ct);
        await using var cmd = new SqlCommand(RealPorMesSql, con);
        cmd.Parameters.AddWithValue("@Año", año);
        cmd.Parameters.AddWithValue("@Partida", (object?)partida ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@MesCsv", string.Join(",", meses));
        cmd.CommandTimeout = _commandTimeout;
        var list = new List<RealMes>();
        await using var rd = await cmd.ExecuteReaderAsync(ct);
        while (await rd.ReadAsync(ct))
            list.Add(new RealMes
            {
                Periodo = new Periodo(año, rd.GetInt32(0)),
                Moneda = ParseMoneda(rd.GetString(1)),
                // B3: sin redondeo por fila; redondeo único en el nivel de comparación
                Importe = Money.SinRedondear(rd.GetDecimal(2), ParseMoneda(rd.GetString(1))),
                FilasOrigen = rd.GetInt64(3)
            });
        return list;
    }

    /// <summary>
    /// Real por subelemento — REM-003 C: TODAS las monedas (una fila por (subelemento, moneda)),
    /// con su moneda real; nunca filtradas ni mezcladas.
    /// DEF-01 (REPAIR-005): [Cod Subelemento] NULL en origen (30.216 filas de la vista) se lee
    /// con IsDBNull y se modela como (CodSubelemento=null, EsNullEnOrigen=true). No se descarta
    /// el registro, no se convierte NULL en '' ni en cero ni en un código inventado: NULL, ''
    /// y código real siguen siendo TRES estados distinguibles. La etiqueta «SIN SUBELEMENTO»
    /// vive SOLO en presentación/exportación (RealSubelemento.EtiquetaPresentacion).
    /// </summary>
    public async Task<IReadOnlyList<RealSubelemento>> GetRealPorSubelementoAsync(int año, IReadOnlyCollection<int> meses, string? partida, CancellationToken ct)
    {
        await using var con = new SqlConnection(_connectionString);
        await con.OpenAsync(ct);
        await using var cmd = new SqlCommand(RealPorSubelementoSql, con);
        cmd.Parameters.AddWithValue("@Año", año);
        cmd.Parameters.AddWithValue("@Partida", (object?)partida ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@MesCsv", string.Join(",", meses));
        cmd.CommandTimeout = _commandTimeout;
        var list = new List<RealSubelemento>();
        await using var rd = await cmd.ExecuteReaderAsync(ct);
        while (await rd.ReadAsync(ct))
        {
            // DEF-01: IsDBNull(0) — el NULL de origen se conserva como null + EsNullEnOrigen;
            // '' real (si existiera) llegaría como "" con EsNullEnOrigen=false. Sin fusión.
            bool esNull = rd.IsDBNull(0);
            list.Add(new RealSubelemento
            {
                CodSubelemento = esNull ? null : rd.GetString(0),
                EsNullEnOrigen = esNull,
                DescSubelemento = rd.IsDBNull(1) ? null : rd.GetString(1),
                Moneda = ParseMoneda(rd.GetString(2)),
                Importe = Money.SinRedondear(rd.GetDecimal(3), ParseMoneda(rd.GetString(2))),   // B3
                StdDev = rd.IsDBNull(4) ? null : rd.GetDouble(4),         // estadístico descriptivo GD-2, nunca contable
                FilasOrigen = rd.GetInt64(5)
            });
        }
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
        // REM-003 C: SIN filtro de moneda — la consulta ve TODAS las monedas; el mapeo
        // (ParseMoneda) detecta desconocidas y el motor separa por moneda. Nunca ocultar.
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
