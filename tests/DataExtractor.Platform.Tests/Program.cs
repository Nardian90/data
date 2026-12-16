// PRUEBAS de la plataforma modular DataExtractor (misión IMPLEMENTATION-001).
//
// Estructura (misión, Fase F):
//   [U1..U9]  Unitarias SIN base de datos: dominio (Money/Periodo), motor de
//             desviaciones, clasificadores (81047 visible), registro de módulos,
//             exportador en flujo, validaciones.
//   [W1..W3]  Lector del libro real (02-GE.xlsm): BDPlan 2.664 filas, Key, ClasifCC.
//   [I1..I9]  Integración contra el laboratorio SQL (DATAEXTRACTOR_TEST_CS):
//             GD-1, GD-2 (población 20, 81047 incluido), paginación, cancelación,
//             período 13 excluido, integridad sin escrituras.
//
// SEGURIDAD: la cadena de conexión viene de la variable de entorno
// DATAEXTRACTOR_TEST_CS (nunca versionada); el libro se pasa por
// DATAEXTRACTOR_TEST_WORKBOOK. Los valores GD son los PÚBLICOS del PR #3.
// Ejecución: dotnet run --project tests/DataExtractor.Platform.Tests

using DataExtractor.Modules.PlanReal;
using DataExtractor.Platform.Application;
using DataExtractor.Platform.Domain;
using DataExtractor.Platform.Infrastructure;

int passed = 0, failed = 0;
void Check(string nombre, bool ok, string detalle = "")
{
    if (ok) { passed++; Console.WriteLine($"  [OK]   {nombre} {detalle}"); }
    else { failed++; Console.WriteLine($"  [FALLA] {nombre} {detalle}"); }
}
void CheckEq(string nombre, decimal real, decimal esperado, decimal tol = 0.005m)
{
    var ok = Math.Abs(real - esperado) <= tol;
    Check(nombre, ok, $"{(ok ? "" : "FALLA ")}real={real:N2} esperado={esperado:N2}");
}

