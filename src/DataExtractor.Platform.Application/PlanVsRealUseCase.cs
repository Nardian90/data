using DataExtractor.Platform.Domain;

namespace DataExtractor.Platform.Application;

/// <summary>
/// Motor de cálculo de desviaciones Plan vs Real del núcleo.
/// Regla única de la plataforma: Desviación = Plan − Real (misión 6.3), redondeo contable
/// en Money.Redondear (2 decimales, AwayFromZero). Sin SQL, sin UI: reutilizable por
/// Dashboard, tabla, reporte y exportación (UNA implementación, misión 6.3).
/// </summary>
public sealed class DesviacionEngine
{
    /// <summary>Tolerancia estándar de comparación al céntimo (validación GD).</summary>
    public const decimal ToleranciaCero = 0.005m;

    /// <summary>Calcula la desviación punto a punto. Regla: Plan − Real, redondeada una sola vez al final.</summary>
    public static (Money desviacion, decimal? pct) Calcular(Money plan, Money real)
    {
        if (plan.Moneda != real.Moneda)
            throw new InvalidOperationException("Plan y Real en monedas distintas: la plataforma no mezcla monedas.");
        var desv = (plan - real).Redondeado();
        decimal? pct = plan.Valor == 0 ? null : decimal.Round(desv.Valor / plan.Valor * 100m, 2, MidpointRounding.AwayFromZero);
        return (desv, pct);
    }

    /// <summary>Cruza Plan y Real por la clave de área+partida+subgrupo en un período dado.
    /// Devuelve TODAS las combinaciones: con plan y sin real, con real y sin plan, y clasificadas.
    /// Nada se descarta silenciosamente: cada fila lleva su estado de clasificación (misión 6.4).</summary>
    public static List<PlanRealRow> Cruzar(
        IReadOnlyList<PlanRow> plan,
        IReadOnlyList<RealRow> real,
        IReadOnlyList<Classifier> clasificadores,
        int año,
        IReadOnlyCollection<int> meses,
        bool incluirCierre = false)
    {
        var clasifCC = clasificadores.FirstOrDefault(c => c.Id == "clasifcc");
        var clasifSub = clasificadores.FirstOrDefault(c => c.Id == "catsubgrupos");

        // índice de Real por (área, partida, subgrupo, mes) — la clave de negocio del Excel validada en 002.
        var realIdx = new Dictionary<(string area, string partida, string subgrupo, int mes), List<RealRow>>();
        foreach (var r in real)
        {
            if (r.Periodo.Año != año) continue;
            if (!incluirCierre && r.Periodo.IsCierre) continue;      // cierre NUNCA mezclado (misión 6.3)
            if (meses.Count > 0 && !meses.Contains(r.Periodo.Mes)) continue;
            var (area, subgrupo, estadoArea, estadoSub) = Clasificar(r, clasifCC, clasifSub);
            var k = (area, r.Partida, subgrupo, r.Periodo.Mes);
            if (!realIdx.TryGetValue(k, out var l)) realIdx[k] = l = new List<RealRow>();
            l.Add(r);
        }

        var salida = new List<PlanRealRow>();
        var consumidas = new HashSet<(string, string, string, int)>();

        // 1) filas con Plan
        foreach (var p in plan)
        {
            if (p.Periodo.Año != año) continue;
            if (meses.Count > 0 && !meses.Contains(p.Periodo.Mes)) continue;
            var k = (p.Area, p.Partida, p.Subgrupo, p.Periodo.Mes);
            Money realSum = Money.Zero(p.Importe.Moneda);
            long filasReal = 0;
            ClassificationStatus estado = ClassificationStatus.Classified;
            if (realIdx.TryGetValue(k, out var rows))
            {
                foreach (var r in rows)
                {
                    realSum += r.Importe;
                    filasReal += r.FilasOrigen;
                    estado = CombinarEstado(estado, EstadoDeReal(r, clasifCC, clasifSub));
                }
                consumidas.Add(k);
            }
            var (desv, pct) = Calcular(p.Importe, realSum);
            salida.Add(new PlanRealRow
            {
                Area = p.Area, Partida = p.Partida, Subgrupo = p.Subgrupo, Periodo = p.Periodo,
                Plan = p.Importe, Real = realSum, Desviacion = desv, DesviacionPct = pct,
                FilasReal = filasReal, EstadoClasificacion = filasReal == 0 && realSum.Valor == 0
                    ? ClassificationStatus.Classified : estado,
                HayPlan = true, HayReal = filasReal > 0,
                Evidencia = new Evidence
                {
                    Fuente = "02-GE.xlsm!BDPlan + dbo.AsaldoCtacentro",
                    Proceso = "planreal.cruce",
                    Parametros = new[] { $"año={año}", $"mes={p.Periodo.Mes}", $"partida={p.Partida}", $"área={p.Area}", $"subgrupo={p.Subgrupo}" },
                    Periodo = p.Periodo.ToString(),
                    ClasificadoresAplicados = clasificadores.Select(c => c.Id).ToArray(),
                    ReglaCalculo = "desviacion = plan - real",
                }
            });
        }

        // 2) Real SIN plan (diferencias por clasificación o partidas no planificadas): visibles, nunca descartadas
        foreach (var ((area, partida, subgrupo, mes), rows) in realIdx)
        {
            if (consumidas.Contains((area, partida, subgrupo, mes))) continue;
            if (meses.Count > 0 && !meses.Contains(mes)) continue;
            Money realSum = Money.Zero(rows[0].Importe.Moneda);
            long filasReal = 0;
            ClassificationStatus estado = ClassificationStatus.Classified;
            foreach (var r in rows)
            {
                realSum += r.Importe;
                filasReal += r.FilasOrigen;
                estado = CombinarEstado(estado, EstadoDeReal(r, clasifCC, clasifSub));
            }
            var (desv, pct) = Calcular(Money.Zero(realSum.Moneda), realSum);
            salida.Add(new PlanRealRow
            {
                Area = area, Partida = partida, Subgrupo = subgrupo, Periodo = new Periodo(año, mes),
                Plan = Money.Zero(realSum.Moneda), Real = realSum, Desviacion = desv, DesviacionPct = pct,
                FilasReal = filasReal, EstadoClasificacion = estado,
                HayPlan = false, HayReal = true,
                Evidencia = new Evidence
                {
                    Fuente = "dbo.AsaldoCtacentro",
                    Proceso = "planreal.cruce.real_sin_plan",
                    Parametros = new[] { $"año={año}", $"mes={mes}", $"partida={partida}", $"área={area}", $"subgrupo={subgrupo}" },
                    Periodo = new Periodo(año, mes).ToString(),
                    ClasificadoresAplicados = clasificadores.Select(c => c.Id).ToArray(),
                    ReglaCalculo = "desviacion = plan - real",
                    Nota = "Real sin plan asignado (área/partida/subgrupo no planificados o clasificación pendiente)"
                }
            });
        }

        salida.Sort((a, b) => Math.Abs(b.Desviacion.Valor).CompareTo(Math.Abs(a.Desviacion.Valor)));
        return salida;
    }

