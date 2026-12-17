using DataExtractor.Platform.Domain;

namespace DataExtractor.Platform.Application;

/// <summary>
/// Casos de uso y contratos del núcleo de la plataforma.
/// Los puertos (interfaces) los implementará Infrastructure; los módulos solo ven esto.
/// </summary>

// ═══════════════════ Contratos: registro de módulos ═══════════════════

/// <summary>Registro funcional de módulos (estático por DI, sin plugins dinámicos: docs/implementacion/MODULAR_CORE_DESIGN_001.md §4.3).</summary>
public interface IModuleRegistry
{
    void Register(ModuleDefinition definition, Func<ModuleAvailability> availability);
    IReadOnlyList<ModuleDefinition> Modules { get; }
    ModuleAvailability AvailabilityOf(string moduleId);
}

/// <summary>Registro por defecto: lista en memoria con verificación perezosa de disponibilidad.</summary>
public sealed class ModuleRegistry : IModuleRegistry
{
    private sealed class Entry(ModuleDefinition def, Func<ModuleAvailability> avail)
    {
        public ModuleDefinition Def { get; } = def;
        public Func<ModuleAvailability> Avail { get; } = avail;
    }
    private readonly List<Entry> _entries = new();

    public void Register(ModuleDefinition definition, Func<ModuleAvailability> availability) =>
        _entries.Add(new Entry(definition, availability));

    public IReadOnlyList<ModuleDefinition> Modules => _entries.Select(e => e.Def).ToList();
    public ModuleAvailability AvailabilityOf(string moduleId) =>
        _entries.FirstOrDefault(e => e.Def.Id == moduleId)?.Avail() ?? ModuleAvailability.Unavailable;
}

// ═══════════════════ Contratos: fuentes de datos ═══════════════════

/// <summary>Proveedor de una fuente de datos del núcleo (Real contable, Plan, catálogos…).</summary>
public interface IDataSourceProvider
{
    string SourceId { get; }
    string DisplayName { get; }
    bool IsAvailable { get; }
}

/// <summary>
/// Filtros de la consulta de Real (misma granularidad validada de las misiones 002-005).
/// Record inmutable (REM-003 D): el recorrido de páginas clona con `with { Pagina = n }`
/// manteniendo TODOS los filtros idénticos entre páginas (orden determinista).
/// </summary>
public sealed record RealQueryFilters
{
    public int? Año { get; init; }
    /// <summary>Meses 1..12; el 13 (cierre) NUNCA se mezcla: se consulta aparte (ExcluirCierre=true por defecto).</summary>
    public IReadOnlyCollection<int> Meses { get; init; } = Array.Empty<int>();
    public bool ExcluirCierre { get; init; } = true;
    public string? Partida { get; init; }
    /// <summary>Área: NO se filtra en SQL (el área se resuelve en memoria con el clasificador CC→Área);
    /// lo aplica el caso de uso tras el cruce. Mantener por contrato para futuras fuentes que sí lo soporten.</summary>
    public string? Area { get; init; }
    public string? CentroCosto { get; init; }
    public string? CodSubelemento { get; init; }
    public string? Subgrupo { get; init; }              // aplicado tras clasificar en memoria
    /// <summary>
    /// REM-003 C: SIN USO en SqlRealDataSource (la consulta ve TODAS las monedas; el motor separa).
    /// Se conserva por contrato para fuentes que solo sirvan una moneda.
    /// NUNCA debe usarse para ocultar monedas del resultado.
    /// </summary>
    public Moneda Moneda { get; init; } = Moneda.CUP;
    public int Pagina { get; init; } = 1;
    public int PorPagina { get; init; } = 500;
    public string Orden { get; init; } = "importe";      // whitelist en la implementación
    public bool OrdenDesc { get; init; }

    public IEnumerable<string> Describe() =>
        new[]
        {
            Año is { } a ? $"año={a}" : "año=(todos)",
            Meses.Count > 0 ? $"meses={string.Join(",", Meses.OrderBy(m => m))}" + (ExcluirCierre ? " (sin cierre)" : " (incl. cierre)") : "meses=(todos)",
            Partida is null ? "partida=(todas)" : $"partida={Partida}",
            Area is null ? "área=(todas)" : $"área={Area}",
            CentroCosto is null ? "cc=(todos)" : $"cc={CentroCosto}",
            CodSubelemento is null ? "subelem=(todos)" : $"subelem={CodSubelemento}",
        };
}

