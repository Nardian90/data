using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using DataExtractor.Core.Data;
using Microsoft.Data.SqlClient;

namespace DataExtractor.Core.Analytics;

/// <summary>
/// MISIÓN 012 §24/§25 — proveedor de datos analíticos.
/// Todas las agregaciones se calculan EN SQL Server (nunca se descargan los
/// 87 142 registros para calcular un KPI); el detalle se pagina con el MISMO
/// <see cref="ConsultaEjecutor"/> de la aplicación (una única implementación
/// de acceso a datos, misión §22: resumen y detalle comparten el SQL real).
/// SQL parametrizado con tipos explícitos; sin AddWithValue; cancelable.
/// </summary>
public sealed class ProveedorAnaliticoSql
{
    /// <summary>Código de subelemento mostrado cuando el registro no lo trae.</summary>
    public const string SubelementoVacio = "(sin subelemento)";

    private readonly string _connectionString;
    private readonly int _timeout;
    private readonly ConsultaEjecutor _ejecutor;

    private const string Origen = "dbo.AsaldoCtacentro";
    private const string Medida = "SUM(CAST([Importe] AS decimal(19,2)))";
    private const string ColCuenta = "[Cuenta]";
    private const string ColSub = "[Cod Subelemento]";

    // SQL del detalle (compartido por versión paginada y de flujo — misión §22: sin duplicación)
    private const string DetalleSelect = @"
SELECT [Cuenta] AS [Cuenta], ISNULL([descripcion], '') AS [Descripcion],
       ISNULL([Cod Subelemento], '') AS [CodSubelemento], ISNULL([Desc Subelemento], '') AS [DescSubelemento],
       ISNULL([C Costo], '') AS [CentroCosto], ISNULL([Partida], '') AS [Partida], [Moneda],
       CAST([Importe] AS decimal(19,2)) AS [Importe], TRY_CONVERT(int, [Año]) AS [Ejercicio], [Mes.] AS [Mes]
FROM dbo.AsaldoCtacentro
";
    private const string DetalleOrden = "ORDER BY [Cuenta], [Ejercicio], [Mes], [CodSubelemento], [CentroCosto], [Importe]";

    public ProveedorAnaliticoSql(string connectionString, int commandTimeoutSeconds = 90)
    {
        _connectionString = connectionString;
        _timeout = commandTimeoutSeconds;
        _ejecutor = new ConsultaEjecutor(connectionString, commandTimeoutSeconds);
    }

    // ───────────────────────── Serie mensual (KPI 1/2 y gráficos) ─────────────────────────

