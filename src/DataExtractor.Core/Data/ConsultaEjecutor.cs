using System.Collections.Generic;
using System.Data;
using System.Threading;
using Microsoft.Data.SqlClient;

namespace DataExtractor.Core.Data;

/// <summary>Resultado paginado de una consulta ejecutada.</summary>
public sealed class ConsultaResultado
{
    /// <summary>Filas de la página actual (cada fila es un diccionario columna→valor).</summary>
    public List<Dictionary<string, object?>> Filas { get; set; } = new();

    /// <summary>Nombres de columnas en orden.</summary>
    public List<string> Columnas { get; set; } = new();

    /// <summary>Total de filas filtradas (exacto o estimado).</summary>
    public long TotalFilas { get; set; }

    /// <summary>Número de página actual (1-based).</summary>
    public int Pagina { get; set; }

    /// <summary>Tamaño de página.</summary>
    public int PorPagina { get; set; }

    /// <summary>Total de páginas calculado.</summary>
    public int TotalPaginas => PorPagina > 0 ? (int)System.Math.Ceiling(TotalFilas / (double)PorPagina) : 1;

    /// <summary>Tiempo de ejecución de la consulta.</summary>
    public System.TimeSpan Duracion { get; set; }

    /// <summary>Mensaje de error si la consulta falló.</summary>
    public string? Error { get; set; }

    /// <summary>Si la consulta se ejecutó correctamente.</summary>
    public bool Exito => Error is null;
}

/// <summary>
/// Parámetros de filtro para una consulta genérica.
/// Las claves deben coincidir con los nombres de parámetros del SQL (@Nombre).
/// </summary>
public sealed class ConsultaFiltros
{
    public Dictionary<string, object?> Parametros { get; set; } = new();
    public int Pagina { get; set; } = 1;
    public int PorPagina { get; set; } = 200;
    public string? Orden { get; set; }
    public bool OrdenDesc { get; set; }
}

/// <summary>
/// Superficie de acceso a datos para consultas SQL genéricas integradas en DataExtractor.
/// Solo SELECT parametrizado, cancelable y paginado.
/// </summary>
public interface IConsultaEjecutor : IDisposable
{
    /// <summary>Ejecuta una consulta paginada y devuelve el resultado.</summary>
    Task<ConsultaResultado> EjecutarAsync(string sqlSelect, string sqlCount, ConsultaFiltros filtros, CancellationToken ct);

    /// <summary>Lee todas las filas filtradas en flujo (streaming) para exportación.</summary>
    Task<long> LeerEnFlujoAsync(string sqlSelect, ConsultaFiltros filtros, System.Action<Dictionary<string, object?>> onRow, System.Action<long>? onProgress, CancellationToken ct);
}

/// <summary>
/// Implementación SQL Server de IConsultaEjecutor.
/// Abre y cierra conexiones por operación; no mantiene estado.
/// </summary>
public sealed class ConsultaEjecutor : IConsultaEjecutor
{
    private readonly string _connectionString;
    private readonly int _timeout;

    public ConsultaEjecutor(string connectionString, int commandTimeoutSeconds = 90)
    {
        _connectionString = connectionString;
        _timeout = commandTimeoutSeconds;
    }

    public void Dispose() { }

