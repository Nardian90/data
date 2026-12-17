using System.Collections.ObjectModel;

namespace DataExtractor.Platform.Domain;

/// <summary>
/// Núcleo de dominio de la plataforma DataExtractor (misión IMPLEMENTATION-001).
///
/// Principios (docs/implementacion/DATA_MODEL_001.md):
/// - Solo conceptos empresariales puros: sin SQL, sin WPF, sin infraestructura.
/// - decimal para TODO importe; double prohibido en cálculo contable.
/// - Redondeo explícito y único punto de verdad: <see cref="Money"/>.
/// - Trazabilidad integrada: todo resultado relevante lleva su evidencia.
/// </summary>

/// <summary>Módulo funcional registrado en la plataforma (contrato del núcleo).</summary>
public sealed class ModuleDefinition
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public string Description { get; init; } = "";
    public required Version Version { get; init; }
    /// <summary>Disponibilidad observada por el núcleo (p. ej. falta de conexión o de fuente Plan).</summary>
    public bool IsAvailable { get; init; } = true;
    /// <summary>Nombres de capacidades que el módulo espera del núcleo (documentativas).</summary>
    public IReadOnlyList<string> RequiredCapabilities { get; init; } = Array.Empty<string>();
}

/// <summary>Estado de disponibilidad de un módulo (explícito, nunca oculto).</summary>
public enum ModuleAvailability
{
    Available,
    NeedsConnection,
    NeedsPlanSource,
    Unavailable
}

/// <summary>
/// Incidencias de clasificación de una fila o grupo frente a los clasificadores.
/// [Flags]: una fila puede acumular VARIAS incidencias simultáneas (p. ej. área
/// pendiente Y subgrupo pendiente) sin que una sustituya a otra (REM-002 Fase F).
/// </summary>
[Flags]
public enum ClassificationStatus
{
    None          = 0,
    /// <summary>Clasificado completamente (área y subgrupo resueltos): sin incidencias.</summary>
    Classified    = 1 << 0,
    /// <summary>Centro de costo presente pero sin área (bucket «Sin clasificar», visible en UI).</summary>
    AreaPending   = 1 << 1,
    /// <summary>Subelemento sin subgrupo: estado visible, NUNCA oculto.</summary>
    SubgroupPending = 1 << 2,
    /// <summary>Sin centro de costo (NULL): sin área resoluble.</summary>
    Unclassified  = 1 << 3,
    /// <summary>Comodín de todas las incidencias (para consultas).</summary>
    AnyPending    = AreaPending | SubgroupPending | Unclassified
}

/// <summary>Extensiones de clasificación (tests tipados, sin reflection).</summary>
public static class ClassificationStatusExtensions
{
    /// <summary>Lista las incidencias activas de un estado combinado.</summary>
    public static IReadOnlyList<ClassificationStatus> Incidencias(this ClassificationStatus s)
    {
        var list = new List<ClassificationStatus>();
        if (s.HasFlag(ClassificationStatus.AreaPending)) list.Add(ClassificationStatus.AreaPending);
        if (s.HasFlag(ClassificationStatus.SubgroupPending)) list.Add(ClassificationStatus.SubgroupPending);
        if (s.HasFlag(ClassificationStatus.Unclassified)) list.Add(ClassificationStatus.Unclassified);
        return list;
    }
    /// <summary>Texto visible y estable para UI/exportación (todas las incidencias, nunca una sola).</summary>
    public static string Texto(this ClassificationStatus s)
    {
        if (s == ClassificationStatus.Classified || s == ClassificationStatus.None) return "Clasificado";
        return string.Join(" + ", s.Incidencias().Select(i => i switch
        {
            ClassificationStatus.AreaPending => "Área pendiente",
            ClassificationStatus.SubgroupPending => "Subgrupo pendiente",
            ClassificationStatus.Unclassified => "Sin clasificar (sin CC)",
            _ => "?"
        }));
    }
}

/// <summary>Identidad de un período contable. Meses 1..12; 13 = cierre de ejercicio (NUNCA mezclado con 1..12).</summary>
public readonly record struct Periodo(int Año, int Mes)
{
    public bool IsCierre => Mes == 13;
    public bool EsValido => Año is > 1900 and < 2100 && Mes is >= 1 and <= 13;
    public override string ToString() => IsCierre ? $"{Año}-Cierre" : $"{Año}-{Mes:D2}";
}

/// <summary>Moneda. La plataforma opera en una sola moneda por consulta (sin mezcla).</summary>
public enum Moneda { CUP, CUC, MLC }