    private static (string area, string subgrupo, ClassificationStatus eArea, ClassificationStatus eSub) Clasificar(
        RealRow r, Classifier? clasifCC, Classifier? clasifSub)
    {
        string area = clasifCC is not null && clasifCC.TryMap(r.CentroCosto, out var a) ? a : clasifCC?.ValorSinClasificar ?? "Sin clasificar";
        string subgrupo = clasifSub is not null && clasifSub.TryMap(r.CodSubelemento, out var s) ? s : clasifSub?.ValorSinClasificar ?? "Sin clasificar";
        var eArea = clasifCC is not null && clasifCC.TryMap(r.CentroCosto, out _)
            ? ClassificationStatus.Classified
            : (string.IsNullOrEmpty(r.CentroCosto) ? ClassificationStatus.Unclassified : ClassificationStatus.AreaPending);
        var eSub = clasifSub is not null && clasifSub.TryMap(r.CodSubelemento, out _)
            ? ClassificationStatus.Classified
            : ClassificationStatus.SubgroupPending;
        return (area, subgrupo, eArea, eSub);
    }

    private static ClassificationStatus EstadoDeReal(RealRow r, Classifier? cc, Classifier? sub) =>
        CombinarEstado(CombinarEstado(ClassificationStatus.Classified,
            cc is not null && cc.TryMap(r.CentroCosto, out _)
                ? ClassificationStatus.Classified
                : (string.IsNullOrEmpty(r.CentroCosto) ? ClassificationStatus.Unclassified : ClassificationStatus.AreaPending)),
            sub is not null && sub.TryMap(r.CodSubelemento, out _)
                ? ClassificationStatus.Classified
                : ClassificationStatus.SubgroupPending);