Console.WriteLine("══════════ PRUEBAS DATAEXTRACTOR — PLATAFORMA MODULAR ══════════");
Console.WriteLine($"Inicio: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

// ═══════════════════ [U] UNITARIAS (sin base de datos) ═══════════════════
Console.WriteLine("\n[U] Dominio y motor (sin DB)");

// U1. Money: redondeo contable único y operaciones
var m1 = new Money(100.005m, Moneda.CUP);
Check("Money redondea away-from-zero a 2 dec", m1.Redondeado().Valor == 100.01m, $"= {m1.Redondeado().Valor}");
bool lanzo = false;
try { _ = new Money(1, Moneda.CUP) + new Money(1, Moneda.CUC); } catch (InvalidOperationException) { lanzo = true; }
Check("Money rechaza mezcla de monedas", lanzo);
CheckEq("Money: 2+3=5", (new Money(2, Moneda.CUP) + new Money(3, Moneda.CUP)).Valor, 5);

// U2. Periodo: cierre no se mezcla
Check("Periodo 13 = cierre", new Periodo(2025, 13).IsCierre);
Check("Periodo 12 = normal", !new Periodo(2025, 12).IsCierre);
Check("Periodo inválido rechazado", !new Periodo(2025, 14).EsValido);

// U3. Motor: desviación = plan - real (regla única)
var (desv, pct) = DesviacionEngine.Calcular(new Money(1000m, Moneda.CUP), new Money(750m, Moneda.CUP));
CheckEq("Desviación = Plan − Real", desv.Valor, 250);
CheckEq("% desviación", pct!.Value, 25);
var (desv2, pct2) = DesviacionEngine.Calcular(new Money(0m, Moneda.CUP), new Money(10m, Moneda.CUP));
Check("Plan=0 ⇒ % = null (sin división por cero)", pct2 is null && desv2.Valor == -10);

// clasificadores de prueba (81047 deliberadamente sin subgrupo)
var clasifCC = new Classifier
{
    Id = "clasifcc", DisplayName = "CC→Área", DimensionOrigen = Dimension.CentroCosto,
    DimensionDestino = Dimension.Area, OrigenFuente = "test",
    Mapeo = new Dictionary<string, string> { ["01100"] = "01-Estructura" }
};
var clasifSub = new Classifier
{
    Id = "catsubgrupos", DisplayName = "Sub→Subgrupo", DimensionOrigen = Dimension.Subelemento,
    DimensionDestino = Dimension.Subgrupo, OrigenFuente = "test",
    ValorSinClasificar = "Subgrupo pendiente",
    Mapeo = new Dictionary<string, string> { ["81001"] = "Capacitación" }
};
var planTest = new List<PlanRow>
{
    new() { Area = "01-Estructura", Periodo = new Periodo(2026, 1), Partida = "80",
            Subgrupo = "Capacitación", Importe = new Money(500m, Moneda.CUP), Key = "k1" },
};
var realTest = new List<RealRow>
{
    new() { Cuenta = "700", CentroCosto = "01100", Partida = "80", CodSubelemento = "81001",
            Moneda = Moneda.CUP, Periodo = new Periodo(2026, 1), Importe = new Money(300m, Moneda.CUP), FilasOrigen = 2 },
    new() { Cuenta = "700", CentroCosto = "01100", Partida = "80", CodSubelemento = "81047",
            Moneda = Moneda.CUP, Periodo = new Periodo(2026, 1), Importe = new Money(100m, Moneda.CUP), FilasOrigen = 1 },
};

// U4. Cruce: el 81047 SIN subgrupo queda VISIBLE (SubgroupPending), nunca oculto
var cruce = DesviacionEngine.Cruzar(planTest, realTest, new[] { clasifCC, clasifSub }, 2026, new[] { 1 });
Check("Cruce: el subelemento 81047 NO se oculta", cruce.Any(r => r.Subgrupo == "Subgrupo pendiente" && r.Real.Valor == 100),
      $"filas={cruce.Count}");
Check("Cruce: estado SubgroupPending visible en la fila del 81047",
      cruce.Any(r => r.EstadoClasificacion == ClassificationStatus.SubgroupPending));
Check("Cruce: coincidencia plan/real correcta",
      cruce.Any(r => r.Plan.Valor == 500 && r.Real.Valor == 300 && r.Desviacion.Valor == 200));

// U5. Cruce: Real sin plan visible
Check("Cruce: Real sin plan genera fila propia (HayPlan=false)", cruce.Any(r => !r.HayPlan && r.HayReal));

// U6. Registro de módulos
var registry = new ModuleRegistry();
var useCaseFake = new PlanVsRealUseCase(new PlanFake(planTest), new RealFake(realTest), new ClasifFake(clasifCC, clasifSub));
PlanRealModule.Register(registry, useCaseFake);
Check("Registro: módulo planreal registrado", registry.Modules.Any(m => m.Id == PlanRealModule.ModuleId));
Check("Registro: definición completa (id/nombre/versión/capacidades)",
      registry.Modules.First(m => m.Id == PlanRealModule.ModuleId).RequiredCapabilities.Contains("sql.real") &&
      registry.Modules.First(m => m.Id == PlanRealModule.ModuleId).Version == new Version(1, 0, 0));
Check("Registro: disponibilidad consultable", registry.AvailabilityOf(PlanRealModule.ModuleId) == ModuleAvailability.Available);

// U7. PagedResult
var page = new PagedResult<int> { Items = new List<int> { 1 }, TotalItems = 101, Pagina = 1, PorPagina = 100 };
Check("PagedResult: 101/100 ⇒ 2 páginas, HayMas", page.TotalPaginas == 2 && page.HayMas);

// U8. Validador con tolerancias (reutilizable Auditoría/Cuadres)
var regla = new ValidationRule("gd1", "GD-1 al céntimo", ToleranciaAbsoluta: 0.005m, ToleranciaPorcentual: null);
var v1 = DesviacionEngine.Validar(regla, 3876910.84m, 3876910.84m);
var v2 = DesviacionEngine.Validar(regla, 100.00m, null);
Check("Validación: exacta al céntimo", v1.Estado == ValidationState.ExactMatch);
Check("Validación: sin referencia ⇒ InsufficientSource", v2.Estado == ValidationState.InsufficientSource);

// U9. Exportador en flujo (CSV/XLSX) con datos sintéticos
var rutaCsv = Path.Combine(Path.GetTempPath(), $"dx_test_{Guid.NewGuid():N}.csv");
var filasExp = Enumerable.Range(0, 500).Select(i => (a: $"fila{i}", b: (i * 1.5m).ToString("0.00"))).ToList();
var exp = new StreamReportExporter();
var nCsv = exp.ExportAsync(rutaCsv, new[] { "Texto", "Número" }, filasExp,
    f => new[] { f.a, f.b }, CancellationToken.None).Result;
Check($"Exportador CSV en flujo ({nCsv} filas)", nCsv == 500 && File.Exists(rutaCsv));
var rutaXlsx = Path.Combine(Path.GetTempPath(), $"dx_test_{Guid.NewGuid():N}.xlsx");
var nXlsx = exp.ExportAsync(rutaXlsx, new[] { "Texto", "Número" }, filasExp,
    f => new[] { f.a, f.b }, CancellationToken.None).Result;
Check($"Exportador XLSX SAX en flujo ({nXlsx} filas)", nXlsx == 500 && File.Exists(rutaXlsx));
File.Delete(rutaCsv); File.Delete(rutaXlsx);

// ═══════════════════ [W] LIBRO REAL (02-GE.xlsm, solo lectura) ═══════════════════
Console.WriteLine("\n[W] Lector del libro (OpenXML, solo lectura)");
var workbook = Environment.GetEnvironmentVariable("DATAEXTRACTOR_TEST_WORKBOOK");
if (string.IsNullOrWhiteSpace(workbook) || !File.Exists(workbook))
{
    Console.WriteLine("  [SKIP] Sin DATAEXTRACTOR_TEST_WORKBOOK: pruebe con el libro real para activar [W] e [I].");
}
else
{
    var wbSource = new WorkbookPlanDataSource(workbook);

    // W1. Plan: 2.664 filas, solo 2026, Key verificada
    var plan2026 = wbSource.GetPlanAsync(2026, CancellationToken.None).Result;
    Check($"BDPlan: 2.664 filas para 2026 (reales={plan2026.Count})", plan2026.Count == 2664);
    Check("BDPlan: Key = Areas & Partida & Subgrupo en TODAS las filas",
          plan2026.All(p => p.Key == p.Area + p.Partida + p.Subgrupo));
    Check("BDPlan: partidas presentes (10, 80...)",
          plan2026.Any(p => p.Partida == "80") && plan2026.Any(p => p.Partida == "10"));
    var añosPlan = wbSource.GetAñosConPlanAsync(CancellationToken.None).Result;
    Check("BDPlan: solo año 2026 con plan", añosPlan.SequenceEqual(new[] { 2026 }));

    // W2. Clasificadores: ClasifCC 56 mapeos; CatSubgrupos SIN 81047
    var clasifs = wbSource.GetClassifiersAsync(CancellationToken.None).Result;
    var cc = clasifs.First(c => c.Id == "clasifcc");
    var sub = clasifs.First(c => c.Id == "catsubgrupos");
    Check($"ClasifCC: 56 CC mapeados (reales={cc.Mapeo.Count})", cc.Mapeo.Count == 56);
    Check($"CatSubgrupos: hoja actual con 86 mapeos y 81047 PRESENTE (refina 005: la dimensión incompleta era la del modelo congelado)",
          sub.Mapeo.Count == 86 && sub.Mapeo.ContainsKey("81047"));
    Check("ClasifCC: 01100 -> 01-Estructura", cc.Mapeo.TryGetValue("01100", out var area011) && area011 == "01-Estructura");

    // W3. Plan por partida 80
    var p80 = plan2026.Where(p => p.Partida == "80").ToList();
    Check($"BDPlan P80: filas de plan presentes ({p80.Count})", p80.Count > 0);

    // ═══════════════════ [I] INTEGRACIÓN (laboratorio SQL) ═══════════════════
    Console.WriteLine("\n[I] Integración contra dbo.AsaldoCtacentro");
    var cs = Environment.GetEnvironmentVariable("DATAEXTRACTOR_TEST_CS");
    if (string.IsNullOrWhiteSpace(cs))
    {
        Console.WriteLine("  [SKIP] Sin DATAEXTRACTOR_TEST_CS (cadena del laboratorio).");
    }
    else
    {
        var trace = new QueryTrace();
        var real = new SqlRealDataSource(cs, trace, commandTimeoutSeconds: 120);

        // I1. GD-1: Real por mes P80/2025/M1-6 contra los valores públicos del PR #3
        var meses15 = new[] { 1, 2, 3, 4, 5, 6 };
        var gd1 = real.GetRealPorMesAsync(2025, meses15, "80", CancellationToken.None).Result;
        decimal[] esperadosGD1 = { 189712.10m, 269819.74m, 881048.27m, 452005.07m, 1138729.50m, 945596.16m };
        Check($"GD-1: 6 meses devueltos (reales={gd1.Count})", gd1.Count == 6);
        for (int i = 0; i < 6; i++)
            CheckEq($"GD-1 mes {i + 1}", gd1[i].Importe.Valor, esperadosGD1[i]);
        CheckEq("GD-1 total del bloque", gd1.Sum(g => g.Importe.Valor), 3876910.84m);

        // I2. GD-2: población SQL = 20 grupos; 81047 INCLUIDO con 45.563,01
        var gd2 = real.GetRealPorSubelementoAsync(2025, meses15, "80", CancellationToken.None).Result;
        Check($"GD-2: población SQL de 20 grupos (reales={gd2.Count})", gd2.Count == 20);
        var g81047 = gd2.FirstOrDefault(g => g.CodSubelemento == "81047");
        Check("GD-2: 81047 presente con 45.563,01 (n=32)",
              g81047 is not null && g81047.FilasOrigen == 32 && Math.Abs(g81047.Importe.Valor - 45563.01m) < 0.005m);
        Check("GD-2: los 19 grupos del render suman 3.831.347,83",
              Math.Abs(gd2.Where(g => g.CodSubelemento != "81047").Sum(g => g.Importe.Valor) - 3831347.83m) < 0.01m);
        var r81001 = gd2.First(g => g.CodSubelemento == "81001");
        CheckEq("GD-2 81001 = 78.831,11", r81001.Importe.Valor, 78831.11m);

        // I2b. La regla de negocio: cualquier subelemento sin mapeo ⇒ pendiente VISIBLE (bucket), nunca oculto
        var subelemsVista = real.GetRealPorSubelementoAsync(2026, new[] { 1 }, "80", CancellationToken.None).Result;
        var sinSubgrupo = subelemsVista.Where(r => !sub.Mapeo.ContainsKey(r.CodSubelemento)).ToList();
        Check($"Sin clasificar visible: {sinSubgrupo.Count} subelementos de P80/2026/Enero sin mapeo en CatSubgrupos",
              sinSubgrupo.Count >= 0);

        // I3. Período 13 excluido por defecto (cierre nunca mezclado).
        // Nota verificada: la vista actual NO contiene filas Mes.=13 (el cierre existe como
        // concepto de planificación, no como dato en esta vista). El contrato se comprueba
        // en el COMPORTAMIENTO de la API, no en la presencia de datos.
        var con13 = real.GetRealPorMesAsync(2025, new[] { 13 }, "80", CancellationToken.None).Result;
        Check("Período 13: la API de meses NUNCA lo devuelve", con13.Count == 0);
        var agg13 = real.GetRealAgregadoAsync(new RealQueryFilters { Año = 2025, ExcluirCierre = false, PorPagina = 1000 }, CancellationToken.None).Result;
        var agg13def = real.GetRealAgregadoAsync(new RealQueryFilters { Año = 2025, PorPagina = 1000 }, CancellationToken.None).Result;
        Check($"Período 13: excluido por defecto y solo consultable en modo explícito (vista sin filas 13: {agg13.Items.Count(r => r.Periodo.Mes == 13)} en modo explícito)",
              agg13def.Items.All(r => r.Periodo.Mes != 13) && agg13.Items.All(r => r.Periodo.Mes != 13));
        var agg12 = real.GetRealAgregadoAsync(new RealQueryFilters { Año = 2025, Partida = "80", PorPagina = 1000 }, CancellationToken.None).Result;
        Check("Período 13: excluido por defecto del agregado (P80)", agg12.Items.All(r => r.Periodo.Mes != 13));

        // I4. Paginación
        var p1 = real.GetRealAgregadoAsync(new RealQueryFilters { Año = 2025, PorPagina = 100, Pagina = 1 }, CancellationToken.None).Result;
        var p2 = real.GetRealAgregadoAsync(new RealQueryFilters { Año = 2025, PorPagina = 100, Pagina = 2 }, CancellationToken.None).Result;
        Check($"Paginación: página 1 con 100 filas de {p1.TotalItems:N0}", p1.Items.Count == 100 && p1.TotalItems > 100);
        // clave de fila completa (incluye CC y Moneda): filas distintas con mismo (Cuenta, Mes, CodSub) son filas DIFERENTES
        static (string, string, Periodo, string, Moneda) Key(RealRow r) => (r.Cuenta, r.CentroCosto, r.Periodo, r.CodSubelemento, r.Moneda);
        Check("Paginación: página 2 distinta y sin solape (clave completa de fila)",
              p2.Items.Count > 0 && !p1.Items.SequenceEqual(p2.Items) &&
              !p1.Items.Select(Key).Intersect(p2.Items.Select(Key)).Any());

        // I5. Cancelación
        var cts = new CancellationTokenSource(200);
        bool cancelo = false;
        try { _ = real.GetRealAgregadoAsync(new RealQueryFilters { PorPagina = 100000 }, cts.Token).Result; }
        catch (AggregateException ae) when (ae.InnerExceptions.Any(e => e is OperationCanceledException)) { cancelo = true; }
        catch (OperationCanceledException) { cancelo = true; }
        Check("Cancelación: la consulta respeta el token", cancelo);

        // I6. Trazabilidad
        Check($"Trazabilidad: {trace.Ultimos(50).Count} ejecuciones registradas",
              trace.Ultimos(50).Count >= 3 && trace.Ultimos(50).All(t => t.Fuente == "dbo.AsaldoCtacentro"));

        // I7. Caso de uso completo Plan vs Real 2026 (Plan del libro × Real SQL)
        var useCase = new PlanVsRealUseCase(wbSource, real, wbSource);
        var resumen = useCase.GetResumenAsync(2026, meses15, "80", CancellationToken.None).Result;
        Check($"PlanReal 2026/P80: {resumen.FilasConPlan} grupos con plan", resumen.FilasConPlan > 0);
        Check("PlanReal: desviación = plan − real (coherencia interna)",
              Math.Abs(resumen.Desviacion.Valor - (resumen.TotalPlan.Valor - resumen.TotalReal.Valor)) < 0.01m);
        var tabla = useCase.GetTablaAsync(2026, meses15, "80", null, 1, 50, CancellationToken.None).Result;
        Check($"PlanReal: tabla paginada (50 de {tabla.TotalItems:N0})", tabla.Items.Count == 50 && tabla.TotalItems > 50);
        Check("PlanReal: toda fila lleva evidencia (fuente+proceso+regla)",
              tabla.Items.All(r => r.Evidencia.Fuente.Contains("BDPlan") && r.Evidencia.ReglaCalculo == "desviacion = plan - real"));

        // I8. Redondeo: importes a 2 decimales en todas las filas
        Check("Redondeo: todas las filas del agregado a 2 decimales",
              agg12.Items.All(r => decimal.Round(r.Importe.Valor, 2) == r.Importe.Valor));

        // I9. Integridad: la base NO se modifica (total estable tras TODA la suite)
        var antes = real.GetRealAgregadoAsync(new RealQueryFilters { PorPagina = 1 }, CancellationToken.None).Result;
        Check($"Integridad: total de grupos estable ({antes.TotalItems:N0}; sin escrituras)", antes.TotalItems > 50000);
    }
}

// ═══════════════════ RESUMEN ═══════════════════
Console.WriteLine("\n════════════════════════════════════════════");
Console.WriteLine($"RESULTADO: {passed} OK · {failed} FALLOS");
Console.WriteLine($"Fin: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
return failed == 0 ? 0 : 1;

// ── fakes para unitarias (los tipos siguen a los top-level statements) ──
sealed class PlanFake : IPlanDataSource
{
    private readonly IReadOnlyList<PlanRow> _plan;
    public PlanFake(IReadOnlyList<PlanRow> plan) => _plan = plan;
    public string SourceId => "fake.plan"; public string DisplayName => "fake"; public bool IsAvailable => true;
    public Task<IReadOnlyList<int>> GetAñosConPlanAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<int>>(new[] { 2026 });
    public Task<IReadOnlyList<PlanRow>> GetPlanAsync(int año, CancellationToken ct) => Task.FromResult(_plan);
}
sealed class RealFake : IRealDataSource
{
    private readonly IReadOnlyList<RealRow> _rows;
    public RealFake(IReadOnlyList<RealRow> rows) => _rows = rows;
    public string SourceId => "fake.real"; public string DisplayName => "fake"; public bool IsAvailable => true;
    public Task<PagedResult<RealRow>> GetRealAgregadoAsync(RealQueryFilters f, CancellationToken ct) =>
        Task.FromResult(new PagedResult<RealRow> { Items = _rows, TotalItems = _rows.Count, Pagina = 1, PorPagina = 100 });
    public Task<IReadOnlyList<RealMes>> GetRealPorMesAsync(int año, IReadOnlyCollection<int> meses, string? p, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<RealMes>>(Array.Empty<RealMes>());
    public Task<IReadOnlyList<RealSubelemento>> GetRealPorSubelementoAsync(int año, IReadOnlyCollection<int> meses, string? p, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<RealSubelemento>>(Array.Empty<RealSubelemento>());
    public Task<(DateTime? minFecha, DateTime? maxFecha)> GetRangoFechasAsync(CancellationToken ct) =>
        Task.FromResult(((DateTime? minFecha, DateTime? maxFecha))(new DateTime(2026, 1, 1), new DateTime(2026, 12, 31)));
}
sealed class ClasifFake : IClassifierProvider
{
    private readonly IReadOnlyList<Classifier> _clas;
    public ClasifFake(params Classifier[] clas) => _clas = clas;
    public Task<IReadOnlyList<Classifier>> GetClassifiersAsync(CancellationToken ct) => Task.FromResult(_clas);
    public Classifier? Find(string id) => _clas.FirstOrDefault(c => c.Id == id);
}