/// <summary>
/// Importe contable con unidad y regla de redondeo única (2 decimales, AwayFromZero).
/// REM-002 B3: el redondeo SOLO se aplica en el nivel de agregación final de la regla
/// de negocio (DesviacionEngine/Cruzar); las lecturas de fuente preservan la precisión
/// decimal de origen (hasta 4 decimales de SUMA SQL) mediante <see cref="SinRedondear"/>.
/// </summary>
public readonly record struct Money(decimal Valor, Moneda Moneda)
{
    /// <summary>Construye preservando la precisión de origen (sin redondeo). Para lecturas de fuente.</summary>
    public static Money SinRedondear(decimal valor, Moneda moneda) => new(valor, moneda);

    public static Money Zero(Moneda m = Moneda.CUP) => new(0m, m);
    /// <summary>Redondeo contable único de la plataforma: 2 decimales, away-from-zero (estándar financiero).</summary>
    public static decimal Redondear(decimal v) => decimal.Round(v, 2, MidpointRounding.AwayFromZero);

    public Money Redondeado() => new(Redondear(Valor), Moneda);
    public static Money operator +(Money a, Money b)
    {
        if (a.Moneda != b.Moneda) throw new InvalidOperationException("No se pueden sumar importes de monedas distintas (regla de la plataforma).");
        return new Money(a.Valor + b.Valor, a.Moneda);
    }
    public static Money operator -(Money a, Money b)
    {
        if (a.Moneda != b.Moneda) throw new InvalidOperationException("No se pueden restar importes de monedas distintas (regla de la plataforma).");
        return new Money(a.Valor - b.Valor, a.Moneda);
    }
    public override string ToString() => $"{Redondear(Valor):N2} {Moneda}";
}

/// <summary>Tipo de medida declarada (cada medida declara definición, unidad y origen).</summary>
public enum MeasureKind { Importe, Cantidad, Saldo, Plan, Real, Diferencia, Porcentaje, Promedio, Conteo, Indicador }

/// <summary>Definición de una medida (metadato en memoria; no requiere persistencia propia).</summary>
public sealed class MeasureDefinition
{
    public required string Id { get; init; }               // "plan.importe", "real.importe", "desviacion.abs", "desviacion.pct"
    public required string DisplayName { get; init; }
    public required MeasureKind Kind { get; init; }
    public required string Unidad { get; init; }           // "CUP", "CUC", "%", "n"
    public int Precision { get; init; } = 2;               // decimales de redondeo
    public required string Origen { get; init; }           // "BDPlan.Plan", "dbo.AsaldoCtacentro.Importe", "calculada: plan-real"…
    public string FormulaDescription { get; init; } = "";
}

/// <summary>Resultado de una medida calculada con su evidencia.</summary>
public sealed record CalculatedMeasure(MeasureDefinition Definition, Money Valor, Evidence? Evidencia);

/// <summary>Dimensión analítica (Año, Mes, Área, CC, Partida, Subgrupo, Cuenta, Moneda…). No es una propiedad fija: cada módulo declara las que usa.</summary>
public sealed record Dimension(string Id, string DisplayName)
{
    public static readonly Dimension Año = new("año", "Año");
    public static readonly Dimension Mes = new("mes", "Mes");
    public static readonly Dimension Area = new("area", "Área");
    public static readonly Dimension CentroCosto = new("cc", "Centro de costo");
    public static readonly Dimension Partida = new("partida", "Partida");
    public static readonly Dimension Subgrupo = new("subgrupo", "Subgrupo");
    public static readonly Dimension Cuenta = new("cuenta", "Cuenta");
    public static readonly Dimension Moneda = new("moneda", "Moneda");
    public static readonly Dimension Subelemento = new("subelemento", "Subelemento");
}

/// <summary>Valor de una dimensión en una fila de resultado.</summary>
public sealed record DimensionValue(Dimension Dimension, string Valor);

/// <summary>Estado de validación de un resultado (aceptación de la misión: distinguir 5 casos).</summary>
public enum ValidationState
{
    /// <summary>Coincidencia exacta al céntimo.</summary>
    ExactMatch,
    /// <summary>Coincidencia dentro de tolerancia declarada.</summary>
    WithinTolerance,
    /// <summary>Diferencia explicada por clasificación (área/subgrupo pendiente, p. ej. 81047).</summary>
    ExplainedByClassification,
    /// <summary>Diferencia no explicada (requiere investigación).</summary>
    UnexplainedDifference,
    /// <summary>Fuente insuficiente (sin Plan, sin Real, o fuente no validada).</summary>
    InsufficientSource
}

/// <summary>Evidencia de trazabilidad de un resultado o cálculo (sin credenciales ni datos sensibles).</summary>
public sealed class Evidence
{
    public required string Fuente { get; init; }            // "dbo.AsaldoCtacentro", "02-GE.xlsm!BDPlan", "calculado"
    public required string Proceso { get; init; }           // id de consulta o proceso del núcleo
    public IReadOnlyList<string> Parametros { get; init; } = Array.Empty<string>();  // "partida=80", "año=2025", "meses=1-6"…
    public string? Periodo { get; init; }
    public IReadOnlyList<string> ClasificadoresAplicados { get; init; } = Array.Empty<string>();
    public string? ReglaCalculo { get; init; }              // "desviacion = plan - real"
    public DateTime FechaEjecucion { get; init; } = DateTime.Now;
    public ValidationState? Validacion { get; init; }
    public string? Nota { get; init; }

