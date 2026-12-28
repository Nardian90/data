using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using DataExtractor.Core.Analytics;
using DataExtractor.Core.Data;
using Microsoft.Data.SqlClient;

namespace DataExtractor.Core.Contabilidad;

// ═════════════════════════════════════════════════════════════════════════════
// MISIÓN 014 §10/§13 — MotorContableSql: única superficie SQL del motor contable.
// UNA consulta agregada compartida por TODO (KPI, cuadres, jerarquía, drill-down):
//   GROUP BY (Cuenta, Año, Mes, cierre) — medido en la base real: ~15 324 filas
//   (24 309 con centro de costo), nunca los 87 142 registros originales.
// La agregación pesada la hace SQL Server; el motor aplica las reglas contables
// sobre los agregados. Solo lectura; parametrizada; cancelable.
// ═════════════════════════════════════════════════════════════════════════════

/// <summary>
/// Carga los datos contables agregados desde dbo.AsaldoCtacentro y produce
/// el modelo en memoria del motor. La vista ya contiene el agregado natural
/// (cuenta × subelemento × mes): agrupar de nuevo por cuenta/período es
/// exacto y barato (verificado en la MISIÓN 012).
/// </summary>
public sealed class MotorContableSql
{
    private readonly string _connectionString;
    private readonly int _timeout;

    public MotorContableSql(string connectionString, int commandTimeoutSeconds = 90)
    {
        _connectionString = connectionString;
        _timeout = commandTimeoutSeconds;
    }

    /// <summary>Carga el modelo contable: una fila por (cuenta, año, mes, cierre).
    /// Los filtros dimensionales (centro de costo, moneda) son parametrizados.</summary>
    public async Task<DatosContables> CargarAsync(FiltrosAnaliticos? filtros, CancellationToken ct)
    {
        var where = new List<string>();
        var pars = new Dictionary<string, object?>();
        if (filtros?.CentrosCosto is { Count: > 0 } cc)
        {
            // MISIÓN 015: la selección puede incluir «(sin centro de costo)» → [C Costo] IS NULL.
            var reales = FiltrosAnaliticos.CentrosReales(cc);
            for (int i = 0; i < reales.Count; i++) pars["@cc" + i] = reales[i];
            where.Add(FiltrosAnaliticos.PredicadoCentrosCosto(cc, i => "@cc" + i));
        }
        if (filtros?.Moneda is { Length: > 0 } m)
        {
            pars["@moneda"] = m;
            where.Add("[Moneda] = @moneda");
        }
        var whereSql = where.Count == 0 ? "" : "WHERE " + string.Join(" AND ", where);

        var sql = $@"
SELECT LTRIM(RTRIM([Cuenta])) AS Cuenta,
       TRY_CONVERT(int, [Año]) AS Ejercicio,
       CASE WHEN [Mes] = 'Cierre de Ejercicio' THEN 1 ELSE 0 END AS EsCierre,
       CASE WHEN [Mes] = 'Cierre de Ejercicio' THEN 12 ELSE [Mes.] END AS Mes,
       SUM(CAST([Importe] AS decimal(19,2))) AS Importe,
       COUNT(*) AS Registros,
       MAX([C Costo]) AS CentroCosto,
       MAX([Moneda]) AS Moneda
FROM dbo.AsaldoCtacentro
{whereSql}
GROUP BY LTRIM(RTRIM([Cuenta])), TRY_CONVERT(int, [Año]),
         CASE WHEN [Mes] = 'Cierre de Ejercicio' THEN 1 ELSE 0 END,
         CASE WHEN [Mes] = 'Cierre de Ejercicio' THEN 12 ELSE [Mes.] END;";

        var movimientos = new List<MovimientoContable>();
        int inicio = int.MaxValue;
        int ignorados = 0;
        await using var cn = new SqlConnection(_connectionString);
        await cn.OpenAsync(ct);
        await using var cmd = new SqlCommand(sql, cn) { CommandTimeout = _timeout };
        foreach (var kv in pars)
            cmd.Parameters.Add(kv.Key, kv.Value is string s ? System.Data.SqlDbType.VarChar : System.Data.SqlDbType.Int).Value = kv.Value ?? DBNull.Value;
        await using var rd = await cmd.ExecuteReaderAsync(ct);
        while (await rd.ReadAsync(ct))
        {
            if (rd.IsDBNull(1) || rd.IsDBNull(0)) { ignorados++; continue; } // año no numérico o cuenta NULL: se cuentan y se informan (nunca en silencio)
            var ej = rd.GetInt32(1);
            movimientos.Add(new MovimientoContable
            {
                Cuenta = rd.GetString(0),
                Ejercicio = ej,
                EsCierre = rd.GetInt32(2) == 1,
                Mes = rd.GetInt32(3),
                Importe = rd.GetDecimal(4),
                CentroCosto = rd.IsDBNull(6) ? null : rd.GetString(6),
                Moneda = rd.IsDBNull(7) ? null : rd.GetString(7),
            });
            if (ej < inicio) inicio = ej;
        }
        if (movimientos.Count == 0) inicio = 0;
        return new DatosContables { Movimientos = movimientos, InicioHistorico = inicio, RegistrosIgnorados = ignorados };
    }

