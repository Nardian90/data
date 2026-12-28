using System;
using System.Collections.Generic;

namespace DataExtractor.Core.Analytics;

/// <summary>
/// MISIÓN 012 — estado de un dato analítico. Distingue obligatoriamente
/// (misión §26) el valor cero de las distintas formas de ausencia:
/// la vista AsaldoCtacentro solo emite filas cuando hay movimiento.
/// </summary>
public enum EstadoDato
{
    /// <summary>Existe al menos un registro y el agregado vale exactamente 0.</summary>
    Cero,

    /// <summary>Existe al menos un registro con valor distinto de cero.</summary>
    Valor,

    /// <summary>La cuenta/código no tiene filas en ese período (mes transcurrido de un ejercicio con datos).</summary>
    SinRegistros,

    /// <summary>El período está más allá del último dato disponible de la fuente (ej.: diciembre cuando el último cierre es noviembre).</summary>
    NoDisponible,

    /// <summary>No se pudo calcular (error, sin conexión, definición no aplicable al filtro pedido).</summary>
    NoCalculable,
}

/// <summary>Un punto de una serie temporal (mes del ejercicio seleccionado).</summary>
public sealed class PuntoSerie
{
    public int Mes { get; init; }
    public string Etiqueta { get; init; } = "";
    public decimal? Valor { get; init; }
    public EstadoDato Estado { get; init; }
    public int Registros { get; init; }
}

/// <summary>Resultado tipado de una definición analítica de tipo serie/KPI.</summary>
public sealed class ResultadoSerie
{
    public string DefinicionId { get; set; } = "";
    public int Ejercicio { get; set; }
    /// <summary>Último mes con datos reales en el ejercicio (null si el ejercicio no existe en la fuente).</summary>
    public int? MesMaximoConDatos { get; set; }
    public List<PuntoSerie> Puntos { get; init; } = new();
    public string? Error { get; set; }
}

/// <summary>Desglose por una dimensión (subcuenta, subelemento, cuenta nominal…).</summary>
public sealed class FilaDesglose
{
    public string Codigo { get; init; } = "";
    public string Descripcion { get; init; } = "";
    public int Registros { get; init; }
    public decimal? Acumulado { get; init; }
    public decimal? MovimientoPeriodo { get; set; }
}

/// <summary>Celda de la matriz de control (cuenta × período).</summary>
public sealed class CeldaControl
{
    public decimal? Valor { get; init; }
    public EstadoDato Estado { get; init; }
    public int Registros { get; init; }
}

/// <summary>Resultado de la matriz de control de cuentas 700–731.</summary>
public sealed class ResultadoMatriz
{
    public string DefinicionId { get; set; } = "";
    public int Ejercicio { get; set; }
    public List<string> Cuentas { get; set; } = new();
    public List<string> EtiquetasPeriodos { get; init; } = new();
    /// <summary>clave = "cuenta|mes" (1–12).</summary>
    public Dictionary<string, CeldaControl> Celdas { get; init; } = new();
    public int Incidencias { get; set; }
    public string? Error { get; set; }
}

/// <summary>Resultado del saldo acumulado de la cuenta 731 (regla acumulativa desde el inicio).</summary>
public sealed class ResultadoSaldoAcumulado
{
    public string DefinicionId { get; set; } = "";
    public int Ejercicio { get; set; }
    public int Periodo { get; set; }
    public decimal? AcumuladoDesdeInicio { get; set; }
    public decimal? MovimientoPeriodo { get; set; }
    public List<FilaDesglose> Subcuentas { get; init; } = new();
    public string? Error { get; set; }
}

/// <summary>
/// Parámetros de ejecución de una definición analítica.
/// El ejercicio es obligatorio para las definiciones nominales (800–900, salarios, ventas, control);
/// la definición de saldo acumulado 731 NO lo usa como límite de datos (acumula desde el inicio),
/// solo como período de corte seleccionado por el usuario.
/// </summary>
public sealed class ParametrosAnaliticos
{
    public int Ejercicio { get; set; }
    public int Periodo { get; set; } = 12;
    public string? Codigo { get; set; }
}

/// <summary>
/// MISIÓN 013 P1 — filtros analíticos de ejecución.
/// Ejercicio/Período viajan aparte (su semántica varía por definición: filtro o corte);
/// los filtros dimensionales SQL que el proveedor aplica son los centros de costo
/// (multi-selección) y la moneda. Los valores provienen de catálogos de la propia
/// base — nunca texto libre del usuario concatenado.
/// </summary>
public sealed class FiltrosAnaliticos
{
    /// <summary>Valor seleccionable que representa las filas con [C Costo] NULL (MISIÓN 015). No contiene
    /// « — » para no chocar con el formato «código — descripción» del control de filtro.</summary>
    public const string SinCentroCosto = "(sin centro de costo)";

