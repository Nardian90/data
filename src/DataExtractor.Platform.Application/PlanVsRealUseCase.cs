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
            // REM-003 C: las filas con plan (libro CUP) son comparables por definición
            salida.Add(new PlanRealRow
            {
                Area = p.Area, Partida = p.Partida, Subgrupo = p.Subgrupo, Periodo = p.Periodo,
                Moneda = p.Importe.Moneda, EsComparable = true,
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
            // REM-003 C: comparable SOLO si es la moneda del plan (CUP). No comparable ⇒
            // desviación AUSENTE (null), nunca «cero − Real».
            bool esComparable = moneda == Moneda.CUP;   // el plan del libro es CUP
            (Money? desv, decimal? pct) = esComparable
                ? Calcular(Money.Zero(moneda), realSum)
                : ((Money?)null, (decimal?)null);
            salida.Add(new PlanRealRow
            {
                Area = area, Partida = partida, Subgrupo = subgrupo, Periodo = new Periodo(año, mes),
                Moneda = moneda, EsComparable = esComparable,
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
                    Nota = esComparable
                        ? "Real sin plan informado (área/partida/subgrupo no planificados o clasificación pendiente)"
                        : $"Real en moneda {moneda}: NO comparable con el plan (CUP) — visible sin sumar; desviación NO calculada (REM-003 C)"
                }
            });
        }

        // REM-003 C: las filas no comparables (desviación ausente) van al final;
        // las comparables se ordenan por |desviación| (criterio original del cruce)
        salida.Sort((a, b) =>
        {
            var da = a.Desviacion; var db = b.Desviacion;
            if (da.HasValue && db.HasValue)
                return Math.Abs(db.Value.Valor).CompareTo(Math.Abs(da.Value.Valor));
            if (da.HasValue) return -1;   // comparable antes que no comparable
            if (db.HasValue) return 1;
            return 0;
        });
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
    /// <summary>Moneda REAL de la fila (REM-003 C): el Plan del libro es CUP; el Real conserva su moneda de origen.</summary>
    public required Moneda Moneda { get; init; }
    /// <summary>
    /// REM-003 C: true solo si la fila puede compararse con el Plan (moneda CUP).
    /// Una fila no comparable NO tiene desviación (null): la ausencia de medida no se
    /// representa como «cero − Real».
    /// </summary>
    public required bool EsComparable { get; init; }
    public required Money Plan { get; init; }
    public required Money Real { get; init; }
    /// <summary>Desviación Plan − Real; NULL para filas no comparables (REM-003 C).</summary>
    public required Money? Desviacion { get; init; }
    /// <summary>% de desviación; NULL sin plan o no comparable.</summary>
    public required decimal? DesviacionPct { get; init; }
    public required long FilasReal { get; init; }
    /// <summary>[Flags]: TODAS las incidencias de clasificación de la fila (F), combinables.</summary>
    public required ClassificationStatus EstadoClasificacion { get; init; }
    public required bool HayPlan { get; init; }
    public required bool HayReal { get; init; }
    public required Evidence Evidencia { get; init; }

    /// <summary>Texto con TODAS las incidencias (ninguna sustituye a otra).</summary>
    public string EstadoTexto => EstadoClasificacion.Texto();

    /// <summary>Estado de comparación visible (REM-003 C): «Comparable (CUP)» o «No comparable (moneda X)».</summary>
    public string EstadoComparacion => EsComparable
        ? "Comparable (CUP)"
        : $"No comparable ({Moneda})";

    /// <summary>Desviación visible (REM-003 C): importe con 2 dec o «—» si no comparable (ausencia de medida).</summary>
    public string DesviacionTexto => Desviacion is { } d ? d.Valor.ToString("N2") : "—";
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

    /// <summary>
    /// Cruce completo con los MISMOS filtros para resumen y tabla (C3).
    /// REM-003 Fase D: recorre TODAS las páginas de la fuente y VERIFICA la cobertura
    /// contra TotalItems — nunca acepta resultados parciales en silencio: si la fuente
    /// no entrega la población completa, lanza error explícito (el resumen jamás se
    /// presenta como definitivo si está incompleto).
    /// </summary>
    private async Task<(List<PlanRealRow> rows, IReadOnlyList<RealMes> porMes, IReadOnlyList<RealSubelemento> porSub, IReadOnlyList<Classifier> clasifs)> ConsultarBaseAsync(
        int año, IReadOnlyCollection<int> meses, string? partida, string? area, CancellationToken ct)
    {
        var clasifs = await _clasificadores.GetClassifiersAsync(ct);
        var plan = await _plan.GetPlanAsync(año, ct);

        // Fase D: recorrido de TODAS las páginas con el MISMO orden determinista
        var filtros = new RealQueryFilters
        {
            Año = año, Meses = meses, Partida = partida, Area = area,
            Orden = "periodo", PorPagina = PagedResult<RealRow>.MaxPorPagina, Pagina = 1
        };
        var primera = await _real.GetRealAgregadoAsync(filtros, ct);
        var todos = new List<RealRow>((int)Math.Min(primera.TotalItems, int.MaxValue));
        todos.AddRange(primera.Items);
        long acumulado = primera.Items.Count;
        int pagina = 2;
        while (acumulado < primera.TotalItems)
        {
            ct.ThrowIfCancellationRequested();
            var sig = await _real.GetRealAgregadoAsync(filtros with { Pagina = pagina }, ct);
            if (sig.Items.Count == 0)
                throw new InvalidOperationException(
                    $"La fuente devolvió {acumulado:N0} de {primera.TotalItems:N0} filas y la página {pagina} llegó vacía. " +
                    "No se puede presentar un resultado parcial como completo (REM-003 D).");
            todos.AddRange(sig.Items);
            acumulado += sig.Items.Count;
            pagina++;
            if (pagina > 100_000)
                throw new InvalidOperationException("Recorrido de páginas excesivo (REM-003 D): posible inconsistencia de la fuente.");
        }
        // Fase D: verificación de cobertura exacta contra TotalItems
        if (acumulado != primera.TotalItems)
            throw new InvalidOperationException(
                $"Cobertura incompleta: {acumulado:N0} filas recibidas de {primera.TotalItems:N0} declaradas (REM-003 D).");

        var rows = DesviacionEngine.Cruzar(plan, todos, clasifs, año, meses);
        // C3: el filtro de área se aplica al cruce completo (resumen y tabla sobre la misma población)
        if (!string.IsNullOrEmpty(area))
            rows = rows.Where(r => string.Equals(r.Area, area, StringComparison.OrdinalIgnoreCase)).ToList();
        // REM-003 C: por-mes y por-subelemento devuelven TODAS las monedas (el consumidor separa)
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

    /// <summary>
    /// Datos del caso dorado GD-1: Real por mes con filtros de los slicers.
    /// REM-003 C: devuelve TODAS las monedas presentes (una fila por (mes, moneda));
    /// la UI separa por moneda para no mezclar series.
    /// </summary>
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
    /// <summary>REM-003 C: filas de Real en moneda distinta a la del plan (visibles en la tabla, no sumadas en los totales).</summary>
    public required long FilasMonedaNoComparable { get; init; }
    /// <summary>REM-003 C: importe acumulado por moneda de las filas no comparables (visibles, nunca sumadas entre sí).</summary>
    public required IReadOnlyDictionary<Moneda, decimal> ImportePorMonedaNoComparable { get; init; }
    public required IReadOnlyList<RealMes> RealPorMes { get; init; }

    public static PlanRealResumen From(IReadOnlyList<PlanRealRow> rows, int año, IReadOnlyCollection<int> meses, string? partida, string? area, IReadOnlyList<RealMes> porMes)
    {
        // REM-003 C: los totales ejecutivos se calculan EXCLUSIVAMENTE con filas
        // comparables (moneda CUP). Las filas en otra moneda quedan visibles pero
        // fuera de la suma, contadas aparte y con su importe total desglosado.
        Money plan = Money.Zero(Moneda.CUP), real = Money.Zero(Moneda.CUP);
        long conPlan = 0, sinPlan = 0, subPend = 0, areaPend = 0, noComparable = 0;
        var porMonedaNoComparable = new Dictionary<Moneda, decimal>();
        foreach (var r in rows)
        {
            if (!r.EsComparable)
            {
                noComparable++;
                porMonedaNoComparable.TryGetValue(r.Moneda, out var acum);
                porMonedaNoComparable[r.Moneda] = acum + r.Real.Valor;
                continue;   // C: nunca sumar monedas distintas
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
            ImportePorMonedaNoComparable = porMonedaNoComparable,
            RealPorMes = porMes
        };
    }
}