    private static ClassificationStatus CombinarEstado(ClassificationStatus a, ClassificationStatus b) => (ClassificationStatus)Math.Max((int)a, (int)b);

    /// <summary>Valida un resultado frente a su referencia con la tolerancia declarada (reutilizable por Auditoría/Cuadres).</summary>
    public static ValidationResult Validar(ValidationRule regla, decimal valor, decimal? referencia)
    {
        if (referencia is null)
            return new ValidationResult(regla, ValidationState.InsufficientSource, valor, null, "Sin referencia disponible");
        var dif = Math.Abs(valor - referencia.Value);
        if (dif == 0) return new ValidationResult(regla, ValidationState.ExactMatch, valor, referencia, "Coincidencia exacta al céntimo");
        if (regla.ToleranciaAbsoluta is { } ta && dif <= ta)
            return new ValidationResult(regla, ValidationState.WithinTolerance, valor, referencia, $"Dentro de tolerancia ±{ta}");
        if (regla.ToleranciaPorcentual is { } tp && referencia.Value != 0 && dif / Math.Abs(referencia.Value) * 100m <= tp)
            return new ValidationResult(regla, ValidationState.WithinTolerance, valor, referencia, $"Dentro de tolerancia {tp}%");
        return new ValidationResult(regla, ValidationState.UnexplainedDifference, valor, referencia, $"Diferencia {dif:N2} sin explicación");
    }
}

/// <summary>Fila cruzada Plan×Real con la clave de negocio del Excel (área, partida, subgrupo, período).</summary>
public sealed class PlanRealRow
{
    public required string Area { get; init; }
    public required string Partida { get; init; }
    public required string Subgrupo { get; init; }
    public required Periodo Periodo { get; init; }
    public required Money Plan { get; init; }
    public required Money Real { get; init; }
    public required Money Desviacion { get; init; }
    public required decimal? DesviacionPct { get; init; }
    public required long FilasReal { get; init; }
    public required ClassificationStatus EstadoClasificacion { get; init; }
    public required bool HayPlan { get; init; }
    public required bool HayReal { get; init; }
    public required Evidence Evidencia { get; init; }

    public string EstadoTexto => EstadoClasificacion switch
    {
        ClassificationStatus.Classified => "Clasificado",
        ClassificationStatus.AreaPending => "Área pendiente",
        ClassificationStatus.SubgroupPending => "Subgrupo pendiente",
        ClassificationStatus.Unclassified => "Sin clasificar (sin CC)",
        _ => "?"
    };
}

/// <summary>Caso de uso principal del módulo Plan vs Real: UNA implementación para dashboard, tabla, reporte y exportación.</summary>
public sealed class PlanVsRealUseCase
{
    private readonly IPlanDataSource _plan;
    private readonly IRealDataSource _real;
    private readonly IClassifierProvider _clasificadores;

    public PlanVsRealUseCase(IPlanDataSource plan, IRealDataSource real, IClassifierProvider clasificadores)
    {
        _plan = plan; _real = real; _clasificadores = clasificadores;
    }

    /// <summary>Disponibilidad del caso de uso (para el registro del módulo).</summary>
    public ModuleAvailability Disponibilidad()
    {
        if (!_real.IsAvailable) return ModuleAvailability.NeedsConnection;
        if (!_plan.IsAvailable) return ModuleAvailability.NeedsPlanSource;
        return ModuleAvailability.Available;
    }

    /// <summary>Resumen ejecutivo (dashboard): totales por mes del período consultado.</summary>
    public async Task<PlanRealResumen> GetResumenAsync(int año, IReadOnlyCollection<int> meses, string? partida, CancellationToken ct)
    {
        var clasifs = await _clasificadores.GetClassifiersAsync(ct);
        var planTask = _plan.GetPlanAsync(año, ct);
        var realTask = _real.GetRealAgregadoAsync(new RealQueryFilters { Año = año, Meses = meses, Partida = partida, PorPagina = int.MaxValue }, ct);
        await Task.WhenAll(planTask, realTask);
        var rows = DesviacionEngine.Cruzar(planTask.Result, realTask.Result.Items, clasifs, año, meses);
        return PlanRealResumen.From(rows, año, meses, partida);
    }