    /// <summary>Centros reales de la selección (sin el marcador «sin centro de costo»), en su orden.</summary>
    public static IReadOnlyList<string> CentrosReales(IReadOnlyList<string>? seleccion) =>
        seleccion?.Where(c => c != SinCentroCosto).ToList() ?? new List<string>();

    /// <summary>Predicado SQL de centros de costo: «IN (@cc0…)» con los centros REALES (índices 0..n-1) y, si la
    /// selección incluye el marcador, «OR [C Costo] IS NULL». Antes las filas sin centro quedaban excluidas de
    /// cualquier filtro por centro (MISIÓN 015: 12 956 filas en la base real).</summary>
    public static string PredicadoCentrosCosto(IReadOnlyList<string>? seleccion, Func<int, string> parametro)
    {
        var reales = CentrosReales(seleccion);
        var partes = new List<string>();
        if (reales.Count > 0) partes.Add("[C Costo] IN (" + string.Join(", ", reales.Select((_, i) => parametro(i))) + ")");
        if (seleccion?.Contains(SinCentroCosto) == true) partes.Add("[C Costo] IS NULL");
        return partes.Count == 0 ? "1 = 0" : "(" + string.Join(" OR ", partes) + ")";
    }

    public IReadOnlyList<string>? CentrosCosto { get; set; }
    public string? Moneda { get; set; }
    public bool Vacio => (CentrosCosto is null || CentrosCosto.Count == 0) && string.IsNullOrEmpty(Moneda);

    /// <summary>Resumen estable para encabezados de exportación y trazas (sin datos sensibles).</summary>
    public string Resumen() =>
        (CentrosCosto is { Count: > 0 } cc ? "centros de costo: " + string.Join(", ", cc) + "; " : "")
        + (Moneda is { Length: > 0 } m ? "moneda: " + m : "");
}

/// <summary>
/// MISIÓN 012 §5.D — definición analítica: fuente de verdad del indicador.
/// Metadatos declarativos; la semántica NO se puede redefinir desde el editor
/// visual de dashboards (misión §6.D). El SQL vive en el proveedor
/// (una única implementación para resumen y detalle — misión §22).
/// </summary>
public sealed class DefinicionAnalitica
{
    public string Id { get; init; } = "";
    public string Nombre { get; init; } = "";
    public string Descripcion { get; init; } = "";
    /// <summary>Objeto SQL real del que nace el indicador (documentado en docs/FILTROS_DATAEXTRACTOR.md §4).</summary>
    public string Origen { get; init; } = "";
    /// <summary>Medida SQL con su agregación, tal como se calcula en el motor.</summary>
    public string Medida { get; init; } = "";
    public IReadOnlyList<string> Dimensiones { get; init; } = new List<string>();
    /// <summary>Filtros que admite la definición (heredables del dashboard).</summary>
    public IReadOnlyList<string> FiltrosPermitidos { get; init; } = new List<string>();
    /// <summary>Regla de cálculo aprobada por el usuario (misión §14) — texto literal, no editable desde la UI.</summary>
    public string Regla { get; init; } = "";
    /// <summary>Notas de procedencia y ambigüedades documentadas.</summary>
    public string Notas { get; init; } = "";
    /// <summary>Visualizaciones que la definición soporta (ids del catálogo de widgets).</summary>
    public IReadOnlyList<string> Visualizaciones { get; init; } = new List<string>();
    public string Formato { get; init; } = "N2";
}

