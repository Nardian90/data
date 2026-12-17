using DataExtractor.Platform.Domain;

namespace DataExtractor.Platform.Application;

/// <summary>
/// Motor de cálculo de desviaciones Plan vs Real del núcleo.
/// Regla única de la plataforma: Desviación = Plan − Real (misión 6.3).
///
/// REM-002:
/// - B1: el cruce trabaja en UNA moneda (CUP, la del Plan); los grupos de Real en otra
///   moneda quedan fuera del cruce y se reportan como «Real sin plan» con estado visible
///   (nunca se suman ni convierten). Sumar Money de monedas distintas sigue lanzando
///   excepción (guardas de Money).
/// - B3: la acumulación usa la precisión de origen (Money sin redondear) y el redondeo
///   contable se aplica UNA sola vez, en la granularidad final de comparación (por fila
///   de cruce y en los totales del resumen).
/// - B4: distingue Plan informado (incluso 0,00) de plan no informado (celda vacía):
///   HayPlan solo es true si PlanInformado. Las filas sin plan informado no generan
///   fila de cruce.
/// - F: el estado de clasificación es [Flags]: una fila puede acumular ÁreaPendiente +
///   SubgrupoPendiente simultáneamente; ninguna incidencia sustituye a otra.
/// </summary>
public sealed class DesviacionEngine
{
    /// <summary>Tolerancia estándar de comparación al céntimo (validación GD).</summary>
    public const decimal ToleranciaCero = 0.005m;

    /// <summary>Calcula la desviación punto a punto. Regla: Plan − Real, redondeada una sola vez.</summary>
    public static (Money desviacion, decimal? pct) Calcular(Money plan, Money real)
    {
        if (plan.Moneda != real.Moneda)
            throw new InvalidOperationException("Plan y Real en monedas distintas: la plataforma no mezcla monedas (REM-002 B1).");
        var desv = (plan - real).Redondeado();
        decimal? pct = plan.Valor == 0 ? null : decimal.Round(desv.Valor / plan.Valor * 100m, 2, MidpointRounding.AwayFromZero);
        return (desv, pct);
    }

    /// <summary>
    /// Cruza Plan y Real por la clave (área, partida, subgrupo, mes) en UNA moneda (la del Plan: CUP).
    /// Devuelve TODAS las combinaciones con su estado de clasificación combinable ([Flags]):
    /// nada se descarta ni oculta silenciosamente.
    /// </summary>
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

        // índice de Real por (área, partida, subgrupo, mes, MONEDA) — B1: la moneda forma
        // parte de la identidad del grupo: nunca se mezclan filas de monedas distintas
        var realIdx = new Dictionary<(string area, string partida, string subgrupo, int mes, Moneda moneda), List<RealRow>>();
        foreach (var r in real)
        {
            if (r.Periodo.Año != año) continue;
            if (!incluirCierre && r.Periodo.IsCierre) continue;      // cierre NUNCA mezclado
            if (meses.Count > 0 && !meses.Contains(r.Periodo.Mes)) continue;
            var (area, subgrupo, incidencias) = Clasificar(r, clasifCC, clasifSub);
            var k = (area, r.Partida, subgrupo, r.Periodo.Mes, r.Moneda);
            if (!realIdx.TryGetValue(k, out var l)) realIdx[k] = l = new List<RealRow>();
            l.Add(r);
        }

        var salida = new List<PlanRealRow>();
        var consumidas = new HashSet<(string area, string partida, string subgrupo, int mes, Moneda moneda)>();