    /// <summary>Tabla paginada: cruza TODO el Real visible (páginas grandes) y pagina en memoria por |desviación|.
    /// La paginación SQL fina (por clave de negocio) la usa GetRealAgregadoAsync.</summary>
    public async Task<PagedResult<PlanRealRow>> GetTablaAsync(int año, IReadOnlyCollection<int> meses, string? partida,
                                                               string? area, int pagina, int porPagina, CancellationToken ct)
    {
        var clasifs = await _clasificadores.GetClassifiersAsync(ct);
        var plan = await _plan.GetPlanAsync(año, ct);
        var real = await _real.GetRealAgregadoAsync(new RealQueryFilters
        {
            Año = año, Meses = meses, Partida = partida, Area = area, PorPagina = int.MaxValue
        }, ct);
        var rows = DesviacionEngine.Cruzar(plan, real.Items, clasifs, año, meses);
        if (!string.IsNullOrEmpty(area))
            rows = rows.Where(r => string.Equals(r.Area, area, StringComparison.OrdinalIgnoreCase)).ToList();
        var total = rows.Count;
        var page = rows.Skip((pagina - 1) * porPagina).Take(porPagina).ToList();
        return new PagedResult<PlanRealRow> { Items = page, TotalItems = total, Pagina = pagina, PorPagina = porPagina };
    }

    /// <summary>Datos del caso dorado GD-1: Real por mes con filtros de los slicers (misión 6.4).</summary>
    public Task<IReadOnlyList<RealMes>> GetRealPorMesAsync(int año, IReadOnlyCollection<int> meses, string? partida, CancellationToken ct) =>
        _real.GetRealPorMesAsync(año, meses, partida, ct);

    /// <summary>Datos GD-2: Real por subelemento (incluye TODOS, también 81047 sin clasificar).</summary>
    public Task<IReadOnlyList<RealSubelemento>> GetRealPorSubelementoAsync(int año, IReadOnlyCollection<int> meses, string? partida, CancellationToken ct) =>
        _real.GetRealPorSubelementoAsync(año, meses, partida, ct);

    /// <summary>Clasificadores activos (para la UI y las pruebas).</summary>
    public Task<IReadOnlyList<Classifier>> GetClasificadoresAsync(CancellationToken ct) =>
        _clasificadores.GetClassifiersAsync(ct);
}

/// <summary>Resumen del dashboard (una sola implementación para la pantalla y el reporte).</summary>
public sealed class PlanRealResumen
{
    public required int Año { get; init; }
    public required IReadOnlyCollection<int> Meses { get; init; }
    public string? Partida { get; init; }
    public required Money TotalPlan { get; init; }
    public required Money TotalReal { get; init; }
    public required Money Desviacion { get; init; }
    public required long FilasConPlan { get; init; }
    public required long FilasSinPlan { get; init; }
    public required long GruposSubgrupoPendiente { get; init; }
    public required long GruposAreaPendiente { get; init; }
    public required IReadOnlyList<RealMes> RealPorMes { get; init; }

    public static PlanRealResumen From(IReadOnlyList<PlanRealRow> rows, int año, IReadOnlyCollection<int> meses, string? partida)
    {
        Money plan = Money.Zero(), real = Money.Zero(), zero = Money.Zero();
        long conPlan = 0, sinPlan = 0, subPend = 0, areaPend = 0;
        foreach (var r in rows)
        {
            plan += r.Plan; real += r.Real;
            if (r.HayPlan) conPlan++; else sinPlan++;
            if (r.EstadoClasificacion == ClassificationStatus.SubgroupPending) subPend++;
            if (r.EstadoClasificacion is ClassificationStatus.AreaPending or ClassificationStatus.Unclassified) areaPend++;
        }
        var (desv, _) = DesviacionEngine.Calcular(plan, real);
        return new PlanRealResumen
        {
            Año = año, Meses = meses, Partida = partida,
            TotalPlan = plan.Redondeado(), TotalReal = real.Redondeado(), Desviacion = desv,
            FilasConPlan = conPlan, FilasSinPlan = sinPlan,
            GruposSubgrupoPendiente = subPend, GruposAreaPendiente = areaPend,
            RealPorMes = Array.Empty<RealMes>()
        };
    }
}