    public override string ToString() =>
        $"{Fuente} · {Proceso} · {string.Join("; ", Parametros)} · {FechaEjecucion:yyyy-MM-dd HH:mm}" +
        (Nota is null ? "" : $" · {Nota}");
}

/// <summary>Regla de validación con tolerancia explícita (reutilizable por Auditoría/Cuadres en el futuro).</summary>
public sealed record ValidationRule(string Id, string Descripcion, decimal? ToleranciaAbsoluta, decimal? ToleranciaPorcentual);

/// <summary>Resultado de una validación sobre un valor comparado contra referencia.</summary>
public sealed record ValidationResult(ValidationRule Regla, ValidationState Estado, decimal Valor, decimal? Referencia, string Detalle);

/// <summary>Página de resultados con total conocido (contrato de paginación del núcleo).</summary>
public sealed class PagedResult<T>
{
    public required IReadOnlyList<T> Items { get; init; }
    public required long TotalItems { get; init; }
    public required int Pagina { get; init; }
    /// <summary>Tamaño de página EFECTIVO aplicado en la consulta (REM-002 B2): idéntico al usado en SQL, nunca el solicitado si fue acotado.</summary>
    public required int PorPagina { get; init; }
    /// <summary>Máximo tamaño de página admisible por el puerto (documentado, no oculto).</summary>
    public const int MaxPorPagina = 100_000;
    public long TotalPaginas => PorPagina <= 0 ? 0 : (TotalItems + PorPagina - 1) / PorPagina;
    public bool HayMas => Pagina * PorPagina < TotalItems;
}

/// <summary>Clasificador: mapea una clave de origen a un valor de dimensión (p. ej. CC→Área, subelemento→subgrupo).</summary>
public sealed class Classifier
{
    public required string Id { get; init; }                 // "clasifcc", "catsubgrupos"
    public required string DisplayName { get; init; }       // "Centro de costo → Área"
    public required Dimension DimensionOrigen { get; init; }
    public required Dimension DimensionDestino { get; init; }
    public required string OrigenFuente { get; init; }       // "02-GE.xlsm!ClasifCC"
    /// <summary>Mapeo clave→valor. Claves ausentes ⇒ estado pendiente (nunca descartar).</summary>
    public IReadOnlyDictionary<string, string> Mapeo { get; init; } = new Dictionary<string, string>();
    /// <summary>Valor por defecto cuando la clave no existe: SIEMPRE visible como bucket, no un área ficticia.</summary>
    public string ValorSinClasificar { get; init; } = "Sin clasificar";

    public bool TryMap(string clave, out string valor) => Mapeo.TryGetValue(clave, out valor!);
}

/// <summary>Registro de ejecución de una consulta (trazabilidad de fuente; sin parámetros sensibles).</summary>
public sealed class QueryExecution
{
    public required string QueryId { get; init; }
    public required string Fuente { get; init; }
    public DateTime Inicio { get; init; }
    public TimeSpan Duracion { get; init; }
    public long Filas { get; init; }
    public bool Cancelada { get; init; }
    public string? Error { get; init; }
}

/// <summary>Catálogo de medidas estándar de Plan vs Real (único punto de definición).</summary>
public static class Measures
{
    public static readonly MeasureDefinition PlanImporte = new()
    { Id = "plan.importe", DisplayName = "Plan", Kind = MeasureKind.Plan, Unidad = "CUP", Origen = "02-GE.xlsm!BDPlan.Plan", FormulaDescription = "Importe planificado del libro" };
    public static readonly MeasureDefinition RealImporte = new()
    { Id = "real.importe", DisplayName = "Real", Kind = MeasureKind.Real, Unidad = "CUP", Origen = "dbo.AsaldoCtacentro.Importe", FormulaDescription = "SUM(Importe) de la vista contable" };
    public static readonly MeasureDefinition DesviacionAbs = new()
    { Id = "desviacion.abs", DisplayName = "Desviación", Kind = MeasureKind.Diferencia, Unidad = "CUP", Origen = "calculada", FormulaDescription = "Desviación = Plan − Real (regla contable estándar del módulo)" };
    public static readonly MeasureDefinition DesviacionPct = new()
    { Id = "desviacion.pct", DisplayName = "% Desviación", Kind = MeasureKind.Porcentaje, Unidad = "%", Precision = 2, Origen = "calculada", FormulaDescription = "Desviación % = Desviación / Plan × 100 (solo si Plan ≠ 0)" };
}