    /// <summary>Anula los comodines de LIKE en un valor de prefijo (ESCape con barra invertida).</summary>
    internal static string EscaparLike(string? valor) =>
        (valor ?? "").Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_").Replace("[", "\\[");

    /// <summary>Detalle paginado de registros de un prefijo de cuenta para el drill-down
    /// (misión §16: trazabilidad hasta los registros de origen). Reutiliza ConsultaEjecutor.</summary>
    public Task<ConsultaResultado> DetalleAsync(string prefijoCuenta, int? ejercicio, int? mes, bool incluirCierres, int pagina, int porPagina, CancellationToken ct)
    {
        // MISIÓN 015: el modelo agrega sobre LTRIM(RTRIM(Cuenta)); el detalle usa la MISMA normalización
        // (antes no recortaba los espacios iniciales) y anula los comodines de LIKE en el prefijo
        // («%», «_», «[», «\») para que un prefijo nunca amplíe la selección.
        var pred = new List<string> { "LTRIM(RTRIM([Cuenta])) LIKE @cta + '%' ESCAPE '\\'" };
        var pars = new Dictionary<string, object?> { ["@cta"] = EscaparLike(prefijoCuenta) };
        if (ejercicio.HasValue) { pred.Add("TRY_CONVERT(int, [Año]) = @ej"); pars["@ej"] = ejercicio.Value; }
        if (mes.HasValue) { pred.Add("[Mes.] = @mes"); pars["@mes"] = mes.Value; }
        if (!incluirCierres) pred.Add("[Mes] <> 'Cierre de Ejercicio'");
        var where = "WHERE " + string.Join(" AND ", pred);
        const string select = @"
SELECT [Cuenta] AS [Cuenta], ISNULL([descripcion], '') AS [Descripcion],
       ISNULL([C Costo], '') AS [CentroCosto], ISNULL([Partida], '') AS [Partida], [Moneda],
       CAST([Importe] AS decimal(19,2)) AS [Importe], TRY_CONVERT(int, [Año]) AS [Ejercicio],
       CASE WHEN [Mes]='Cierre de Ejercicio' THEN 'Cierre' ELSE [Mes] END AS [Mes], [Mes.] AS [NumMes]
FROM dbo.AsaldoCtacentro
";
        const string orden = "ORDER BY [Cuenta], [Ejercicio], [NumMes], [Importe]";
        var sqlSelect = select + where + "\r\n" + orden + "\r\nOFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;";
        var sqlCount = "SELECT COUNT_BIG(*) FROM dbo.AsaldoCtacentro\r\n" + where + ";";
        return new ConsultaEjecutor(_connectionString, _timeout).EjecutarAsync(sqlSelect, sqlCount,
            new ConsultaFiltros { Parametros = pars, Pagina = pagina, PorPagina = porPagina }, ct);
    }
}