/// <summary>Registro central de definiciones analíticas (misión §5.D).</summary>
public static class DefinicionesAnaliticas
{
    public static IReadOnlyList<DefinicionAnalitica> Todas { get; } = new List<DefinicionAnalitica>
    {
        new()
        {
            Id = "ventas-900",
            Nombre = "Ventas — cuenta 900",
            Descripcion = "Agregado de la cuenta agrupadora 900 por mes del ejercicio.",
            Origen = "dbo.AsaldoCtacentro",
            Medida = "SUM(CAST([Importe] AS decimal(19,2)))",
            Dimensiones = new List<string> { "Ejercicio", "Mes", "Cuenta (prefijo 3)" },
            FiltrosPermitidos = new List<string> { "ejercicio", "periodo", "moneda", "centrocosto" },
            Regla = "Cuenta agrupadora = LEFT(Cuenta, 3) = '900'. Cuenta nominal: el saldo se reinicia en cada ejercicio (misión §14.D).",
            Notas = "El importe llega con el signo de la fuente (naturaleza acreedora). No se altera el signo; validación contable pendiente del responsable.",
            Visualizaciones = new List<string> { "kpi-tarjeta", "grafico-columnas", "grafico-lineas", "tabla" },
        },
        new()
        {
            Id = "salarios-50",
            Nombre = "Gastos de salarios — subelementos 50*",
            Descripcion = "Agregado de los subelementos cuyo código comienza por 50, por mes del ejercicio.",
            Origen = "dbo.AsaldoCtacentro",
            Medida = "SUM(CAST([Importe] AS decimal(19,2)))",
            Dimensiones = new List<string> { "Ejercicio", "Mes", "Cod Subelemento" },
            FiltrosPermitidos = new List<string> { "ejercicio", "periodo", "moneda", "centrocosto" },
            Regla = "Subelementos con [Cod Subelemento] LIKE '50%' (todos los códigos existentes, sin lista estática; misión §14.B).",
            Notas = "Códigos reales presentes: 50100, 50300, 50400, 50500, 50600. El ejemplo 50500 de la regla solo existe en esta vista (no en AnonTodoADconCuenta). Códigos tratados como texto.",
            Visualizaciones = new List<string> { "kpi-tarjeta", "grafico-columnas", "grafico-lineas", "tabla" },
        },
        new()
        {
            Id = "control-700-731",
            Nombre = "Control de cuentas 700–731",
            Descripcion = "Matriz cuenta × período: las cuentas 700 a 731 deben estar en cero en cada período.",
            Origen = "dbo.AsaldoCtacentro",
            Medida = "SUM(CAST([Importe] AS decimal(19,2)))",
            Dimensiones = new List<string> { "Cuenta (prefijo 3)", "Mes" },
            FiltrosPermitidos = new List<string> { "ejercicio", "moneda", "centrocosto" },
            Regla = "Cuentas con LEFT(Cuenta,3) BETWEEN '700' AND '731'; se considera incidencia todo valor distinto de cero. El cero se determina sobre el agregado sin redondear (misión §15.KPI3). «Cierre de Ejercicio» no es movimiento de diciembre y se excluye de las celdas mensuales (auditoría 015).",
            Notas = "La cuenta 731 aparece aquí por período (control) y en su KPI individual como saldo acumulado desde el inicio — criterios deliberadamente separados (misión §14.E).",
            Visualizaciones = new List<string> { "matriz", "kpi-tarjeta", "tabla" },
        },
        new()
        {
            Id = "saldo-731",
            Nombre = "Saldo acumulado cuenta 731",
            Descripcion = "Saldo agrupado de 731 acumulado desde el inicio hasta el período seleccionado.",
            Origen = "dbo.AsaldoCtacentro",
            Medida = "SUM(CAST([Importe] AS decimal(19,2)))",
            Dimensiones = new List<string> { "Cuenta (prefijo 3)", "Ejercicio", "Mes" },
            FiltrosPermitidos = new List<string> { "ejercicio", "periodo", "moneda", "centrocosto" },
            Regla = "LEFT(Cuenta,3) = '731'; saldo a la fecha de corte según la regla 5.1 confirmada: cierres de ejercicios anteriores + movimientos ordinarios del ejercicio hasta el período seleccionado; «Cierre de Ejercicio» nunca cuenta como movimiento de diciembre (auditoría 015, alineado con el motor contable).",
            Notas = "8 subcuentas reales 731… El «movimiento del período» es el agregado del período seleccionado y el «acumulado» incluye todo el histórico hasta el corte.",
            Visualizaciones = new List<string> { "kpi-tarjeta", "tabla" },
        },
        new()
        {
            Id = "nominales-800-900",
            Nombre = "Cuentas nominales 800–900",
            Descripcion = "Acumulado del ejercicio de las cuentas nominales 800 a 900 (se reinician cada ejercicio).",
            Origen = "dbo.AsaldoCtacentro",
            Medida = "SUM(CAST([Importe] AS decimal(19,2)))",
            Dimensiones = new List<string> { "Cuenta (prefijo 3)", "Ejercicio", "Mes" },
            FiltrosPermitidos = new List<string> { "ejercicio", "periodo", "moneda", "centrocosto" },
            Regla = "LEFT(Cuenta,3) BETWEEN '800' AND '900'; solo el ejercicio seleccionado, sin arrastre de ejercicios anteriores (misión §14.D).",
            Notas = "La cuenta 900 reutiliza la definición ventas-900 cuando corresponde (misión §15): misma fuente y misma medida, sin definiciones contradictorias.",
            Visualizaciones = new List<string> { "tabla", "grafico-columnas" },
        },
    };

    public static DefinicionAnalitica? PorId(string id) =>
        id is null ? null : System.Linq.Enumerable.FirstOrDefault(Todas, d => string.Equals(d.Id, id, StringComparison.OrdinalIgnoreCase));
}
