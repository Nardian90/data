using System.Globalization;
using System.Text;
using System.Collections.Generic;

namespace DataExtractor.Core.Analytics;

/// <summary>
/// MISIÓN 013 P3 — exportador CSV compartido de los widgets del dashboard.
/// Contrato (ADR-005): RFC 4180 (CRLF, escape de comillas/separador/saltos),
/// UTF-8 con BOM (compatibilidad Excel Windows), separador «;» (constante con el
/// resto de la aplicación), decimales invariantes («.») y NULL como vacío.
/// Las filas de contexto se emiten como registros de UNA columna con prefijo
/// «# »: siguen siendo CSV válido y son legibles/informativas al abrir el archivo.
/// El módulo Consultas conserva su contrato propio validado en la MISIÓN 011.
/// </summary>
public sealed class OpcionesCsv
{
    public char Separador { get; set; } = ';';
    public bool IncluirBom { get; set; } = true;
    /// <summary>RFC 4180 prescribe CRLF como terminador de línea.</summary>
    public bool CrLf { get; set; } = true;
    public string NullTexto { get; set; } = "";
}

public static class ExportadorCsv
{
    /// <summary>Formatea un valor con formato invariable: decimal sin separador de miles y «.»,
    /// fecha ISO yyyy-MM-dd, NULL según opciones. Nunca depende de la cultura del proceso.</summary>
    public static string Formatear(object? v, string nullTexto = "")
    {
        return v switch
        {
            null or System.DBNull => nullTexto,
            decimal d => d.ToString("0.0############################", CultureInfo.InvariantCulture),
            double db => db.ToString("0.0############################", CultureInfo.InvariantCulture),
            float f => f.ToString("0.0############################", CultureInfo.InvariantCulture),
            int or long or short or byte => ((System.IFormattable)v).ToString(null, CultureInfo.InvariantCulture),
            System.DateTime dt => dt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            bool b => b ? "true" : "false",
            _ => v.ToString() ?? "",
        };
    }

    /// <summary>Escapa un campo RFC 4180 y lo une con el separador; termina la fila con CRLF.</summary>
    public static void EscribirFila(StringBuilder sb, IList<string> campos, OpcionesCsv op)
    {
        for (int i = 0; i < campos.Count; i++)
        {
            if (i > 0) sb.Append(op.Separador);
            var c = campos[i] ?? "";
            if (c.IndexOfAny(new[] { op.Separador, '"', '\r', '\n' }) >= 0)
                sb.Append('"').Append(c.Replace("\"", "\"\"")).Append('"');
            else
                sb.Append(c);
        }
        sb.Append(op.CrLf ? "\r\n" : "\n");
    }

    /// <summary>Fila de contexto de una sola columna (legible y a la vez CSV válido).</summary>
    public static void EscribirContexto(StringBuilder sb, string etiqueta, string valor, OpcionesCsv op) =>
        EscribirFila(sb, new[] { "# " + etiqueta + ": " + valor }, op);