        // 1) filas con Plan INFORMADO (B4: celda vacía no es plan)
        foreach (var p in plan)
        {
            if (p.Periodo.Año != año) continue;
            if (meses.Count > 0 && !meses.Contains(p.Periodo.Mes)) continue;
            if (!p.PlanInformado) continue;                            // B4: plan no informado no genera fila de cruce

            var kMon = (area: p.Area, partida: p.Partida, subgrupo: p.Subgrupo, mes: p.Periodo.Mes, moneda: p.Importe.Moneda);
            Money realSum = Money.Zero(p.Importe.Moneda);
            long filasReal = 0;
            ClassificationStatus estado = ClassificationStatus.Classified;
            if (realIdx.TryGetValue(kMon, out var rows))
            {
                // B1: la clave del índice YA incluye la moneda del plan: solo filas de esa moneda
                foreach (var r in rows)
                {
                    realSum = Money.SinRedondear(realSum.Valor + r.Importe.Valor, realSum.Moneda);  // B3: sin redondeo intermedio
                    filasReal += r.FilasOrigen;
                    estado |= EstadoDeReal(r, clasifCC, clasifSub);     // F: acumulación de incidencias
                }
                consumidas.Add(kMon);   // solo se consume la (clave, moneda) realmente cruzada
            }
            // B3: redondeo contable UNA sola vez, aquí (granularidad de comparación)
            var (desv, pct) = Calcular(p.Importe, realSum);
            salida.Add(new PlanRealRow
            {
                Area = p.Area, Partida = p.Partida, Subgrupo = p.Subgrupo, Periodo = p.Periodo,
                Plan = p.Importe.Redondeado(), Real = realSum.Redondeado(), Desviacion = desv, DesviacionPct = pct,
                FilasReal = filasReal, EstadoClasificacion = estado,
                HayPlan = true, HayReal = filasReal > 0,
                Evidencia = new Evidence
                {
                    Fuente = "02-GE.xlsm!BDPlan + dbo.AsaldoCtacentro",
                    Proceso = "planreal.cruce",
                    Parametros = new[] { $"año={año}", $"mes={p.Periodo.Mes}", $"partida={p.Partida}", $"área={p.Area}", $"subgrupo={p.Subgrupo}", $"moneda={p.Importe.Moneda}" },
                    Periodo = p.Periodo.ToString(),
                    ClasificadoresAplicados = clasificadores.Select(c => c.Id).ToArray(),
                    ReglaCalculo = "desviacion = plan - real",
                }
            });
        }

        // 2) Real sin plan informado en la misma moneda (nunca descartado):
        //    incluye diferencias por clasificación, partidas no planificadas y
        //    grupos en moneda distinta a la del plan (B1: visibles, sin sumar).
        foreach (var ((area, partida, subgrupo, mes, moneda), rows) in realIdx)
        {
            // B1: la (clave, moneda) ya cruzada con plan no se duplica; el resto de monedas
            // de la misma clave de negocio se emiten AQUÍ, visibles, sin sumarse entre sí
            if (consumidas.Contains((area, partida, subgrupo, mes, moneda))) continue;
            if (meses.Count > 0 && !meses.Contains(mes)) continue;

            Money realSum = Money.Zero(moneda);
            long filasReal = 0;
            ClassificationStatus estado = ClassificationStatus.Classified;
            foreach (var r in rows)
            {
                realSum = Money.SinRedondear(realSum.Valor + r.Importe.Valor, realSum.Moneda);
                filasReal += r.FilasOrigen;
                estado |= EstadoDeReal(r, clasifCC, clasifSub);
            }
            var (desv, pct) = Calcular(Money.Zero(moneda), realSum);
            bool mismaMonedaPlan = moneda == Moneda.CUP;   // el plan del libro es CUP
            salida.Add(new PlanRealRow
            {
                Area = area, Partida = partida, Subgrupo = subgrupo, Periodo = new Periodo(año, mes),
                Plan = Money.Zero(moneda), Real = realSum.Redondeado(), Desviacion = desv, DesviacionPct = pct,
                FilasReal = filasReal, EstadoClasificacion = estado,
                HayPlan = false, HayReal = true,
                Evidencia = new Evidence
                {
                    Fuente = "dbo.AsaldoCtacentro",
                    Proceso = "planreal.cruce.real_sin_plan",
                    Parametros = new[] { $"año={año}", $"mes={mes}", $"partida={partida}", $"área={area}", $"subgrupo={subgrupo}", $"moneda={moneda}" },
                    Periodo = new Periodo(año, mes).ToString(),
                    ClasificadoresAplicados = clasificadores.Select(c => c.Id).ToArray(),
                    ReglaCalculo = "desviacion = plan - real",
                    Nota = mismaMonedaPlan
                        ? "Real sin plan informado (área/partida/subgrupo no planificados o clasificación pendiente)"
                        : $"Real en moneda {moneda}: NO comparable con el plan (CUP) — se muestra sin sumar (REM-002 B1)"
                }
            });
        }