/// <summary>Fila de Real agregada por la clave de negocio validada (Cuenta, CC, Partida, CodSub, Moneda, Mes, Año).</summary>
public sealed class RealRow
{
    public required string Cuenta { get; init; }
    public required string CentroCosto { get; init; }     // "" si NULL en la vista
    public string? DescCentroCosto { get; init; }
    public required string Partida { get; init; }
    public required string CodSubelemento { get; init; }
    public string? DescSubelemento { get; init; }
    public required Moneda Moneda { get; init; }           // B1: moneda REAL leída de la fuente, validada (nunca asumida)
    public required Periodo Periodo { get; init; }
    public required Money Importe { get; init; }         // SUM(Importe) del grupo; signo contable tal cual la vista
    public required long FilasOrigen { get; init; }
}

/// <summary>
/// Fuente de Real contable (puerto; implementación: SQL Server sobre dbo.AsaldoCtacentro).
/// REM-003 C — política de moneda del núcleo: las implementaciones NO filtran por moneda
/// en SQL (ninguna moneda debe volverse invisible); devuelven la moneda REAL de cada grupo
/// (desconocida ⇒ error explícito) y el MOTOR separa por moneda: solo CUP se cruza con el
/// Plan (CUP); CUC/MLC/otras quedan visibles como «no comparables», sin sumarse ni
/// convertirse. El motor rechaza (excepción) sumar o comparar monedas distintas.
/// </summary>
public interface IRealDataSource : IDataSourceProvider
{
    /// <summary>Devuelve la página pedida y el total de grupos que cumplen el filtro.</summary>
    Task<PagedResult<RealRow>> GetRealAgregadoAsync(RealQueryFilters filtros, CancellationToken ct);

    /// <summary>Agregado POR MES de una combinación (para el caso dorado GD-1 y la tabla mensual del módulo).</summary>
    Task<IReadOnlyList<RealMes>> GetRealPorMesAsync(int año, IReadOnlyCollection<int> meses, string? partida, CancellationToken ct);

    /// <summary>Agregado POR SUBELEMENTO (GD-2): NO filtra subelementos sin clasificar; el llamador decide presentación.</summary>
    Task<IReadOnlyList<RealSubelemento>> GetRealPorSubelementoAsync(int año, IReadOnlyCollection<int> meses, string? partida, CancellationToken ct);

    /// <summary>Metadato del último refresco demostrable de la fuente (fecha de datos, no de la consulta).</summary>
    Task<(DateTime? minFecha, DateTime? maxFecha)> GetRangoFechasAsync(CancellationToken ct);
}

/// <summary>Real agregado por (mes, moneda) — REM-003 C: cada fila lleva su moneda real; nunca mezcladas.</summary>
public sealed class RealMes
{
    public required Periodo Periodo { get; init; }
    /// <summary>Moneda REAL del grupo (REM-003 C), leída de la fuente.</summary>
    public required Moneda Moneda { get; init; }
    public required Money Importe { get; init; }
    public required long FilasOrigen { get; init; }
}

/// <summary>Real agregado por (subelemento, moneda) — REM-003 C: cada fila lleva su moneda real; nunca mezcladas.</summary>
public sealed class RealSubelemento
{
    /// <summary>
    /// DEF-01 (REPAIR-005): el código de subelemento puede ser NULL EN ORIGEN (30.216 filas de
    /// dbo.AsaldoCtacentro). Se modela como string? con estado explícito: los TRES estados son
    /// distinguibles y no se fusionan —
    ///   • NULL en origen  ⇒ CodSubelemento = null  Y EsNullEnOrigen = true
    ///   • vacío real ''   ⇒ CodSubelemento = ""    Y EsNullEnOrigen = false
    ///   • código informado ⇒ CodSubelemento = "…"   Y EsNullEnOrigen = false
    /// «SIN SUBELEMENTO» es SOLO una etiqueta de presentación/exportación: NUNCA se convierte
    /// en código contable ni sustituye el valor de este campo.
    /// </summary>
    public string? CodSubelemento { get; init; }
    /// <summary>TRUE solo si el código era NULL en la base (no cubre '' ni códigos reales).</summary>
    public bool EsNullEnOrigen { get; init; }
    public string? DescSubelemento { get; init; }
    /// <summary>Moneda REAL del grupo (REM-003 C), leída de la fuente.</summary>
    public required Moneda Moneda { get; init; }
    public required Money Importe { get; init; }
    /// <summary>Desviación estándar de los importes del grupo (misma definición STDDEV_SPL/STDDEV del pivote); null si el motor no la provee.</summary>
    public double? StdDev { get; init; }
    public required long FilasOrigen { get; init; }