    public async Task<ConsultaResultado> EjecutarAsync(string sqlSelect, string sqlCount, ConsultaFiltros filtros, CancellationToken ct)
    {
        var resultado = new ConsultaResultado
        {
            Pagina = Math.Max(1, filtros.Pagina),
            PorPagina = System.Math.Clamp(filtros.PorPagina, 1, 5000),
        };
        var sw = System.Diagnostics.Stopwatch.StartNew();

        try
        {
            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync(ct);

            // Parámetros de paginación pasados por diccionario (evita sustitución de texto frágil)
            filtros.Parametros["@Skip"] = (resultado.Pagina - 1) * resultado.PorPagina;
            filtros.Parametros["@Take"] = resultado.PorPagina;

            // COUNT total
            await using var cmdCount = new SqlCommand(sqlCount, conn) { CommandTimeout = _timeout };
            AgregarParametros(cmdCount, filtros);
            var totalObj = await cmdCount.ExecuteScalarAsync(ct);
            resultado.TotalFilas = totalObj is long l ? l : Convert.ToInt64(totalObj);

            // SELECT paginado (el SQL ya lleva OFFSET @Skip ... FETCH NEXT @Take)
            await using var cmd = new SqlCommand(sqlSelect, conn) { CommandTimeout = _timeout };
            AgregarParametros(cmd, filtros);

            await using var rd = await cmd.ExecuteReaderAsync(ct);
            var columnas = new List<string>();
            for (int i = 0; i < rd.FieldCount; i++)
                columnas.Add(rd.GetName(i));
            resultado.Columnas = columnas;

            while (await rd.ReadAsync(ct))
            {
                var fila = new Dictionary<string, object?>(columnas.Count, System.StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < columnas.Count; i++)
                {
                    var val = rd.IsDBNull(i) ? null : rd.GetValue(i);
                    fila[columnas[i]] = val;
                }
                resultado.Filas.Add(fila);
            }

            sw.Stop();
            resultado.Duracion = sw.Elapsed;
        }
        catch (System.OperationCanceledException)
        {
            resultado.Error = "Consulta cancelada por el usuario.";
            throw;
        }
        catch (System.Exception ex)
        {
            sw.Stop();
            resultado.Duracion = sw.Elapsed;
            resultado.Error = ex.Message;
        }

        return resultado;
    }

    public async Task<long> LeerEnFlujoAsync(string sqlSelect, ConsultaFiltros filtros, System.Action<Dictionary<string, object?>> onRow, System.Action<long>? onProgress, CancellationToken ct)
    {
        var sqlCompleto = sqlSelect; // sin paginación: todas las filas (sin @Skip/@Take)
        long n = 0;

        // D-011-2 (MISIÓN 011): el SQL de las definiciones lleva «OFFSET @Skip ROWS
        // FETCH NEXT @Take ROWS ONLY». Para leer TODAS las filas hay que declarar
        // ambos parámetros (si no, SQL Server falla con el error 137 «Must declare
        // the scalar variable "@Skip"»); se fijan 0/int.MaxValue = sin límite.
        filtros.Parametros["@Skip"] = 0;
        filtros.Parametros["@Take"] = int.MaxValue;

        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync(ct);
        await using var cmd = new SqlCommand(sqlCompleto, conn) { CommandTimeout = 0 };
        AgregarParametros(cmd, filtros);

        await using var rd = await cmd.ExecuteReaderAsync(ct);
        while (await rd.ReadAsync(ct))
        {
            var columnas = new List<string>();
            for (int i = 0; i < rd.FieldCount; i++)
                columnas.Add(rd.GetName(i));
            var fila = new Dictionary<string, object?>(columnas.Count, System.StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < columnas.Count; i++)
                fila[columnas[i]] = rd.IsDBNull(i) ? null : rd.GetValue(i);
            onRow(fila);
            n++;
            if (onProgress != null && n % 5000 == 0) onProgress(n);
        }
        onProgress?.Invoke(n);
        return n;
    }

    private static void AgregarParametros(SqlCommand cmd, ConsultaFiltros filtros)
    {
        foreach (var kv in filtros.Parametros)
        {
            var pname = kv.Key.StartsWith("@") ? kv.Key : "@" + kv.Key;
            var value = kv.Value ?? DBNull.Value;
            var sqlType = SqlDbType.NVarChar;
            object sqlValue = value;

            if (value is string s)
                sqlType = SqlDbType.NVarChar;
            else if (value is int || value is int?)
                sqlType = SqlDbType.Int;
            else if (value is decimal || value is decimal?)
                sqlType = SqlDbType.Decimal;
            else if (value is DateTime || value is DateTime?)
                sqlType = SqlDbType.DateTime;
            else if (value is bool || value is bool?)
                sqlType = SqlDbType.Bit;
            else if (value is long || value is long?)
                sqlType = SqlDbType.BigInt;

            cmd.Parameters.Add(pname, sqlType).Value = sqlValue;
        }
    }
}