        salida.Sort((a, b) => Math.Abs(b.Desviacion.Valor).CompareTo(Math.Abs(a.Desviacion.Valor)));
        return salida;
    }

    private static (string area, string subgrupo, ClassificationStatus incidencias) Clasificar(
        RealRow r, Classifier? clasifCC, Classifier? clasifSub)
    {
        string area = clasifCC is not null && clasifCC.TryMap(r.CentroCosto, out var a) ? a : clasifCC?.ValorSinClasificar ?? "Sin clasificar";
        string subgrupo = clasifSub is not null && clasifSub.TryMap(r.CodSubelemento, out var s) ? s : clasifSub?.ValorSinClasificar ?? "Sin clasificar";

        // F: incidencias COMBINABLES — una fila puede acumular varias a la vez
        var estado = ClassificationStatus.Classified;
        if (clasifCC is null || !clasifCC.TryMap(r.CentroCosto, out _))
            estado |= string.IsNullOrEmpty(r.CentroCosto) ? ClassificationStatus.Unclassified : ClassificationStatus.AreaPending;
        if (clasifSub is null || !clasifSub.TryMap(r.CodSubelemento, out _))
            estado |= ClassificationStatus.SubgroupPending;
        return (area, subgrupo, estado);
    }

    private static ClassificationStatus EstadoDeReal(RealRow r, Classifier? cc, Classifier? sub)
    {
        var estado = ClassificationStatus.Classified;
        if (cc is null || !cc.TryMap(r.CentroCosto, out _))
            estado |= string.IsNullOrEmpty(r.CentroCosto) ? ClassificationStatus.Unclassified : ClassificationStatus.AreaPending;
        if (sub is null || !sub.TryMap(r.CodSubelemento, out _))
            estado |= ClassificationStatus.SubgroupPending;
        return estado;
    }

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
    /// <summary>[Flags]: TODAS las incidencias de clasificación de la fila (F), combinables.</summary>
    public required ClassificationStatus EstadoClasificacion { get; init; }
    public required bool HayPlan { get; init; }
    public required bool HayReal { get; init; }
    public required Evidence Evidencia { get; init; }

    /// <summary>Texto con TODAS las incidencias (ninguna sustituye a otra).</summary>
    public string EstadoTexto => EstadoClasificacion.Texto();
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

    // ─────────── consulta interna común (C3: MISMA población para resumen y tabla) ───────────

    /// <summary>Cruce completo con los MISMOS filtros para resumen y tabla (C3).</summary>
    private async Task<(List<PlanRealRow> rows, IReadOnlyList<RealMes> porMes, IReadOnlyList<RealSubelemento> porSub, IReadOnlyList<Classifier> clasifs)> ConsultarBaseAsync(
        int año, IReadOnlyCollection<int> meses, string? partida, string? area, CancellationToken ct)
    {
        var clasifs = await _clasificadores.GetClassifiersAsync(ct);
        var plan = await _plan.GetPlanAsync(año, ct);
        var real = await _real.GetRealAgregadoAsync(new RealQueryFilters
        {
            Año = año, Meses = meses, Partida = partida, Area = area, PorPagina = PagedResult<RealRow>.MaxPorPagina
        }, ct);
        var rows = DesviacionEngine.Cruzar(plan, real.Items, clasifs, año, meses);
        // C3: el filtro de área se aplica al cruce completo (resumen y tabla sobre la misma población)
        if (!string.IsNullOrEmpty(area))
            rows = rows.Where(r => string.Equals(r.Area, area, StringComparison.OrdinalIgnoreCase)).ToList();
        var porMes = await _real.GetRealPorMesAsync(año, meses, partida, ct);
        var porSub = await _real.GetRealPorSubelementoAsync(año, meses, partida, ct);
        return (rows, porMes, porSub, clasifs);
    }

    /// <summary>Resumen ejecutivo (dashboard): mismos filtros que la tabla (C3).</summary>
    public async Task<PlanRealResumen> GetResumenAsync(int año, IReadOnlyCollection<int> meses, string? partida, CancellationToken ct)
        => await GetResumenAsync(año, meses, partida, null, ct);

    /// <summary>Resumen ejecutivo con área (C3: coherente con GetTablaAsync).</summary>
    public async Task<PlanRealResumen> GetResumenAsync(int año, IReadOnlyCollection<int> meses, string? partida, string? area, CancellationToken ct)
    {
        var (rows, porMes, _, _) = await ConsultarBaseAsync(año, meses, partida, area, ct);
        return PlanRealResumen.From(rows, año, meses, partida, area, porMes);
    }

    /// <summary>Tabla paginada (C3/C4): misma población que el resumen; pagina en memoria del cruce YA filtrado.</summary>
    public async Task<PagedResult<PlanRealRow>> GetTablaAsync(int año, IReadOnlyCollection<int> meses, string? partida,
                                                               string? area, int pagina, int porPagina, CancellationToken ct)
    {
        var (rows, _, _, _) = await ConsultarBaseAsync(año, meses, partida, area, ct);
        var porPaginaEfectivo = Math.Min(Math.Max(porPagina, 1), PagedResult<PlanRealRow>.MaxPorPagina);
        var total = rows.Count;
        var page = rows.Skip((pagina - 1) * porPaginaEfectivo).Take(porPaginaEfectivo).ToList();
        return new PagedResult<PlanRealRow> { Items = page, TotalItems = total, Pagina = pagina, PorPagina = porPaginaEfectivo };
    }

    /// <summary>Flujo completo para exportación (C5): TODAS las filas del cruce filtrado.</summary>
    public async Task<IReadOnlyList<PlanRealRow>> GetFilasExportacionAsync(int año, IReadOnlyCollection<int> meses, string? partida, string? area, CancellationToken ct)
    {
        var (rows, _, _, _) = await ConsultarBaseAsync(año, meses, partida, area, ct);
        return rows;
    }

    /// <summary>Datos del caso dorado GD-1: Real por mes con filtros de los slicers.</summary>
    public Task<IReadOnlyList<RealMes>> GetRealPorMesAsync(int año, IReadOnlyCollection<int> meses, string? partida, CancellationToken ct) =>
        _real.GetRealPorMesAsync(año, meses, partida, ct);

    /// <summary>Datos GD-2: Real por subelemento (incluye TODOS, también los sin clasificar).</summary>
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
    /// <summary>Área del filtro (C3): los totales corresponden EXACTAMENTE a la población filtrada.</summary>
    public string? Area { get; init; }
    public required Money TotalPlan { get; init; }
    public required Money TotalReal { get; init; }
    public required Money Desviacion { get; init; }
    public required long FilasConPlan { get; init; }
    public required long FilasSinPlan { get; init; }
    public required long GruposSubgrupoPendiente { get; init; }
    public required long GruposAreaPendiente { get; init; }
    /// <summary>B1: filas de Real en moneda distinta a la del plan (visibles en la tabla, no sumadas aquí).</summary>
    public required long FilasMonedaNoComparable { get; init; }
    public required IReadOnlyList<RealMes> RealPorMes { get; init; }

    public static PlanRealResumen From(IReadOnlyList<PlanRealRow> rows, int año, IReadOnlyCollection<int> meses, string? partida, string? area, IReadOnlyList<RealMes> porMes)
    {
        // B1: los totales se calculan SOLO en la moneda del plan (CUP). Las filas en
        // moneda no comparable se excluyen de la suma y se cuentan aparte (visibles).
        Money plan = Money.Zero(Moneda.CUP), real = Money.Zero(Moneda.CUP);
        long conPlan = 0, sinPlan = 0, subPend = 0, areaPend = 0, noComparable = 0;
        foreach (var r in rows)
        {
            if (r.Plan.Moneda != Moneda.CUP || r.Real.Moneda != Moneda.CUP)
            {
                noComparable++;
                continue;   // B1: nunca sumar monedas distintas
            }
            plan = Money.SinRedondear(plan.Valor + r.Plan.Valor, plan.Moneda);      // B3: acumular sin redondear
            real = Money.SinRedondear(real.Valor + r.Real.Valor, real.Moneda);
            if (r.HayPlan) conPlan++; else sinPlan++;
            // F: contabilizar CADA incidencia presente (combinables)
            if (r.EstadoClasificacion.HasFlag(ClassificationStatus.SubgroupPending)) subPend++;
            if (r.EstadoClasificacion.HasFlag(ClassificationStatus.AreaPending) ||
                r.EstadoClasificacion.HasFlag(ClassificationStatus.Unclassified)) areaPend++;
        }
        var (desv, _) = DesviacionEngine.Calcular(plan, real);
        return new PlanRealResumen
        {
            Año = año, Meses = meses, Partida = partida, Area = area,
            TotalPlan = plan.Redondeado(), TotalReal = real.Redondeado(), Desviacion = desv,   // B3: redondeo único aquí
            FilasConPlan = conPlan, FilasSinPlan = sinPlan,
            GruposSubgrupoPendiente = subPend, GruposAreaPendiente = areaPend,
            FilasMonedaNoComparable = noComparable,
            RealPorMes = porMes
        };
    }
}