    /// <summary>
    /// Serie mensual de una definición dentro del ejercicio. Devuelve solo los meses
    /// con filas reales: el llamador marca los ausentes (misión §26 — no se fabrican
    /// meses con cero). Predicados de definición elegidos por <paramref name="definicionId"/>
    /// (constantes internas, nunca texto del usuario).
    /// </summary>
    public async Task<ResultadoSerie> SerieMensualAsync(string definicionId, int ejercicio, CancellationToken ct, FiltrosAnaliticos? filtros = null)
    {
        var r = new ResultadoSerie { DefinicionId = definicionId, Ejercicio = ejercicio };
        try
        {
            await using var cn = new SqlConnection(_connectionString);
            await cn.OpenAsync(ct);

            // (1) máximo mes con datos del ejercicio para distinguir SinRegistros de NoDisponible
            int? mesMax = null;
            await using (var cmd = new SqlCommand(
                $"SELECT MAX([Mes.]) FROM {Origen} WHERE TRY_CONVERT(int, [Año]) = @ej AND {NoCierre}", cn) { CommandTimeout = _timeout })
            {
                cmd.Parameters.Add("@ej", System.Data.SqlDbType.Int).Value = ejercicio;
                var o = await cmd.ExecuteScalarAsync(ct);
                if (o != null && o != DBNull.Value) mesMax = Convert.ToInt32(o);
            }
            r.MesMaximoConDatos = mesMax;
            if (mesMax is null) return r; // ejercicio sin datos en la fuente

            // (2) agregado mensual de la definición
            var sql = $"""
                SELECT [Mes.] AS Mes, {Medida} AS Total, COUNT(*) AS Registros
                FROM {Origen}
                WHERE TRY_CONVERT(int, [Año]) = @ej AND {NoCierre} AND {Predicado(definicionId, includePrefixo: true)}{PredicadoFiltros(filtros)}
                GROUP BY [Mes.];
                """;
            await using var cmd2 = new SqlCommand(sql, cn) { CommandTimeout = _timeout };
            cmd2.Parameters.Add("@ej", System.Data.SqlDbType.Int).Value = ejercicio;
            AgregarParametroPrefijo(cmd2, definicionId);
            EnlazarFiltros(cmd2, filtros);

            var porMes = new Dictionary<int, (decimal Valor, int N)>();
            await using var rd = await cmd2.ExecuteReaderAsync(ct);
            while (await rd.ReadAsync(ct))
            {
                var mes = rd.GetInt32(0);
                var total = rd.GetDecimal(1);
                porMes[mes] = (total, rd.GetInt32(2));
            }

            for (var mes = 1; mes <= 12; mes++)
            {
                if (porMes.TryGetValue(mes, out var d))
                    r.Puntos.Add(new PuntoSerie { Mes = mes, Etiqueta = NombreMes(mes), Valor = d.Valor, Estado = d.Valor == 0m ? EstadoDato.Cero : EstadoDato.Valor, Registros = d.N });
                else
                    r.Puntos.Add(new PuntoSerie { Mes = mes, Etiqueta = NombreMes(mes), Valor = null,
                        Estado = mes <= mesMax.Value ? EstadoDato.SinRegistros : EstadoDato.NoDisponible, Registros = 0 });
            }
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { r.Error = ex.Message; }
        return r;
    }

    // ───────────────────────── Matriz de control 700–731 (KPI 3) ─────────────────────────

    public async Task<ResultadoMatriz> MatrizControlAsync(int ejercicio, CancellationToken ct, FiltrosAnaliticos? filtros = null)
    {
        var r = new ResultadoMatriz { DefinicionId = "control-700-731", Ejercicio = ejercicio };
        try
        {
            await using var cn = new SqlConnection(_connectionString);
            await cn.OpenAsync(ct);

            int? mesMax = null;
            await using (var cmd = new SqlCommand(
                $"SELECT MAX([Mes.]) FROM {Origen} WHERE TRY_CONVERT(int, [Año]) = @ej AND {NoCierre}", cn) { CommandTimeout = _timeout })
            {
                cmd.Parameters.Add("@ej", System.Data.SqlDbType.Int).Value = ejercicio;
                var o = await cmd.ExecuteScalarAsync(ct);
                if (o != null && o != DBNull.Value) mesMax = Convert.ToInt32(o);
            }
            if (mesMax is null) return r;

            var sql = $"""
                SELECT LEFT({ColCuenta}, 3) AS Cuenta, [Mes.] AS Mes, {Medida} AS Total, COUNT(*) AS Registros
                FROM {Origen}
                WHERE TRY_CONVERT(int, [Año]) = @ej AND {NoCierre} AND LEFT({ColCuenta}, 3) BETWEEN '700' AND '731'{PredicadoFiltros(filtros)}
                GROUP BY LEFT({ColCuenta}, 3), [Mes.]
                ORDER BY Cuenta, Mes;
                """;
            await using var cmd2 = new SqlCommand(sql, cn) { CommandTimeout = _timeout };
            cmd2.Parameters.Add("@ej", System.Data.SqlDbType.Int).Value = ejercicio;
            EnlazarFiltros(cmd2, filtros);

            var cuentas = new List<string>();
            var agr = new Dictionary<(string c, int m), (decimal v, int n)>();
            await using var rd = await cmd2.ExecuteReaderAsync(ct);
            while (await rd.ReadAsync(ct))
            {
                var cta = rd.GetString(0);
                var mes = rd.GetInt32(1);
                var total = rd.GetDecimal(2);
                agr[(cta, mes)] = (total, rd.GetInt32(3));
                if (!cuentas.Contains(cta)) cuentas.Add(cta);
            }

            var incidencias = 0;
            for (var mes = 1; mes <= 12; mes++) r.EtiquetasPeriodos.Add(NombreMes(mes));
            foreach (var cta in cuentas)
            {
                for (var mes = 1; mes <= 12; mes++)
                {
                    EstadoDato est;
                    decimal? val = null; int n = 0;
                    if (agr.TryGetValue((cta, mes), out var d))
                    {
                        val = d.v; n = d.n;
                        est = d.v == 0m ? EstadoDato.Cero : EstadoDato.Valor;
                        if (est == EstadoDato.Valor) incidencias++;
                    }
                    else
                    {
                        // sin filas: mes transcurrido → SinRegistros; mes posterior al último dato → NoDisponible
                        est = mes <= mesMax.Value ? EstadoDato.SinRegistros : EstadoDato.NoDisponible;
                    }
                    r.Celdas[cta + "|" + mes] = new CeldaControl { Valor = val, Estado = est, Registros = n };
                }
            }
            r.Cuentas = cuentas;
            r.Incidencias = incidencias;
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { r.Error = ex.Message; }
        return r;
    }

    // ───────────────────────── Saldo acumulado 731 (KPI 4) ─────────────────────────

    public async Task<ResultadoSaldoAcumulado> SaldoAcumulado731Async(int ejercicio, int periodo, CancellationToken ct, FiltrosAnaliticos? filtros = null)
    {
        var r = new ResultadoSaldoAcumulado { DefinicionId = "saldo-731", Ejercicio = ejercicio, Periodo = periodo };
        try
        {
            await using var cn = new SqlConnection(_connectionString);
            await cn.OpenAsync(ct);

            // REGLA 5.1 (MISIÓN 015.1): saldo real al corte = cierres de ejercicios anteriores (desde el inicio
            // histórico efectivo) + ordinarios del ejercicio consultado hasta el período. Los ordinarios de años
            // anteriores NO entran (la versión anterior los incluía: observación de revisión P2 del PR #10).
            var inicio = await InicioEfectivoAsync(cn, ct);
            await using (var cmd = new SqlCommand($"""
                SELECT {Medida} FROM {Origen}
                WHERE LEFT({ColCuenta}, 3) = '731'
                  AND {HastaCorteRegla51}{PredicadoFiltros(filtros)}
                """, cn) { CommandTimeout = _timeout })
            {
                cmd.Parameters.Add("@inicio", System.Data.SqlDbType.Int).Value = inicio;
                cmd.Parameters.Add("@ej", System.Data.SqlDbType.Int).Value = ejercicio;
                cmd.Parameters.Add("@mes", System.Data.SqlDbType.Int).Value = periodo;
                EnlazarFiltros(cmd, filtros);
                var o = await cmd.ExecuteScalarAsync(ct);
                r.AcumuladoDesdeInicio = o == DBNull.Value ? 0m : (decimal)o;
            }

            await using (var cmd = new SqlCommand($"""
                SELECT {Medida} FROM {Origen}
                WHERE LEFT({ColCuenta}, 3) = '731'
                  AND TRY_CONVERT(int, [Año]) = @ej AND [Mes.] = @mes AND {NoCierre}{PredicadoFiltros(filtros)}
                """, cn) { CommandTimeout = _timeout })
            {
                cmd.Parameters.Add("@ej", System.Data.SqlDbType.Int).Value = ejercicio;
                cmd.Parameters.Add("@mes", System.Data.SqlDbType.Int).Value = periodo;
                EnlazarFiltros(cmd, filtros);
                var o = await cmd.ExecuteScalarAsync(ct);
                r.MovimientoPeriodo = o == DBNull.Value ? null : (decimal)o;
            }

            await using (var cmd = new SqlCommand($"""
                SELECT {ColCuenta}, {Medida}, COUNT(*) FROM {Origen}
                WHERE LEFT({ColCuenta}, 3) = '731'
                  AND {HastaCorteRegla51}{PredicadoFiltros(filtros)}
                GROUP BY {ColCuenta} ORDER BY {ColCuenta};
                """, cn) { CommandTimeout = _timeout })
            {
                cmd.Parameters.Add("@inicio", System.Data.SqlDbType.Int).Value = inicio;
                cmd.Parameters.Add("@ej", System.Data.SqlDbType.Int).Value = ejercicio;
                cmd.Parameters.Add("@mes", System.Data.SqlDbType.Int).Value = periodo;
                EnlazarFiltros(cmd, filtros);
                await using var rd = await cmd.ExecuteReaderAsync(ct);
                while (await rd.ReadAsync(ct))
                    r.Subcuentas.Add(new FilaDesglose { Codigo = rd.GetString(0), Descripcion = "", Acumulado = rd.GetDecimal(1), Registros = rd.GetInt32(2) });
            }
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { r.Error = ex.Message; }
        return r;
    }

    // ───────────────────────── Desgloses ─────────────────────────

    /// <summary>Desglose por subcuenta de una agrupadora de 3 dígitos dentro del ejercicio.</summary>
    public async Task<List<FilaDesglose>> DesglosePorCuentaAsync(string prefijo, int ejercicio, int? periodo, CancellationToken ct, FiltrosAnaliticos? filtros = null)
    {
        var sql = $"""
            SELECT {ColCuenta}, MAX([Expr1]), {Medida}, COUNT(*) FROM {Origen}
            WHERE LEFT({ColCuenta}, 3) = @pref AND TRY_CONVERT(int, [Año]) = @ej
              AND {NoCierre} AND (@mes IS NULL OR [Mes.] = @mes){PredicadoFiltros(filtros)}
            GROUP BY {ColCuenta} ORDER BY {ColCuenta};
            """;
        return await DesgloseGenericoAsync(sql, cmd =>
        {
            cmd.Parameters.Add("@pref", System.Data.SqlDbType.VarChar, 3).Value = prefijo;
            cmd.Parameters.Add("@ej", System.Data.SqlDbType.Int).Value = ejercicio;
            cmd.Parameters.Add("@mes", System.Data.SqlDbType.Int).Value = (object?)periodo ?? DBNull.Value;
            EnlazarFiltros(cmd, filtros);
        }, ct);
    }

    /// <summary>Desglose por subelemento (prefijo 2+ dígitos, p. ej. '50' para salarios) dentro del ejercicio.</summary>
    public async Task<List<FilaDesglose>> DesglosePorSubelementoAsync(string prefijo, int ejercicio, int? periodo, CancellationToken ct, FiltrosAnaliticos? filtros = null)
    {
        var sql = $"""
            SELECT {ColSub}, MAX([Desc Subelemento]), {Medida}, COUNT(*) FROM {Origen}
            WHERE {ColSub} LIKE @pref + '%' AND TRY_CONVERT(int, [Año]) = @ej
              AND {NoCierre} AND (@mes IS NULL OR [Mes.] = @mes){PredicadoFiltros(filtros)}
            GROUP BY {ColSub} ORDER BY {ColSub};
            """;
        return await DesgloseGenericoAsync(sql, cmd =>
        {
            cmd.Parameters.Add("@pref", System.Data.SqlDbType.VarChar, 10).Value = prefijo;
            cmd.Parameters.Add("@ej", System.Data.SqlDbType.Int).Value = ejercicio;
            cmd.Parameters.Add("@mes", System.Data.SqlDbType.Int).Value = (object?)periodo ?? DBNull.Value;
            EnlazarFiltros(cmd, filtros);
        }, ct);
    }

    /// <summary>Desglose de las cuentas nominales 800–900 por agrupadora (KPI adicional).</summary>
    public async Task<List<FilaDesglose>> DesgloseNominalesAsync(int ejercicio, int? periodo, CancellationToken ct, FiltrosAnaliticos? filtros = null)
    {
        var sql = $"""
            SELECT LEFT({ColCuenta}, 3), MAX([Expr1]), {Medida}, COUNT(*) FROM {Origen}
            WHERE LEFT({ColCuenta}, 3) BETWEEN '800' AND '900' AND TRY_CONVERT(int, [Año]) = @ej
              AND {NoCierre} AND (@mes IS NULL OR [Mes.] = @mes){PredicadoFiltros(filtros)}
            GROUP BY LEFT({ColCuenta}, 3) ORDER BY LEFT({ColCuenta}, 3);
            """;
        return await DesgloseGenericoAsync(sql, cmd =>
        {
            cmd.Parameters.Add("@ej", System.Data.SqlDbType.Int).Value = ejercicio;
            cmd.Parameters.Add("@mes", System.Data.SqlDbType.Int).Value = (object?)periodo ?? DBNull.Value;
            EnlazarFiltros(cmd, filtros);
        }, ct);
    }

    private async Task<List<FilaDesglose>> DesgloseGenericoAsync(string sql, Action<SqlCommand> bind, CancellationToken ct)
    {
        var filas = new List<FilaDesglose>();
        await using var cn = new SqlConnection(_connectionString);
        await cn.OpenAsync(ct);
        await using var cmd = new SqlCommand(sql, cn) { CommandTimeout = _timeout };
        bind(cmd);
        await using var rd = await cmd.ExecuteReaderAsync(ct);
        while (await rd.ReadAsync(ct))
        {
            var cod = rd.IsDBNull(0) ? SubelementoVacio : rd.GetString(0).Trim();
            var desc = rd.IsDBNull(1) ? "" : rd.GetString(1);
            filas.Add(new FilaDesglose { Codigo = cod, Descripcion = desc, Acumulado = rd.GetDecimal(2), Registros = rd.GetInt32(3) });
        }
        return filas;
    }

    // ───────────────────────── Detalle (drill-down paginado) ─────────────────────────

    /// <summary>
    /// Detalle paginado de registros de AsaldoCtacentro según el contexto del widget.
    /// Reutiliza <see cref="ConsultaEjecutor"/> (misma superficie que las 8 consultas):
    /// filtros idénticos para SELECT y COUNT, paginación y exportación coherentes.
    /// </summary>
    public async Task<ConsultaResultado> DetalleAsync(string? prefijoCuenta, string? prefijoSubelemento, int? ejercicio, int? periodo, int pagina, int porPagina, CancellationToken ct, int? corteEjercicio = null, int? cortePeriodo = null, FiltrosAnaliticos? filtros = null)
    {
        var pred = new List<string>();
        var pars = new Dictionary<string, object?>();
        if (prefijoCuenta is { Length: > 0 })
        {
            pred.Add($"{ColCuenta} LIKE @cta + '%'");
            pars["@cta"] = prefijoCuenta;
        }
        if (prefijoSubelemento is { Length: > 0 })
        {
            pred.Add($"{ColSub} LIKE @sub + '%'");
            pars["@sub"] = prefijoSubelemento;
        }
        if (ejercicio is int ej)
        {
            pred.Add("TRY_CONVERT(int, [Año]) = @ej");
            pars["@ej"] = ej;
        }
        if (periodo is int mes)
        {
            pred.Add($"[Mes.] = @mes AND {NoCierre}");
            pars["@mes"] = mes;
        }
        if (corteEjercicio is int cj && cortePeriodo is int cm)
        {
            // Detalle del saldo acumulado (cuenta 731): exactamente los registros que forman el saldo al corte
            // según la REGLA 5.1 (cierres de ejercicios anteriores + ordinarios del ejercicio hasta el período).
            pred.Add(HastaCorteRegla51);
            pars["@inicio"] = await InicioEfectivoAsync(ct);
            pars["@ej"] = cj;
            pars["@mes"] = cm;
        }
        AgregarFiltrosDetalle(pred, pars, filtros);
        var where = pred.Count == 0 ? "" : "WHERE " + string.Join(" AND ", pred);
        var sqlSelect = DetalleSelect + where + "\r\n" + DetalleOrden + "\r\nOFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;";
        var sqlCount = $"SELECT COUNT_BIG(*) FROM {Origen}\r\n{where};";
        return await _ejecutor.EjecutarAsync(sqlSelect, sqlCount, new ConsultaFiltros
        {
            Parametros = pars,
            Pagina = pagina,
            PorPagina = porPagina,
        }, ct);
    }

    /// <summary>Versión en flujo del detalle (exportación): mismos filtros y mismo SQL que DetalleAsync.</summary>
    public async Task<long> DetalleEnFlujoAsync(string? prefijoCuenta, string? prefijoSubelemento, int? ejercicio, int? periodo,
        Action<Dictionary<string, object?>> alRecibirFila, CancellationToken ct, int? corteEjercicio = null, int? cortePeriodo = null, FiltrosAnaliticos? filtros = null)
    {
        var pred = new List<string>();
        var pars = new Dictionary<string, object?>();
        if (prefijoCuenta is { Length: > 0 }) { pred.Add($"{ColCuenta} LIKE @cta + '%'"); pars["@cta"] = prefijoCuenta; }
        if (prefijoSubelemento is { Length: > 0 }) { pred.Add($"{ColSub} LIKE @sub + '%'"); pars["@sub"] = prefijoSubelemento; }
        if (ejercicio is int ej) { pred.Add("TRY_CONVERT(int, [Año]) = @ej"); pars["@ej"] = ej; }
        if (periodo is int mes) { pred.Add($"[Mes.] = @mes AND {NoCierre}"); pars["@mes"] = mes; }
        if (corteEjercicio is int cj && cortePeriodo is int cm)
        {
            pred.Add(HastaCorteRegla51);
            pars["@inicio"] = await InicioEfectivoAsync(ct);
            pars["@ej"] = cj;
            pars["@mes"] = cm;
        }
        AgregarFiltrosDetalle(pred, pars, filtros);
        var where = pred.Count == 0 ? "" : "WHERE " + string.Join(" AND ", pred);
        return await _ejecutor.LeerEnFlujoAsync(DetalleSelect + where + "\r\n" + DetalleOrden, new ConsultaFiltros { Parametros = pars }, alRecibirFila, null, ct);
    }

    // ───────────────────────── Catálogos (misión §10, poblados desde SQL Server) ─────────────────────────

    public async Task<List<int>> CatalogoEjerciciosAsync(CancellationToken ct)
    {
        var lista = new List<int>();
        await using var cn = new SqlConnection(_connectionString);
        await cn.OpenAsync(ct);
        await using var cmd = new SqlCommand($"SELECT DISTINCT TRY_CONVERT(int, [Año]) AS Ej FROM {Origen} WHERE TRY_CONVERT(int, [Año]) IS NOT NULL ORDER BY Ej DESC", cn) { CommandTimeout = _timeout };
        await using var rd = await cmd.ExecuteReaderAsync(ct);
        while (await rd.ReadAsync(ct)) lista.Add(rd.GetInt32(0));
        return lista;
    }

    public async Task<List<string>> CatalogoCuentasAsync(string prefijo, int limite, CancellationToken ct)
    {
        var lista = new List<string>();
        await using var cn = new SqlConnection(_connectionString);
        await cn.OpenAsync(ct);
        await using var cmd = new SqlCommand("SELECT TOP (@lim) clave FROM dbo.con_cuenta WHERE clave LIKE @pref + '%' ORDER BY clave", cn) { CommandTimeout = _timeout };
        cmd.Parameters.Add("@lim", System.Data.SqlDbType.Int).Value = limite;
        cmd.Parameters.Add("@pref", System.Data.SqlDbType.VarChar, 12).Value = prefijo ?? "";
        await using var rd = await cmd.ExecuteReaderAsync(ct);
        while (await rd.ReadAsync(ct)) lista.Add(rd.GetString(0));
        return lista;
    }

    public async Task<List<(string Codigo, string Descripcion)>> CatalogoSubelementosAsync(string prefijo, int limite, CancellationToken ct)
    {
        var lista = new List<(string, string)>();
        await using var cn = new SqlConnection(_connectionString);
        await cn.OpenAsync(ct);
        await using var cmd = new SqlCommand($"""
            SELECT TOP (@lim) {ColSub}, MAX([Desc Subelemento]) FROM {Origen}
            WHERE {ColSub} LIKE @pref + '%'
            GROUP BY {ColSub} ORDER BY {ColSub};
            """, cn) { CommandTimeout = _timeout };
        cmd.Parameters.Add("@lim", System.Data.SqlDbType.Int).Value = limite;
        cmd.Parameters.Add("@pref", System.Data.SqlDbType.VarChar, 10).Value = prefijo ?? "";
        await using var rd = await cmd.ExecuteReaderAsync(ct);
        while (await rd.ReadAsync(ct))
            lista.Add((rd.IsDBNull(0) ? "" : rd.GetString(0), rd.IsDBNull(1) ? "" : rd.GetString(1)));
        return lista;
    }

    // ───────────────── Búsqueda incremental (MISIÓN 013 P1 §4.3) ─────────────────
    // SQL parametrizado (LIKE @q + '%'), LIMITado, cancelable y sin duplicados (DISTINCT/GROUP BY).
    // La UI aplica debounce y cancela solicitudes obsoletas; aquí se garantiza el contrato SQL.

    /// <summary>Resultado de una búsqueda incremental: página de valores + total real coincidente (para distinguir truncado).</summary>
    public sealed class PaginaBusqueda<T>
    {
        public List<T> Valores { get; init; } = new();
        /// <summary>total de coincidencias en la fuente (no solo la página devuelta).</summary>
        public int TotalCoincidencias { get; init; }
    }

    /// <summary>Búsqueda incremental de cuentas del catálogo oficial con_cuenta por prefijo (cardinalidad 2080).</summary>
    public async Task<PaginaBusqueda<string>> BuscarCuentasAsync(string texto, int limite, CancellationToken ct)
    {
        await using var cn = new SqlConnection(_connectionString);
        await cn.OpenAsync(ct);
        var lista = new List<string>();
        int total = 0;
        await using (var cmd = new SqlCommand("SELECT COUNT_BIG(*) FROM dbo.con_cuenta WHERE clave LIKE @q + '%'", cn) { CommandTimeout = _timeout })
        {
            cmd.Parameters.Add("@q", System.Data.SqlDbType.VarChar, 30).Value = texto ?? "";
            total = Convert.ToInt32(await cmd.ExecuteScalarAsync(ct));
        }
        await using (var cmd = new SqlCommand("SELECT clave FROM dbo.con_cuenta WHERE clave LIKE @q + '%' ORDER BY clave OFFSET 0 ROWS FETCH NEXT @lim ROWS ONLY", cn) { CommandTimeout = _timeout })
        {
            cmd.Parameters.Add("@q", System.Data.SqlDbType.VarChar, 30).Value = texto ?? "";
            cmd.Parameters.Add("@lim", System.Data.SqlDbType.Int).Value = limite;
            await using var rd = await cmd.ExecuteReaderAsync(ct);
            while (await rd.ReadAsync(ct)) lista.Add(rd.GetString(0));
        }
        return new PaginaBusqueda<string> { Valores = lista, TotalCoincidencias = total };
    }

    /// <summary>Búsqueda incremental de centros de costo por código O descripción (baja cardinalidad real: 59).</summary>
    public async Task<PaginaBusqueda<(string Codigo, string Descripcion)>> BuscarCentrosCostoAsync(string texto, int limite, CancellationToken ct)
    {
        await using var cn = new SqlConnection(_connectionString);
        await cn.OpenAsync(ct);
        var lista = new List<(string, string)>();
        int total = 0;
        const string filtro = "WHERE [C Costo] LIKE @q + '%' OR [Desc C Costo] LIKE '%' + @q + '%'";
        // MISIÓN 015: las filas SIN centro de costo (NULL) también son seleccionables; antes quedaban fuera
        // del catálogo y de cualquier filtro «IN (...)», omitiendo en silencio parte de los movimientos.
        const string descSinCentro = "Registros sin centro de costo asignado";
        var q = (texto ?? "").Trim();
        bool incluirSinCentro;
        await using (var cmd = new SqlCommand($"SELECT COUNT(*) FROM {Origen} WHERE [C Costo] IS NULL", cn) { CommandTimeout = _timeout })
            incluirSinCentro = Convert.ToInt64(await cmd.ExecuteScalarAsync(ct)) > 0
                && (q.Length == 0 || FiltrosAnaliticos.SinCentroCosto.Contains(q, StringComparison.OrdinalIgnoreCase) || descSinCentro.Contains(q, StringComparison.OrdinalIgnoreCase));
        await using (var cmd = new SqlCommand($"SELECT COUNT(DISTINCT [C Costo]) FROM {Origen} {filtro}", cn) { CommandTimeout = _timeout })
        {
            cmd.Parameters.Add("@q", System.Data.SqlDbType.VarChar, 30).Value = texto ?? "";
            // el marcador cuenta como una coincidencia más (MISIÓN 015: antes se sumaba y se sobrescribía)
            total = Convert.ToInt32(await cmd.ExecuteScalarAsync(ct)) + (incluirSinCentro ? 1 : 0);
        }
        if (incluirSinCentro) lista.Add((FiltrosAnaliticos.SinCentroCosto, descSinCentro));
        await using (var cmd = new SqlCommand($"""
            SELECT TOP (@lim) [C Costo], MAX([Desc C Costo]) FROM {Origen} {filtro} AND [C Costo] IS NOT NULL
            GROUP BY [C Costo] ORDER BY [C Costo];
            """, cn) { CommandTimeout = _timeout })
        {
            cmd.Parameters.Add("@q", System.Data.SqlDbType.VarChar, 30).Value = texto ?? "";
            cmd.Parameters.Add("@lim", System.Data.SqlDbType.Int).Value = limite;
            await using var rd = await cmd.ExecuteReaderAsync(ct);
            while (await rd.ReadAsync(ct))
                lista.Add((rd.GetString(0), rd.IsDBNull(1) ? "" : rd.GetString(1)));
        }
        return new PaginaBusqueda<(string, string)> { Valores = lista, TotalCoincidencias = total };
    }

    /// <summary>Búsqueda incremental de subelementos por prefijo de código.</summary>
    public async Task<PaginaBusqueda<(string Codigo, string Descripcion)>> BuscarSubelementosAsync(string texto, int limite, CancellationToken ct)
    {
        await using var cn = new SqlConnection(_connectionString);
        await cn.OpenAsync(ct);
        var lista = new List<(string, string)>();
        int total = 0;
        await using (var cmd = new SqlCommand($"SELECT COUNT(DISTINCT {ColSub}) FROM {Origen} WHERE {ColSub} LIKE @q + '%'", cn) { CommandTimeout = _timeout })
        {
            cmd.Parameters.Add("@q", System.Data.SqlDbType.VarChar, 30).Value = texto ?? "";
            total = Convert.ToInt32(await cmd.ExecuteScalarAsync(ct));
        }
        await using (var cmd = new SqlCommand($"""
            SELECT TOP (@lim) {ColSub}, MAX([Desc Subelemento]) FROM {Origen}
            WHERE {ColSub} LIKE @q + '%'
            GROUP BY {ColSub} ORDER BY {ColSub};
            """, cn) { CommandTimeout = _timeout })
        {
            cmd.Parameters.Add("@q", System.Data.SqlDbType.VarChar, 30).Value = texto ?? "";
            cmd.Parameters.Add("@lim", System.Data.SqlDbType.Int).Value = limite;
            await using var rd = await cmd.ExecuteReaderAsync(ct);
            while (await rd.ReadAsync(ct))
                lista.Add((rd.GetString(0), rd.IsDBNull(1) ? "" : rd.GetString(1)));
        }
        return new PaginaBusqueda<(string, string)> { Valores = lista, TotalCoincidencias = total };
    }

    /// <summary>Catálogo genérico de valores distintos de una columna baja-cardinalidad para los filtros de las 8 consultas.</summary>
    public async Task<List<string>> CatalogoDistintoAsync(string vista, string columna, int limite, CancellationToken ct)
    {
        // El par (vista, columna) lo fija el CÓDIGO (whitelist), nunca el usuario.
        var permitidas = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "dbo.AsaldoCtacentro|Moneda", "dbo.Afzas80000|MONEDA", "dbo.Afzas80000|Estado Dcto",
            "dbo.Aventas|ALMAC", "dbo.AactaConcProducc|CodAlm", "dbo.AInvGastoCCosto|Almacen",
            "dbo.AInvGastoCCosto|Cod CC", "dbo.ADisponta|NombAlm", "dbo.Acompras|NombAlmacen",
            "dbo.AnonTodoADconCuenta|Nomina", "dbo.AnonTodoADconCuenta|Cuenta",
        };
        if (!permitidas.Contains(vista + "|" + columna)) throw new ArgumentException("Catálogo no autorizado.");
        var lista = new List<string>();
        await using var cn = new SqlConnection(_connectionString);
        await cn.OpenAsync(ct);
        await using var cmd = new SqlCommand($"SELECT DISTINCT [{columna}] FROM {vista} WHERE [{columna}] IS NOT NULL ORDER BY 1", cn) { CommandTimeout = _timeout };
        await using var rd = await cmd.ExecuteReaderAsync(ct);
        while (await rd.ReadAsync(ct) && lista.Count < limite) lista.Add(rd.GetString(0));
        return lista;
    }

    // ───────────────── Filtros dimensionales (MISIÓN 013 P1) ─────────────────
    // Los valores de centros de costo y moneda provienen de catálogos consultados a
    // la propia base: se enlanzan como PARÁMETROS @ccN/@moneda (nunca concatenados).

    /// <summary>«Cierre de Ejercicio» lleva [Mes.] = 12 en la fuente: NO es un movimiento de diciembre.
    /// MISIÓN 015 (hallazgo P1): las consultas por mes no lo excluían, de modo que el cierre anual se sumaba a
    /// diciembre (p. ej. ventas-900 de 2022 mostraba diciembre = +160 211 024,85 en lugar de −15 720 073,22).</summary>
    private const string NoCierre = "[Mes] <> 'Cierre de Ejercicio'";

    /// <summary>Cláusula «hasta el corte» de la REGLA 5.1 confirmada (MISIÓN 015.1, observación de revisión P2):
    ///   ([Cierre de Ejercicio] de ejercicios ANTERIORES, desde el inicio histórico efectivo @inicio hasta antes de @ej)
    ///   OR (ordinarios SOLO del ejercicio consultado @ej, hasta el mes de corte @mes).
    /// La versión anterior dejaba entrar los movimientos ORDINARIOS de ejercicios anteriores (cualquier año ≤ corte),
    /// que la regla no contempla: el saldo se reconstruye con los cierres anteriores, no releyendo los años pasados.
    /// Requiere los parámetros @inicio, @ej y @mes.</summary>
    private const string HastaCorteRegla51 =
        "((([Mes] = 'Cierre de Ejercicio') AND (TRY_CONVERT(int, [Año]) >= @inicio) AND (TRY_CONVERT(int, [Año]) < @ej))" +
        " OR ((" + NoCierre + ") AND (TRY_CONVERT(int, [Año]) = @ej) AND ([Mes.] <= @mes)))";

    /// <summary>Inicio histórico CONFIGURADO de la entidad (MISIÓN 015.1). Null: el que detecten los datos.</summary>
    public int? InicioHistoricoConfigurado { get; set; }
    private int? _inicioDetectado;

    /// <summary>Inicio histórico efectivo para la regla 5.1: el configurado y, si no existe, el primer ejercicio
    /// de los DATOS (detectado UNA vez por instancia, SIN filtros dimensionales: un filtro de centro o moneda no
    /// puede alterar el inicio histórico de la entidad). Sin años fijos. Reutiliza una conexión ya abierta.</summary>
    private async Task<int> InicioEfectivoAsync(SqlConnection cn, CancellationToken ct)
    {
        if (InicioHistoricoConfigurado is { } configurado) return configurado;
        if (_inicioDetectado is { } detectado) return detectado;
        await using var cmd = new SqlCommand($"SELECT MIN(TRY_CONVERT(int, [Año])) FROM {Origen}", cn) { CommandTimeout = _timeout };
        var o = await cmd.ExecuteScalarAsync(ct);
        _inicioDetectado = o is null or DBNull ? 0 : Convert.ToInt32(o);
        return _inicioDetectado.Value;
    }

    /// <summary>Lo mismo para llamadores sin conexión abierta: solo abre una si hace falta detectar el inicio.</summary>
    private async Task<int> InicioEfectivoAsync(CancellationToken ct)
    {
        if (InicioHistoricoConfigurado is { } configurado) return configurado;
        if (_inicioDetectado is { } detectado) return detectado;
        await using var cn = new SqlConnection(_connectionString);
        await cn.OpenAsync(ct);
        return await InicioEfectivoAsync(cn, ct);
    }

    /// <summary>Predicado SQL adicional por filtros dimensionales (vacío si no hay).</summary>
    private static string PredicadoFiltros(FiltrosAnaliticos? f)
    {
        var pred = new List<string>();
        if (f?.CentrosCosto is { Count: > 0 } cc)
            pred.Add(FiltrosAnaliticos.PredicadoCentrosCosto(cc, i => "@cc" + i));
        if (f?.Moneda is { Length: > 0 } m)
            pred.Add("[Moneda] = @moneda");
        return pred.Count == 0 ? "" : " AND " + string.Join(" AND ", pred);
    }

    private static void EnlazarFiltros(SqlCommand cmd, FiltrosAnaliticos? f)
    {
        if (f?.CentrosCosto is { Count: > 0 } cc)
        {
            var reales = FiltrosAnaliticos.CentrosReales(cc);
            for (int i = 0; i < reales.Count; i++)
                cmd.Parameters.Add("@cc" + i, System.Data.SqlDbType.VarChar, 20).Value = reales[i];
        }
        if (f?.Moneda is { Length: > 0 } m)
            cmd.Parameters.Add("@moneda", System.Data.SqlDbType.NVarChar, 6).Value = m;
    }

    /// <summary>Añade los filtros dimensionales al detalle (parámetros @ccN/@moneda, mismos en SELECT y COUNT).</summary>
    private static void AgregarFiltrosDetalle(List<string> pred, Dictionary<string, object?> pars, FiltrosAnaliticos? f)
    {
        if (f?.CentrosCosto is { Count: > 0 } cc)
        {
            var reales = FiltrosAnaliticos.CentrosReales(cc);
            for (int i = 0; i < reales.Count; i++) pars["@cc" + i] = reales[i];
            pred.Add(FiltrosAnaliticos.PredicadoCentrosCosto(cc, i => "@cc" + i));
        }
        if (f?.Moneda is { Length: > 0 } m)
        {
            pars["@moneda"] = m;
            pred.Add("[Moneda] = @moneda");
        }
    }

    // ───────────────────────── Helpers ─────────────────────────

    private static string Predicado(string definicionId, bool includePrefixo) => definicionId switch
    {
        "ventas-900" => $"LEFT({ColCuenta}, 3) = '900'",
        "nominales-800-900" => $"LEFT({ColCuenta}, 3) BETWEEN '800' AND '900'",
        "salarios-50" => includePrefixo ? $"{ColSub} LIKE '50%'" : "1 = 1",
        _ => throw new ArgumentException("Definición sin serie mensual: " + definicionId),
    };

    private static void AgregarParametroPrefijo(SqlCommand cmd, string definicionId)
    {
        // Reservado para definiciones cuyo prefijo sea parametrizable; hoy son constantes de regla aprobada.
    }

    public static string NombreMes(int mes) => mes switch
    {
        1 => "Enero", 2 => "Febrero", 3 => "Marzo", 4 => "Abril", 5 => "Mayo", 6 => "Junio",
        7 => "Julio", 8 => "Agosto", 9 => "Septiembre", 10 => "Octubre", 11 => "Noviembre", 12 => "Diciembre",
        _ => "?" + mes,
    };
}
