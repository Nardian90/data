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

        var sql = SqlCarga(Origen, whereSql);
        await using var cn = new SqlConnection(_connectionString);
        await cn.OpenAsync(ct);
        int? inicioSinFiltros = null;
        if (where.Count > 0)
        {
            // MISIÓN 015.1 §3: los filtros dimensionales NO alteran el inicio histórico efectivo de la entidad.
            // El inicio se toma del origen SIN filtros (la misma fuente que usa el proveedor analítico), nunca del
            // subconjunto filtrado, que podría empezar más tarde y «inventaría» un inicio distinto.
            await using var cmdIni = new SqlCommand($"SELECT MIN(TRY_CONVERT(int, [Año])) FROM {Origen}", cn) { CommandTimeout = _timeout };
            var o = await cmdIni.ExecuteScalarAsync(ct);
            if (o is not null and not DBNull) inicioSinFiltros = Convert.ToInt32(o);
        }
        return await LeerModeloAsync(cn, sql, pars, _timeout, ct, inicioSinFiltros);
    }

    /// <summary>Inicio histórico del origen SIN filtros (mínimo ejercicio); 0 si la vista está vacía.</summary>
    public async Task<int> InicioSinFiltrosAsync(CancellationToken ct)
    {
        await using var cn = new SqlConnection(_connectionString);
        await cn.OpenAsync(ct);
        await using var cmd = new SqlCommand($"SELECT MIN(TRY_CONVERT(int, [Año])) FROM {Origen}", cn) { CommandTimeout = _timeout };
        var o = await cmd.ExecuteScalarAsync(ct);
        return o is null or DBNull ? 0 : Convert.ToInt32(o);
    }

    /// <summary>Vista de origen del modelo (constante: nunca texto del usuario).</summary>
    public const string Origen = "dbo.AsaldoCtacentro";

    /// <summary>Consulta agregada del modelo: una fila por (cuenta, año, mes, cierre) con el nº de registros originales
    /// de cada grupo. <paramref name="origen"/> es una constante interna; las pruebas pasan un origen sintético.</summary>
    internal static string SqlCarga(string origen, string whereSql) => $@"
SELECT LTRIM(RTRIM([Cuenta])) AS Cuenta,
       TRY_CONVERT(int, [Año]) AS Ejercicio,
       CASE WHEN [Mes] = 'Cierre de Ejercicio' THEN 1 ELSE 0 END AS EsCierre,
       CASE WHEN [Mes] = 'Cierre de Ejercicio' THEN 12 ELSE [Mes.] END AS Mes,
       SUM(CAST([Importe] AS decimal(19,2))) AS Importe,
       COUNT(*) AS Registros,
       MAX([C Costo]) AS CentroCosto,
       MAX([Moneda]) AS Moneda