    /// <summary>Encabezado de contexto completo: plantilla, widget, ejercicio/período, filtros y fecha.</summary>
    public static void EscribirEncabezadoContexto(StringBuilder sb, string plantilla, string widget, int ejercicio, int? periodo, string filtrosTexto, OpcionesCsv op)
    {
        if (plantilla.Length > 0) EscribirContexto(sb, "Plantilla", plantilla, op);
        if (widget.Length > 0) EscribirContexto(sb, "Widget", widget, op);
        EscribirContexto(sb, "Ejercicio", ejercicio.ToString(CultureInfo.InvariantCulture), op);
        if (periodo is int p) EscribirContexto(sb, "Período", ProveedorAnaliticoSql.NombreMes(p), op);
        if (filtrosTexto.Length > 0) EscribirContexto(sb, "Filtros", filtrosTexto, op);
        EscribirContexto(sb, "Fecha de exportación", System.DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture), op);
        EscribirFila(sb, new[] { "" }, op); // línea en blanco separa contexto de datos
    }

    /// <summary>Codifica el texto final a bytes; con BOM UTF-8 cuando la opción lo pide (Excel Windows).
    /// GetBytes NO escribe el preámbulo: se concatena explícitamente GetPreamble().</summary>
    public static byte[] ABytes(string contenido, OpcionesCsv op)
    {
        if (!op.IncluirBom) return Encoding.UTF8.GetBytes(contenido);
        var encoding = new UTF8Encoding(true);
        var bom = encoding.GetPreamble();
        var cuerpo = encoding.GetBytes(contenido);
        var resultado = new byte[bom.Length + cuerpo.Length];
        bom.CopyTo(resultado, 0);
        cuerpo.CopyTo(resultado, bom.Length);
        return resultado;
    }

    // ───────────────────────── Constructores por widget ─────────────────────────

    private static string EstadoTexto(EstadoDato e) => e switch
    {
        EstadoDato.Cero => "Cero real",
        EstadoDato.Valor => "Valor",
        EstadoDato.SinRegistros => "Sin registros",
        EstadoDato.NoDisponible => "Sin información disponible",
        _ => "No calculable",
    };

    /// <summary>Serie mensual de un widget (KPI/gráfico): mes, etiqueta, valor, estado, registros.</summary>
    public static string SerieACsv(ResultadoSerie serie, string plantilla, string widget, string filtrosTexto, OpcionesCsv? op = null)
    {
        var o = op ?? new OpcionesCsv();
        var sb = new StringBuilder();
        EscribirEncabezadoContexto(sb, plantilla, widget, serie.Ejercicio, null, filtrosTexto, o);
        EscribirFila(sb, new[] { "Mes", "Etiqueta", "Valor", "Estado", "Registros" }, o);
        foreach (var p in serie.Puntos)
            EscribirFila(sb, new[]
            {
                p.Mes.ToString(CultureInfo.InvariantCulture),
                p.Etiqueta,
                p.Valor is null ? o.NullTexto : Formatear(p.Valor, o.NullTexto),
                EstadoTexto(p.Estado),
                p.Registros.ToString(CultureInfo.InvariantCulture),
            }, o);
        return sb.ToString();
    }

    /// <summary>Matriz de control: una fila por celda cuenta × período con su estado.</summary>
    public static string MatrizACsv(ResultadoMatriz m, string plantilla, string widget, string filtrosTexto, OpcionesCsv? op = null)
    {
        var o = op ?? new OpcionesCsv();
        var sb = new StringBuilder();
        EscribirEncabezadoContexto(sb, plantilla, widget, m.Ejercicio, null, filtrosTexto, o);
        EscribirFila(sb, new[] { "Cuenta", "Mes", "Etiqueta", "Valor", "Estado", "Registros" }, o);
        foreach (var cta in m.Cuentas)
            for (var mes = 1; mes <= 12; mes++)
            {
                if (!m.Celdas.TryGetValue(cta + "|" + mes, out var cel)) continue;
                EscribirFila(sb, new[]
                {
                    cta,
                    mes.ToString(CultureInfo.InvariantCulture),
                    ProveedorAnaliticoSql.NombreMes(mes),
                    cel.Valor is null ? o.NullTexto : Formatear(cel.Valor, o.NullTexto),
                    EstadoTexto(cel.Estado),
                    cel.Registros.ToString(CultureInfo.InvariantCulture),
                }, o);
            }
        return sb.ToString();
    }

    /// <summary>Desglose tabular de un widget (subcuentas, subelementos, nominales).</summary>
    public static string DesgloseACsv(List<FilaDesglose> filas, string plantilla, string widget, int ejercicio, string filtrosTexto, OpcionesCsv? op = null)
    {
        var o = op ?? new OpcionesCsv();
        var sb = new StringBuilder();
        EscribirEncabezadoContexto(sb, plantilla, widget, ejercicio, null, filtrosTexto, o);
        EscribirFila(sb, new[] { "Código", "Descripción", "Registros", "Acumulado" }, o);
        foreach (var f in filas)
            EscribirFila(sb, new[]
            {
                f.Codigo,
                f.Descripcion,
                f.Registros.ToString(CultureInfo.InvariantCulture),
                f.Acumulado is null ? o.NullTexto : Formatear(f.Acumulado, o.NullTexto),
            }, o);
        return sb.ToString();
    }

    /// <summary>Saldo acumulado (cuenta 731): resumen + desglose de subcuentas.</summary>
    public static string SaldoACsv(ResultadoSaldoAcumulado s, string plantilla, string widget, string filtrosTexto, OpcionesCsv? op = null)
    {
        var o = op ?? new OpcionesCsv();
        var sb = new StringBuilder();
        EscribirEncabezadoContexto(sb, plantilla, widget, s.Ejercicio, s.Periodo, filtrosTexto, o);
        EscribirContexto(sb, "Acumulado desde el inicio", Formatear(s.AcumuladoDesdeInicio, o.NullTexto), o);
        EscribirContexto(sb, "Movimiento del período", s.MovimientoPeriodo is null ? "sin registros" : Formatear(s.MovimientoPeriodo, o.NullTexto), o);
        EscribirFila(sb, new[] { "" }, o);
        EscribirFila(sb, new[] { "Subcuenta", "Registros", "Acumulado" }, o);
        foreach (var f in s.Subcuentas)
            EscribirFila(sb, new[]
            {
                f.Codigo,
                f.Registros.ToString(CultureInfo.InvariantCulture),
                f.Acumulado is null ? o.NullTexto : Formatear(f.Acumulado, o.NullTexto),
            }, o);
        return sb.ToString();
    }

    /// <summary>Encabezados y filas del detalle paginado (drill-down) — mismo formato que la vista.</summary>
    public static string DetalleACsv(List<string> columnas, IEnumerable<Dictionary<string, object?>> filas, OpcionesCsv? op = null)
    {
        var o = op ?? new OpcionesCsv();
        var sb = new StringBuilder();
        EscribirFila(sb, columnas, o);
        foreach (var fila in filas)
        {
            var campos = new string[columnas.Count];
            for (int i = 0; i < columnas.Count; i++)
                campos[i] = fila.TryGetValue(columnas[i], out var v) ? Formatear(v, o.NullTexto) : o.NullTexto;
            EscribirFila(sb, campos, o);
        }
        return sb.ToString();
    }
}
