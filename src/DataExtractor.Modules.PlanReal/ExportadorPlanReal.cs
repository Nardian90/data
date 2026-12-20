using DataExtractor.Platform.Application;
using DataExtractor.Platform.Domain;

namespace DataExtractor.Modules.PlanReal;

/// <summary>
/// REM-001 Fase D — construcción TESTEABLE de la exportación Plan vs Real.
/// Garantía estructural por construcción: el número de ENCABEZADOS es SIEMPRE igual
/// al número de CELDAS de cada fila (12 en Real; 13 en Demo con la columna ORIGEN
/// precedida de la etiqueta en cada registro). Cualquier desalineación lanza
/// <see cref="InvalidOperationException"/> en lugar de generar archivos engañosos.
/// La fila de metadatos Demo ocupa las 13 columnas con el texto de origen.
/// El modo Real conserva la estructura original del PR #4 (12 columnas).
/// </summary>
public sealed class ExportadorPlanReal
{
    /// <summary>Columnas estructurales (modo Real — contrato PR #4).</summary>
    public static readonly string[] CabReal =
    {
        "Área", "Partida", "Subgrupo", "Mes", "Moneda", "Comparabilidad",
        "Plan", "Real", "Desviación", "% Desv.", "Estado clasificación", "Filas Real",
    };

    /// <summary>Etiqueta por registro en exportación Demo (columna ORIGEN).</summary>
    public const string EtiquetaDemo = "DEMO";

    /// <summary>Texto de la fila de metadatos (identifica inequívocamente el origen sintético).</summary>
    public const string TextoMetaDemo = "Entorno: DEMO — datos sintéticos no productivos";

    /// <summary>Encabezados coherentes con las filas que genera este componente.</summary>
    public IReadOnlyList<string> Cabeceras(bool esDemo) =>
        esDemo ? new[] { "ORIGEN" }.Concat(CabReal).ToArray() : CabReal;

    /// <summary>
    /// Fila de metadatos de origen sintético: primer registro del archivo Demo, con
    /// la MISMA forma que los datos (13 celdas) y valores neutros no comparables.
    /// </summary>
    public PlanRealRow FilaMetaDemo(int año) => new()
    {
        Area = TextoMetaDemo,
        Partida = "—", Subgrupo = "—",
        Periodo = new Periodo(año, 1),
        Moneda = Moneda.CUP,
        EsComparable = false,
        Plan = Money.Zero(Moneda.CUP),
        Real = Money.Zero(Moneda.CUP),
        Desviacion = null, DesviacionPct = null,
        FilasReal = 0,
        EstadoClasificacion = ClassificationStatus.None,
        HayPlan = false, HayReal = false,
        Evidencia = null,
    };

    /// <summary>
    /// Celdas de un registro, ALINEADAS con <see cref="Cabeceras"/>: 13 en Demo
    /// (la primera con la etiqueta de origen), 12 en Real. Falla si alguna rama
    /// produce un número distinto (imposible por construcción, defensa en profundidad).
    /// </summary>
    public CeldaExport[] Celdas(PlanRealRow f, bool esDemo)
    {
        var celdas = new List<CeldaExport>(esDemo ? 13 : 12);
        if (esDemo) celdas.Add(CeldaExport.De(EtiquetaDemo));
        celdas.Add(f.Area);
        celdas.Add(f.Partida);
        celdas.Add(f.Subgrupo);
        celdas.Add(f.Periodo.Mes);
        celdas.Add(f.Moneda.ToString());
        celdas.Add(f.EstadoComparacion);
        celdas.Add(f.Plan.Valor);
        celdas.Add(f.Real.Valor);
        celdas.Add(f.Desviacion is { } d ? d.Valor : "—");
        celdas.Add(f.DesviacionPct is { } pct ? pct : "—");
        celdas.Add(f.EstadoTexto);
        celdas.Add(f.FilasReal);
        var esperado = esDemo ? 13 : 12;
        if (celdas.Count != esperado)
            throw new InvalidOperationException($"Export desalineada: {celdas.Count} celdas para {esperado} encabezados (esDemo={esDemo}).");
        return celdas.ToArray();
    }

    /// <summary>
    /// Secuencia completa a exportar: en Demo anteponga la fila de metadatos; en Real
    /// las filas tal cual. El número de celdas por fila queda verificado en <see cref="Celdas"/>.
    /// </summary>
    public (IReadOnlyList<string> cabeceras, IEnumerable<PlanRealRow> filas) Preparar(
        IReadOnlyList<PlanRealRow> filasExport, bool esDemo, int año)
    {
        var cab = Cabeceras(esDemo);
        IEnumerable<PlanRealRow> filas = filasExport;
        if (esDemo)
            filas = new[] { FilaMetaDemo(año) }.Concat(filasExport);
        return (cab, filas);
    }
}