FROM {origen}
{whereSql}
GROUP BY LTRIM(RTRIM([Cuenta])), TRY_CONVERT(int, [Año]),
         CASE WHEN [Mes] = 'Cierre de Ejercicio' THEN 1 ELSE 0 END,
         CASE WHEN [Mes] = 'Cierre de Ejercicio' THEN 12 ELSE [Mes.] END;";

    /// <summary>Lee el agregado y construye el modelo. Los grupos con año no numérico o cuenta nula se descartan
    /// contando los REGISTROS ORIGINALES de cada grupo (COUNT(*)), no el número de grupos (MISIÓN 015.1,
    /// observación de revisión P2: antes un grupo de 40 registros inválidos se informaba como 1).</summary>
    internal static async Task<DatosContables> LeerModeloAsync(SqlConnection cn, string sql, Dictionary<string, object?> pars, int timeout, CancellationToken ct, int? inicioSinFiltros = null)
    {
        var movimientos = new List<MovimientoContable>();
        int inicio = int.MaxValue;
        int ignorados = 0;
        await using var cmd = new SqlCommand(sql, cn) { CommandTimeout = timeout };
        foreach (var kv in pars)
            cmd.Parameters.Add(kv.Key, kv.Value is string s ? System.Data.SqlDbType.VarChar : System.Data.SqlDbType.Int).Value = kv.Value ?? DBNull.Value;
        await using var rd = await cmd.ExecuteReaderAsync(ct);
        while (await rd.ReadAsync(ct))
        {
            if (rd.IsDBNull(1) || rd.IsDBNull(0))
            {
                ignorados += rd.GetInt32(5); // COUNT(*) del grupo descartado: nunca en silencio, nunca por grupos
                continue;
            }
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
        if (movimientos.Count == 0 && inicioSinFiltros is null) inicio = 0;
        else if (inicioSinFiltros is { } i0) inicio = i0; // filtros dimensionales: el inicio es el de la entidad, incluso sin filas
        return new DatosContables { Movimientos = movimientos, InicioHistorico = inicio, RegistrosIgnorados = ignorados };
    }

    /// <summary>Anula los comodines de LIKE en un valor de prefijo (ESCape con barra invertida).</summary>
    internal static string EscaparLike(string? valor) =>
        (valor ?? "").Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_").Replace("[", "\\[");

    /// <summary>Detalle paginado de registros de un prefijo de cuenta para el drill-down
    /// (misión §16: trazabilidad hasta los registros de origen). Reutiliza ConsultaEjecutor.
    /// <para><b>MISIÓN 015.1 (observación de revisión P2):</b> con <paramref name="incluirCierres"/> a true y un
    /// ejercicio seleccionado, el detalle de una cuenta REAL devuelve EXACTAMENTE los registros de la regla 5.1 —
    /// cierres de ejercicios anteriores (desde <paramref name="inicioHistorico"/>, o el inicio de los datos si no se
    /// indica) y movimientos ordinarios del ejercicio hasta <paramref name="mes"/> (12 por defecto) — de modo que
    /// la suma de los registros reconcilia el saldo del motor. Antes se filtraba al ejercicio seleccionado y el
    /// cierre mostrado era el del propio ejercicio, que no forma parte del saldo.</para>
    /// <para>Solo aplica a cuentas REALES (<paramref name="cuentaReal"/>), cuyo saldo sigue la regla 5.1. En cuentas
    /// nominales y de memorándum el cierre NO forma parte del acumulado (reglas 5.2/5.3): allí «incluir cierres»
    /// muestra los cierres del ejercicio seleccionado como información, sin presentarlos como parte del saldo.</para></summary>
    public async Task<ConsultaResultado> DetalleAsync(string prefijoCuenta, int? ejercicio, int? mes, bool incluirCierres, int pagina, int porPagina, CancellationToken ct, int? inicioHistorico = null, bool cuentaReal = true)
    {
        // El modelo agrega sobre LTRIM(RTRIM(Cuenta)); el detalle usa la MISMA normalización y anula los comodines
        // de LIKE en el prefijo («%», «_», «[», «\») para que un prefijo nunca amplíe la selección (MISIÓN 015).
        var pred = new List<string> { "LTRIM(RTRIM([Cuenta])) LIKE @cta + '%' ESCAPE '\\'" };
        var pars = new Dictionary<string, object?> { ["@cta"] = EscaparLike(prefijoCuenta) };
        bool reconciliacion = incluirCierres && ejercicio.HasValue && cuentaReal;
        string? tipoRegistro;
        if (reconciliacion)
        {
            // REGLA 5.1: cierres [inicio, ej) ∪ ordinarios (ej, mes ≤ corte). El inicio efectivo lo aporta el
            // llamador (el del modelo); sin él se resuelve con una consulta propia (MIN sin filtros) y se pasa
            // como parámetro: una subconsulta escalar dentro del predicado OR obligaba a reevaluarla por fila
            // en SQL Server (más de un minuto de CPU sobre la base real; MISIÓN 015.1 §11).
            var inicio = inicioHistorico ?? await InicioSinFiltrosAsync(ct);
            pars["@inicio"] = inicio;
            pred.Add("((([Mes] = 'Cierre de Ejercicio') AND (TRY_CONVERT(int, [Año]) >= @inicio) AND (TRY_CONVERT(int, [Año]) < @ej))" +
                     " OR (([Mes] <> 'Cierre de Ejercicio') AND (TRY_CONVERT(int, [Año]) = @ej) AND ([Mes.] <= @mes)))");
            pars["@ej"] = ejercicio!.Value;
            pars["@mes"] = mes ?? 12;
            tipoRegistro = "CASE WHEN [Mes] = 'Cierre de Ejercicio' THEN N'Cierre de ejercicio anterior' ELSE N'Movimiento ordinario del ejercicio' END";
        }
        else
        {
            // Sin reconciliación (nominales, memorándum o sin cierres): TODOS los registros del ejercicio hasta el mes
            // de corte — no solo el mes seleccionado — (MISIÓN 015.1 §5.2: el detalle debe cubrir el período que
            // acumula el componente). Los cierres entran solo si se piden, marcados como «Cierre de ejercicio».
            if (ejercicio.HasValue) { pred.Add("TRY_CONVERT(int, [Año]) = @ej"); pars["@ej"] = ejercicio.Value; }
            if (mes.HasValue) { pred.Add("[Mes.] <= @mes"); pars["@mes"] = mes.Value; }
            if (!incluirCierres) pred.Add("[Mes] <> 'Cierre de Ejercicio'");
            tipoRegistro = "CASE WHEN [Mes] = 'Cierre de Ejercicio' THEN N'Cierre de ejercicio' ELSE N'Movimiento ordinario' END";
        }
        var where = "WHERE " + string.Join(" AND ", pred);
        const string select = @"
SELECT [Cuenta] AS [Cuenta], ISNULL([descripcion], '') AS [Descripcion],
       ISNULL([C Costo], '') AS [CentroCosto], ISNULL([Partida], '') AS [Partida], [Moneda],
       CAST([Importe] AS decimal(19,2)) AS [Importe], TRY_CONVERT(int, [Año]) AS [Ejercicio],
       CASE WHEN [Mes]='Cierre de Ejercicio' THEN 'Cierre' ELSE [Mes] END AS [Mes], [Mes.] AS [NumMes],
       CASE WHEN [Mes]='Cierre de Ejercicio' THEN 1 ELSE 0 END AS [EsCierre],
       {TIPO} AS [TipoRegistro]
FROM dbo.AsaldoCtacentro
";
        var orden = reconciliacion
            ? "ORDER BY [EsCierre] DESC, [Ejercicio], [NumMes], [Cuenta], [Importe]"
            : "ORDER BY [Cuenta], [Ejercicio], [NumMes], [Importe]";
        var sqlSelect = select.Replace("{TIPO}", tipoRegistro) + where + "\r\n" + orden + "\r\nOFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;";
        var sqlCount = "SELECT COUNT_BIG(*) FROM dbo.AsaldoCtacentro\r\n" + where + ";";
        return await new ConsultaEjecutor(_connectionString, _timeout).EjecutarAsync(sqlSelect, sqlCount,
            new ConsultaFiltros { Parametros = pars, Pagina = pagina, PorPagina = porPagina }, ct);
    }
}