    /// <summary>Etiqueta EXCLUSIVA de presentación/exportación: «SIN SUBELEMENTO» para NULL en origen, el código tal cual para el resto. No es un código contable.</summary>
    public string EtiquetaPresentacion => CodSubelemento is null ? "SIN SUBELEMENTO" : CodSubelemento;
}

/// <summary>Fuente de Plan (puerto; implementación: hoja BDPlan del libro 02-GE.xlsm vía OpenXML).</summary>
public interface IPlanDataSource : IDataSourceProvider
{
    Task<IReadOnlyList<PlanRow>> GetPlanAsync(int año, CancellationToken ct);
    /// <summary>Devuelve los años con plan disponible (BDPlan: solo 2026 verificado).</summary>
    Task<IReadOnlyList<int>> GetAñosConPlanAsync(CancellationToken ct);
}

public sealed class PlanRow
{
    public required string Area { get; init; }            // "01-Estructura"…
    public required Periodo Periodo { get; init; }        // Año + Mes
    public required string Partida { get; init; }         // "10", "80"…
    public required string Subgrupo { get; init; }        // "Materias Primas"…
    public required Money Importe { get; init; }
    public required string Key { get; init; }              // Areas & Partida & Subgrupo (verificado 2.664/2.664)
    /// <summary>
    /// REM-002 B4: distingue el Plan INFORMADO (celda con valor, aunque sea 0,00) del plan
    /// NO informado (celda vacía). Vacío ≠ cero: nunca se convierte implícitamente.
    /// </summary>
    public required bool PlanInformado { get; init; }
}

/// <summary>Proveedor de clasificadores (puerto; implementación: hojas del libro + opcionalmente SQL).</summary>
public interface IClassifierProvider
{
    Task<IReadOnlyList<Classifier>> GetClassifiersAsync(CancellationToken ct);
    Classifier? Find(string id);
}

// ═══════════════════ Contratos: exportación y trazabilidad ═══════════════════

/// <summary>
/// Celda tipada para exportación (REM-002 Fase D): un valor es Decimal o Texto,
/// decidido por EL QUE LLAMA (que conoce el dato), nunca por parseo cultural del texto.
/// Los decimales viajan como decimal hasta la celda (Excel numérico real, formato 0,00);
/// los textos (códigos con ceros iniciales, descripciones) se escriben como texto.
/// </summary>
public readonly record struct CeldaExport
{
    public decimal? Numero { get; }
    public string? Texto { get; }
    private CeldaExport(decimal? n, string? t) { Numero = n; Texto = t; }

    /// <summary>Celda numérica (decimal nativo, sin conversiones de cultura).</summary>
    public static CeldaExport De(decimal valor) => new(valor, null);
    /// <summary>Celda de texto (preserva ceros iniciales; se marca como texto).</summary>
    public static CeldaExport De(string texto) => new(null, texto);

    public static implicit operator CeldaExport(decimal valor) => De(valor);
    public static implicit operator CeldaExport(string texto) => De(texto);
}

/// <summary>Exportador de resultados en flujo (puerto; implementación OpenXML/CSV en Infrastructure, patrón Exporters de Core).
/// REM-002 D: recibe celdas TIPADAS (CeldaExport): el exportador jamás interpreta números
/// desde cadenas dependientes de la cultura; los decimales llegan como decimal.</summary>
public interface IReportExporter
{
    Task<long> ExportAsync<T>(string ruta, IReadOnlyList<string> cabeceras,
                              IEnumerable<T> filas, Func<T, CeldaExport[]> filaACeldas, CancellationToken ct);
}

/// <summary>Registro de ejecuciones de consultas (trazabilidad; implementación local en memoria + log).</summary>
public interface IQueryTrace
{
    void Registrar(QueryExecution ejecucion);
    IReadOnlyList<QueryExecution> Ultimos(int n);
}

public sealed class QueryTrace : IQueryTrace
{
    private readonly object _lock = new();
    private readonly List<QueryExecution> _items = new();
    public void Registrar(QueryExecution ejecucion)
    {
        lock (_lock) { _items.Add(ejecucion); if (_items.Count > 200) _items.RemoveAt(0); }
    }
    public IReadOnlyList<QueryExecution> Ultimos(int n) { lock (_lock) { return _items.TakeLast(n).ToList(); } }
}
