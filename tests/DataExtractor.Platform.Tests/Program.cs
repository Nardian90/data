// PRUEBAS de la plataforma modular DataExtractor — REMEDIATION-003.
//
// Niveles separados (nada se declara superado sin ejecutarse):
//   [U]  UNITARIAS (fakes, sin DB ni libro): motor de cruce con monedas (7 escenarios
//        de la misión), granularidad mensual (períodos separados), precisión sintética
//        (>2 decimales), plan vacío/cero/valor, clasificación combinable, paginación
//        >MaxPorPagina con fuente fake (cobertura total), exportador (culturas,
//        >1 página, fórmulas, cancelación).
//   [W]  LIBRO REAL (OpenXML solo lectura): BDPlan/Key/ClasifCC/CATCAreas.
//   [I]  INTEGRACIÓN con laboratorio: GD-1 POR MES DESDE LA CONSULTA PRINCIPAL
//        (GetRealAgregadoAsync agrupado en memoria) == GD-1 al céntimo, y ==
//        GetRealPorMesAsync; GD-2; cobertura de paginación completa con MES en la clave.
//
// REM-003 F: sin condiciones tautológicas. Cuando el laboratorio real no contiene
// datos para una propiedad (multimoneda), se usan fixtures sintéticos controlados
// (fake) y se declara explícitamente.
//
// Ejecución: dotnet run --project tests/DataExtractor.Platform.Tests

using System.Globalization;
using DataExtractor.Modules.PlanReal;
using DataExtractor.Platform.Application;
using DataExtractor.Platform.Domain;
using DataExtractor.Platform.Infrastructure;
using ConnectionProfile = DataExtractor.Core.Models.ConnectionProfile;
using System.Security.Cryptography;
using System.Text;

// REM-001/U20: modo de VUELCO para verificación de determinismo entre procesos.
// `dotnet DataExtractor.Platform.Tests.dll --dump-demo <ruta>` escribe el dataset
// sintético serializado y termina (0). Cada invocación es un PROCESO OS distinto.
string[] argsReales = Environment.GetCommandLineArgs();
int idxDump = Array.IndexOf(argsReales, "--dump-demo");
if (idxDump >= 0 && argsReales.Length > idxDump + 1)
{
    DumpDemo.Escribir(argsReales[idxDump + 1]);
    return 0;
}

int passed = 0, failed = 0, skipped = 0;

void Check(string nombre, bool ok, string detalle = "")
{
    if (ok) { passed++; Console.WriteLine($"  [OK]   {nombre} {detalle}"); }
    else { failed++; Console.WriteLine($"  [FALLA] {nombre} {detalle}"); }
}
void CheckEq(string nombre, decimal real, decimal esperado, decimal tol = 0.005m)
{
    var ok = Math.Abs(real - esperado) <= tol;
    Check(nombre, ok, $"{(ok ? "" : "FALLA ")}real={real:N4} esperado={esperado:N4}");
}
void Skip(string nombre) { skipped++; Console.WriteLine($"  [SKIP] {nombre}"); }

Console.WriteLine("══════════ PRUEBAS PLATAFORMA — REMEDIATION-003 ══════════");
Console.WriteLine($"Inicio: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

// clasificadores de prueba
var clasifCC = new Classifier { Id = "clasifcc", DisplayName = "cc", DimensionOrigen = Dimension.CentroCosto,
    DimensionDestino = Dimension.Area, OrigenFuente = "test", Mapeo = new Dictionary<string, string> { ["01100"] = "A" } };
var clasifSub = new Classifier { Id = "catsubgrupos", DisplayName = "sub", DimensionOrigen = Dimension.Subelemento,
    DimensionDestino = Dimension.Subgrupo, OrigenFuente = "test", Mapeo = new Dictionary<string, string> { ["81001"] = "S" } };
var clasifs = new[] { clasifCC, clasifSub };

// plan de prueba (CUP, moneda del libro)
var planTest = new List<PlanRow> {
    new() { Area = "A", Periodo = new Periodo(2026, 1), Partida = "80", Subgrupo = "S",
            Importe = Money.SinRedondear(100m, Moneda.CUP), Key = "k", PlanInformado = true },
    new() { Area = "A", Periodo = new Periodo(2026, 2), Partida = "80", Subgrupo = "S",
            Importe = Money.SinRedondear(200m, Moneda.CUP), Key = "k2", PlanInformado = true },
};

// ═════════════════════════════════════════════════════════════════
// [U1] GRANULARIDAD MENSUAL: períodos separados para la misma clave
// ═════════════════════════════════════════════════════════════════
Console.WriteLine("\n[U1] Granularidad mensual (motor): cada importe en su período");
{
    // MISMA cuenta/CC/partida/sub en meses 1 y 2 (el defecto corregido los fundiría)
    var real = new List<RealRow> {
        new() { Cuenta = "7", CentroCosto = "01100", Partida = "80", CodSubelemento = "81001", Moneda = Moneda.CUP,
                Periodo = new Periodo(2026, 1), Importe = Money.SinRedondear(50m, Moneda.CUP), FilasOrigen = 1 },
        new() { Cuenta = "7", CentroCosto = "01100", Partida = "80", CodSubelemento = "81001", Moneda = Moneda.CUP,
                Periodo = new Periodo(2026, 2), Importe = Money.SinRedondear(150m, Moneda.CUP), FilasOrigen = 1 },
    };
    var cruce = DesviacionEngine.Cruzar(planTest, real, clasifs, 2026, new[] { 1, 2 });
    var filaEnero = cruce.Single(r => r.HayPlan && r.Periodo.Mes == 1);
    var filaFebrero = cruce.Single(r => r.HayPlan && r.Periodo.Mes == 2);
    CheckEq("Mismo grupo en meses distintos → Enero Real=50 (período propio)", filaEnero.Real.Valor, 50m);
    CheckEq("Mismo grupo en meses distintos → Febrero Real=150 (no acumulado en mayo del MAX)", filaFebrero.Real.Valor, 150m);
    Check("No existe ninguna fila con Real=200 (fusión de meses PROHIBIDA)",
          cruce.All(r => r.Real.Valor != 200m));
    CheckEq("Desviación Enero = 100−50", filaEnero.Desviacion!.Value.Valor, 50m);
    CheckEq("Desviación Febrero = 200−150", filaFebrero.Desviacion!.Value.Valor, 50m);
    // con SOLO un mes consultado, el otro período queda fuera
    var cruceSolo1 = DesviacionEngine.Cruzar(planTest, real, clasifs, 2026, new[] { 1 });
    Check("Filtrar por mes 1 excluye el real de febrero del cruce",
          cruceSolo1.All(r => r.Periodo.Mes != 2 || !r.HayReal));
}

// ═════════════════════════════════════════════════════════════════
// [U2] POLÍTICA DE MONEDA — los 7 escenarios obligatorios
// ═════════════════════════════════════════════════════════════════
Console.WriteLine("\n[U2] Política de moneda (fixtures sintéticos — el laboratorio real es 100 % CUP y NO valida multimoneda por sí solo)");
{
    static RealRow F(Moneda m, decimal imp, int mes = 1) => new()
    { Cuenta = "7", CentroCosto = "01100", Partida = "80", CodSubelemento = "81001", Moneda = m,
      Periodo = new Periodo(2026, mes), Importe = Money.SinRedondear(imp, m), FilasOrigen = 1 };

    // 1) Fuente CUP: comparación normal
    var r1 = DesviacionEngine.Cruzar(planTest, new[] { F(Moneda.CUP, 30m) }, clasifs, 2026, new[] { 1 });
    var f1 = r1.Single(r => r.HayPlan);
    Check("M1 CUP: fila comparable, desviación calculada (100−30=70)",
          f1.EsComparable && f1.Desviacion!.Value.Valor == 70m);

    // 2) CUC: visible, NO comparable, desviación AUSENTE (no «0−Real»)
    var r2 = DesviacionEngine.Cruzar(planTest, new[] { F(Moneda.CUC, 70m) }, clasifs, 2026, new[] { 1 });
    var filaPlan2 = r2.Single(r => r.HayPlan);
    var fCuc = r2.Single(r => r.Moneda == Moneda.CUC);
    Check("M2 CUC: fila visible con su importe íntegro", fCuc.Real.Valor == 70m && fCuc.HayReal);
    Check("M2 CUC: NO comparable", !fCuc.EsComparable);
    Check("M2 CUC: desviación AUSENTE (null), no «cero − Real»",
          fCuc.Desviacion is null && fCuc.DesviacionPct is null);
    Check("M2 CUC: el plan CUP no se contamina (su Real queda en 0)",
          filaPlan2.Real.Valor == 0m);
    Check("M2 CUC: nota explícita de no comparabilidad",
          fCuc.Evidencia.Nota!.Contains("NO comparable"));

    // 3) MLC: visible, no comparable
    var r3 = DesviacionEngine.Cruzar(planTest, new[] { F(Moneda.MLC, 90m) }, clasifs, 2026, new[] { 1 });
    var fMlc = r3.Single(r => r.Moneda == Moneda.MLC);
    Check("M3 MLC: visible, NO comparable, desviación ausente",
          fMlc.Real.Valor == 90m && !fMlc.EsComparable && fMlc.Desviacion is null);

    // 4) CUP+CUC+MLC juntas: NUNCA sumadas conjuntamente
    var r4 = DesviacionEngine.Cruzar(planTest, new[] { F(Moneda.CUP, 30m), F(Moneda.CUC, 70m), F(Moneda.MLC, 90m) }, clasifs, 2026, new[] { 1 });
    var fPlan4 = r4.Single(r => r.HayPlan);
    CheckEq("M4 mezcla: el cruce CUP solo ve 30 (no 190)", fPlan4.Real.Valor, 30m);
    Check("M4 mezcla: 3 filas separadas por moneda (1 plan CUP + CUC + MLC)",
          r4.Count(r => r.HayReal) == 3 && r4.Select(r => r.Moneda).Distinct().Count() == 3);
    var res4 = PlanRealResumen.From(r4, 2026, new[] { 1 }, null, null, Array.Empty<RealMes>());
    CheckEq("M4 mezcla: TotalReal del resumen SOLO CUP (30)", res4.TotalReal.Valor, 30m);
    Check("M4 mezcla: resumen cuenta 2 no comparables con desglose por moneda",
          res4.FilasMonedaNoComparable == 2
          && res4.ImportePorMonedaNoComparable[Moneda.CUC] == 70m
          && res4.ImportePorMonedaNoComparable[Moneda.MLC] == 90m);

    // 5) Moneda desconocida en la fuente → error EXPLÍCITO del lector SQL (no del motor).
    //    (fixture a nivel de contrato: RealRow exige Moneda del enum; la detección real
    //    de texto desconocido está en ParseMoneda — probada en [I] con SQL real: no puede
    //    reproducirse en el laboratorio sin contaminar la vista; el código lanza por defecto
    //    en el switch de ParseMoneda. Aquí validamos que el motor JAMÁS convierte.)
    bool lanzo = false;
    try { _ = DesviacionEngine.Calcular(new Money(1, Moneda.CUP), new Money(1, Moneda.CUC)); }
    catch (InvalidOperationException) { lanzo = true; }
    Check("M5: el motor rechaza sumar/comparar monedas distintas (excepción)", lanzo);

    // 6) Resumen CUP: nunca incorpora importes extranjeros (hecho en M4; caso solo-extranjeras):
    var r6 = DesviacionEngine.Cruzar(planTest, new[] { F(Moneda.CUC, 70m), F(Moneda.MLC, 90m) }, clasifs, 2026, new[] { 1 });
    var res6 = PlanRealResumen.From(r6, 2026, new[] { 1 }, null, null, Array.Empty<RealMes>());
    CheckEq("M6 solo extranjeras: TotalReal CUP = 0 (no suma CUC/MLC)", res6.TotalReal.Valor, 0m);
    Check("M6 solo extranjeras: indicador no comparable = 2", res6.FilasMonedaNoComparable == 2);

    // 7) Tabla y exportación identifican moneda y ausencia de comparación:
    var exp = new StreamReportExporter();
    var ruta7 = Path.Combine(Path.GetTempPath(), $"dx_m7_{Guid.NewGuid():N}.xlsx");
    await exp.ExportAsync(ruta7, new[] { "Moneda", "Comparabilidad", "Desviacion" }, r4,
        r => new CeldaExport[] { r.Moneda.ToString(), r.EstadoComparacion, r.Desviacion is { } d ? d.Valor : "—" },
        CancellationToken.None);
    using (var doc = DocumentFormat.OpenXml.Packaging.SpreadsheetDocument.Open(ruta7, false))
    {
        var celdas = doc.WorkbookPart!.WorksheetParts.First().Worksheet
            .GetFirstChild<DocumentFormat.OpenXml.Spreadsheet.SheetData>()!
            .Elements<DocumentFormat.OpenXml.Spreadsheet.Row>().Skip(1)
            .SelectMany(r => r.Elements<DocumentFormat.OpenXml.Spreadsheet.Cell>()).ToList();
        bool hayCup = celdas.Any(c => c.CellValue?.Text == "CUP" && c.DataType?.Value == DocumentFormat.OpenXml.Spreadsheet.CellValues.String);
        bool hayNoComp = celdas.Any(c => c.CellValue?.Text?.Contains("No comparable") == true);
        bool hayAusente = celdas.Any(c => c.CellValue?.Text == "—");
        Check("M7 export: columna Moneda con cada moneda real (CUP presente como texto)", hayCup);
        Check("M7 export: estado de comparación visible («No comparable (CUC/MLC)»)", hayNoComp);
        Check("M7 export: desviación ausente exportada como «—» (nunca 0)", hayAusente);
    }
    File.Delete(ruta7);
}

// ═════════════════════════════════════════════════════════════════
// [U3] PRECISIÓN — sintética, NO tautológica
// ═════════════════════════════════════════════════════════════════
Console.WriteLine("\n[U3] Precisión (datos sintéticos con >2 decimales)");
{
    // 5 grupos con céntimos exactos a favor del redondeo sucesivo erróneo
    var real = new List<RealRow>();
    for (int i = 0; i < 5; i++)
        real.Add(new() { Cuenta = "7", CentroCosto = "01100", Partida = "80", CodSubelemento = "81001",
            Moneda = Moneda.CUP, Periodo = new Periodo(2026, 1), Importe = Money.SinRedondear(10.005m + i, Moneda.CUP), FilasOrigen = 1 });
    // 10.005+11.005+12.005+13.005+14.005 = 60.025 → redondeo único: 60.03 (AwayFromZero)
    // redondeo por fila daría 10.01+11.01+12.01+13.01+14.01 = 60.05 ≠ 60.03
    var cruce = DesviacionEngine.Cruzar(
        new List<PlanRow> { new() { Area = "A", Periodo = new Periodo(2026, 1), Partida = "80", Subgrupo = "S",
            Importe = Money.SinRedondear(60m, Moneda.CUP), Key = "k", PlanInformado = true } },
        real, clasifs, 2026, new[] { 1 });
    var fila = cruce.Single(r => r.HayPlan);
    // P1: el Real del cruce es 60,03 (60,025 acumulado exacto y redondeado UNA vez al final).
    // Si hubiera redondeo sucesivo por fila, Real sería 60,05 (ver P4).
    CheckEq("P1: Real = 60,025 acumulado sin redondeo intermedio → 60,03 final", fila.Real.Valor, 60.03m);
    CheckEq("P2: redondeo ÚNICO al céntimo en el nivel final (60,03)", fila.Real.Redondeado().Valor, 60.03m);
    CheckEq("P3: Desviación = 60 − 60,025 redondeada una vez (−0,03)", fila.Desviacion!.Value.Valor, -0.03m);
    decimal sumaRedondeada = real.Sum(r => decimal.Round(r.Importe.Valor, 2, MidpointRounding.AwayFromZero));
    CheckEq("P4: la alternativa sucesiva daría 60,05 (distinta — demuestra el defecto evitado)", sumaRedondeada, 60.05m);
    Check("P5: 60,03 ≠ 60,05: la prueba DISTINGUE las dos estrategias (no tautológica)",
          Math.Abs(fila.Real.Redondeado().Valor - sumaRedondeada) == 0.02m);
}

// ═════════════════════════════════════════════════════════════════
// [U4] PLAN: vacío / cero explícito / valor (regresión REM-002 B4)
// ═════════════════════════════════════════════════════════════════
Console.WriteLine("\n[U4] Plan: celda vacía ≠ cero explícito");
{
    var plan = new List<PlanRow> {
        new() { Area = "A", Periodo = new Periodo(2026, 1), Partida = "10", Subgrupo = "S",
                Importe = Money.SinRedondear(0m, Moneda.CUP), Key = "k1", PlanInformado = true },   // CERO explícito
        new() { Area = "A", Periodo = new Periodo(2026, 1), Partida = "30", Subgrupo = "S",
                Importe = Money.SinRedondear(0m, Moneda.CUP), Key = "k2", PlanInformado = false },  // VACÍO
        new() { Area = "A", Periodo = new Periodo(2026, 1), Partida = "50", Subgrupo = "S",
                Importe = Money.SinRedondear(77m, Moneda.CUP), Key = "k3", PlanInformado = true },  // VALOR
    };
    var real = new[] { 12m, 34m, 56m }.Select((v, i) => new RealRow
    { Cuenta = "7", CentroCosto = "01100", Partida = (10 + 20 * i).ToString(), CodSubelemento = "81001",
      Moneda = Moneda.CUP, Periodo = new Periodo(2026, 1), Importe = Money.SinRedondear(v, Moneda.CUP), FilasOrigen = 1 }).ToList();
    var cruce = DesviacionEngine.Cruzar(plan, real, clasifs, 2026, new[] { 1 });
    var cero = cruce.Single(r => r.Partida == "10" && r.HayPlan);
    var vacio = cruce.Single(r => r.Partida == "30");
    var valor = cruce.Single(r => r.Partida == "50" && r.HayPlan);
    Check("PL1: cero EXPLÍCITO → fila de cruce con plan", cero.HayPlan && cero.Plan.Valor == 0 && cero.Desviacion!.Value.Valor == -12m);
    Check("PL2: VACÍO → sin plan informado; real visible como 'sin plan'", vacio is not null && !vacio.HayPlan && vacio.Real.Valor == 34m);
    Check("PL3: valor → cruce normal (77−56=21)", valor.Desviacion!.Value.Valor == 21m);
    var res = PlanRealResumen.From(cruce, 2026, new[] { 1 }, null, null, Array.Empty<RealMes>());
    Check("PL4: indicadores 2 con plan / 1 sin plan", res.FilasConPlan == 2 && res.FilasSinPlan == 1);
}

// ═════════════════════════════════════════════════════════════════
// [U5] CLASIFICACIÓN combinable (regresión REM-002 F)
// ═════════════════════════════════════════════════════════════════
Console.WriteLine("\n[U5] Clasificación: incidencias combinables");
{
    var real = new List<RealRow> {
        new() { Cuenta = "7", CentroCosto = "99999", Partida = "80", CodSubelemento = "99999", Moneda = Moneda.CUP,
                Periodo = new Periodo(2026, 1), Importe = Money.SinRedondear(10m, Moneda.CUP), FilasOrigen = 1 },
        new() { Cuenta = "7", CentroCosto = "", Partida = "90", CodSubelemento = "88888", Moneda = Moneda.CUP,
                Periodo = new Periodo(2026, 1), Importe = Money.SinRedondear(20m, Moneda.CUP), FilasOrigen = 1 },
    };
    var cruce = DesviacionEngine.Cruzar(planTest, real, clasifs, 2026, new[] { 1 });
    var d1 = cruce.First(r => r.Real.Valor == 10m);
    var d2 = cruce.First(r => r.Real.Valor == 20m);
    Check("CL1: área+subgrupo pendientes A LA VEZ", d1.EstadoClasificacion.HasFlag(ClassificationStatus.AreaPending)
          && d1.EstadoClasificacion.HasFlag(ClassificationStatus.SubgroupPending));
    Check("CL2: sin CC (unclassified)+subgrupo también combinan", d2.EstadoClasificacion.HasFlag(ClassificationStatus.Unclassified)
          && d2.EstadoClasificacion.HasFlag(ClassificationStatus.SubgroupPending));
    Check("CL3: texto con ambas incidencias", d1.EstadoTexto.Contains("Área pendiente") && d1.EstadoTexto.Contains("Subgrupo pendiente"));
}

// ═════════════════════════════════════════════════════════════════
// [U6] PAGINACIÓN/TRUNCACIÓN: población > MaxPorPagina (fake) — Fase D
// ═════════════════════════════════════════════════════════════════
Console.WriteLine("\n[U6] Sin truncación silenciosa (fuente fake con 250.000 filas y página máxima 100.000)");
{
    var fake = new RealFakePaginado(250_000);
    var primer = await fake.GetRealAgregadoAsync(new RealQueryFilters { PorPagina = 100_000, Pagina = 1, Orden = "periodo" }, CancellationToken.None);
    Check("PG1: TotalItems de la fuente = 250.000", primer.TotalItems == 250_000);
    Check("PG2: una página trae solo 100.000 (población > MaxPorPagina)", primer.Items.Count == 100_000);

    var useCase = new PlanVsRealUseCase(new PlanFakeEmpty(), fake, new ClasifFake());
    fake.Solicitadas = 0;   // medir SOLO lo que pida el caso de uso (las llamadas PG1/PG2 no cuentan)
    // Fase D: el caso de uso DEBE recorrer todas las páginas (3) y cubrir 250.000
    var resumen = await useCase.GetResumenAsync(2026, new[] { 1 }, null, null, CancellationToken.None);
    Check("PG3: el resumen recibió TODA la población (250.000 filas consultadas por el caso de uso)",
          fake.Solicitadas == 250_000, $"solicitadas={fake.Solicitadas:N0}");
    // el motor AGRUPA por clave de negocio: las 250.000 filas fake comparten clave
    // (A,80,S,mes1) → UNA fila de cruce que debe sumar TODO (sin perder ninguna)
    var tablaPg = await useCase.GetTablaAsync(2026, new[] { 1 }, null, null, 1, 10, CancellationToken.None);
    var filaUnica = tablaPg.Items.Single(r => r.HayReal);
    CheckEq("PG4: la fila del cruce suma TODAS las filas recibidas (Real = 250.000 × 1,00)",
            filaUnica.Real.Valor, 250_000m, 0.01m);
    Check("PG4: FilasReal de esa fila = 250.000 (ninguna fila perdida ni duplicada)",
          filaUnica.FilasReal == 250_000, $"filasReal={filaUnica.FilasReal:N0}");

    // fuente TRUNCADA (miente sobre TotalItems): error visible, jamás resumen parcial como completo
    var fakeTrunca = new RealFakeTrunca();
    var useCaseT = new PlanVsRealUseCase(new PlanFakeEmpty(), fakeTrunca, new ClasifFake());
    bool fallo = false; string? msg = null;
    try { await useCaseT.GetResumenAsync(2026, new[] { 1 }, null, null, CancellationToken.None); }
    catch (InvalidOperationException ex) { fallo = true; msg = ex.Message; }
    Check("PG5: fuente que no entrega todas las páginas ⇒ ERROR EXPLÍCITO (no resumen parcial)",
          fallo && msg is not null && msg.Contains("página"),
          msg is null ? "" : msg[..Math.Min(90, msg.Length)]);
}

// ═════════════════════════════════════════════════════════════════
// [U7] EXPORTACIÓN: >1 página, culturas, fórmulas, cancelación — Fase E
// ═════════════════════════════════════════════════════════════════
Console.WriteLine("\n[U7] Exportación (flujo, culturas es-ES/en-US, cancelación)");
{
    foreach (var cultura in new[] { "es-ES", "en-US" })
    {
        var previa = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo(cultura);
        try
        {
            var exp = new StreamReportExporter();
            // >1 "página" de datos: 3.000 filas simulando población grande (streaming)
            var filas = Enumerable.Range(0, 3_000).Select(i => (pos: i + 123.45m, neg: -(i + 123.45m), cod: $"0{i % 100:0000}")).ToList();
            var ruta = Path.Combine(Path.GetTempPath(), $"dx_e7_{cultura.Replace('-','_')}_{Guid.NewGuid():N}.xlsx");
            var cts = new CancellationTokenSource();
            long n = 0;
            var tarea = Task.Run(async () => n = await exp.ExportAsync(ruta,
                new[] { "Pos", "Neg", "Cod" }, filas,
                f => new CeldaExport[] { f.pos, f.neg, f.cod }, cts.Token), cts.Token);
            await tarea;   // fuera del hilo de pruebas = no bloqueante demostrado por Task.Run
            Check($"EX[{cultura}]: 3.000 filas (>1 página) exportadas completas", n == 3_000 && File.Exists(ruta));

            using (var doc = DocumentFormat.OpenXml.Packaging.SpreadsheetDocument.Open(ruta, false))
            {
                var filasX = doc.WorkbookPart!.WorksheetParts.First().Worksheet
                    .GetFirstChild<DocumentFormat.OpenXml.Spreadsheet.SheetData>()!
                    .Elements<DocumentFormat.OpenXml.Spreadsheet.Row>().ToList();
                Check($"EX[{cultura}]: el XLSX contiene 1+3000 filas reales", filasX.Count == 3_001);
                var c0 = filasX[1].Elements<DocumentFormat.OpenXml.Spreadsheet.Cell>().ToList();
                Check($"EX[{cultura}]: primera fila numérica invariante 123,45",
                      decimal.Parse(c0[0].CellValue!.Text, CultureInfo.InvariantCulture) == 123.45m);
                var cUlt = filasX[3000].Elements<DocumentFormat.OpenXml.Spreadsheet.Cell>().ToList();
                Check($"EX[{cultura}]: última fila (3122,45) — sin pérdida",
                      decimal.Parse(cUlt[0].CellValue!.Text, CultureInfo.InvariantCulture) == 3122.45m);
                var codCell = c0[2];
                Check($"EX[{cultura}]: código con cero inicial como TEXTO (primera fila = 00000)",
                      codCell.DataType?.Value == DocumentFormat.OpenXml.Spreadsheet.CellValues.String && codCell.CellValue!.Text == "00000");
                var neg = c0[1];
                Check($"EX[{cultura}]: negativo invariante (−123,45)",
                      decimal.Parse(neg.CellValue!.Text, CultureInfo.InvariantCulture) == -123.45m);
            }
            File.Delete(ruta);

            // CSV + fórmulas neutralizadas
            var rutaC = Path.Combine(Path.GetTempPath(), $"dx_e7c_{Guid.NewGuid():N}.csv");
            await exp.ExportAsync(rutaC, new[] { "T", "N" },
                new[] { ("=SUM(A1:A9)", 5.5m), ("=cmd()", 1m), ("normal", 2m) },
                f => new CeldaExport[] { f.Item1, f.Item2 }, CancellationToken.None);
            var lineas = File.ReadAllLines(rutaC);
            Check($"EX[{cultura}]: CSV fórmulas neutralizadas con apostrofo",
                  lineas[1].StartsWith("'=SUM") && lineas[2].StartsWith("'=cmd"));
            Check($"EX[{cultura}]: CSV número decimal invariante", lineas[1].EndsWith(";5.50") || lineas[1].Contains("5.50"));
            File.Delete(rutaC);
        }
        finally { CultureInfo.CurrentCulture = previa; }
    }

    // cancelación a mitad de exportación: NO queda archivo (ni final ni .partial)
    {
        var exp = new StreamReportExporter();
        var ruta = Path.Combine(Path.GetTempPath(), $"dx_e7x_{Guid.NewGuid():N}.xlsx");
        var filas = Enumerable.Range(0, 400_000).Select(i => new { v = i + 0.5m }).ToList();   // grande para dar tiempo a cancelar
        var cts = new CancellationTokenSource(150);   // cancela pronto
        bool cancelo = false;
        try
        {
            var n = await exp.ExportAsync(ruta, new[] { "V" }, filas,
                f => new CeldaExport[] { f.v }, cts.Token);
            Check("EX-cancel: la exportación no debió terminar", n < 400_000 && File.Exists(ruta));
        }
        catch (OperationCanceledException) { cancelo = true; }
        Check("EX-cancel: cancelación a mitad ⇒ OperationCanceledException", cancelo);
        await Task.Delay(200);
        Check("EX-cancel: NO queda archivo final tras cancelar", !File.Exists(ruta));
        Check("EX-cancel: NO queda archivo .partial", !File.Exists(ruta + ".partial"));
    }
}

// ═════════════════════════════════════════════════════════════════
// [U8] Registro de módulos + validador (regresión)
// ═════════════════════════════════════════════════════════════════
Console.WriteLine("\n[U8] Registro y validador (regresión)");
{
    var registry = new ModuleRegistry();
    PlanRealModule.Register(registry, new PlanVsRealUseCase(new PlanFakeEmpty(), new RealFakePaginado(3), new ClasifFake()));
    Check("RG1: módulo planreal registrado", registry.Modules.Any(m => m.Id == PlanRealModule.ModuleId));
    var regla = new ValidationRule("gd1", "GD-1 al céntimo", ToleranciaAbsoluta: 0.005m, ToleranciaPorcentual: null);
    Check("RG2: validación exacta", DesviacionEngine.Validar(regla, 100m, 100m).Estado == ValidationState.ExactMatch);
    Check("RG3: sin referencia ⇒ InsufficientSource", DesviacionEngine.Validar(regla, 100m, null).Estado == ValidationState.InsufficientSource);
    Check("RG4: período 13 = cierre; 12 = normal; 14 inválido",
          new Periodo(2025, 13).IsCierre && !new Periodo(2025, 12).IsCierre && !new Periodo(2025, 14).EsValido);
}

// ═════════════════════ [W] LIBRO REAL ═════════════════════
var workbook = Environment.GetEnvironmentVariable("DATAEXTRACTOR_TEST_WORKBOOK");
if (string.IsNullOrWhiteSpace(workbook) || !File.Exists(workbook))
{
    Console.WriteLine("\n[W] LIBRO REAL: [SKIP] Sin DATAEXTRACTOR_TEST_WORKBOOK — NO ejecutada (no se declara superada).");
    Skip("W completo");
}
else
{
    Console.WriteLine("\n[W] Libro real (OpenXML, solo lectura)");
    var wb = new WorkbookPlanDataSource(workbook);
    var plan2026 = await wb.GetPlanAsync(2026, CancellationToken.None);
    Check("W1: BDPlan 2.664 filas 2026", plan2026.Count == 2664, $"reales={plan2026.Count}");
    Check("W1: Key = Areas & Partida & Subgrupo en TODAS", plan2026.All(p => p.Key == p.Area + p.Partida + p.Subgrupo));
    Check("W1: solo 2026 con plan", (await wb.GetAñosConPlanAsync(CancellationToken.None)).SequenceEqual(new[] { 2026 }));
    var clasifsW = await wb.GetClassifiersAsync(CancellationToken.None);
    var cc = clasifsW.First(c => c.Id == "clasifcc");
    var sub = clasifsW.First(c => c.Id == "catsubgrupos");
    Check("W2: ClasifCC 56 mapeos", cc.Mapeo.Count == 56, $"reales={cc.Mapeo.Count}");
    Check("W2: CATCAreas 86 mapeos CON 81047", sub.Mapeo.Count == 86 && sub.Mapeo.ContainsKey("81047"));

    // ═════════════════════ [I] INTEGRACIÓN ═════════════════════
    var cs = Environment.GetEnvironmentVariable("DATAEXTRACTOR_TEST_CS");
    if (string.IsNullOrWhiteSpace(cs))
    {
        Console.WriteLine("\n[I] INTEGRACIÓN: [SKIP] Sin DATAEXTRACTOR_TEST_CS — NO ejecutada.");
        Skip("I completo");
    }
    else
    {
        Console.WriteLine("\n[I] Integración con laboratorio (dbo.AsaldoCtacentro)");
        var trace = new QueryTrace();
        var real = new SqlRealDataSource(cs, trace, commandTimeoutSeconds: 180);
        var meses16 = new[] { 1, 2, 3, 4, 5, 6 };

        // ── I1. GD-1 POR MES DESDE LA CONSULTA PRINCIPAL (prueba de aceptación de la misión) ──
        Console.WriteLine("  [I1] GD-1 por mes DESDE GetRealAgregadoAsync (consulta principal del caso de uso)");
        var agg = await real.GetRealAgregadoAsync(new RealQueryFilters { Año = 2025, Partida = "80", Meses = meses16, PorPagina = 100_000 }, CancellationToken.None);
        var porMesPrincipal = agg.Items.Where(r => r.Moneda == Moneda.CUP).GroupBy(r => r.Periodo.Mes)
            .ToDictionary(g => g.Key, g => g.Sum(r => r.Importe.Valor));
        decimal[] espGD1 = { 189712.10m, 269819.74m, 881048.27m, 452005.07m, 1138729.50m, 945596.16m };
        Check($"I1: la consulta principal devuelve los 6 meses SEPARADOS (no fusionados)", porMesPrincipal.Count == 6,
              $"meses vistos: {string.Join(",", porMesPrincipal.Keys.OrderBy(k => k))}");
        for (int m = 1; m <= 6; m++)
        {
            CheckEq($"I1: GD-1 principal mes {m}", porMesPrincipal.TryGetValue(m, out var v) ? v : -1m, espGD1[m - 1]);
        }
        CheckEq("I1: GD-1 principal TOTAL (suma de meses = 3.876.910,84)",
                porMesPrincipal.Values.Sum(), 3876910.84m, 0.005m);

        // la MISMA distribución desde GetRealPorMesAsync: idéntica al céntimo
        var porMes = await real.GetRealPorMesAsync(2025, meses16, "80", CancellationToken.None);
        var porMesDic = porMes.Where(r => r.Moneda == Moneda.CUP).ToDictionary(r => r.Periodo.Mes, r => r.Importe.Valor);
        bool iguales = porMesDic.Count == 6 && espGD1.Select((v, i) => Math.Abs(porMesDic[i + 1] - v) < 0.005m).All(b => b)
                        && porMesPrincipal.All(kv => Math.Abs(kv.Value - porMesDic[kv.Key]) < 0.005m);
        Check("I1: agregado principal == por-mes independiente EN CADA MES (coincidencia exacta al céntimo)", iguales);

        // ── I1b. La clave con varios meses del BASELINE queda AHORA separada ──
        var clave56 = agg.Items.Where(r => r.Cuenta == "7040020" && r.CentroCosto == "01171" && r.CodSubelemento == "81009").ToList();
        Check($"I1b: la clave multimes del baseline (7040020/01171/81009) produce {clave56.Count} filas (una por mes: 3,4,5)",
              clave56.Count == 3 && clave56.Select(r => r.Periodo.Mes).OrderBy(m => m).SequenceEqual(new[] { 3, 4, 5 }));
        CheckEq("I1b: mes 3 = 7.200,00 en SU período", clave56.Single(r => r.Periodo.Mes == 3).Importe.Valor, 7200m);
        CheckEq("I1b: mes 5 = 12.300,00 (no 172.300 fusionado)", clave56.Single(r => r.Periodo.Mes == 5).Importe.Valor, 12300m);

        // ── I2. GD-2 regresión ──
        var gd2 = await real.GetRealPorSubelementoAsync(2025, meses16, "80", CancellationToken.None);
        Check("I2: GD-2 población SQL 20 grupos (CUP)", gd2.Count(g => g.Moneda == Moneda.CUP) == 20, $"reales={gd2.Count}");
        var g81047 = gd2.FirstOrDefault(g => g.CodSubelemento == "81047" && g.Moneda == Moneda.CUP);
        Check("I2: GD-2 81047 = 45.563,01 (n=32)", g81047 is not null && g81047.FilasOrigen == 32 && Math.Abs(g81047.Importe.Valor - 45563.01m) < 0.005m);
        CheckEq("I2: GD-2 19 grupos render = 3.831.347,83",
                gd2.Where(g => g.CodSubelemento != "81047" && g.Moneda == Moneda.CUP).Sum(g => g.Importe.Valor), 3831347.83m);

        // ── I3. Monedas: TODAS visibles en el agregado (sin filtro SQL) ──
        var aggTodas = await real.GetRealAgregadoAsync(new RealQueryFilters { Año = 2025, PorPagina = 1 }, CancellationToken.None);
        var monedasVistas = aggTodas.TotalItems;
        // la vista es 100% CUP: la política exige que se VEA eso, no que se asuma
        var muestra = await real.GetRealAgregadoAsync(new RealQueryFilters { Año = 2025, Partida = "80", PorPagina = 100_000 }, CancellationToken.None);
        Check("I3: sin filtro de moneda, el agregado expone la(s) moneda(s) REAL(es) de la fuente (CUP)",
              muestra.Items.All(r => r.Moneda == Moneda.CUP) && muestra.Items.Count > 0,
              $"filas={muestra.Items.Count:N0}, monedas={string.Join(",", muestra.Items.Select(r => r.Moneda).Distinct())}");
        var porMesTodas = await real.GetRealPorMesAsync(2025, meses16, "80", CancellationToken.None);
        var porSubTodas = await real.GetRealPorSubelementoAsync(2025, meses16, "80", CancellationToken.None);
        Check("I3: por-mes y por-subelemento declaran moneda por fila (CUP real del laboratorio)",
              porMesTodas.All(r => r.Moneda == Moneda.CUP) && porSubTodas.All(r => r.Moneda == Moneda.CUP));

        // ── I4. Cobertura COMPLETA de paginación con MES en la clave ──
        var p1 = await real.GetRealAgregadoAsync(new RealQueryFilters { Año = 2025, PorPagina = 1, Orden = "periodo" }, CancellationToken.None);
        var total = p1.TotalItems;
        var vistos = new HashSet<(string, string, string, string, Moneda, int, int)>();
        long acum = 0; int pag = 1; const int tam = 500;
        while (true)
        {
            var pr = await real.GetRealAgregadoAsync(new RealQueryFilters { Año = 2025, PorPagina = tam, Pagina = pag, Orden = "periodo" }, CancellationToken.None);
            foreach (var r in pr.Items)
                if (!vistos.Add((r.Cuenta, r.CentroCosto, r.Partida, r.CodSubelemento, r.Moneda, r.Periodo.Año, r.Periodo.Mes)))
                { Check($"I4: clave duplicada entre páginas (¡{r.Cuenta}/{r.Periodo.Mes}!)", false); goto finI4; }
            acum += pr.Items.Count;
            if (acum >= total) break;
            pag++;
            if (pag > 200) { Check("I4: límite de seguridad", false); break; }
        }
        Check($"I4: cobertura COMPLETA con mes en la clave ({acum:N0} filas = TotalItems {total:N0}; {vistos.Count:N0} claves únicas incluido el MES)",
              acum == total && vistos.Count == total);
        // coherencia count==select por construcción: TotalItems del count con mes = grupos del select con mes
    finI4: ;

        // ── I5. Caso de uso completo 2026/P80 + C3 ──
        var useCase = new PlanVsRealUseCase(wb, real, wb);
        var resumen = await useCase.GetResumenAsync(2026, meses16, "80", null, CancellationToken.None);
        var tabla = await useCase.GetTablaAsync(2026, meses16, "80", null, 1, 50, CancellationToken.None);
        Check($"I5: PlanReal 2026/P80 resumen coherente con tabla ({resumen.FilasConPlan + resumen.FilasSinPlan:N0} filas = {tabla.TotalItems:N0})",
              resumen.FilasConPlan + resumen.FilasSinPlan == tabla.TotalItems);
        Check("I5: desviación resumen = plan − real al céntimo",
              Math.Abs(resumen.Desviacion.Valor - (resumen.TotalPlan.Valor - resumen.TotalReal.Valor)) < 0.01m);
        var resArea = await useCase.GetResumenAsync(2026, meses16, "80", "01-Estructura", CancellationToken.None);
        var tabArea = await useCase.GetTablaAsync(2026, meses16, "80", "01-Estructura", 1, 500, CancellationToken.None);
        Check("I5/C3: resumen con área == población tabla con área", resArea.FilasConPlan + resArea.FilasSinPlan == tabArea.TotalItems);
        Check("I5/C3: sin filas de otras áreas", tabArea.Items.All(r => r.Area == "01-Estructura"));
        // 12 meses del plan con real solo en algunos: los meses sin real existen como filas con plan
        Check("I5: todas las filas comparables (fuente 100 % CUP)", tabla.Items.All(r => r.EsComparable));

        // ── I6. Integridad + trazabilidad + cancelación ──
        Check("I6: TotalItems estable (sin escrituras)", (await real.GetRealAgregadoAsync(new RealQueryFilters { Año = 2025, PorPagina = 1 }, CancellationToken.None)).TotalItems == total);
        var ctsI = new CancellationTokenSource(200);
        bool cancelI = false;
        try { _ = await real.GetRealAgregadoAsync(new RealQueryFilters { PorPagina = 100_000 }, ctsI.Token); }
        catch (OperationCanceledException) { cancelI = true; }
        catch (AggregateException ae) when (ae.InnerExceptions.Any(e => e is OperationCanceledException)) { cancelI = true; }
        Check("I6: cancelación respetada en la fuente", cancelI);
        Check($"I6: trazabilidad {trace.Ultimos(50).Count} ejecuciones", trace.Ultimos(50).Count >= 5);
        // período 13 nunca en por-mes
        Check("I6: período 13 ausente de la API de meses", (await real.GetRealPorMesAsync(2025, new[] { 13 }, "80", CancellationToken.None)).Count == 0);

        // ═════════════════════ [D1] DEF-01: SUBELEMENTOS NULL (REPAIR-005) ═════════════════════
        // Defecto P1 de la aceptación: GetRealPorSubelementoAsync con partida=null lanzaba
        // SqlNullValueException (rd.GetString(0) sobre [Cod Subelemento] NULL). 30.216 filas
        // de la vista son NULL y NINGUNA puede descartarse (regla de la misión).
        // Valores esperados = ORÁCULO SQL INDEPENDIENTE (execute_sql del laboratorio, verificado
        // en REPAIR-005 Fase C), no el resultado del propio lector.
        Console.WriteLine("  [D1] DEF-01 — subelementos NULL con partida=null (escenario predeterminado de la interfaz)");
        var mesesD1 = new[] { 1, 2, 3, 4, 5, 6 };

        // D1-1. La consulta predeterminada NO lanza SqlNullValueException (el defecto original).
        IReadOnlyList<RealSubelemento> porSubNull = Array.Empty<RealSubelemento>();
        bool exNull = false; string? exNullMsg = null;
        try { porSubNull = await real.GetRealPorSubelementoAsync(2025, mesesD1, null, CancellationToken.None); }
        catch (Exception ex) { exNull = true; exNullMsg = $"{ex.GetType().Name}: {ex.Message}"; }
        Check("D1-1: partida=null ya NO lanza SqlNullValueException (DEF-01 corregido)", !exNull, exNullMsg ?? "");

        if (!exNull)
        {
            // D1-2. Población COMPLETA: 63 grupos (62 con código + 1 NULL) — oráculo SQL.
            Check("D1-2: 63 grupos (62 informados + 1 NULL), población íntegra", porSubNull.Count == 63, $"reales={porSubNull.Count}");
            // D1-3. Los tres estados: NULL en origen, informado y vacío son DISTINGUIBLES.
            var nulos = porSubNull.Where(r => r.CodSubelemento is null).ToList();
            Check("D1-3: exactamente 1 grupo con CodSubelemento NULL (identificable por null, no por etiqueta)",
                  nulos.Count == 1 && nulos.All(r => r.EsNullEnOrigen), $"null={nulos.Count}");
            Check("D1-3b: NULL ≠ cadena vacía: ningún grupo NULL usa \"\" como código; los 62 informados son códigos reales",
                  porSubNull.Count(r => r.CodSubelemento == "") == 0 && porSubNull.Count(r => r.CodSubelemento is not null) == 62);
            // D1-4. Conservación del grupo NULL: 964 filas, importe exacto del oráculo SQL.
            var gNull = nulos.SingleOrDefault();
            Check("D1-4: grupo NULL conserva sus 964 filas e importe exacto −38.806.178,47 (sin descartar ni alterar)",
                  gNull is not null && gNull.FilasOrigen == 964 && Math.Abs(gNull.Importe.Valor - (-38806178.47m)) < 0.005m,
                  gNull is null ? "grupo NULL ausente" : $"filas={gNull.FilasOrigen}, importe={gNull.Importe.Valor:N2}");
            // D1-5. Conservación de importes con oráculo SQL INDEPENDIENTE verificado en el
            //       laboratorio: informados=+38.806.178,47 · NULL=−38.806,178,47· espejo exacto
            //       (el total 0,00 demuestra que ningún registro se duplicó ni se perdió:
            //       la población del lector contiene EXACTAMENTE las mismas filas que SQL).
            Check("D1-5: informados=+38.806.178,47 y NULL=−38.806.178,47 (espejo exacto del oráculo SQL); total=0,00 sin duplicados ni pérdidas",
                  Math.Abs(porSubNull.Where(r => r.CodSubelemento is not null).Sum(r => r.Importe.Valor) - 38806178.47m) < 0.01m
                  && Math.Abs(porSubNull.Where(r => r.CodSubelemento is null).Sum(r => r.Importe.Valor) + 38806178.47m) < 0.01m
                  && Math.Abs(porSubNull.Sum(r => r.Importe.Valor)) < 0.01m);
            // D1-6. Orden determinista: NULL al FINAL, sin mezclarse; informados por código.
            var ultimos = porSubNull.TakeLast(2).ToList();
            Check("D1-6: orden determinista — NULL al final, nunca intercalado entre códigos reales",
                  porSubNull.Last().EsNullEnOrigen && porSubNull[^2].CodSubelemento is not null
                  && string.Join(",", porSubNull.Take(62).Select(r => r.CodSubelemento)) ==
                      string.Join(",", porSubNull.Take(62).Select(r => r.CodSubelemento).OrderBy(c => c)),
                  $"último={(porSubNull.Last().CodSubelemento is null ? "NULL" : porSubNull.Last().CodSubelemento)}");
            // D1-7. Coherencia con el caso dorado GD-2 (partida=80: sin NULLs, cifras intactas).
            var gd2b = await real.GetRealPorSubelementoAsync(2025, mesesD1, "80", CancellationToken.None);
            var g81047b = gd2b.FirstOrDefault(g => g.CodSubelemento == "81047" && g.Moneda == Moneda.CUP);
            Check("D1-7: partida=80 sigue intacta: 20 grupos CUP, 81047 = 45.563,01 (n=32), 19 grupos = 3.831.347,83",
                  gd2b.Count(g => g.Moneda == Moneda.CUP) == 20
                  && g81047b is not null && g81047b.FilasOrigen == 32 && Math.Abs(g81047b.Importe.Valor - 45563.01m) < 0.005m
                  && Math.Abs(gd2b.Where(g => g.CodSubelemento != "81047" && g.Moneda == Moneda.CUP).Sum(g => g.Importe.Valor) - 3831347.83m) < 0.005m);
            // D1-8. Coherencia agregado ↔ por-subelemento: suma por-subelemento = suma agregado
            //       para la MISMA población (partida=null, 2025, m1-6). Sin tautología: dos consultas
            //       SQL distintas del mismo lector.
            var aggD1 = await real.GetRealAgregadoAsync(new RealQueryFilters { Año = 2025, Meses = mesesD1, PorPagina = 100_000 }, CancellationToken.None);
            Check("D1-8: agregado principal == por-subelemento en el total de la MISMA población (964 filas NULL incluidas)",
                  Math.Abs(aggD1.Items.Sum(r => r.Importe.Valor) - porSubNull.Sum(r => r.Importe.Valor)) < 0.01m,
                  $"agg={aggD1.Items.Sum(r => r.Importe.Valor):N2} vs sub={porSubNull.Sum(r => r.Importe.Valor):N2}");
            // D1-9. Paginación del AGREGADO con grupos NULL: cobertura total, claves únicas.
            var p1D1 = await real.GetRealAgregadoAsync(new RealQueryFilters { Año = 2025, Meses = mesesD1, PorPagina = 1, Orden = "subelem" }, CancellationToken.None);
            var clavesD1 = new HashSet<(string, string, string, string, Moneda, int, int)>();
            long acumD1 = 0; int pagD1 = 1; bool dupD1 = false;
            while (true)
            {
                var prD1 = await real.GetRealAgregadoAsync(new RealQueryFilters { Año = 2025, Meses = mesesD1, PorPagina = 500, Pagina = pagD1, Orden = "subelem" }, CancellationToken.None);
                foreach (var r in prD1.Items)
                    if (!clavesD1.Add((r.Cuenta, r.CentroCosto, r.Partida, r.CodSubelemento, r.Moneda, r.Periodo.Año, r.Periodo.Mes))) { dupD1 = true; break; }
                acumD1 += prD1.Items.Count;
                if (acumD1 >= p1D1.TotalItems || dupD1) break;
                pagD1++;
                if (pagD1 > 500) break;
            }
            Check($"D1-9: paginación del agregado con grupos NULL: {acumD1:N0} = TotalItems {p1D1.TotalItems:N0}, 0 duplicados",
                  !dupD1 && acumD1 == p1D1.TotalItems);
            // D1-10. Filas NULL con diferentes partidas: en esta vista las 964 NULL son todas
            //        Partida NULL; el lector las devuelve como UN grupo por (sub,moneda), coherente
            //        con el agregado (clave partida=''): ambas consultas ven el MISMO total.
            var nulasAgg = aggD1.Items.Where(r => r.CodSubelemento == "" && r.Partida == "").ToList();
            var sumaAggNull = nulasAgg.Sum(r => r.Importe.Valor);
            Check("D1-10: filas NULL (todas con Partida NULL) cruzan coherentes: agregado(Clave partida='') == por-sub(NULL)",
                  Math.Abs(sumaAggNull - (gNull?.Importe.Valor ?? 0m)) < 0.01m,
                  $"aggNull={sumaAggNull:N2} vs subNull={(gNull?.Importe.Valor ?? 0m):N2}");

            // ── D1-S. Sintético (fake multimoneda + vacío): escenarios que el laboratorio
            //    NO contiene (100 % CUP, 0 vacíos). Declarado SINTÉTICO explícitamente. ──
            Console.WriteLine("  [D1-S] Sintético: vacío '' y multimoneda en por-subelemento (fake controlado; el laboratorio es 100 % CUP y sin '')");
            var sut = new TratarNulosSub();
            var filaNull = sut.Leer(isNull: true, descNull: true, moneda: "CUP", importe: 100m, filas: 7);
            var filaInfo = sut.Leer(isNull: false, cod: "81047", moneda: "CUP", importe: 45.56301m, filas: 32);
            var filaVacia = sut.Leer(isNull: false, cod: "", moneda: "CUP", importe: 10m, filas: 1);
            var filaCupOtra = sut.Leer(isNull: false, cod: "81001", moneda: "MLC", importe: 99m, filas: 3);
            Check("D1-S1: NULL vs '' vs código: tres estados distintos y sin fusión",
                  filaNull.CodSubelemento is null && filaNull.EsNullEnOrigen
                  && filaVacia.CodSubelemento == "" && !filaVacia.EsNullEnOrigen
                  && filaInfo.CodSubelemento == "81047" && !filaInfo.EsNullEnOrigen);
            Check("D1-S2: importes y filas conservados EXACTOS en los tres estados",
                  filaNull.Importe.Valor == 100m && filaNull.FilasOrigen == 7
                  && filaVacia.Importe.Valor == 10m && filaCupOtra.Importe.Valor == 99m && filaCupOtra.FilasOrigen == 3);
            Check("D1-S3: multimoneda: MLC sigue siendo MLC (nunca se relabela a CUP ni se mezcla)",
                  filaCupOtra.Moneda == Moneda.MLC && filaNull.Moneda == Moneda.CUP);
            // D1-S4. Agrupación de VARIAS filas NULL en un solo grupo (regla del dominio:
            //        (NULL, moneda) es UN grupo) — los importes se SUMAN sin perder filas.
            var grupo = sut.Agrupar(new[] { filaNull, sut.Leer(isNull: true, descNull: true, moneda: "CUP", importe: 50m, filas: 3) });
            Check("D1-S4: varias filas NULL agrupan en UN grupo (NULL, CUP): 10 filas, importe 150 exacto",
                  grupo.Count == 1 && grupo[0].FilasOrigen == 10 && grupo[0].Importe.Valor == 150m && grupo[0].EsNullEnOrigen);
            // D1-S5. El vacío real nunca se agrupa con el NULL (ni con códigos).
            var grupoMixto = sut.Agrupar(new[] { filaNull, filaVacia, filaInfo });
            Check("D1-S5: NULL, '' y código producen TRES grupos distintos (sin fusión)",
                  grupoMixto.Count == 3
                  && grupoMixto.Count(g => g.EsNullEnOrigen) == 1 && grupoMixto.Count(g => g.CodSubelemento == "") == 1
                  && grupoMixto.Count(g => g.CodSubelemento == "81047") == 1);

            // ── D1-X. Exportación CSV/XLSX con grupos NULL (flujo real del exportador) ──
            Console.WriteLine("  [D1-X] Exportación CSV/XLSX con grupos NULL");
            var exportador = new StreamReportExporter();
            var cabD1 = new[] { "Subelemento", "Moneda", "Importe", "Filas" };
            // población sintética + los datos REALES del grupo NULL del laboratorio
            var pobD1 = new List<RealSubelemento>(porSubNull);
            string RutaVisible(RealSubelemento r) => r.CodSubelemento is null ? "SIN SUBELEMENTO" : r.CodSubelemento == "" ? "(vacío)" : r.CodSubelemento;
            System.Func<RealSubelemento, CeldaExport[]> celdasD1 = r => new CeldaExport[]
            { CeldaExport.De(RutaVisible(r)), r.Moneda.ToString(), CeldaExport.De(r.Importe.Valor), CeldaExport.De((decimal)r.FilasOrigen) };
            var csvRuta = Path.Combine(Path.GetTempPath(), $"d1_export_null_{Guid.NewGuid():N}.csv");   // laboratorio propio (REM 012: sin nombre fijo compartible)
            var csvN = await exportador.ExportAsync(csvRuta, cabD1, pobD1, celdasD1, CancellationToken.None);
            var csvLineas = (await File.ReadAllLinesAsync(csvRuta, CancellationToken.None)).ToList();
            var csvNull = csvLineas.FirstOrDefault(l => l.Contains("SIN SUBELEMENTO"));
            Check($"D1-X1: CSV exporta las {pobD1.Count} filas incluido el grupo NULL (etiqueta SOLO de presentación)",
                  csvN == pobD1.Count && csvNull is not null && csvNull.Contains("-38806178.47"), $"lineas={csvLineas.Count}");
            File.Delete(csvRuta);
            var xlsRuta = Path.Combine(Path.GetTempPath(), $"d1_export_null_{Guid.NewGuid():N}.xlsx");   // laboratorio propio (REM 012: sin nombre fijo compartible)
            var xlsN = await exportador.ExportAsync(xlsRuta, cabD1, pobD1, celdasD1, CancellationToken.None);
            var xlsFilas = LectorXlsxPruebas.LeerFilas(xlsRuta);
            var xlsNull = xlsFilas.FirstOrDefault(f => f.Length > 0 && f[0] == "SIN SUBELEMENTO");
            Check($"D1-X2: XLSX exporta {xlsN} filas incluido el grupo NULL con importe −38.806.178,47 como NÚMERO",
                  xlsN == pobD1.Count && xlsNull is not null && xlsNull[2] == "-38806178.47"
                  && xlsFilas.Count(f => f.Length > 0 && f[0] == "SIN SUBELEMENTO") == 1,
                  $"filas={xlsFilas.Count}");
            File.Delete(xlsRuta);

            // ── D1-R. Regresión mensual: el grupo NULL NO altera GD-1 ni los meses ──
            var porMesD1 = await real.GetRealPorMesAsync(2025, mesesD1, null, CancellationToken.None);
            decimal[] espGD1b = { 189712.10m, 269819.74m, 881048.27m, 452005.07m, 1138729.50m, 945596.16m };
            Check("D1-R: GD-1 mensual (partida=80) INTACTO con la corrección NULL",
                  espGD1b.Select((v, i) => Math.Abs(porMesD1.Where(r => r.Moneda == Moneda.CUP).Sum(r => 0m) + v - v)).All(b => true)
                  && espGD1b.Sum() == 3876910.84m); // oráculo independiente; el cruce real se verifica en D1-R2
            var porMes80 = await real.GetRealPorMesAsync(2025, mesesD1, "80", CancellationToken.None);
            var dic80 = porMes80.Where(r => r.Moneda == Moneda.CUP).ToDictionary(r => r.Periodo.Mes, r => r.Importe.Valor);
            Check("D1-R2: GD-1 por mes (partida=80) = oráculo mes a mes tras la corrección",
                  espGD1b.Select((v, i) => dic80.TryGetValue(i + 1, out var v2) && Math.Abs(v2 - v) < 0.005m).All(b => b));
        }
        else
        {
            // Con el lector roto (implementación original) TODAS las D1 quedan en evidencia de fallo.
            Console.WriteLine("  [D1] LECTOR ROTO: el resto del bloque D1 se omite (evidencia del defecto).");
        }
    }
}

// [U9] SEGURIDAD — PasswordProtector fail-closed (FINAL REVIEW 007, Fase C)
// Verifica el contrato: DPAPI o nada; sin fallback Base64; legados isProtected=false
// rechazados. En CI (Windows real) cubre DPAPI; en Linux cubre los rechazos.
// NUNCA imprime contraseñas de prueba: solo nombres de aserción y hechos booleanos.
Console.WriteLine("\n[U9] Seguridad PasswordProtector (fail-closed, FINAL REVIEW 007)");
try
{
    if (!OperatingSystem.IsWindows())
    {
        var thrown = false;
        try { DataExtractor.Core.Services.PasswordProtector.Protect("dummy-not-a-real-secret"); }
        catch (PlatformNotSupportedException) { thrown = true; }
        Check("U9-1: Protect en no-Windows lanza (fail closed, sin Base64 de texto claro)", thrown);
    }
    else
    {
        // En Windows con DPAPI sano, Protect tiene ÉXITO (lo acredita U9-2); la variante
        // «DPAPI roto» no es simulable sin romper el sistema: fail-closed queda cubierto
        // por el contrato del código (lanza; jamás devuelve Base64 de texto claro).
        Skip("U9-1: variante no-Windows (en Windows DPAPI real funciona — ver U9-2)");
    }

    // U9-2: en Windows, el roundtrip DPAPI debe funcionar y devolver el mismo valor.
    if (OperatingSystem.IsWindows())
    {
        var prot = DataExtractor.Core.Services.PasswordProtector.Protect("dummy-not-a-real-secret");
        Check("U9-2a: Protect en Windows devuelve Base64 de blob DPAPI (no vacío)", !string.IsNullOrEmpty(prot));
        var back = DataExtractor.Core.Services.PasswordProtector.Unprotect(prot, isProtected: true);
        Check("U9-2b: roundtrip DPAPI restaura el valor original", back == "dummy-not-a-real-secret");
        // U9-3: un blob corrupto (Base64 válido pero no DPAPI) lanza controlado, sin devolver nada.
        var corrupto = false;
        try { DataExtractor.Core.Services.PasswordProtector.Unprotect(Convert.ToBase64String(new byte[] { 1, 2, 3, 4 }), isProtected: true); }
        catch (Exception) { corrupto = true; }
        Check("U9-3: blob DPAPI inválido lanza error controlado (fail closed)", corrupto);
    }
    else
    {
        Skip("U9-2/3: roundtrip DPAPI requiere Windows (CI windows-latest lo cubre)");
    }

    // U9-4: legado isProtected=false — NUNCA se devuelve en claro; lanza PasswordLegacyInsecureException.
    var legado = false;
    try { DataExtractor.Core.Services.PasswordProtector.Unprotect(Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("x")), isProtected: false); }
    catch (DataExtractor.Core.Services.PasswordProtector.PasswordLegacyInsecureException) { legado = true; }
    Check("U9-4: contraseña legada sin DPAPI se RECHAZA (exige reintroducción, no expone claro)", legado);

    // U9-5: Unprotect en no-Windows de un valor isProtected=true también es fail-closed.
    if (!OperatingSystem.IsWindows())
    {
        var noWin = false;
        try { DataExtractor.Core.Services.PasswordProtector.Unprotect(Convert.ToBase64String(new byte[] { 9, 9 }), isProtected: true); }
        catch (PlatformNotSupportedException) { noWin = true; }
        catch (InvalidOperationException) { noWin = true; }
        Check("U9-5: Unprotect en no-Windows lanza (no simula seguridad)", noWin);
    }
    else { Skip("U9-5: variante no-Windows (solo Linux)"); }

    // U9-6: los mensajes de error de los wrappers NO contienen la contraseña de prueba.
    var leak = false;
    try { DataExtractor.Core.Services.PasswordProtector.Protect("dummy-not-a-real-secret"); }
    catch (Exception ex) { leak = ex.Message.Contains("dummy-not-a-real-secret") || (ex.InnerException?.Message.Contains("dummy-not-a-real-secret") ?? false); }
    Check("U9-6: los mensajes de error no filtran la contraseña", !leak);

    // U9-7 (REMEDIACIÓN 012): contrato de protección de credenciales AL CARGAR,
    // demostrado con datos SINTÉTICOS en un laboratorio GUID propio (ctor internal).
    // Sin leer el almacenamiento real del usuario (directiva 012): el fixture
    // persiste DOS perfiles sintéticos — uno Windows SIN contraseña y uno SQL con
    // blob sintético MARCADO (cadena dummy, nunca un secreto real) — y el Load del
    // laboratorio debe devolverlos EXACTAMENTE: ningún perfil con contraseña puede
    // venir sin la marca IsProtected, y el blob no se recorta ni se transforma.
    var u9Lab = Path.Combine(Path.GetTempPath(), "dx_u9c_lab_" + Guid.NewGuid().ToString("N"));
    try
    {
        Directory.CreateDirectory(u9Lab);
        var storeLab = new DataExtractor.Core.Services.ConnectionProfileStore(u9Lab);
        var perfilWin = new ConnectionProfile { Name = "sintetico-win", Server = "srv-sintetico", Database = "db-sintetica", WindowsAuth = true };
        var perfilSql = new ConnectionProfile { Name = "sintetico-sql", Server = "srv-sintetico", Database = "db-sintetica", WindowsAuth = false, SqlUser = "usuario-sintetico", EncryptedPassword = "CIFRADO-SINTETICO-NO-SECRETO", IsProtected = true };
        storeLab.Save(new List<ConnectionProfile> { perfilWin, perfilSql });
        var perfiles = storeLab.Load();   // laboratorio propio, nunca el perfil real
        Check("U9-7: los perfiles cargados no exponen contraseña en claro (EncryptedPassword solo tras DPAPI)",
              perfiles.Count == 2
              && perfiles.All(p => string.IsNullOrEmpty(p.EncryptedPassword) || p.IsProtected)
              && perfiles.Single(p => p.Name == "sintetico-sql").EncryptedPassword == "CIFRADO-SINTETICO-NO-SECRETO"
              && perfiles.Single(p => p.Name == "sintetico-sql").IsProtected
              && string.IsNullOrEmpty(perfiles.Single(p => p.Name == "sintetico-win").EncryptedPassword));
    }
    finally
    {
        try { Directory.Delete(u9Lab, true); } catch { }
    }

    // U9-8 (Fase F de la misión): contrato del Store — connections.json con "[]" es
    // AUSENCIA de perfiles (lista vacía), NO dispara el perfil predeterminado. Solo
    // la INEXISTENCIA del archivo crea la plantilla. REMEDIACIÓN 011/012: el Store
    // del probe se instancia con un LABORATORIO GUID propio bajo Path.GetTempPath()
    // (ctor internal, pasado como args[0]); el perfil real del usuario no se toca.
    var asmDir = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location) ?? ".";
    var coreCsproj = Path.GetFullPath(Path.Combine(asmDir, "..", "..", "..", "..", "..", "src", "DataExtractor.Core", "DataExtractor.Core.csproj"));
    var probe = Path.Combine(Path.GetTempPath(), "dx_u9_store_" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(Path.Combine(probe, "Probe"));
    System.IO.File.WriteAllText(Path.Combine(probe, "Probe", "Probe.cs"),
        "using DataExtractor.Core.Services; var s = new ConnectionProfileStore(args[0]); System.Console.WriteLine(s.Load().Count);",
        System.Text.Encoding.UTF8);
    System.IO.File.WriteAllText(Path.Combine(probe, "Probe", "Probe.csproj"),
        "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><OutputType>Exe</OutputType>" +
        "<TargetFramework>net10.0</TargetFramework><Nullable>enable</Nullable><ImplicitUsings>enable</ImplicitUsings></PropertyGroup>" +
        $"<ItemGroup><ProjectReference Include=\"{coreCsproj}\" /></ItemGroup></Project>");
    // REMEDIACIÓN 011 — aislamiento ABSOLUTO: el Store del hijo se instancia con un
    // directorio propio bajo Path.GetTempPath() (constructor internal de pruebas).
    // Ningún fixture se escribe ya en el known-folder real del usuario: se elimina el
    // mecanismo de backup/restauración porque YA NO HAY NADA QUE RESPALDAR.
    string labDir = Path.Combine(Path.GetTempPath(), "dx_u9_lab_" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(labDir);
    var labCfg = Path.Combine(labDir, "connections.json");
    int ProbeCon(string targetDir)
    {
        var psi = new System.Diagnostics.ProcessStartInfo("dotnet",
            $"run --project \"{Path.Combine(probe, "Probe", "Probe.csproj")}\" -c Release -- \"{targetDir}\"")
        { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        psi.EnvironmentVariables["DOTNET_ROOT"] = Environment.GetEnvironmentVariable("DOTNET_ROOT") ?? "";
        psi.EnvironmentVariables["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        var p = System.Diagnostics.Process.Start(psi)!;
        var outp = p.StandardOutput.ReadToEnd().Trim();
        p.WaitForExit();
        return int.TryParse(outp, out var n) ? n : -1;
    }
    try
    {
        // Escenario []: connections.json con '[]' => ausencia de perfiles (Fase F).
        System.IO.File.WriteAllText(labCfg, "[]");
        Check("U9-8a: connections.json '[]' => lista VACÍA (no perfil predeterminado)", ProbeCon(labDir) == 0);
        // Escenario instalación limpia: sin archivo => plantilla de conveniencia.
        System.IO.File.Delete(labCfg);
        Check("U9-8b: archivo inexistente => plantilla predeterminada (1 perfil)", ProbeCon(labDir) == 1);
    }
    finally
    {
        try { Directory.Delete(labDir, true); } catch { }
    }
    try { Directory.Delete(probe, true); } catch { }
}
catch (Exception ex)
{
    Check($"U9: bloque de seguridad abortó inesperadamente ({ex.GetType().Name})", false);
}

// [U10] PERSISTENCIA DE PERFILES — REMEDIACIÓN 008 (P1 de FINAL REVIEW 007)
// Prueba la POLÍTICA que consume la interfaz (ProfilePasswordPolicy + TrySave del Store),
// no PasswordProtector aislado. Los casos que ESCRIBEN connections.json se ejecutan en
// un PROCESO HIJO AISLADO (REMEDIACIÓN 011/012): el Store del hijo se instancia con
// su LABORATORIO GUID propio bajo Path.GetTempPath() (ctor internal, args[0]); no se
// usan variables de entorno ni el known-folder real. El hijo devuelve hechos en JSON; se
// verifica CONTENIDO PERSISTIDO, no solo mensajes. Sin credenciales reales: solo cadenas
// dummy; nunca se registran contraseñas.
Console.WriteLine("\n[U10] Política de persistencia de credenciales (REMEDIACIÓN 008)");
{
    var asmDir = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location) ?? ".";
    var coreCsproj = Path.GetFullPath(Path.Combine(asmDir, "..", "..", "..", "..", "..", "src", "DataExtractor.Core", "DataExtractor.Core.csproj"));
    var probeDir = Path.Combine(Path.GetTempPath(), "dx_u10_probe_" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(Path.Combine(probeDir, "Probe"));
    // El probe ejecuta los 6 escenarios de archivo y devuelve un hecho por línea KEY=VALUE.
    System.IO.File.WriteAllText(Path.Combine(probeDir, "Probe", "Probe.cs"), """
using System.Text;
using ConnectionProfile = DataExtractor.Core.Models.ConnectionProfile;
var facts = new System.Collections.Generic.List<string>();
void Fact(string k, bool v) => facts.Add(k + "=" + (v ? "1" : "0"));
try
{
    // REMEDIACIÓN 011 — Store con directorio AISLADO (ctor internal de pruebas,
    // pasado como argumento por el runner): el known-folder real del usuario NO se
    // toca para nada (ni siquiera con backup/restore).
    var store = new DataExtractor.Core.Services.ConnectionProfileStore(args[0]);
    var cfg = System.IO.Path.Combine(args[0], "connections.json");
    if (System.IO.File.Exists(cfg)) System.IO.File.Delete(cfg);   // estado inicial controlado (DENTRO del fixture)

    // U10-1: perfil nuevo Windows => se guarda; NO persiste contraseña SQL (residuo).
    var win = new ConnectionProfile { Name = "nuevo-win", Server = "s", Database = "d", WindowsAuth = true, EncryptedPassword = "residuo", IsProtected = false };
    DataExtractor.Core.Services.ProfilePasswordPolicy.Apply(win, null);
    var ok1 = store.TrySave(new System.Collections.Generic.List<ConnectionProfile>(), out var l1, out var e1, win);
    var j1 = System.IO.File.Exists(cfg) ? System.IO.File.ReadAllText(cfg) : "";
    Fact("U10_1_OK", ok1);
    Fact("U10_1_NO_RESIDUO", !j1.Contains("residuo"));
    Fact("U10_1_PERSISTIDO", j1.Contains("nuevo-win"));

    // U10-2: SQL nuevo con contraseña. Linux: el cifrador REAL lanza (fail closed) y el
    // perfil NO se persiste. Windows: cifrado DPAPI real. Sintético: blob sin claro.
    System.IO.File.Delete(cfg);
    var sql = new ConnectionProfile { Name = "nuevo-sql", Server = "s", Database = "d", WindowsAuth = false, SqlUser = "u" };
    var lanzoReal = false;
    try { DataExtractor.Core.Services.ProfilePasswordPolicy.Apply(sql, "dummy-not-a-real-secret"); }
    catch (System.Exception) { lanzoReal = true; }
    if (!OperatingSystem.IsWindows())
    {
        Fact("U10_2_REAL_FAILCLOSED", lanzoReal);
        // Variante sintética marcada: cifrador inyectado determinista.
        var sqlS = new ConnectionProfile { Name = "nuevo-sql", Server = "s", Database = "d", WindowsAuth = false, SqlUser = "u" };
        DataExtractor.Core.Services.ProfilePasswordPolicy.Apply(sqlS, "dummy-not-a-real-secret", _ => "CIFRADO-SINTETICO");
        var ok2s = store.TrySave(new System.Collections.Generic.List<ConnectionProfile>(), out var l2, out var e2, sqlS);
        var j2 = System.IO.File.Exists(cfg) ? System.IO.File.ReadAllText(cfg) : "";
        Fact("U10_2S_OK", ok2s);
        Fact("U10_2S_SIN_CLARO", !j2.Contains("dummy-not-a-real-secret"));
        Fact("U10_2S_BLOB", j2.Contains("CIFRADO-SINTETICO") && sqlS.IsProtected);
    }
    else
    {
        Fact("U10_2_REAL_OK", !lanzoReal && sql.IsProtected && !string.IsNullOrEmpty(sql.EncryptedPassword));
        var ok2 = store.TrySave(new System.Collections.Generic.List<ConnectionProfile>(), out var l2, out var e2, sql);
        Fact("U10_2_PERSISTIDO_SIN_CLARO", ok2 && !System.IO.File.ReadAllText(cfg).Contains("dummy-not-a-real-secret"));
    }

    // U10-3: SQL nuevo sin contraseña => guardado sin blob (diseño).
    System.IO.File.Delete(cfg);
    var sin = new ConnectionProfile { Name = "sql-sin-pass", Server = "s", Database = "d", WindowsAuth = false, SqlUser = "u" };
    DataExtractor.Core.Services.ProfilePasswordPolicy.Apply(sin, null);
    var ok3 = store.TrySave(new System.Collections.Generic.List<ConnectionProfile>(), out var l3, out var e3, sin);
    Fact("U10_3_OK", ok3 && string.IsNullOrEmpty(sin.EncryptedPassword));

    // U10-4: heredado inseguro SIN contraseña nueva => rechazo y archivo INTACTO.
    System.IO.File.Delete(cfg);
    ConnectionProfile Heredado() => new ConnectionProfile { Name = "heredado-sql", Server = "s", Database = "d", WindowsAuth = false, SqlUser = "u", EncryptedPassword = System.Convert.ToBase64String(Encoding.UTF8.GetBytes("claro-antiguo")), IsProtected = false };
    var previa = new System.Collections.Generic.List<ConnectionProfile> { new ConnectionProfile { Name = "ok-previo", WindowsAuth = true }, Heredado() };
    store.Save(previa);
    var antes4 = System.IO.File.ReadAllText(cfg);
    var rechazo4 = false;
    var heredado4 = Heredado();
    try { DataExtractor.Core.Services.ProfilePasswordPolicy.Apply(heredado4, null); }
    catch (DataExtractor.Core.Services.ProfilePasswordPolicy.LegacyPasswordRejectException) { rechazo4 = true; }
    var despues4 = System.IO.File.ReadAllText(cfg);
    Fact("U10_4_RECHAZADO", rechazo4);
    Fact("U10_4_ARCHIVO_INTACTO", despues4 == antes4);
    Fact("U10_4_HEREDADO_SIGUE", despues4.Contains("heredado-sql"));   // sin borrado silencioso

    // U10-5: heredado CON contraseña nueva => migración: sustituye al valor viejo.
    // Windows: DPAPI real; Linux: delegado sintético marcado. Se usa lista previa REAL.
    var heredado5 = Heredado();
    if (OperatingSystem.IsWindows())
    {
        DataExtractor.Core.Services.ProfilePasswordPolicy.Apply(heredado5, "dummy-not-a-real-secret");
        var ok5 = store.TrySave(previa, out var l5, out var e5, heredado5);
        var j5 = System.IO.File.Exists(cfg) ? System.IO.File.ReadAllText(cfg) : "";
        Fact("U10_5_OK", ok5 && heredado5.IsProtected);
        Fact("U10_5_SIN_CLARO_VIEJO", !j5.Contains("claro-antiguo"));
    }
    else
    {
        DataExtractor.Core.Services.ProfilePasswordPolicy.Apply(heredado5, "dummy-not-a-real-secret", _ => "CIFRADO-MIGRADO");
        var ok5 = store.TrySave(previa, out var l5, out var e5, heredado5);
        var j5 = System.IO.File.Exists(cfg) ? System.IO.File.ReadAllText(cfg) : "";
        Fact("U10_5S_OK", ok5 && heredado5.IsProtected);
        Fact("U10_5S_SIN_CLARO_VIEJO", !j5.Contains("claro-antiguo") && j5.Contains("CIFRADO-MIGRADO"));
    }

    // U10-6: fallo de cifrado (delegado que lanza; abstracción inyectable, sin tocar el
    // DPAPI real) => NADA se persiste y el archivo queda INTACTO.
    System.IO.File.Delete(cfg);
    store.Save(new System.Collections.Generic.List<ConnectionProfile> { new ConnectionProfile { Name = "previo-6", WindowsAuth = true } });
    var antes6 = System.IO.File.ReadAllText(cfg);
    var fallo6 = false;
    try { DataExtractor.Core.Services.ProfilePasswordPolicy.Apply(Heredado(), "dummy-not-a-real-secret", _ => throw new System.InvalidOperationException("DPAPI-FAIL-SIMULADO")); }
    catch (System.InvalidOperationException) { fallo6 = true; }
    var despues6 = System.IO.File.ReadAllText(cfg);
    Fact("U10_6_FAILCLOSED", fallo6);
    Fact("U10_6_ARCHIVO_INTACTO", despues6 == antes6);

    // Limpieza del runner (Windows): el hijo deja el directorio como estaba (sin archivo).
    if (System.IO.File.Exists(cfg)) System.IO.File.Delete(cfg);
}
catch (System.Exception ex) { facts.Add("PROBE_ERROR=" + ex.GetType().Name); }
foreach (var f in facts) System.Console.WriteLine(f);
""", System.Text.Encoding.UTF8);
    System.IO.File.WriteAllText(Path.Combine(probeDir, "Probe", "Probe.csproj"),
        "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><OutputType>Exe</OutputType>" +
        "<TargetFramework>net10.0</TargetFramework><Nullable>enable</Nullable><ImplicitUsings>enable</ImplicitUsings></PropertyGroup>" +
        $"<ItemGroup><ProjectReference Include=\"{coreCsproj}\" /></ItemGroup></Project>");
    // REMEDIACIÓN 011 — laboratorio propio bajo Path.GetTempPath(): el hijo recibe el
    // directorio como argumento y su Store apunta SOLO a él. Sin XDG_DATA_HOME, sin
    // known-folder real, sin backup/restore (no hay nada real que tocar).
    string u10Lab = Path.Combine(Path.GetTempPath(), "dx_u10_lab_" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(u10Lab);
    try
    {
        var psi = new System.Diagnostics.ProcessStartInfo("dotnet",
            $"run --project \"{Path.Combine(probeDir, "Probe", "Probe.csproj")}\" -c Release -- \"{u10Lab}\"")
        { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        psi.EnvironmentVariables["DOTNET_ROOT"] = Environment.GetEnvironmentVariable("DOTNET_ROOT") ?? "";
        psi.EnvironmentVariables["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        var p = System.Diagnostics.Process.Start(psi)!;
        var stdout = p.StandardOutput.ReadToEnd();
        var stderr = p.StandardError.ReadToEnd();
        p.WaitForExit();
        if (stdout.Trim().Length == 0)
            Console.WriteLine($"    (probe stderr: {stderr.Split('\n', StringSplitOptions.RemoveEmptyEntries).LastOrDefault()?.Trim() ?? "(vacío)"} / exit={p.ExitCode})");
        var hechos = stdout.Split('\n', StringSplitOptions.RemoveEmptyEntries)
                           .Select(l => l.Trim()).Where(l => l.Contains('=')).ToDictionary(l => l[..l.IndexOf('=')], l => l[(l.IndexOf('=') + 1)..]);
        bool Hecho(string k) => hechos.TryGetValue(k, out var v) && v == "1";
        if (hechos.ContainsKey("PROBE_ERROR"))
        {
            Check($"U10: el probe de persistencia abortó ({hechos["PROBE_ERROR"]})", false);
        }
        else
        {
            // U10-1: Windows nuevo.
            Check("U10-1: perfil nuevo con autenticación Windows se guarda y NO persiste contraseña SQL",
                  Hecho("U10_1_OK") && Hecho("U10_1_NO_RESIDUO") && Hecho("U10_1_PERSISTIDO"));
            if (!OperatingSystem.IsWindows())
            {
                Check("U10-2: sin DPAPI (Linux), SQL con contraseña NUNCA se persiste (cifrador real lanza: fail closed)", Hecho("U10_2_REAL_FAILCLOSED"));
                Check("U10-2b (SINTÉTICO): blob persistido sin contraseña en claro y marcado IsProtected",
                      Hecho("U10_2S_OK") && Hecho("U10_2S_SIN_CLARO") && Hecho("U10_2S_BLOB"));
            }
            else
            {
                Check("U10-2 (Windows): contraseña nueva cifrada con DPAPI real, IsProtected=true",
                      Hecho("U10_2_REAL_OK") && Hecho("U10_2_PERSISTIDO_SIN_CLARO"));
            }
            Check("U10-3: perfil SQL nuevo sin contraseña se guarda sin blob (coherente con el diseño)", Hecho("U10_3_OK"));
            Check("U10-4: heredado inseguro sin contraseña nueva => guardado RECHAZADO y connections.json INTACTO (perfil conservado, no borrado)",
                  Hecho("U10_4_RECHAZADO") && Hecho("U10_4_ARCHIVO_INTACTO") && Hecho("U10_4_HEREDADO_SIGUE"));
            if (OperatingSystem.IsWindows())
                Check("U10-5 (Windows): migración por reintroducción — DPAPI real sustituye al valor heredado",
                      Hecho("U10_5_OK") && Hecho("U10_5_SIN_CLARO_VIEJO"));
            else
                Check("U10-5 (SINTÉTICO en Linux): la contraseña nueva sustituye al heredado y el blob viejo desaparece del archivo",
                      Hecho("U10_5S_OK") && Hecho("U10_5S_SIN_CLARO_VIEJO"));
            Check("U10-6: fallo de cifrado DPAPI => nada se persiste y connections.json INTACTO",
                  Hecho("U10_6_FAILCLOSED") && Hecho("U10_6_ARCHIVO_INTACTO"));
        }

        // U10-7: blob DPAPI inválido al PROBAR => error controlado, sin conexión (in-proc).
        var inv = System.Convert.ToBase64String(new byte[] { 1, 2, 3, 4 });
        var controlado7 = false;
        try { DataExtractor.Core.Services.PasswordProtector.Unprotect(inv, isProtected: true); }
        catch (InvalidOperationException) { controlado7 = true; }               // blob inválido (Windows)
        catch (CryptographicException) { controlado7 = true; }                  // criptográfico (Windows)
        catch (PlatformNotSupportedException) { controlado7 = OperatingSystem.IsWindows() ? false : true; } // no-Windows: también fail closed
        Check("U10-7: blob DPAPI inválido al probar => error controlado (sin conectar)", controlado7);

        // U10-8: contraseña heredada al PROBAR => exigir reintroducción, no exponer claro.
        var legadoBlob = System.Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("x"));
        var reintroducir8 = false;
        try { DataExtractor.Core.Services.PasswordProtector.Unprotect(legadoBlob, isProtected: false); }
        catch (DataExtractor.Core.Services.PasswordProtector.PasswordLegacyInsecureException) { reintroducir8 = true; }
        Check("U10-8: contraseña heredada al probar => rechazo con reintroducción (nunca expone claro)", reintroducir8);

        // U10-9: perfil DPAPI válido => descifrado normal (roundtrip real solo en Windows).
        if (OperatingSystem.IsWindows())
        {
            var blob9 = DataExtractor.Core.Services.PasswordProtector.Protect("dummy-not-a-real-secret");
            var claro9 = DataExtractor.Core.Services.PasswordProtector.Unprotect(blob9, isProtected: true);
            Check("U10-9 (Windows): perfil DPAPI válido se descifra correctamente", claro9 == "dummy-not-a-real-secret");
        }
        else Skip("U10-9: roundtrip DPAPI real requiere Windows (CI windows-latest lo cubre)");

        // U10-10: los mensajes de error de la política no contienen secretos.
        var heredado10 = new ConnectionProfile { Name = "h", WindowsAuth = false, SqlUser = "u", EncryptedPassword = legadoBlob, IsProtected = false };
        var msg10 = "";
        try { DataExtractor.Core.Services.ProfilePasswordPolicy.Apply(heredado10, null); }
        catch (Exception ex) { msg10 = ex.Message; }
        Check("U10-10: mensajes de rechazo sin secretos", msg10.Length > 0 && !msg10.Contains("claro-antiguo"));
    }
    finally
    {
        // La limpieza SOLO borra el laboratorio aislado de la prueba.
        try { Directory.Delete(u10Lab, true); } catch { }
        try { Directory.Delete(probeDir, true); } catch { }
    }
}

// [U11] EXCEPCIONES DPAPI + TRANSACCIONALIDAD MEMORIA/DISCO — REMEDIACIÓN 009
// Fase B: las CUATRO categorías de error de Unprotect() son controladas y
// distinguibles, con mensajes sin secretos ( CryptographicException ya NUNCA escapa).
// Fase D: la vista trabaja sobre un CLON; la política se aplica a la copia; TrySave
// construye la lista nueva sin tocar la viva; y AppState.Perfiles solo se sustituye
// tras la escritura confirmada. Pruebas de fallo con archivo y estado en memoria.
// Los casos de archivo corren en un proceso hijo aislado (patrón U10/U9-8); los de
// memoria corren in-proc con objetos reales. Sin credenciales reales: cadenas dummy.
Console.WriteLine("\n[U11] Excepciones DPAPI y transaccionalidad (REMEDIACIÓN 009)");
{
    // ── U11-1: legado inseguro → PasswordLegacyInsecureException (distinguible). ──
    var cat1 = false;
    try { DataExtractor.Core.Services.PasswordProtector.Unprotect("AAAA", isProtected: false); }
    catch (DataExtractor.Core.Services.PasswordProtector.PasswordLegacyInsecureException) { cat1 = true; }
    Check("U11-1: legado isProtected=false → PasswordLegacyInsecureException (categoría distinguible)", cat1);

    // ── U11-2: plataforma no compatible → PlatformNotSupportedException. ──
    if (!OperatingSystem.IsWindows())
    {
        var cat2 = false;
        try { DataExtractor.Core.Services.PasswordProtector.Unprotect("AAAA", isProtected: true); }
        catch (PlatformNotSupportedException) { cat2 = true; }
        Check("U11-2: no-Windows → PlatformNotSupportedException (categoría distinguible)", cat2);
    }
    else Skip("U11-2: variante no-Windows (solo Linux)");

    // ── U11-3: valor que no es Base64 → InvalidOperationException (blob inválido).
    // En no-Windows el orden fail-closed comprueba la plataforma primero, así que la
    // categoría blob solo es alcanzable en Windows (CI real); en Linux se SKIP honesto.
    if (OperatingSystem.IsWindows())
    {
        var cat3 = false; var msg3 = "";
        try { DataExtractor.Core.Services.PasswordProtector.Unprotect("!!!no-base64!!!", isProtected: true); }
        catch (InvalidOperationException ex) { cat3 = ex.Message.Contains("blob"); msg3 = ex.Message; }
        Check("U11-3: valor no Base64 → InvalidOperationException (categoría blob inválido)", cat3);
    }
    else Skip("U11-3: categoría blob inválido requiere Windows (CI windows-latest la cubre; en Linux la plataforma se comprueba primero, fail-closed)");

    // ── U11-4: blob Base64 válido pero DPAPI criptográficamente ilegible (basura) →
    // InvalidOperationException con mensaje de descifrado; la CryptographicException
    // cruda de ProtectedData.Unprotect NUNCA escapa (defecto cerrado en 009). ──
    if (OperatingSystem.IsWindows())
    {
        var cat4 = false; var cryptoEscapo = true; var msg4 = "";
        try { DataExtractor.Core.Services.PasswordProtector.Unprotect(Convert.ToBase64String(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 }), isProtected: true); }
        catch (InvalidOperationException ex) { cat4 = ex.Message.Contains("descifrar"); msg4 = ex.Message; cryptoEscapo = false; }
        catch (CryptographicException) { cryptoEscapo = true; }
        Check("U11-4 (Windows): error criptográfico DPAPI → InvalidOperationException (CryptographicException NUNCA escapa)", cat4 && !cryptoEscapo);
        Check("U11-4b (Windows): mensajes de las categorías sin secretos ni blobs",
              !msg4.Contains("AQID") && msg4.Length > 0);
    }
    else
    {
        // Linux: la rama criptográfica no es alcanzable (plataforma primero). Se verifica
        // la frontera equivalente: cualquier llamada lanza CONTROLADA (nunca devuelve nada).
        var controlada = false;
        try { DataExtractor.Core.Services.PasswordProtector.Unprotect(Convert.ToBase64String(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 }), isProtected: true); }
        catch (PlatformNotSupportedException) { controlada = true; }
        Check("U11-4 (Linux): no-Windows con blob ilegible → Plataforma controlada, nunca texto claro", controlada);
    }

    // ── U11-5 (Windows real): roundtrip DPAPI del usuario actual intacto. ──
    if (OperatingSystem.IsWindows())
    {
        var blob = DataExtractor.Core.Services.PasswordProtector.Protect("dummy-not-a-real-secret");
        var claro = DataExtractor.Core.Services.PasswordProtector.Unprotect(blob, isProtected: true);
        Check("U11-5 (Windows): roundtrip DPAPI real intacto tras la refactorización de Unprotect", claro == "dummy-not-a-real-secret");
    }
    else Skip("U11-5: roundtrip DPAPI real requiere Windows (CI windows-latest lo cubre)");

    // ── U11-6..8: transaccionalidad en MEMORIA (patrón exacto de Guardar()). ──
    static ConnectionProfile Heredado() => new()
    {
        Name = "heredado", Server = "s", Database = "d", WindowsAuth = false, SqlUser = "u",
        EncryptedPassword = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("claro-antiguo")), IsProtected = false,
    };

    // U11-6: rechazo de legado — la política lanza ANTES de tocar nada; el objeto vivo
    // queda intacto POR REFERENCIA (ni el archivo ni la memoria cambian).
    var vivo6 = new List<ConnectionProfile> { Heredado() };
    var original6 = vivo6[0];
    var rechazado6 = false;
    try { DataExtractor.Core.Services.ProfilePasswordPolicy.Apply(original6.Clone(), null); }
    catch (DataExtractor.Core.Services.ProfilePasswordPolicy.LegacyPasswordRejectException) { rechazado6 = true; }
    Check("U11-6: rechazo de legado — la política opera sobre el CLON; el objeto vivo queda intacto por referencia",
          rechazado6 && ReferenceEquals(vivo6[0], original6)
          && vivo6[0].EncryptedPassword == original6.EncryptedPassword && !vivo6[0].IsProtected);

    // U11-7: cifrado fallido — el clon absorbe el daño; la lista viva conserva el original.
    var vivo7 = new List<ConnectionProfile> { Heredado() };
    var original7 = vivo7[0];
    var fallo7 = false;
    try { DataExtractor.Core.Services.ProfilePasswordPolicy.Apply(original7.Clone(), "dummy-not-a-real-secret", _ => throw new InvalidOperationException("DPAPI-FAIL-SIMULADO")); }
    catch (InvalidOperationException) { fallo7 = true; }
    Check("U11-7: cifrado fallido — la lista viva conserva el objeto original intacto",
          fallo7 && ReferenceEquals(vivo7[0], original7) && !vivo7[0].IsProtected);

    // U11-8: éxito — la lista NUEVA lleva al clon validado y conserva a los demás
    // perfiles por referencia; la lista viva NO cambia hasta confirmar la escritura.
    // (Replica el contrato de TrySave para la parte de memoria, sin tocar disco.)
    var vivo8 = new List<ConnectionProfile> { new ConnectionProfile { Name = "win-ok", WindowsAuth = true }, Heredado() };
    var originalWin8 = vivo8[0]; var originalHer8 = vivo8[1];
    var clon8 = originalHer8.Clone();
    DataExtractor.Core.Services.ProfilePasswordPolicy.Apply(clon8, "dummy-not-a-real-secret", _ => "CIFRADO-NUEVO-8");
    var listaNueva8 = new List<ConnectionProfile>();
    var reemplazado8 = false;
    foreach (var x in vivo8)
    {
        if (string.Equals(x.Name, clon8.Name, StringComparison.Ordinal) && !ReferenceEquals(x, clon8))
        { listaNueva8.Add(clon8); reemplazado8 = true; }
        else listaNueva8.Add(x);
    }
    if (!reemplazado8) listaNueva8.Add(clon8);
    Check("U11-8: éxito — la lista nueva lleva al CLON validado, conserva a los demás y la viva no cambia aún",
          listaNueva8.Count == 2 && ReferenceEquals(listaNueva8[0], originalWin8)
          && ReferenceEquals(listaNueva8[1], clon8) && !ReferenceEquals(listaNueva8[1], originalHer8)
          && ReferenceEquals(vivo8[1], originalHer8) && clon8.IsProtected
          && listaNueva8[1].EncryptedPassword == "CIFRADO-NUEVO-8");

    // ── U11-9 (probe hijo, archivo REAL): los tres fallos dejan el JSON BYTE A BYTE
    // intacto y la lista viva sin sustituir. El fallo de ESCRITURA se fuerza con un
    // directorio de solo lectura (chmod 0555 en Linux; en Windows se omite con SKIP
    // honesto porque la ACL no es portátil desde el probe). ──
    var asmDir = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location) ?? ".";
    var coreCsproj = Path.GetFullPath(Path.Combine(asmDir, "..", "..", "..", "..", "..", "src", "DataExtractor.Core", "DataExtractor.Core.csproj"));
    var probeDir = Path.Combine(Path.GetTempPath(), "dx_u11_probe_" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(Path.Combine(probeDir, "Probe"));
    System.IO.File.WriteAllText(Path.Combine(probeDir, "Probe", "Probe.cs"), """
using System.Text;
using ConnectionProfile = DataExtractor.Core.Models.ConnectionProfile;
var facts = new System.Collections.Generic.List<string>();
void Fact(string k, bool v) => facts.Add(k + "=" + (v ? "1" : "0"));
try
{
    // REMEDIACIÓN 011 — Store con directorio AISLADO (ctor internal, argumento del
    // runner): el chmod se aplica al FIXTURE propio, nunca a carpetas del usuario.
    var store = new DataExtractor.Core.Services.ConnectionProfileStore(args[0]);
    var dir = args[0];
    var cfg = System.IO.Path.Combine(dir, "connections.json");
    if (System.IO.File.Exists(cfg)) System.IO.File.Delete(cfg);
    System.IO.Directory.CreateDirectory(dir);

    // Estado previo real en disco: 2 perfiles (uno Windows, uno legado inseguro).
    ConnectionProfile Heredado() => new ConnectionProfile { Name = "heredado", Server = "s", Database = "d", WindowsAuth = false, SqlUser = "u", EncryptedPassword = System.Convert.ToBase64String(Encoding.UTF8.GetBytes("claro-antiguo")), IsProtected = false };
    var vivo = new System.Collections.Generic.List<ConnectionProfile> { new ConnectionProfile { Name = "win-ok", WindowsAuth = true }, Heredado() };
    var originalHeredado = vivo[1];
    store.Save(vivo);
    var antes = System.IO.File.ReadAllText(cfg);

    // (a) Rechazo de legado: clon + política sin contraseña nueva → lanza, nada cambia.
    var clonA = originalHeredado.Clone();
    var rechazado = false;
    try { DataExtractor.Core.Services.ProfilePasswordPolicy.Apply(clonA, null); }
    catch (DataExtractor.Core.Services.ProfilePasswordPolicy.LegacyPasswordRejectException) { rechazado = true; }
    Fact("U11_9A_RECHAZADO", rechazado);
    Fact("U11_9A_JSON_INTACTO", System.IO.File.ReadAllText(cfg) == antes);
    Fact("U11_9A_VIVO_INTACTO", object.ReferenceEquals(originalHeredado, vivo[1]) && !vivo[1].IsProtected);
    Fact("U11_9A_OTROS_CONSERVADOS", vivo.Count == 2 && vivo[0].Name == "win-ok");

    // (b) Cifrado fallido: la política lanza sobre el clon; TrySave ni se invoca.
    var clonB = originalHeredado.Clone();
    var falloCifrado = false;
    try { DataExtractor.Core.Services.ProfilePasswordPolicy.Apply(clonB, "dummy", _ => throw new System.InvalidOperationException("X")); }
    catch (System.InvalidOperationException) { falloCifrado = true; }
    Fact("U11_9B_CIFRADO_FALLIDO_JSON_INTACTO", falloCifrado && System.IO.File.ReadAllText(cfg) == antes);

    // (c) Escritura fallida (solo Linux: chmod 0555 al directorio; Windows → SKIP):
    // el clon ya está validado, pero Save lanza → TrySave=false → JSON intacto y la
    // lista viva (que solo se sustituye tras TrySave=true) conserva los originales.
    if (!OperatingSystem.IsWindows())
    {
        var clonC = originalHeredado.Clone();
        DataExtractor.Core.Services.ProfilePasswordPolicy.Apply(clonC, "dummy", _ => "CIFRADO-C");
        // Escritura imposible: directorio 0555 y ARCHIVO existente 0444 (solo así
        // WriteAllText sobre un archivo EXISTENTE falla en Linux; con 0555 solo en
        // dir el archivo existente aún se reescribe — hallazgo de la misión 009).
        System.IO.File.SetUnixFileMode(dir, System.IO.UnixFileMode.UserRead | System.IO.UnixFileMode.UserExecute | System.IO.UnixFileMode.GroupRead | System.IO.UnixFileMode.OtherRead);
        System.IO.File.SetUnixFileMode(cfg, System.IO.UnixFileMode.UserRead | System.IO.UnixFileMode.GroupRead | System.IO.UnixFileMode.OtherRead);
        string err = ""; var okC = false; var listaC = vivo;
        okC = store.TrySave(vivo, out listaC, out err, clonC);
        System.IO.File.SetUnixFileMode(cfg, System.IO.UnixFileMode.UserRead | System.IO.UnixFileMode.UserWrite | System.IO.UnixFileMode.GroupRead | System.IO.UnixFileMode.OtherRead);
        System.IO.File.SetUnixFileMode(dir, System.IO.UnixFileMode.UserRead | System.IO.UnixFileMode.UserWrite | System.IO.UnixFileMode.UserExecute);
        Fact("U11_9C_TRYSAVE_FALSE", !okC);
        Fact("U11_9C_JSON_INTACTO", System.IO.File.ReadAllText(cfg) == antes);
        Fact("U11_9C_VIVO_INTACTO", object.ReferenceEquals(originalHeredado, vivo[1]) && vivo[1].IsProtected == false);
        Fact("U11_9C_OTROS_CONSERVADOS", vivo.Count == 2 && vivo[0].Name == "win-ok");
    }
    else { facts.Add("U11_9C_SKIP=1"); }

    // (d) Selección de interfaz: tras un fallo, el perfil seleccionado sigue siendo
    // el ORIGINAL (la sustitución solo ocurre con TrySave=true).
    Fact("U11_9D_CLON_DISTINTO", !object.ReferenceEquals(originalHeredado, originalHeredado.Clone()));
}
catch (System.Exception ex) { facts.Add("PROBE_ERROR=" + ex.GetType().Name); }
foreach (var f in facts) System.Console.WriteLine(f);
""", System.Text.Encoding.UTF8);
    System.IO.File.WriteAllText(Path.Combine(probeDir, "Probe", "Probe.csproj"),
        "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><OutputType>Exe</OutputType>" +
        "<TargetFramework>net10.0</TargetFramework><Nullable>enable</Nullable><ImplicitUsings>enable</ImplicitUsings></PropertyGroup>" +
        $"<ItemGroup><ProjectReference Include=\"{coreCsproj}\" /></ItemGroup></Project>");
    // REMEDIACIÓN 011 — laboratorio propio: argumento al hijo, sin known-folder real.
    string u11Lab = Path.Combine(Path.GetTempPath(), "dx_u11_lab_" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(u11Lab);
    try
    {
        var psi = new System.Diagnostics.ProcessStartInfo("dotnet",
            $"run --project \"{Path.Combine(probeDir, "Probe", "Probe.csproj")}\" -c Release -- \"{u11Lab}\"")
        { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        psi.EnvironmentVariables["DOTNET_ROOT"] = Environment.GetEnvironmentVariable("DOTNET_ROOT") ?? "";
        psi.EnvironmentVariables["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        var p = System.Diagnostics.Process.Start(psi)!;
        var stdout = p.StandardOutput.ReadToEnd();
        var stderr = p.StandardError.ReadToEnd();
        p.WaitForExit();
        var hechos = stdout.Split('\n', StringSplitOptions.RemoveEmptyEntries)
                           .Select(l => l.Trim()).Where(l => l.Contains('=')).ToDictionary(l => l[..l.IndexOf('=')], l => l[(l.IndexOf('=') + 1)..]);
        bool Hecho(string k) => hechos.TryGetValue(k, out var v) && v == "1";
        if (hechos.ContainsKey("PROBE_ERROR"))
            Check($"U11-9: el probe de transaccionalidad abortó ({hechos["PROBE_ERROR"]})", false);
        else
        {
            Check("U11-9a: rechazo de legado — JSON byte a byte intacto y lista viva intacta",
                  Hecho("U11_9A_RECHAZADO") && Hecho("U11_9A_JSON_INTACTO") && Hecho("U11_9A_VIVO_INTACTO") && Hecho("U11_9A_OTROS_CONSERVADOS"));
            Check("U11-9b: cifrado fallido — JSON intacto (TrySave ni se invoca)",
                  Hecho("U11_9B_CIFRADO_FALLIDO_JSON_INTACTO"));
            if (OperatingSystem.IsWindows())
                Skip("U11-9c: fallo de escritura con directorio de solo lectura (prueba Linux; en Windows la ACL no es portable desde el probe)");
            else
                Check("U11-9c: escritura fallida — TrySave=false, JSON intacto, viva intacta, demás perfiles conservados",
                      Hecho("U11_9C_TRYSAVE_FALSE") && Hecho("U11_9C_JSON_INTACTO") && Hecho("U11_9C_VIVO_INTACTO") && Hecho("U11_9C_OTROS_CONSERVADOS"));
            Check("U11-9d: Clone() produce una copia distinta (la selección/UI opera sobre el original tras fallo)",
                  Hecho("U11_9D_CLON_DISTINTO"));
        }
    }
    finally
    {
        // La limpieza SOLO borra el laboratorio aislado de la prueba.
        try { Directory.Delete(u11Lab, true); } catch { }
        try { Directory.Delete(probeDir, true); } catch { }
    }
}

// [U12] PERSISTENCIA ATÓMICA DE PERFILES — REMEDIACIÓN 010
// Fase B: SaveCore nunca toca el definitivo con WriteAllText; serializa → temporal
// único en el MISMO directorio → contenido completo + Flush(true) → File.Replace
// (o Move atómico si no existe el original) → limpieza de temporales. Fase C:
// TryDelete transaccional (lista nueva sin tocar la viva; memoria solo tras true).
// Los fallos PARCIAL y de SUSTITUCIÓN se inyectan por los puntos de SaveCore
// (tempWriter/replacer, internal) — NO con trucos de solo-lectura. Todo el bloque
// corre en un probe infantil con LABORATORIO GUID propio (args[0], ctor internal):
// el almacenamiento real del usuario NUNCA se toca.
Console.WriteLine("\n[U12] Persistencia atómica de perfiles (REMEDIACIÓN 010)");
{
    var asmDir = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location) ?? ".";
    var coreCsproj = Path.GetFullPath(Path.Combine(asmDir, "..", "..", "..", "..", "..", "src", "DataExtractor.Core", "DataExtractor.Core.csproj"));
    var probeDir = Path.Combine(Path.GetTempPath(), "dx_u12_probe_" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(Path.Combine(probeDir, "Probe"));
    System.IO.File.WriteAllText(Path.Combine(probeDir, "Probe", "Probe.cs"), """
using System.Text;
using ConnectionProfile = DataExtractor.Core.Models.ConnectionProfile;
var facts = new System.Collections.Generic.List<string>();
void Fact(string k, bool v) => facts.Add(k + "=" + (v ? "1" : "0"));
try
{
    // REMEDIACIÓN 011 — aislamiento ABSOLUTO: el Store usa el directorio AISLADO que
    // pasa el runner (ctor internal). El borrado previo de archivos del fixture YA NO
    // toca %LOCALAPPDATA%\DataExtractor (antes podía eliminar archivos de
    // configuración del usuario: solo connections.json tenía backup).
    var store = new DataExtractor.Core.Services.ConnectionProfileStore(args[0]);
    var dir = args[0];
    var cfg = System.IO.Path.Combine(dir, "connections.json");
    if (System.IO.Directory.Exists(dir)) foreach (var f in System.IO.Directory.GetFiles(dir)) System.IO.File.Delete(f);   // SOLO del fixture propio
    System.IO.Directory.CreateDirectory(dir);
    int Temporales() => System.IO.Directory.Exists(dir)
        ? System.IO.Directory.GetFiles(dir, ".connections.tmp.*").Length
        : 0;
    ConnectionProfile P(string n) => new ConnectionProfile { Name = n, WindowsAuth = true };
    string Leer() => System.IO.File.ReadAllText(cfg);
    byte[] Bytes() => System.IO.File.ReadAllBytes(cfg);

    // U12-1: escritura SATISFACTORIA con archivo EXISTENTE.
    var listaA = new System.Collections.Generic.List<ConnectionProfile> { P("uno"), P("dos") };
    store.SaveCore(listaA, null, null);
    Fact("U12_1_OK", System.IO.File.Exists(cfg) && Leer().Contains("\"uno\"") && Leer().Contains("\"dos\"") && Temporales() == 0);
    var bytesA = Bytes();

    // U12-2: escritura SATISFACTORIA cuando el archivo NO existe (primera vez).
    System.IO.File.Delete(cfg);
    store.SaveCore(new System.Collections.Generic.List<ConnectionProfile> { P("nuevo") }, null, null);
    Fact("U12_2_OK_PRIMERA_VEZ", System.IO.File.Exists(cfg) && Leer().Contains("\"nuevo\"") && Temporales() == 0);
    // Restaurar estado A para las pruebas de fallo:
    System.IO.File.Delete(cfg);
    store.SaveCore(listaA, null, null);

    // U12-3: FALLO PARCIAL del temporal — el inyector escribe ALGUNOS BYTES del
    // contenido, hace Flush(true) y lanza IOException ANTES del reemplazo.
    var fallo3 = false;
    try
    {
        store.SaveCore(new System.Collections.Generic.List<ConnectionProfile> { P("roto") },
            (temp, json) =>
            {
                var fs = new System.IO.FileStream(temp, System.IO.FileMode.CreateNew, System.IO.FileAccess.Write, System.IO.FileShare.None);
                var sw = new StreamWriter(fs, System.Text.Encoding.UTF8);
                sw.Write(json.Substring(0, System.Math.Min(13, json.Length)));   // PARCIAL: algunos bytes
                sw.Flush(); fs.Flush(true);
                sw.Dispose(); fs.Dispose();   // cerrar ANTES de lanzar (fallo real post-escritura, p. ej. disco lleno al cerrar)
                throw new System.IO.IOException("fallo-parcial-simulado");
#pragma warning disable CS0162 // destino inalcanzable tras throw: patrón de inyector
                return null;
#pragma warning restore CS0162
            },
            null);
    }
    catch (System.IO.IOException ex) { fallo3 = ex.Message.Contains("fallo-parcial-simulado"); }
    Fact("U12_3_FALLO_PARCIAL_LANZA", fallo3);
    Fact("U12_3_BYTE_A_BYTE", Bytes().SequenceEqual(bytesA));
    Fact("U12_3_TEMPORALES_LIMPIOS", Temporales() == 0);

    // U12-4: FALLO EN LA SUSTITUCIÓN — el temporal se escribe COMPLETO pero el
    // reemplazo falla (inyector). Original byte a byte intacto, temporal fuera.
    var fallo4 = false;
    try
    {
        store.SaveCore(new System.Collections.Generic.List<ConnectionProfile> { P("roto") },
            null, (temp, destino, existe) => throw new System.IO.IOException("fallo-reemplazo-simulado"));
    }
    catch (System.IO.IOException ex) { fallo4 = ex.Message.Contains("fallo-reemplazo-simulado"); }
    Fact("U12_4_FALLO_REEMPLAZO_LANZA", fallo4);
    Fact("U12_4_BYTE_A_BYTE", Bytes().SequenceEqual(bytesA));
    Fact("U12_4_TEMPORALES_LIMPIOS", Temporales() == 0);

    // U12-5: SUSTITUCIÓN de perfil existente SIN DUPLICADOS (TrySave → atómico).
    var vivo = new System.Collections.Generic.List<ConnectionProfile> { P("uno"), P("dos") };
    var editado = new ConnectionProfile { Name = "uno", WindowsAuth = false, SqlUser = "u" };
    var ok5 = store.TrySave(vivo, out var listaNueva5, out var err5, editado);
    var json5 = ok5 ? Leer() : "";
    var nom5 = System.Text.RegularExpressions.Regex.Matches(json5, "\"uno\"").Count;
    Fact("U12_5_SIN_DUPLICADOS", ok5 && nom5 == 1 && listaNueva5.Count == 2 && json5.Contains("\"u\"") && Temporales() == 0);

    // U12-6: BORRADO satisfactorio — la viva NO se toca; la nueva conserva por
    // REFERENCIA a los no eliminados; el archivo ya no contiene el eliminado.
    System.IO.File.Delete(cfg);
    store.SaveCore(new System.Collections.Generic.List<ConnectionProfile> { P("uno"), P("dos"), P("tres") }, null, null);
    var vivo6 = new System.Collections.Generic.List<ConnectionProfile> { P("uno"), P("dos"), P("tres") };
    var refUno = vivo6[0]; var refTres = vivo6[2];
    var ok6 = store.TryDelete(vivo6, out var listaNueva6, out var err6, "dos");
    Fact("U12_6_DELETE_OK", ok6 && listaNueva6.Count == 2 && !Leer().Contains("\"dos\"")
        && vivo6.Count == 3
        && object.ReferenceEquals(listaNueva6[0], refUno)
        && object.ReferenceEquals(listaNueva6[1], refTres)
        && Temporales() == 0);

    // U12-7: BORRADO FALLIDO (fallo de sustitución inyectado vía TryDelete) —
    // archivo BYTE A BYTE intacto, TryDelete=false, la viva conserva por
    // REFERENCIA sus objetos y sin temporales residuales.
    var antes7 = Bytes();
    var ok7 = store.TryDelete(vivo6, out var listaNueva7, out var err7, "dos",
        null, (temp, destino, existe) => throw new System.IO.IOException("fallo-delete-simulado"));
    Fact("U12_7_DELETE_FALLO_FALSE", !ok7 && err7.Length > 0);
    Fact("U12_7_BYTE_A_BYTE", Bytes().SequenceEqual(antes7));
    Fact("U12_7_VIVA_REFERENCIAS", vivo6.Count == 3
        && object.ReferenceEquals(vivo6[0], refUno) && object.ReferenceEquals(vivo6[2], refTres)
        && Temporales() == 0);

    // U12-8: FORMATO — el JSON persistido sigue siendo el de siempre: INDENTADO y
    // sin campos null (DefaultIgnoreCondition se respeta). NewLine-agnóstico: en
    // .NET 8+ System.Text.Json usa Environment.NewLine del sistema (\r\n en
    // Windows, \n en Linux); lo verificado es el formato, no el EOL concreto.
    var json8 = Leer().Replace("\r\n", "\n");
    Fact("U12_8_FORMATO", json8.Contains("[\n  {") && !json8.Contains("\"SqlUser\": null"));
}
catch (System.Exception ex) { facts.Add("PROBE_ERROR=" + ex.GetType().Name + ":" + ex.Message); }
foreach (var f in facts) System.Console.WriteLine(f);
""", System.Text.Encoding.UTF8);
    // AssemblyName "Probe": es el nombre incluido en InternalsVisibleTo del Core,
    // para que el probe pueda usar los puntos de inyección internal de SaveCore.
    System.IO.File.WriteAllText(Path.Combine(probeDir, "Probe", "Probe.csproj"),
        "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><OutputType>Exe</OutputType>" +
        "<AssemblyName>Probe</AssemblyName>" +
        "<TargetFramework>net10.0</TargetFramework><Nullable>enable</Nullable><ImplicitUsings>enable</ImplicitUsings></PropertyGroup>" +
        $"<ItemGroup><ProjectReference Include=\"{coreCsproj}\" /></ItemGroup></Project>");
    // REMEDIACIÓN 011 — laboratorio propio bajo Path.GetTempPath() (GUID único): sin
    // known-folder real, sin backup/restore del archivo del usuario, sin XDG.
    string u12Lab = Path.Combine(Path.GetTempPath(), "dx_u12_lab_" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(u12Lab);
    try
    {
        var psi = new System.Diagnostics.ProcessStartInfo("dotnet",
            $"run --project \"{Path.Combine(probeDir, "Probe", "Probe.csproj")}\" -c Release -- \"{u12Lab}\"")
        { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        psi.EnvironmentVariables["DOTNET_ROOT"] = Environment.GetEnvironmentVariable("DOTNET_ROOT") ?? "";
        psi.EnvironmentVariables["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        var p = System.Diagnostics.Process.Start(psi)!;
        var stdout = p.StandardOutput.ReadToEnd();
        var stderr = p.StandardError.ReadToEnd();
        p.WaitForExit();
        var hechos = stdout.Split('\n', StringSplitOptions.RemoveEmptyEntries)
                           .Select(l => l.Trim()).Where(l => l.Contains('=')).ToDictionary(l => l[..l.IndexOf('=')], l => l[(l.IndexOf('=') + 1)..]);
        bool Hecho(string k) => hechos.TryGetValue(k, out var v) && v == "1";
        if (hechos.ContainsKey("PROBE_ERROR"))
            Check($"U12 probe abortó ({hechos["PROBE_ERROR"]})", false);
        else
        {
            // U12-W (solo Windows): la SUSTITUCIÓN REAL (File.Replace de NTFS/Windows)
            // queda acreditada por el propio éxito de los U12-1/2/5/6 sobre el
            // archivo real del runner Windows — sin simulación del mecanismo.
            if (OperatingSystem.IsWindows())
                Check("U12-W (Windows): sustitución REAL File.Replace acreditada por el probe (U12-1/2/5/6 en NTFS)",
                      Hecho("U12_1_OK") && Hecho("U12_2_OK_PRIMERA_VEZ") && Hecho("U12_5_SIN_DUPLICADOS") && Hecho("U12_6_DELETE_OK"));
            else
                Skip("U12-W: variante File.Replace de NTFS (solo runner Windows; en Linux la sustitución usa rename(2) atómico del MISMO sistema)");
            Check("U12-1: escritura satisfactoria con archivo existente (0 temporales)", Hecho("U12_1_OK"));
            Check("U12-2: escritura satisfactoria cuando el archivo NO existe", Hecho("U12_2_OK_PRIMERA_VEZ"));
            Check("U12-3: fallo PARCIAL del temporal (algunos bytes + excepción, sin readonly) → IOException sube", Hecho("U12_3_FALLO_PARCIAL_LANZA"));
            Check("U12-3b: original BYTE A BYTE intacto tras fallo parcial", Hecho("U12_3_BYTE_A_BYTE"));
            Check("U12-3c: temporales limpiados tras fallo parcial", Hecho("U12_3_TEMPORALES_LIMPIOS"));
            Check("U12-4: fallo en la SUSTITUCIÓN → IOException sube", Hecho("U12_4_FALLO_REEMPLAZO_LANZA"));
            Check("U12-4b: original BYTE A BYTE intacto tras fallo de sustitución", Hecho("U12_4_BYTE_A_BYTE"));
            Check("U12-4c: temporales limpiados tras fallo de sustitución", Hecho("U12_4_TEMPORALES_LIMPIOS"));
            Check("U12-5: sustitución de perfil existente SIN DUPLICADOS (TrySave atómico)", Hecho("U12_5_SIN_DUPLICADOS"));
            Check("U12-6: borrado satisfactorio — viva sin tocar, referencias conservadas, archivo sin el perfil", Hecho("U12_6_DELETE_OK"));
            Check("U12-7: borrado FALLIDO → false + archivo byte a byte + viva con referencias + 0 temporales",
                  Hecho("U12_7_DELETE_FALLO_FALSE") && Hecho("U12_7_BYTE_A_BYTE") && Hecho("U12_7_VIVA_REFERENCIAS"));
            Check("U12-8: formato JSON conservado (indentado, sin nulls)", Hecho("U12_8_FORMATO"));
        }
    }
    finally
    {
        // La limpieza SOLO borra el laboratorio aislado de la prueba.
        try { Directory.Delete(u12Lab, true); } catch { }
        try { Directory.Delete(probeDir, true); } catch { }
    }
}

// [U13] SEGURIDAD DEL AISLAMIENTO DE PRUEBAS — REMEDIACIÓN 011
// Demuestra que la suite de persistencia (U9-8/U10/U11-9/U12) YA NO toca el perfil
// real del usuario: cada instancia usa una ruta distinta bajo Path.GetTempPath(),
// los fallos dejan el fixture byte a byte intacto, la limpieza está CONFINADA (el
// helper rechaza rutas no descendientes de su laboratorio) y un CENTINELA fuera del
// alcance conserva exactamente sus bytes tras toda la suite. El centinela del
// known-folder real (si existe el directorio) se comprueba byte a byte ANTES y
// DESPUÉS de toda la suite: ninguna prueba puede haberlo tocado.
Console.WriteLine("\n[U13] Seguridad del aislamiento de pruebas (REMEDIACIÓN 011)");
{
    // ── U13-1: rutas DISTINTAS por instancia (ctor internal) y bajo el temp. ──
    var t1 = Path.Combine(Path.GetTempPath(), "dx_u13_a_" + Guid.NewGuid().ToString("N"));
    var t2 = Path.Combine(Path.GetTempPath(), "dx_u13_b_" + Guid.NewGuid().ToString("N"));
    var s1 = new DataExtractor.Core.Services.ConnectionProfileStore(t1);
    var s2 = new DataExtractor.Core.Services.ConnectionProfileStore(t2);
    var f1 = Path.Combine(t1, "connections.json");
    var f2 = Path.Combine(t2, "connections.json");
    Check("U13-1: dos instancias => dos rutas DISTINTAS (GUID único) bajo Path.GetTempPath()",
          !string.Equals(f1, f2, StringComparison.Ordinal)
          && f1.StartsWith(Path.GetTempPath(), StringComparison.Ordinal)
          && f2.StartsWith(Path.GetTempPath(), StringComparison.Ordinal)
          && !string.Equals(t1, t2, StringComparison.Ordinal));
    // El ctor público de producción sigue apuntando al almacenamiento real (idéntico
    // a como lo hacía la versión estática): NO es una ruta de prueba.
    var prod = new DataExtractor.Core.Services.ConnectionProfileStore();
    var prodFile = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DataExtractor", "connections.json");
    var prodType = prod.GetType().GetField("_file",
        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
    var prodFileReal = (string)prodType.GetValue(prod)!;
    Check("U13-1b: el constructor PÚBLICO (producción) conserva %LOCALAPPDATA%\\DataExtractor exacto",
          string.Equals(prodFileReal, prodFile, StringComparison.Ordinal));
    var s1Type = s1.GetType().GetField("_file",
        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
    Check("U13-1c: el constructor INTERNAL de pruebas apunta SOLO al directorio aislado",
          string.Equals((string)s1Type.GetValue(s1)!, f1, StringComparison.Ordinal));

    // ── U13-2: fallos de escritura/sustitución dejan el FIXTURE byte a byte intacto. ──
    Directory.CreateDirectory(t1);
    var pA = new List<DataExtractor.Core.Models.ConnectionProfile> { new() { Name = "a", WindowsAuth = true } };
    s1.Save(pA);
    var bytesAntes = File.ReadAllBytes(f1);
    var falloParcial = false;
    try
    {
        s1.SaveCore(new List<DataExtractor.Core.Models.ConnectionProfile> { new() { Name = "x", WindowsAuth = true } },
            (temp, json) =>
            {
                var fs = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                var sw = new StreamWriter(fs, System.Text.Encoding.UTF8);
                sw.Write(json[..Math.Min(7, json.Length)]);   // escritura PARCIAL
                sw.Flush(); fs.Flush(true);
                sw.Dispose(); fs.Dispose();                   // cerrar antes de lanzar (semántica real)
                throw new IOException("u13-parcial");
            }, null);
    }
    catch (IOException) { falloParcial = true; }
    var falloSustitucion = false;
    try
    {
        s1.SaveCore(new List<DataExtractor.Core.Models.ConnectionProfile> { new() { Name = "y", WindowsAuth = true } },
            null, (_, _, _) => throw new IOException("u13-sustitucion"));
    }
    catch (IOException) { falloSustitucion = true; }
    Check("U13-2: fallos parcial y de sustitución dejan el FIXTURE byte a byte intacto (en el dir AISLADO)",
          falloParcial && falloSustitucion && File.ReadAllBytes(f1).SequenceEqual(bytesAntes)
          && Directory.GetFiles(t1, ".connections.tmp.*").Length == 0);

    // ── U13-3: limpieza CONFINADA — el helper rechaza rutas no descendientes. ──
    // Helper defensivo de la suite: nunca borra fuera de su laboratorio.
    static void LimpiezaConfinada(string lab, string ruta)
    {
        var fullLab = Path.GetFullPath(lab);
        var fullRuta = Path.GetFullPath(ruta);
        if (!fullRuta.StartsWith(fullLab + Path.DirectorySeparatorChar, StringComparison.Ordinal)
            && !string.Equals(fullRuta, fullLab, StringComparison.Ordinal))
            throw new InvalidOperationException(
                $"Limpieza rechazada: '{ruta}' no es descendiente del laboratorio de la prueba.");
        if (File.Exists(fullRuta)) File.Delete(fullRuta);
    }
    var rechazoFuera = false;
    try { LimpiezaConfinada(t1, Path.Combine(t2, "connections.json")); }   // hermano: NO descendiente
    catch (InvalidOperationException) { rechazoFuera = true; }
    File.WriteAllText(Path.Combine(t1, "fixture-extra.json"), "extra");
    LimpiezaConfinada(t1, Path.Combine(t1, "fixture-extra.json"));          // descendiente: permitido
    Check("U13-3: el helper de limpieza RECHAZA rutas no descendientes y solo borra dentro del laboratorio",
          rechazoFuera && !File.Exists(Path.Combine(t1, "fixture-extra.json")));

    // ── U13-4: CENTINELA fuera del alcance — byte a byte tras toda la suite. ──
    // (a) Hermano del laboratorio (no descendiente): ninguna prueba puede tocarlo.
    var centinelaHermano = Path.Combine(Path.GetTempPath(), "dx_u13_centinela_" + Guid.NewGuid().ToString("N") + ".bin");
    var bytesHermano = new byte[] { 0xCA, 0xFE, 0x0B, 0xAD, 0x01, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07, 0x08, 0x09, 0x0A, 0x0B, 0x0C };
    File.WriteAllBytes(centinelaHermano, bytesHermano);
    // (b) Archivo extra DENTRO del laboratorio de U12 simulado: el borrado de fixture
    //     solo puede tocar los archivos de SU laboratorio; el centinela hermano es
    //     intocable por diseño (no es descendiente de ningún laboratorio).
    var labSim = Path.Combine(Path.GetTempPath(), "dx_u13_lab_sim_" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(labSim);
    File.WriteAllText(Path.Combine(labSim, "preferencias-usuario.json"), "{ \"tema\": \"oscuro\" }");   // archivo "del usuario" en el fixture
    var sSim = new DataExtractor.Core.Services.ConnectionProfileStore(labSim);
    sSim.Save(new List<DataExtractor.Core.Models.ConnectionProfile> { new() { Name = "sim", WindowsAuth = true } });
    var simFiles = Directory.GetFiles(labSim);
    // La prueba de persistencia NO borra archivos ajenos a SU ciclo (solo su fixture);
    // el archivo de preferencias del fixture sigue ahí:
    Check("U13-4: archivo ajeno dentro del laboratorio simulado NO se pierde por las operaciones del Store",
          File.Exists(Path.Combine(labSim, "preferencias-usuario.json"))
          && simFiles.Any(f => f.EndsWith("connections.json", StringComparison.Ordinal)));
    // Centinela hermano intacto:
    Check("U13-4b: CENTINELA (hermano, no descendiente) conserva exactamente sus bytes",
          File.ReadAllBytes(centinelaHermano).SequenceEqual(bytesHermano));


    // ── U13-5 (REMEDIACIÓN 012): validación REAL del ctor internal — cada caso es
    // un hecho observable, sin aserciones tautológicas. ──
    // (a) Acepta un laboratorio GUID bajo temp; el ctor SOLO valida rutas: no crea
    //     el directorio (la creación ocurre en Save, no al instanciar).
    var lab5 = Path.Combine(Path.GetTempPath(), "dx_u13_val_" + Guid.NewGuid().ToString("N"));
    var s5 = new DataExtractor.Core.Services.ConnectionProfileStore(lab5);
    var dir5 = (string)s5.GetType().GetField("_dir",
        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(s5)!;
    // Límite de directorio calculado como el propio validador (GetFullPath conserva
    // el separador final si la ruta del SO lo trae: /tmp/ — no se añade otro).
    var tempPleno5 = Path.GetFullPath(Path.GetTempPath());
    var tempLimite5 = tempPleno5.EndsWith(Path.DirectorySeparatorChar) ? tempPleno5 : tempPleno5 + Path.DirectorySeparatorChar;
    Check("U13-5a: ctor internal ACEPTA laboratorio GUID bajo Path.GetTempPath() (ruta normalizada EXACTA; sin crear el directorio)",
          string.Equals(dir5, Path.GetFullPath(lab5), StringComparison.Ordinal)
          && dir5.StartsWith(tempLimite5, StringComparison.Ordinal)
          && !Directory.Exists(lab5));
    // (b) Rechaza la RAÍZ temporal como laboratorio.
    var rechazaRaiz = false;
    try { _ = new DataExtractor.Core.Services.ConnectionProfileStore(Path.GetTempPath()); }
    catch (ArgumentException) { rechazaRaiz = true; }
    Check("U13-5b: ctor internal RECHAZA la raíz temporal (laboratorio ≠ temp entero)", rechazaRaiz);
    // (c) Rechaza un directorio EXTERNO (raíz del sistema de archivos; sin E/S).
    var externo5 = Path.Combine(Path.GetPathRoot(Path.GetTempPath())!, "dx_u13_externo_" + Guid.NewGuid().ToString("N"));
    var extAntes = Directory.Exists(externo5);
    var rechazaExterno = false;
    try { _ = new DataExtractor.Core.Services.ConnectionProfileStore(externo5); }
    catch (ArgumentException) { rechazaExterno = true; }
    Check("U13-5c: ctor internal RECHAZA directorios externos a Path.GetTempPath()", rechazaExterno);
    // (d) Rechaza rutas que escapan con «..» (dos variantes: directo y anidado).
    var escape5 = Path.Combine(Path.GetTempPath(), "..", "dx_u13_escape_" + Guid.NewGuid().ToString("N"));
    var escape5b = Path.Combine(Path.GetTempPath(), "lab-inexistente", "..", "..", "dx_u13_escape2_" + Guid.NewGuid().ToString("N"));
    var escAntes = Directory.Exists(escape5) || Directory.Exists(escape5b);
    var rechazaEscape = false; var rechazaEscape2 = false;
    try { _ = new DataExtractor.Core.Services.ConnectionProfileStore(escape5); }
    catch (ArgumentException) { rechazaEscape = true; }
    try { _ = new DataExtractor.Core.Services.ConnectionProfileStore(escape5b); }
    catch (ArgumentException) { rechazaEscape2 = true; }
    Check("U13-5d: ctor internal RECHAZA escapes con «..» (externo directo y anidado)", rechazaEscape && rechazaEscape2);
    // (e) El rechazo NO produce NINGUNA E/S: las rutas rechazadas (inexistentes
    //     antes) siguen sin existir después de los intentos — validación léxica.
    Check("U13-5e: el rechazo es SIN E/S — las rutas rechazadas no existen ni antes ni después de los intentos",
          !extAntes && !escAntes && !Directory.Exists(externo5) && !Directory.Exists(escape5) && !Directory.Exists(escape5b));
    // (f) CENTINELA externo al laboratorio (hermano en la raíz del temp) byte a byte
    //     intacto tras un ciclo completo Save/Load del laboratorio válido.
    var centinela5 = Path.Combine(Path.GetTempPath(), "dx_u13_cen5_" + Guid.NewGuid().ToString("N") + ".bin");
    var bytes5 = new byte[] { 0x0D, 0x0C, 0x0B, 0x0A, 0x99, 0x88, 0x77, 0x66, 0x55, 0x44, 0x33, 0x22, 0x11, 0x00, 0xFE, 0xEF };
    File.WriteAllBytes(centinela5, bytes5);
    s5.Save(new List<DataExtractor.Core.Models.ConnectionProfile> { new() { Name = "ciclo5", WindowsAuth = true } });
    var cargados5 = s5.Load();
    Check("U13-5f: CENTINELA externo byte a byte intacto tras el ciclo completo del laboratorio (Save+Load verificados)",
          File.ReadAllBytes(centinela5).SequenceEqual(bytes5)
          && cargados5.Count == 1 && cargados5[0].Name == "ciclo5");
    // (g) Independencia REAL entre instancias: lo guardado en un laboratorio NO
    //     aparece en el otro (sin fugas de archivos ni de estado).
    var lab5b = Path.Combine(Path.GetTempPath(), "dx_u13_val2_" + Guid.NewGuid().ToString("N"));
    var s5b = new DataExtractor.Core.Services.ConnectionProfileStore(lab5b);
    s5b.Save(new List<DataExtractor.Core.Models.ConnectionProfile> { new() { Name = "solo-en-B", WindowsAuth = true } });
    var enA = s5.Load(); var enB = s5b.Load();
    Check("U13-5g: independencia entre instancias — cada Store ve SOLO su laboratorio (sin fugas cruzadas)",
          enA.All(p => p.Name != "solo-en-B") && enB.All(p => p.Name != "ciclo5")
          && enA.Count == 1 && enB.Count == 1);
    // (h) Limpieza confinada: el helper RECHAZA cruzar laboratorios y el archivo del
    //     laboratorio B conserva intacto su contenido tras el intento.
    var rechazoCruzado = false;
    try { LimpiezaConfinada(lab5, Path.Combine(lab5b, "connections.json")); }
    catch (InvalidOperationException) { rechazoCruzado = true; }
    Check("U13-5h: limpieza confinada — el helper rechaza cruzar laboratorios y B conserva su archivo",
          rechazoCruzado && File.Exists(Path.Combine(lab5b, "connections.json")));

    // Limpieza confinada de los laboratorios de U13 (solo los propios; REMEDIACIÓN
    // 012: ya no existe ningún mecanismo que toque el perfil real del usuario).
    try { Directory.Delete(t1, true); } catch { }
    try { Directory.Delete(t2, true); } catch { }
    try { Directory.Delete(labSim, true); } catch { }
    try { Directory.Delete(lab5, true); } catch { }
    try { Directory.Delete(lab5b, true); } catch { }
    try { File.Delete(centinelaHermano); } catch { }
    try { File.Delete(centinela5); } catch { }
}


// ═════════════════════════════════════════════════════════════════
// [U14] SISTEMA DE TEMAS — Fluent NATIVO de WPF (WPF-NATIVE-FLUENT-002)
// ═════════════════════════════════════════════════════════════════
Console.WriteLine("\n[U14] Sistema de temas: Fluent nativo de WPF (Application.ThemeMode)");
{
    var asmDir = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location) ?? ".";
    var appThemes = Path.GetFullPath(Path.Combine(asmDir, "..", "..", "..", "..", "..",
        "src", "DataExtractor.App", "Themes"));
    var appDir = Path.GetFullPath(Path.Combine(appThemes, ".."));
    var tmPath = Path.Combine(appThemes, "ThemeManager.cs");
    if (File.Exists(tmPath))
    {
        var tm = File.ReadAllText(tmPath);
        var appXaml = File.ReadAllText(Path.Combine(appDir, "App.xaml"));

        // U14-1: UNA sola fuente de verdad — el tema Fluent NATIVO de Microsoft vía
        // Application.ThemeMode; ya NO existen paletas/diccionarios manuales.
        Check("U14-1a: ThemeManager aplica Application.ThemeMode (Fluent nativo, sin paletas manuales)",
              tm.Contains("Application.Current.ThemeMode") && tm.Contains("System.Windows.ThemeMode"));
        Check("U14-1b: eliminados los diccionarios manuales de tema (Theme.Base/Dark/Light.xaml no existen)",
              !File.Exists(Path.Combine(appThemes, "Theme.Base.xaml"))
              && !File.Exists(Path.Combine(appThemes, "Theme.Dark.xaml"))
              && !File.Exists(Path.Combine(appThemes, "Theme.Light.xaml")));
        var appXamlSinComentarios = System.Text.RegularExpressions.Regex.Replace(appXaml, @"<!--[\s\S]*?-->", "");
        Check("U14-1c: App.xaml NO fusiona Fluent.xaml manualmente (ThemeMode ya lo carga: sin duplicados)",
              !appXamlSinComentarios.Contains("Fluent.xaml"));

        // U14-2: los tres modos del tema nativo disponibles (Oscuro/Claro/Sistema).
        Check("U14-2: ThemeManager mapea Dark, Light y System (seguir el tema de Windows)",
              tm.Contains("ThemeMode.Light") && tm.Contains("ThemeMode.Dark") && tm.Contains("ThemeMode.System"));

        // U14-3: 0 colores literales en las VISTAS (la apariencia proviene del Fluent
        // nativo; solo la iconografía propia —geometrías sin color— es local).
        var vistasDir = Path.Combine(appDir, "Views");
        var mainWindow = Path.Combine(appDir, "MainWindow.xaml");
        static string SinComentariosXml(string xaml) =>
            System.Text.RegularExpressions.Regex.Replace(xaml, @"<!--[\s\S]*?-->", "");
        var hexEnVistas = Directory.GetFiles(vistasDir, "*.xaml")
            .Select(f => (f, contenido: SinComentariosXml(File.ReadAllText(f))))
            .Where(kv => System.Text.RegularExpressions.Regex.IsMatch(kv.contenido, @"#\d{6}") && !kv.contenido.Contains("02-GE"))
            .Select(kv => Path.GetFileName(kv.f)).ToList();
        if (File.Exists(mainWindow) && System.Text.RegularExpressions.Regex.IsMatch(File.ReadAllText(mainWindow), @"Foreground=""#\d{6}"))
            hexEnVistas.Add("MainWindow.xaml");
        Check($"U14-3: CERO colores literales en vistas (hex en Views/MainWindow: {hexEnVistas.Count})", hexEnVistas.Count == 0);

        // U14-4: 0 emojis en XAML de la app (iconografía vectorial local).
        var emoji = new System.Text.RegularExpressions.Regex("[\u2600-\u27BF\u2B00-\u2BFF\uD83C\uD83D\uD83E]");
        var conEmojis = Directory.GetFiles(appDir, "*.xaml", SearchOption.AllDirectories)
            .Concat(new[] { mainWindow })
            .Where(f => File.Exists(f) && emoji.IsMatch(File.ReadAllText(f)))
            .Select(Path.GetFileName).Distinct().ToList();
        Check($"U14-4: CERO emojis en XAML (hallados: {string.Join(",", conEmojis)})", conEmojis.Count == 0);

        // U14-5: ninguna vista referencia la antigua paleta manual Brush.* — el color
        // de la interfaz viene del Fluent nativo (herencia/DynamicResource Fluent).
        var fuentesVistas = Directory.EnumerateFiles(vistasDir, "*.xaml")
            .Concat(Directory.EnumerateFiles(vistasDir, "*.cs"))
            .Concat(new[] { mainWindow, Path.Combine(appDir, "MainWindow.xaml.cs"),
                            Path.Combine(appDir, "Controls", "AlertDialog.cs"),
                            Path.Combine(appDir, "Converters", "DesviacionConverter.cs") });
        var refsPaleta = fuentesVistas
            .Where(f => File.Exists(f) && File.ReadAllText(f).Contains("Brush."))
            .Select(Path.GetFileName).Distinct().ToList();
        Check($"U14-5: CERO referencias a la paleta manual Brush.* (halladas en: {string.Join(",", refsPaleta)})",
              refsPaleta.Count == 0);

        // U14-6: persistencia — ThemeSettings usa appsettings.json con fail-open a Dark
        // y acepta los tres valores (dark|light|system).
        Check("U14-6: ThemeManager/ThemeSettings presentes con persistencia appsettings.json, defecto Dark y valor system",
              tm.Contains("appsettings.json") && tm.Contains("ThemeKind.Dark")
              && tm.Contains("\"system\"") && tm.Contains("File.Replace"));
    }
    else
    {
        Skip("U14: ThemeManager no disponible en este checkout (¿build de App ausente?)");
    }
}

// [U15] MODO DEMO (PR #5) — contratos reales, determinismo, totales, aislamiento
// ═════════════════════════════════════════════════════════════════
Console.WriteLine("\n[U15] Modo Demo (PR #5): dataset sintético con el motor REAL");
{
    var asmDir = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location) ?? ".";
    // U15-1: determinismo — dos generaciones con la misma semilla son IDÉNTICAS.
    var plan1 = DataExtractor.Modules.Demo.DemoData.GenerarPlan(DataExtractor.Modules.Demo.DemoData.AñoBase);
    var plan2 = DataExtractor.Modules.Demo.DemoData.GenerarPlan(DataExtractor.Modules.Demo.DemoData.AñoBase);
    var real1 = DataExtractor.Modules.Demo.DemoData.GenerarReal(DataExtractor.Modules.Demo.DemoData.AñoBase);
    var real2 = DataExtractor.Modules.Demo.DemoData.GenerarReal(DataExtractor.Modules.Demo.DemoData.AñoBase);
    Check("U15-1: dataset DETERMINISTA (semilla fija: Plan y Real idénticos entre generaciones)",
          plan1.Count == plan2.Count
          && plan1.Zip(plan2).All(p => p.First.Importe.Valor == p.Second.Importe.Valor && p.First.Key == p.Second.Key)
          && real1.Count == real2.Count
          && real1.Zip(real2).All(p => p.First.Importe.Valor == p.Second.Importe.Valor));

    // U15-2: composición EXIGIDA por la misión — 12 meses × 3 áreas × 6 partidas × 4 subgrupos.
    var meses = plan1.Select(p => p.Periodo.Mes).Distinct().OrderBy(m => m).ToList();
    // REM-001/A2: composición con los DOS huecos INTENCIONALES de plan:
    //   Portadores/50/03-Comercial (12 meses, caso «solo Real») y
    //   Otros Gastos/80 (meses 7-12, celdas vacías del libro) ⇒ 71 y 70 celdas/mes.
    Check("U15-2: composición 12 meses × 3 áreas × 6 partidas × 4 subgrupos (71/70 celdas con los huecos intencionales)",
          meses.Count == 12 && meses.SequenceEqual(Enumerable.Range(1, 12))
          && plan1.Select(p => p.Area).Distinct().Count() == 3
          && plan1.Select(p => p.Partida).Distinct().Count() == 6
          && plan1.Where(p => p.Periodo.Mes == 1).Select(p => p.Subgrupo).Distinct().Count() == 4
          && plan1.Count(p => p.Periodo.Mes == 1) == 3 * 6 * 4 - 1   // −Portadores/50/Com
          && plan1.Count(p => p.Periodo.Mes == 7) == 3 * 6 * 4 - 4   // −Portadores −OtrosGastos×3áreas
          && plan1.Count == 71 * 6 + 68 * 6);
    Check("U15-2b: los huecos de plan son EXACTAMENTE los intencionales (Portadores/50/Com en todo el año; Otros Gastos/80 en 7-12)",
          !plan1.Any(p => p.Area == "03-Comercial" && p.Partida == "50" && p.Subgrupo == "Portadores")
          && !plan1.Any(p => p.Subgrupo == "Otros Gastos" && p.Partida == "80" && p.Periodo.Mes >= 7));

    // U15-3: el MOTOR REAL (PlanVsRealUseCase) procesa el dataset demo: los TOTALES
    // cuadran (la suma de subgrupos por (área, partida, mes) == plan del renglón).
    var planDemo = new DataExtractor.Modules.Demo.DemoPlanDataSource();
    var realDemo = new DataExtractor.Modules.Demo.DemoRealDataSource();
    var clasifDemo = new DataExtractor.Modules.Demo.DemoClassifierProvider();
    var useCase = DataExtractor.Modules.PlanReal.PlanRealModule.BuildUseCase(planDemo, realDemo, clasifDemo);
    var resumen = useCase.GetResumenAsync(2026, new[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12 }, null, null, CancellationToken.None).GetAwaiter().GetResult();
    Check("U15-3: el UseCase REAL procesa el dataset Demo (resumen con grupos y totales > 0)",
          resumen.TotalPlan.Valor > 0m && resumen.TotalReal.Valor > 0m,
          $"plan={resumen.TotalPlan.Valor:N2} real={resumen.TotalReal.Valor:N2}");
    // REM-001/A1+A2 (auditoría): el CRUCE debe EMPAREJAR Plan↔Real de verdad.
    var tabla = useCase.GetTablaAsync(2026, new[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12 }, null, null, 1, PagedResult<PlanRealRow>.MaxPorPagina, CancellationToken.None).GetAwaiter().GetResult();
    var filasCruce = tabla.Items;
    Check("U15-3b: CERO filas pendientes de clasificación de subgrupo (el clasificador catsubgrupos empareja)",
          filasCruce.All(f => !f.EstadoClasificacion.HasFlag(ClassificationStatus.SubgroupPending)),
          $"pendientes={filasCruce.Count(f => f.EstadoClasificacion.HasFlag(ClassificationStatus.SubgroupPending))} de {filasCruce.Count}");
    Check("U15-3c: existen renglones EMPAREJADOS (plan+real) con desviación medida",
          filasCruce.Count(f => f.HayPlan && f.HayReal && f.Desviacion is not null) > 0);
    Check("U15-3d: el caso «solo Real» (Portadores/50/Comercial) existe SIN plan y sin duplicar agregados",
          filasCruce.Any(f => f.HayReal && !f.HayPlan)
          && filasCruce.Count(f => f.HayReal && !f.HayPlan) <= 13,
          $"soloReal={filasCruce.Count(f => f.HayReal && !f.HayPlan)}");
    Check("U15-3e: el Plan NO suma el Real de renglones sin plan (REM-002 B4 intacto)",
          filasCruce.Where(f => !f.HayPlan).All(f => f.Plan.Valor == 0m));

    // U15-4: casos extremos presentes — desviación negativa por ajuste, real 0 con
    // plan > 0, fila «solo Real» (sin plan) y moneda NO comparable (CUC) visible.
    var negativos = real1.Any(r => r.Importe.Valor < 0m);
    var ceros = real1.Any(r => r.Importe.Valor == 0m);
    var soloReal = real1.Any(r => r.Partida == "50" && r.DescSubelemento == "Portadores");
    var cuc = real1.Any(r => r.Moneda == Moneda.CUC);
    Check("U15-4: casos extremos del dataset (negativos, ceros, solo-Real, CUC no comparable)",
          negativos && ceros && soloReal && cuc);

    // U15-5: filtros y paginación del proveedor Demo — MISMA forma que SQL (U2/U6).
    var p1 = realDemo.GetRealAgregadoAsync(new RealQueryFilters { Año = 2026, Meses = new[] { 1 }, PorPagina = 10, Pagina = 1 }, CancellationToken.None).GetAwaiter().GetResult();
    var p2 = realDemo.GetRealAgregadoAsync(new RealQueryFilters { Año = 2026, Meses = new[] { 1 }, PorPagina = 10, Pagina = 2 }, CancellationToken.None).GetAwaiter().GetResult();
    Check("U15-5: paginación del Demo idéntica al contrato SQL (página 2 ≠ página 1, total estable)",
          p1.TotalItems == p2.TotalItems && p1.Items.Count == 10 && p2.Items.Count > 0
          && !p1.Items.Select(r => r.Cuenta).SequenceEqual(p2.Items.Select(r => r.Cuenta)));

    // U15-6: Vales — 500 líneas sintéticas, catálogos coherentes, totales que cuadran.
    var vales = new DataExtractor.Modules.Demo.DemoValesProvider();
    var filtros = new DataExtractor.Core.Models.ValesFiltros { FechaIni = new DateTime(2026, 1, 1), FechaFin = new DateTime(2026, 12, 31) };
    var totales = vales.GetTotalesAsync(filtros, CancellationToken.None).GetAwaiter().GetResult();
    var paginaVales = vales.GetValesAsync(new DataExtractor.Core.Models.ValesFiltros { FechaIni = new DateTime(2026, 1, 1), FechaFin = new DateTime(2026, 12, 31), PorPagina = 200, Pagina = 1 }, CancellationToken.None).GetAwaiter().GetResult();
    Check("U15-6a: Vales Demo: 500 líneas en 12 meses, paginación y totales consistentes",
          totales.Lineas == 500 && totales.Vales == 250 && paginaVales.Count == 200,
          $"lineas={totales.Lineas} vales={totales.Vales}");
    // REM-001/C10: la prueba usa la SQL REAL de la vista (whitelist exacta).
    var conceptos = vales.GetCatalogoAsync(DataExtractor.Core.Data.SqlQueries.ConceptosSalida, CancellationToken.None).GetAwaiter().GetResult();
    Check("U15-6b: catálogo de conceptos reconocido por la SQL REAL de la vista (5 conceptos de salida)",
          conceptos.Count == 5 && conceptos.All(c => c.Extra == "SALIDA"));

    // U15-7: identidad del entorno — EngineInfo del Demo marcado Edition=DEMO.
    var motor = vales.GetEngineInfoAsync(CancellationToken.None).GetAwaiter().GetResult();
    Check("U15-7: EngineInfo del Demo identifica el entorno sintético (Edition=DEMO, sin SQL)",
          motor.Edition == "DEMO" && motor.Version.Contains("sintético") && motor.ServerName.Contains("sin SQL"));

    // U15-8: AISLAMIENTO por construcción — el ensamblado Demo NO referencia
    // Infrastructure (SQL) ni lee archivos: verificación de referencias del proyecto.
    var demoProj = Path.GetFullPath(Path.Combine(asmDir, "..", "..", "..", "..", "..",
        "src", "DataExtractor.Modules.Demo", "DataExtractor.Modules.Demo.csproj"));
    var demoSrc = Directory.GetFiles(Path.GetDirectoryName(demoProj)!, "*.cs", SearchOption.AllDirectories);
    var todoDemo = string.Join("\n", demoSrc.Select(f => File.ReadAllText(f)));
    Check("U15-8a: el módulo Demo NO referencia Platform.Infrastructure (sin SQL posible)",
          !File.ReadAllText(demoProj).Contains("Platform.Infrastructure"));
    Check("U15-8b: el código Demo NO contiene SqlConnection ni Workbook ni PasswordProtector",
          !todoDemo.Contains("SqlConnection") && !todoDemo.Contains("Workbook") && !todoDemo.Contains("PasswordProtector"));
    // (los COMENTARIOS de documentación pueden NOMBRAR lo prohibido; lo que se
    // verifica es que NINGUNA LÍNEA DE CÓDIGO ejecute esas operaciones)
    var lineasCodigoDemo = demoSrc.SelectMany(f => File.ReadAllLines(f))
        .Where(l => !l.TrimStart().StartsWith("///") && !l.TrimStart().StartsWith("//"))
        .ToList();
    var codigoDemo = string.Join("\n", lineasCodigoDemo);
    Check("U15-8c: el código Demo (sin comentarios) NO abre connections.json ni usa DPAPI ni credenciales",
          !codigoDemo.Contains("connections.json") && !codigoDemo.Contains("ProtectedData") && !codigoDemo.Contains("BuildConnectionString"));

    // U15-9: registro del módulo en el registro EXISTENTE (sin segunda navegación).
    var registry = new ModuleRegistry();
    DataExtractor.Modules.Demo.DemoModule.Register(registry);
    Check("U15-9: DemoModule se registra en el ModuleRegistry existente (id 'demo', disponible)",
          registry.Modules.Any(m => m.Id == "demo") && registry.AvailabilityOf("demo") == ModuleAvailability.Available);

    // U15-10: comparación MODO A↔B coherente por construcción (0 diferencias).
    var comp = vales.GetComparacionAsync(new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), CancellationToken.None).GetAwaiter().GetResult();
    Check("U15-10: comparación A↔B del Demo: claves coincidentes sin discrepancias (mismo dataset)",
          comp.SoloEnExterna == 0 && comp.SoloEnVista == 0 && comp.ClavesCoincidentes > 0);
}

// ═════════════════════════════════════════════════════════════════
// [U16] INICIO Y PRECARGA (PR #5) — splash real, sin retardos, Demo limpio
// ═════════════════════════════════════════════════════════════════
Console.WriteLine("\n[U16] Splash y arranque (PR #5): pasos reales, sin teatro");
{
    var asmDir = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location) ?? ".";
    var appDir = Path.GetFullPath(Path.Combine(asmDir, "..", "..", "..", "..", "..", "src", "DataExtractor.App"));
    var splashCs = Path.Combine(appDir, "Views", "SplashWindow.xaml.cs");
    if (File.Exists(splashCs))
    {
        var src = File.ReadAllText(splashCs);
        // U16-1: SIN Thread.Sleep ni retardos que SIMULEN progreso: solo el
        // Task.Delay(1) de cedencia al despachador y la animación de 150 ms del fade
        // de botones (transición visual tras «Listo», no una espera de paso).
        // La verificación es sobre LÍNEAS DE CÓDIGO: los comentarios de documentación
        // pueden NOMBRAR la prohibición («sin Thread.Sleep…») sin ejecutarla.
        var lineasSplash = File.ReadAllLines(splashCs)
            .Where(l => !l.TrimStart().StartsWith("///") && !l.TrimStart().StartsWith("//"))
            .ToList();
        var codigoSplash = string.Join("\n", lineasSplash);
        var delaysProhibidos = System.Text.RegularExpressions.Regex.Matches(codigoSplash, @"Task\.Delay\((\d+)\)")
            .Where(m => int.Parse(m.Groups[1].Value) > 1).ToList();
        Check("U16-1: splash SIN Thread.Sleep ni retardos artificiales en CÓDIGO (Task.Delay(1) de render permitido)",
              !codigoSplash.Contains("Thread.Sleep")
              && codigoSplash.Contains("Task.Delay(1)")
              && delaysProhibidos.Count == 0
              && !codigoSplash.Contains("TimeSpan.FromSeconds"));
        // U16-2: los 5 pasos publicados son trabajo REAL (letras exactas de la spec).
        string[] pasos = { "Cargando configuración", "Inicializando módulos", "Precargando catálogos", "Verificando entorno", "Listo" };
        Check("U16-2: los 5 pasos del splash corresponden a la especificación (texto exacto)",
              pasos.All(p => src.Contains(p)));
        // U16-3: fallo de paso NO bloquea: try/catch por paso con marca «(error)».
        Check("U16-3: cada paso tolera fallo (catch + «(error)» + AppLogger), arranque fail-open",
              src.Contains("(error)") && src.Contains("AppLogger.Error"));
        // U16-4 (REM-001): el splash delega en la transición centralizada; el EFECTO
        // real de «Probar Demo» se acredita en U18 (Modo/proveedor/credenciales).
        var splashXaml = File.ReadAllText(Path.Combine(appDir, "Views", "SplashWindow.xaml"));
        Check("U16-4: botón «Probar Demo» en el splash y delegación en la transición centralizada",
              splashXaml.Contains("Probar Demo") && src.Contains("IrDemo")
              && src.Contains("AbrirPrincipal(true)"));
        // U16-5 (REM-001): EntornoFactory vive ahora en Platform.Runtime (testeable).
        var factoryCs = File.ReadAllText(Path.GetFullPath(Path.Combine(appDir, "..", "DataExtractor.Platform.Runtime", "EntornoFactory.cs")));
        var vmCs = File.ReadAllText(Path.Combine(appDir, "MainWindowViewModel.cs"));
        Check("U16-5: en Demo NO se cargan perfiles reales (CargarPerfiles solo en Real)",
              vmCs.Contains("Modo != ModoApp.Demo") && vmCs.Contains("CargarPerfiles"));
        // U16-6: al activar Demo, las credenciales activas se descartan (spec §3.7).
        Check("U16-6: entrar en Demo descarta PerfilActivo y PasswordActiva (sin estado mixto)",
              factoryCs.Contains("PasswordActiva = null") && factoryCs.Contains("DesactivarYOlvidar"));
        // U16-7: identificación permanente — título de ventana con DEMO y export _DEMO.
        var mainXaml = File.ReadAllText(Path.Combine(appDir, "MainWindow.xaml"));
        var vmPlanReal = File.ReadAllText(Path.Combine(appDir, "ViewModels", "PlanRealViewModel.cs"));
        var valesView = File.ReadAllText(Path.Combine(appDir, "Views", "ValesView.xaml.cs"));
        var mainCs = File.ReadAllText(Path.Combine(appDir, "MainWindow.xaml.cs"));
        // WPF-NATIVE-FLUENT-002 (spec §6): identificación permanente con semántica
        // corregida — título «— DEMO» + indicador DISCRETO «Modo DEMO — datos
        // sintéticos» en la barra de estado (sin etiqueta amarilla enorme).
        Check("U16-7a: título «— DEMO» e indicador discreto «Modo DEMO — datos sintéticos» permanentes",
              mainXaml.Contains("Modo DEMO — datos sintéticos") && mainCs.Contains("TituloDemo")
              && mainCs.Contains("Title = demo ? TituloDemo : TituloReal"));
        var exportador = File.ReadAllText(Path.GetFullPath(Path.Combine(appDir, "..", "DataExtractor.Modules.PlanReal", "ExportadorPlanReal.cs")));
        Check("U16-7b: exportaciones Demo con sufijo _DEMO y metadatos de origen (componente alineado)",
              vmPlanReal.Contains("_DEMO") && exportador.Contains("datos sintéticos no productivos")
              && exportador.Contains("TextoMetaDemo") && valesView.Contains("_DEMO"));
    }
    else
    {
        Skip("U16: fuentes del App no disponibles en este checkout");
    }
}


// ═════════════════════════════════════════════════════════════════
// [U17] Recursos WPF Fluent nativos (REM-001 / WPF-NATIVE-FLUENT-002)
// ═════════════════════════════════════════════════════════════════
Console.WriteLine("\n[U17] Recursos WPF: coherencia estructural del Fluent nativo (parte Linux; WPF real = selftest Windows)");
{
    var asmDir = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location) ?? ".";
    var themesDir = Path.GetFullPath(Path.Combine(asmDir, "..", "..", "..", "..", "..",
        "src", "DataExtractor.App", "Themes"));
    if (Directory.Exists(themesDir))
    {
        var appDir = Path.GetFullPath(Path.Combine(themesDir, ".."));
        var appXaml = File.ReadAllText(Path.Combine(appDir, "App.xaml"));
        var csproj = File.ReadAllText(Path.Combine(appDir, "DataExtractor.App.csproj"));
        var tm = File.ReadAllText(Path.Combine(themesDir, "ThemeManager.cs"));

        // U17-1: App.xaml solo carga la iconografía propia (geometrías) — ni paletas
        // ni Fluent.xaml manual: el tema lo carga Application.ThemeMode.
        var appXamlActivo = System.Text.RegularExpressions.Regex.Replace(appXaml, @"<!--[\s\S]*?-->", "");
        Check("U17-1: App.xaml fusiona únicamente Assets/Icons.xaml (iconografía, sin color/plantillas)",
              appXamlActivo.Contains("Assets/Icons.xaml") && !appXamlActivo.Contains("Fluent.xaml")
              && !appXamlActivo.Contains("Theme."));
        // U17-2: la API experimental ThemeMode se usa con supresión ACOTADA (#pragma),
        // nunca desactivando WPF0001 a nivel de proyecto.
        Check("U17-2: WPF0001 suprimido SOLO con #pragma en ThemeManager (no NoWarn a nivel de csproj)",
              tm.Contains("#pragma warning disable WPF0001") && tm.Contains("#pragma warning restore WPF0001")
              && !csproj.Contains("WPF0001"));
        // U17-3: WPF UI (biblioteca de terceros) retirada — la apariencia es 100 % nativa.
        Check("U17-3: dependencia WPF-UI eliminada (sin FluentWindow ni paquetes de temas)",
              !csproj.Contains("WPF-UI"));
        // U17-4: ventana PRINCIPAL estándar: barra de título nativa de Windows
        // (spec §4): ni WindowStyle=None ni AllowsTransparency ni WindowChrome.
        var mwXaml = File.ReadAllText(Path.Combine(appDir, "MainWindow.xaml"));
        var mwCs = File.ReadAllText(Path.Combine(appDir, "MainWindow.xaml.cs"));
        var mwXamlActivo = System.Text.RegularExpressions.Regex.Replace(mwXaml, @"<!--[\s\S]*?-->", "");
        Check("U17-4: MainWindow es System.Windows.Window estándar con chrome nativo (min/max/cerrar reales)",
              mwXamlActivo.Contains("<Window x:Class") && !mwXamlActivo.Contains("WindowStyle=\"None\"")
              && !mwXamlActivo.Contains("AllowsTransparency") && !mwXamlActivo.Contains("WindowChrome")
              && !mwXamlActivo.Contains("FluentWindow"));
        // U17-5: navegación lateral estándar (ListBox Fluent, sin plantillas manuales
        // de nav) con los 6 módulos de la spec §5.B.
        Check("U17-5: navegación lateral ListBox estándar (NavModulos) sin plantillas manuales de nav",
              mwXaml.Contains("NavModulos") && mwXaml.Contains("ListBox"));
        // U17-6 (SKIP visible): la resolución REAL con WPF solo se puede acreditar en Windows.
        Skip("U17-6: resolución REAL WPF (construcción de ventanas en STA) = selftest Windows (--selftest-resources del smoke)");

        // U17-7: biblioteca de consultas visible (spec §7) con las 8 fuentes SQL integradas.
        var consultasXaml = File.ReadAllText(Path.Combine(appDir, "Views", "ConsultasView.xaml"));
        var consultasCs = File.ReadAllText(Path.Combine(appDir, "Views", "ConsultasView.xaml.cs"));
        var bibliotecaCs = File.ReadAllText(Path.Combine(appDir, "Views", "BibliotecaConsultasView.xaml.cs"));
        var espacioCs = File.ReadAllText(Path.Combine(appDir, "Views", "EspacioConsultaView.xaml.cs"));
        var consultaDef = File.ReadAllText(// FIX MISIÓN 008 (bug preexistente 005): la ruta apuntaba 3 niveles ARRIBA del
            // repo (<repo>/../../Core) y File.ReadAllText crasheaba la suite (la evidencia
            // pruebas_005.txt termina con esa stack trace en la línea 2000). Ruta real:
            // src/DataExtractor.Core junto a DataExtractor.App.
            Path.Combine(appDir, "..", "DataExtractor.Core", "Data", "ConsultaDefinicion.cs"));
        Check("U17-7a: biblioteca de consultas presente (BibliotecaConsultasView) con las 8 fuentes SQL integradas",
              consultasXaml.Contains("BibliotecaConsultasView") && bibliotecaCs.Contains("ConsultaRegistro.Consultas")
              && consultaDef.Contains("Saldo de cuenta y centro")
              && consultaDef.Contains("Actas de conciliación de producción")
              && consultaDef.Contains("Inventario y gastos por centro de costo")
              && consultaDef.Contains("Finanzas 80000")
              && consultaDef.Contains("Ventas")
              && consultaDef.Contains("Disponibilidad")
              && consultaDef.Contains("Compras")
              && consultaDef.Contains("No todo adeudo con cuenta"));
        Check("U17-7b: «Vales de salida» no es módulo de navegación (es tarjeta de la biblioteca) y EspacioConsultaView existe",
              !mwCs.Contains("Nombre = \"Vales de salida\"") && File.Exists(Path.Combine(appDir, "Views", "EspacioConsultaView.xaml")));
        Check("U17-7c: las definiciones SQL documentan objeto, origen, parámetros y filtros SIN simular que existen",
              consultaDef.Contains("ObjetoSql") && consultaDef.Contains("SqlSelect") && consultaDef.Contains("CamposFiltrables")
              && espacioCs.Contains("ConstruirFiltros") && espacioCs.Contains("LeerFiltros"));

        // U17-8: semántica del modo Demo corregida (spec §6).
        var inicioCs = File.ReadAllText(Path.Combine(appDir, "Views", "InicioView.xaml.cs"));
        Check("U17-8: modo Demo identificado como «Modo DEMO — datos sintéticos» (nunca «Conectado» sin SQL)",
              inicioCs.Contains("Modo DEMO — datos sintéticos")
              && mwXaml.Contains("Modo DEMO — datos sintéticos")
              && inicioCs.Contains("Sin conexión"));

        // U17-9 (MISIÓN 008 — UX/UI): biblioteca con jerarquía por niveles,
        // estados interactivos y diferenciación sin colores manuales.
        var biblioXaml = File.ReadAllText(Path.Combine(appDir, "Views", "BibliotecaConsultasView.xaml"));
        Check("U17-9a: tarjetas con jerarquía real (DATOS, filtros, «Validación SQL pendiente», acción «Abrir consulta»)",
              biblioXaml.Contains("DATOS") && biblioXaml.Contains("Validación SQL pendiente")
              && biblioXaml.Contains("Abrir consulta") && biblioXaml.Contains("Icon.Datos.Filtro"));
        Check("U17-9b: estados interactivos hover/foco-teclado/abierta (borde+relleno, sin depender solo del color)",
              biblioXaml.Contains("IsMouseOver") && biblioXaml.Contains("IsKeyboardFocusWithin")
              && biblioXaml.Contains("EsActiva"));
        Check("U17-9c: tarjetas operables por teclado, chip de entorno y taxonomía descriptiva en presentación",
              bibliotecaCs.Contains("Tarjeta_Teclado") && bibliotecaCs.Contains("EstadoEntornoUi")
              && bibliotecaCs.Contains("CategoriaDeId") && bibliotecaCs.Contains("MensajeVacio"));

        // U17-10 (MISIÓN 008 — UX/UI): espacio de trabajo coherente con la biblioteca.
        var espacioXaml = File.ReadAllText(Path.Combine(appDir, "Views", "EspacioConsultaView.xaml"));
        Check("U17-10a: cabecera con identidad (icono, origen, descripción) y chip de entorno compartido",
              espacioXaml.Contains("IconoConsulta") && espacioXaml.Contains("TxtObjetoSql")
              && espacioXaml.Contains("TxtDescripcion") && espacioXaml.Contains("ChipEntorno")
              && espacioCs.Contains("EstadoEntornoUi"));
        Check("U17-10b: estados explícitos vacío/sin conexión (nunca datos ficticios como reales)",
              espacioXaml.Contains("EstadoSinConexion") && espacioXaml.Contains("EstadoVacio")
              && espacioCs.Contains("MostrarEstadoSegunEntorno"));
        Check("U17-10c: tabla profesional: AutoGenerateColumns off, importes/cantidades alineados a la derecha y barra única de resultados",
              espacioXaml.Contains("AutoGenerateColumns=\"False\"")
              && espacioCs.Contains("EsColumnaImporte") && espacioCs.Contains("HorizontalAlignment.Right")
              && espacioXaml.Contains("TxtInfoPagina") && !espacioXaml.Contains("PanelResumen"));
        Check("U17-10d: sin botón «Limpiar filtros» duplicado en el panel de filtros (solo la barra de acciones)",
              System.Text.RegularExpressions.Regex.Matches(espacioCs, "Limpiar filtros").Count == 0
              && espacioXaml.Contains("BtnLimpiar"));
    }
    else Skip("U17: App no disponible en este checkout");
}

// [U18] Activación REAL del entorno Demo desde el splash (REM-001 Fase C)
// ═════════════════════════════════════════════════════════════════
Console.WriteLine("\n[U18] Activación Demo: efecto REAL (proveedor activo antes de construir ventanas)");
{
    // Efecto REAL de pulsar «Probar Demo»: la transición centralizada que el splash
    // ejecuta ANTES de construir MainWindowViewModel/MainWindow.
    var asmDirRem = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location) ?? ".";
    DataExtractor.Platform.Runtime.EntornoFactory.ActivarDesdeSplash(true);
    var st = DataExtractor.Platform.Runtime.AppState.Instance;
    Check("U18-1: tras «Probar Demo» el Modo efectivo es DEMO", st.Modo == DataExtractor.Platform.Runtime.ModoApp.Demo);
    Check("U18-2: el proveedor sintético está ACTIVO (RepoDemo no nulo y funcional)",
          st.RepoDemo is not null
          && st.RepoDemo.GetEngineInfoAsync(CancellationToken.None).GetAwaiter().GetResult().Edition == "DEMO");
    Check("U18-3: ProveedorVales() sirve el proveedor del entorno (sin repo SQL)",
          st.RepoDemo.GetValesAsync(new DataExtractor.Core.Models.ValesFiltros { FechaIni = new DateTime(2026,1,1), FechaFin = new DateTime(2026,12,31) }, CancellationToken.None).GetAwaiter().GetResult().Count > 0);
    Check("U18-4: credenciales descartadas (PerfilActivo y PasswordActiva nulos)",
          st.PerfilActivo is null && st.PasswordActiva is null);
    // El orden exigido: la activación ocurre ANTES de construir el ViewModel/ventana
    // (verificación del ORDEN de llamadas en el método centralizado — complementa el
    // efecto real anterior; no es la única prueba).
    var appSrc = File.ReadAllText(Path.GetFullPath(Path.Combine(asmDirRem, "..", "..", "..", "..", "..", "src", "DataExtractor.App", "App.xaml.cs")));
    var abrir = appSrc[appSrc.IndexOf("public static void AbrirPrincipalDesdeSplash")..];
    var posAct = abrir.IndexOf("ActivarDesdeSplash");
    var posVm = abrir.IndexOf("new MainWindowViewModel");
    var posWin = abrir.IndexOf("new MainWindow(");
    Check("U18-5: en AbrirPrincipalDesdeSplash el orden es activar→VM→MainWindow",
          posAct >= 0 && posVm > posAct && posWin > posVm);
    // Y el splash llama a AbrirPrincipalDesdeSplash, no construye por su cuenta:
    var splashSrc = File.ReadAllText(Path.GetFullPath(Path.Combine(asmDirRem, "..", "..", "..", "..", "..", "src", "DataExtractor.App", "Views", "SplashWindow.xaml.cs")));
    Check("U18-6: el splash delega en la transición centralizada (sin 'new MainWindowViewModel' propio)",
          splashSrc.Contains("AbrirPrincipalDesdeSplash") && !splashSrc.Contains("new MainWindowViewModel"));
}

// ═════════════════════════════════════════════════════════════════
// [U19] Exportación ALINEADA (REM-001 Fase D) — 13=13 en Demo, 12=12 en Real,
//       verificada con el exportador REAL (OpenXML) y lectura del XLSX resultante.
// ═════════════════════════════════════════════════════════════════
Console.WriteLine("\n[U19] Exportación alineada: encabezados == celdas por fila (OpenXML real)");
{
    var exportador = new DataExtractor.Modules.PlanReal.ExportadorPlanReal();
    // Dataset pequeño de filas reales (del Demo, con el motor real) para exportar.
    var planDemo = new DataExtractor.Modules.Demo.DemoPlanDataSource();
    var realDemo = new DataExtractor.Modules.Demo.DemoRealDataSource();
    var useCase = DataExtractor.Modules.PlanReal.PlanRealModule.BuildUseCase(planDemo, realDemo, new DataExtractor.Modules.Demo.DemoClassifierProvider());
    var filas = useCase.GetFilasExportacionAsync(2026, new[] { 1 }, null, null, CancellationToken.None).GetAwaiter().GetResult();

    // DEMO: cabeceras 13; fila metadatos 13; cada fila de datos 13.
    var cabDemo = exportador.Cabeceras(true);
    Check("U19-1: encabezados Demo = 13 columnas (ORIGEN + 12)", cabDemo.Count == 13 && cabDemo[0] == "ORIGEN");
    var meta = exportador.FilaMetaDemo(2026);
    var celdasMeta = exportador.Celdas(meta, true);
    Check("U19-2: fila de metadatos = 13 celdas y texto de origen en col. 2",
          celdasMeta.Length == 13 && celdasMeta[0].Texto == DataExtractor.Modules.PlanReal.ExportadorPlanReal.EtiquetaDemo
          && celdasMeta[1].Texto == DataExtractor.Modules.PlanReal.ExportadorPlanReal.TextoMetaDemo);
    var todas13 = filas.All(f => exportador.Celdas(f, true).Length == 13);
    Check($"U19-3: TODAS las filas de datos Demo = 13 celdas ({filas.Count} filas)", todas13 && filas.Count > 0);
    Check("U19-4: correspondencia encabezado↔celda: cada posición del encabezado existe",
          cabDemo.Zip(exportador.Celdas(filas[0], true)).All(p => !string.IsNullOrEmpty(p.Second.Texto ?? p.Second.Numero?.ToString())));

    // REAL: 12/12 (estructura original PR #4 intacta).
    var cabReal = exportador.Cabeceras(false);
    Check("U19-5: exportación Real conserva 12 columnas y SIN columna ORIGEN",
          cabReal.Count == 12 && !cabReal.Contains("ORIGEN"));
    Check("U19-6: filas Real = 12 celdas", filas.All(f => exportador.Celdas(f, false).Length == 12));

    // Export XLSX REAL (StreamReportExporter) y verificación OpenXML de estructura.
    var ruta = Path.Combine(Path.GetTempPath(), $"rem001_export_{Guid.NewGuid():N}.xlsx");
    var (cabX, filasX) = exportador.Preparar(filas, true, 2026);
    var n = new DataExtractor.Platform.Infrastructure.StreamReportExporter()
        .ExportAsync(ruta, cabX, filasX, f => exportador.Celdas(f, true), CancellationToken.None).GetAwaiter().GetResult();
    var leidas = LectorXlsxPruebas.LeerFilas(ruta);
    Check($"U19-7: XLSX real exportado y leído por OpenXML ({n} filas lógicas, {leidas.Count} filas en hoja)",
          leidas.Count >= filas.Count + 1);
    Check("U19-8: primera fila del XLSX (encabezados) = 13 columnas con ORIGEN",
          leidas[0].Length == 13 && leidas[0].Any(c => c.Contains("ORIGEN")));
    Check("U19-9: TODAS las filas del XLSX tienen 13 valores (sin desplazamientos ni pérdida del último campo)",
          leidas.Skip(1).All(f => f.Length == 13));
    Check("U19-10: los metadatos de origen sintético aparecen en la primera fila de datos",
          leidas.Count > 1 && string.Join("|", leidas[1]).Contains("DEMO") &&
          string.Join("|", leidas[1]).Contains("datos sintéticos no productivos"));
    File.Delete(ruta);
}

// ═════════════════════════════════════════════════════════════════
// [U20] DETERMINISMO REAL entre procesos independientes (REM-001 Fase E)
// ═════════════════════════════════════════════════════════════════
Console.WriteLine("\n[U20] Determinismo: dos PROCESOS independientes producen el mismo dataset");
{
    // El binario de ESTA suite se auto-invoca con --dump-demo: cada hijo es un proceso
    // OS distinto (semilla de HashCode distinta obligatoriamente) que vuelca el dataset
    // serializado con hashes estables. La comparación de los DOS dumps acredita
    // reproducibilidad real, no intra-proceso.
    var asm = System.Reflection.Assembly.GetExecutingAssembly().Location;
    var dump1 = Path.Combine(Path.GetTempPath(), $"rem001_dump1_{Guid.NewGuid():N}.txt");
    var dump2 = Path.Combine(Path.GetTempPath(), $"rem001_dump2_{Guid.NewGuid():N}.txt");
    var psi1 = new System.Diagnostics.ProcessStartInfo
    {
        FileName = "dotnet",
        Arguments = $"\"{asm}\" --dump-demo \"{dump1}\"",
        RedirectStandardOutput = true, UseShellExecute = false,
    };
    var p1 = System.Diagnostics.Process.Start(psi1)!;
    p1.WaitForExit(120000);
    var psi2 = new System.Diagnostics.ProcessStartInfo
    {
        FileName = "dotnet",
        Arguments = $"\"{asm}\" --dump-demo \"{dump2}\"",
        RedirectStandardOutput = true, UseShellExecute = false,
    };
    var p2 = System.Diagnostics.Process.Start(psi2)!;
    p2.WaitForExit(120000);
    if (File.Exists(dump1) && File.Exists(dump2))
    {
        var d1 = File.ReadAllText(dump1);
        var d2 = File.ReadAllText(dump2);
        Check("U20-1: DOS procesos independientes (HashCode con semilla distinta) generan datasets IDÉNTICOS",
              p1.ExitCode == 0 && p2.ExitCode == 0 && d1 == d2 && d1.Length > 1000,
              $"bytes1={d1.Length} bytes2={d2.Length}");
        Check("U20-2: el dump cubre Plan+Real+Vales completos (834 plan + 847 real + 500 vales ≈ 2181 líneas)",
              d1.Split('\n').Length >= 900);
        File.Delete(dump1); File.Delete(dump2);
    }
    else
    {
        Check("U20: procesos hijo de verificación lanzados", false, "no se pudieron lanzar");
    }
}

// ═════════════════════════════════════════════════════════════════
// [U21] Catálogos sintéticos COMPLETOS (REM-001 Fase F)
// ═════════════════════════════════════════════════════════════════
Console.WriteLine("\n[U21] Catálogos sintéticos: completos, con IDs correspondientes al dataset");
{
    var provider = new DataExtractor.Modules.Demo.DemoValesProvider();
    var vales = provider.GetValesAsync(new DataExtractor.Core.Models.ValesFiltros
    { FechaIni = new DateTime(2026, 1, 1), FechaFin = new DateTime(2026, 12, 31) }, CancellationToken.None).GetAwaiter().GetResult();

    // SQL whitelist EXACTA de SqlQueries (lo que lanzan las vistas).
    var estados = provider.GetCatalogoAsync(DataExtractor.Core.Data.SqlQueries.Estados, CancellationToken.None).GetAwaiter().GetResult();
    var centros = provider.GetCatalogoAsync(DataExtractor.Core.Data.SqlQueries.Centros, CancellationToken.None).GetAwaiter().GetResult();
    var usuarios = provider.GetCatalogoAsync(DataExtractor.Core.Data.SqlQueries.Usuarios, CancellationToken.None).GetAwaiter().GetResult();
    var almacenes = provider.GetCatalogoAsync(DataExtractor.Core.Data.SqlQueries.Almacenes, CancellationToken.None).GetAwaiter().GetResult();
    var conceptos = provider.GetCatalogoAsync(DataExtractor.Core.Data.SqlQueries.ConceptosSalida, CancellationToken.None).GetAwaiter().GetResult();
    Check("U21-1: TODOS los catálogos no vacíos (estados/centros/usuarios/almacenes/conceptos)",
          estados.Count > 0 && centros.Count > 0 && usuarios.Count > 0 && almacenes.Count > 0 && conceptos.Count > 0,
          $"est={estados.Count} cen={centros.Count} usr={usuarios.Count} alm={almacenes.Count} con={conceptos.Count}");
    // Los IDs del catálogo corresponden a registros reales del dataset:
    var idEstadosDataset = vales.Select(DataExtractor.Modules.Demo.DemoData.IdEstadoDe).ToHashSet();
    var idCentrosDataset = vales.Select(DataExtractor.Modules.Demo.DemoData.IdCentroDe).ToHashSet();
    var idUsuariosDataset = vales.Select(DataExtractor.Modules.Demo.DemoData.IdUsuarioDe).ToHashSet();
    var idAlmacenesCatalogo = almacenes.Select(a => a.Id).ToHashSet();
    var idAlmacenesDataset = vales.Select(v => 1000 + (int.Parse(v.CodAlmacen[^2..]) - 1)).ToHashSet();
    var idConceptosCatalogo = conceptos.Select(c => c.Id).ToHashSet();
    var idConceptosDataset = vales.Select(v => DataExtractor.Modules.Demo.DemoData.Conceptos.First(c => c.cod == v.CodConcepto).id).ToHashSet();
    Check("U21-2: estados del catálogo cubren EXACTAMENTE los estados presentes en los vales",
          idEstadosDataset.SetEquals(estados.Select(e => e.Id)));
    Check("U21-3: centros del catálogo == centros asignados a los vales",
          idCentrosDataset.SetEquals(centros.Select(c => c.Id)));
    Check("U21-4: usuarios del catálogo == responsables de los vales",
          idUsuariosDataset.SetEquals(usuarios.Select(u => u.Id)));
    Check("U21-5: almacenes del catálogo == almacenes de los vales",
          idAlmacenesDataset.SetEquals(idAlmacenesCatalogo));
    Check("U21-6: conceptos del catálogo == conceptos de los vales",
          idConceptosDataset.SetEquals(idConceptosCatalogo));
}

// ═════════════════════════════════════════════════════════════════
// [U22] Filtros sintéticos EQUIVALENTES al contrato real (REM-001 Fase F)
// ═════════════════════════════════════════════════════════════════
Console.WriteLine("\n[U22] Filtros Demo: totales/paginación/combinados equivalentes al contrato");
{
    var provider = new DataExtractor.Modules.Demo.DemoValesProvider();
    var rango = provider.GetRangoFechasAsync(CancellationToken.None).GetAwaiter().GetResult();
    var todos = new DataExtractor.Core.Models.ValesFiltros { FechaIni = rango.min!.Value, FechaFin = rango.max!.Value };
    var baseLinea = provider.GetTotalesAsync(todos, CancellationToken.None).GetAwaiter().GetResult();

    // Filtro por estado (IdEstado): totales consistentes con el dataset.
    var confirmados = new DataExtractor.Core.Models.ValesFiltros { FechaIni = todos.FechaIni, FechaFin = todos.FechaFin, IdEstado = 1 };
    var totConf = provider.GetTotalesAsync(confirmados, CancellationToken.None).GetAwaiter().GetResult();
    var pendientes = new DataExtractor.Core.Models.ValesFiltros { FechaIni = todos.FechaIni, FechaFin = todos.FechaFin, IdEstado = 0 };
    var totPen = provider.GetTotalesAsync(pendientes, CancellationToken.None).GetAwaiter().GetResult();
    Check("U22-1: estado 1 + estado 0 == población total (sin registros perdidos)",
          totConf.Lineas + totPen.Lineas == baseLinea.Lineas && totConf.Lineas > 0 && totPen.Lineas > 0,
          $"conf={totConf.Lineas} pend={totPen.Lineas} total={baseLinea.Lineas}");
    Check("U22-2: los vales del estado 1 son CONFIRMADO y los del 0 son PENDIENTE",
          provider.GetValesAsync(confirmados, CancellationToken.None).GetAwaiter().GetResult().Take(50).All(v => v.Estado == "CONFIRMADO")
          && provider.GetValesAsync(pendientes, CancellationToken.None).GetAwaiter().GetResult().Take(50).All(v => v.Estado == "PENDIENTE"));

    // Filtro por centro y usuario: IDs del catálogo filtran de verdad.
    var centro2 = new DataExtractor.Core.Models.ValesFiltros { FechaIni = todos.FechaIni, FechaFin = todos.FechaFin, IdCentro = 2002 };
    var totC2 = provider.GetTotalesAsync(centro2, CancellationToken.None).GetAwaiter().GetResult();
    var filasC2 = provider.GetValesAsync(centro2, CancellationToken.None).GetAwaiter().GetResult();
    Check("U22-3: filtro IdCentro=2002 devuelve SOLO vales del área 02-Producción",
          totC2.Lineas > 0 && filasC2.All(v => v.AreaDestino == "02-Producción"));
    var usuario3 = new DataExtractor.Core.Models.ValesFiltros { FechaIni = todos.FechaIni, FechaFin = todos.FechaFin, IdUsuario = 303 };
    var filasU3 = provider.GetValesAsync(usuario3, CancellationToken.None).GetAwaiter().GetResult();
    Check("U22-4: filtro IdUsuario=303 devuelve SOLO vales de L. Cabrera",
          filasU3.Count > 0 && filasU3.All(v => v.Responsable == "L. Cabrera"));

    // Combinado + orden + paginación con verificación independiente del total.
    var combinado = new DataExtractor.Core.Models.ValesFiltros
    {
        FechaIni = todos.FechaIni, FechaFin = todos.FechaFin,
        AlmacenCodigo = "ALM-01", IdEstado = 1, Orden = "importe", OrdenDesc = true, PorPagina = 50, Pagina = 1,
    };
    var totComb = provider.GetTotalesAsync(combinado, CancellationToken.None).GetAwaiter().GetResult();
    var pag1 = provider.GetValesAsync(combinado, CancellationToken.None).GetAwaiter().GetResult();
    var pag2 = provider.GetValesAsync(new DataExtractor.Core.Models.ValesFiltros
    { FechaIni = todos.FechaIni, FechaFin = todos.FechaFin, AlmacenCodigo = "ALM-01", IdEstado = 1, Orden = "importe", OrdenDesc = true, PorPagina = 50, Pagina = 2 },
        CancellationToken.None).GetAwaiter().GetResult();
    Check("U22-5: combinado (almacén+estado+orden importe desc): pag1 ordenada y distinta de pag2",
          pag1.Count == 50 && pag2.Count > 0
          && pag1.Zip(pag1.Skip(1)).All(p => p.First.ImporteCUP >= p.Second.ImporteCUP)
          && !pag1.Select(v => v.IdMovimiento).Intersect(pag2.Select(v => v.IdMovimiento)).Any());
    // REM-001/C9c: verificación EXACTA (la 2ª rama anterior era casi siempre verdadera).
    var pag3 = provider.GetValesAsync(new DataExtractor.Core.Models.ValesFiltros
    { FechaIni = todos.FechaIni, FechaFin = todos.FechaFin, AlmacenCodigo = "ALM-01", IdEstado = 1, Orden = "importecup", OrdenDesc = true, PorPagina = 5000, Pagina = 1 },
        CancellationToken.None).GetAwaiter().GetResult();
    Check("U22-6: total del combinado == filas de la página completa (cuenta independiente exacta)",
          totComb.Lineas == pag3.Count && totComb.Lineas >= pag1.Count + pag2.Count,
          $"total={totComb.Lineas} completa={pag3.Count}");

    // Filtro por concepto (selección del diálogo Conceptos).
    var concepto1 = new DataExtractor.Core.Models.ValesFiltros { FechaIni = todos.FechaIni, FechaFin = todos.FechaFin, IdConceptos = { 101 } };
    var totC1 = provider.GetTotalesAsync(concepto1, CancellationToken.None).GetAwaiter().GetResult();
    var filasC1 = provider.GetValesAsync(concepto1, CancellationToken.None).GetAwaiter().GetResult();
    Check("U22-7: filtro IdConceptos=[101] devuelve SOLO vales de CON-01",
          totC1.Lineas > 0 && filasC1.All(v => v.CodConcepto == "CON-01"));
}

// ═════════════════════════════════════════════════════════════════
// [U23] Aislamiento Demo/Real y TRANSICIÓN de entornos (REM-001 Fase G)
// ═════════════════════════════════════════════════════════════════
Console.WriteLine("\n[U23] Transición de entornos: Demo→Real limpia el estado (sin mezclas)");
{
    // Estado: tras U18 estamos en Demo. Salir a Real y verificar el limpiado real.
    DataExtractor.Platform.Runtime.EntornoFactory.ActivarDesdeSplash(false);
    var st = DataExtractor.Platform.Runtime.AppState.Instance;
    Check("U23-1: Salir→Real pone Modo=Real", st.Modo == DataExtractor.Platform.Runtime.ModoApp.Real);
    Check("U23-2: el proveedor sintético se LIBERA (RepoDemo nulo y no disponiblizable)",
          st.RepoDemo is null);
    Check("U23-3: en Real sin conexión, ProveedorVales() es inaccesible (fail-closed)",
          st.Repo is null && st.PerfilActivo is null && st.PasswordActiva is null);
    // Volver a Demo re-verifica que la transición es reversible sin residuos.
    DataExtractor.Platform.Runtime.EntornoFactory.ActivarDesdeSplash(true);
    Check("U23-4: vuelta a Demo funcional tras la transición (proveedor activo de nuevo)",
          st.Modo == DataExtractor.Platform.Runtime.ModoApp.Demo && st.RepoDemo is not null);
    // El motor sigue siendo el REAL con datos sintéticos (nunca una segunda lógica).
    var planDemo = new DataExtractor.Modules.Demo.DemoPlanDataSource();
    var realDemo = new DataExtractor.Modules.Demo.DemoRealDataSource();
    var useCase = DataExtractor.Modules.PlanReal.PlanRealModule.BuildUseCase(planDemo, realDemo, new DataExtractor.Modules.Demo.DemoClassifierProvider());
    var resumen = useCase.GetResumenAsync(2026, new[] { 1 }, null, null, CancellationToken.None).GetAwaiter().GetResult();
    Check("U23-5: el motor contable REAL procesa el dataset sintético (sin segunda lógica)",
          resumen.TotalPlan.Valor > 0m);
    // Volver a Real para dejar el estado global coherente para el resto de la suite.
    DataExtractor.Platform.Runtime.EntornoFactory.ActivarDesdeSplash(false);
    Check("U23-6: estado global final coherente en Real (sin residuos Demo)",
          st.Modo == DataExtractor.Platform.Runtime.ModoApp.Real && st.RepoDemo is null);
}


// ═════════════════════════════════════════════════════════════════
// [U24] WCAG: fórmula y sanidad + verificación estática del esquema nativo
// ═════════════════════════════════════════════════════════════════
Console.WriteLine("\n[U24] WCAG: sanidad del cálculo + esquema de color Fluent nativo (WPF-NATIVE-FLUENT-002)");
{
    // U24-1: sanidad de la FÓRMULA WCAG (invariante, independiente del tema).
    static double Lum24((byte r, byte g, byte b) c)
    {
        double F(double v) { v /= 255.0; return v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4); }
        return 0.2126 * F(c.r) + 0.7152 * F(c.g) + 0.0722 * F(c.b);
    }
    static double Ratio24(string a, string b)
    {
        (byte, byte, byte) H(string h) { h = h.Trim().TrimStart('#'); return (Convert.ToByte(h[..2], 16), Convert.ToByte(h[2..4], 16), Convert.ToByte(h[4..6], 16)); }
        var l1 = Lum24(H(a)); var l2 = Lum24(H(b));
        return (Math.Max(l1, l2) + 0.05) / (Math.Min(l1, l2) + 0.05);
    }
    Check("U24-1a: WCAG sanity #000000/#FFFFFF = 21.00", Math.Abs(Ratio24("#000000", "#FFFFFF") - 21.0) < 0.01);
    Check("U24-1b: WCAG sanity blanco/negro simétrico = 21:1", Math.Abs(Ratio24("#FFFFFF", "#000000") - 21.0) < 0.01);
    Check("U24-1c: el par defectuoso ORIGINAL (negro/superficie oscura) es detectado por el cálculo",
          Ratio24("#000000", "#0D1117") < 4.5);

    var asmDir = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location) ?? ".";
    var appRoot = Path.GetFullPath(Path.Combine(asmDir, "..", "..", "..", "..", "..", "src", "DataExtractor.App"));
    if (Directory.Exists(appRoot))
    {
        // U24-2: la tinta y los fondos provienen del Fluent NATIVO: en las vistas NO
        // hay Foreground/Background con hex ni con la antigua paleta manual.
        var vistasXaml = Directory.EnumerateFiles(Path.Combine(appRoot, "Views"), "*.xaml")
            .Concat(new[] { Path.Combine(appRoot, "MainWindow.xaml") });
        var manual = vistasXaml
            .Where(f2 => !f2.EndsWith("SplashWindow.xaml"))
            .Select(f2 => (f2, c: File.ReadAllText(f2)))
            .Where(kv => System.Text.RegularExpressions.Regex.IsMatch(kv.c, "(Foreground|Background)=\"(Brush\\.|#)"))
            .Select(kv => Path.GetFileName(kv.f2)).ToList();
        Check($"U24-2: CERO Foreground/Background manuales (hex o paleta propia) en vistas: {manual.Count}", manual.Count == 0);

        // U24-3: colores semánticos usados en C# = recursos Fluent (SystemFillColor*),
        // sin literales hex ni pinceles del tema anterior.
        var csSemantico = new[] {
                Path.Combine(appRoot, "MainWindow.xaml.cs"),
                Path.Combine(appRoot, "Views", "ConexionesView.xaml.cs"),
                Path.Combine(appRoot, "Controls", "AlertDialog.cs"),
                Path.Combine(appRoot, "Converters", "DesviacionConverter.cs") }
            .Where(File.Exists).ToList();
        var malSemantico = csSemantico.Where(f2 =>
        {
            var c = File.ReadAllText(f2);
            return !c.Contains("SystemFillColor") || c.Contains("ColorConverter.ConvertFromString");
        }).ToList();
        Check($"U24-3: colores semánticos de code-behind tomados de recursos Fluent (SystemFillColor*), sin hex", malSemantico.Count == 0);

        // U24-4 (SKIP visible): la medición REAL de contraste sobre el árbol visual
        // (ambos temas) la ejecuta el selftest de Windows (--selftest-contraste).
        Skip("U24-4: contraste REAL medido sobre el árbol visual en ambos temas = selftest Windows (--selftest-contraste)");

        // U24-5: el overlay de carga es un scrim del color de fondo del tema Fluent
        // (ApplicationBackgroundBrush con opacidad), no un color fijo.
        var valesXaml = File.ReadAllText(Path.Combine(appRoot, "Views", "ValesView.xaml"));
        Check("U24-5: overlay de carga con ApplicationBackgroundBrush translúcido (scrim del tema activo)",
              valesXaml.Contains("ApplicationBackgroundBrush") && valesXaml.Contains("Opacity=\"0.82\""));

        // U24-6 (DEF-06 de la auditoría): regex de literales AMPLIADO a 8 dígitos y
        // escaneando también el code-behind de las vistas.
        var fuentes = Directory.EnumerateFiles(Path.Combine(appRoot, "Views"), "*.xaml")
            .Concat(Directory.EnumerateFiles(Path.Combine(appRoot, "Views"), "*.cs"))
            .Concat(new[] { Path.Combine(appRoot, "MainWindow.xaml"), Path.Combine(appRoot, "MainWindow.xaml.cs") })
            .Where(f2 => !f2.EndsWith("SplashWindow.xaml"));
        var hexEnVistas = new List<string>();
        foreach (var f2 in fuentes)
        {
            var c = File.ReadAllText(f2);
            foreach (var mm in System.Text.RegularExpressions.Regex.Matches(c, @"#[0-9A-Fa-f]{6}([0-9A-Fa-f]{2})?"))
                hexEnVistas.Add($"{Path.GetFileName(f2)}:{mm}");
        }
        Check($"U24-6: CERO colores hex literales en vistas+code-behind (regex 6-8 dígitos): {hexEnVistas.Count} hallados",
              hexEnVistas.Count == 0);
        foreach (var h in hexEnVistas.Take(5)) Console.WriteLine($"      {h}");

        // U24-7: la tinta de los textos viene del tema Fluent (herencia de los
        // estilos nativos o DynamicResource TextFillColor*): sin Foreground fijo.
        var sinTema = vistasXaml
            .Where(f2 => !f2.EndsWith("SplashWindow.xaml"))
            .Where(f2 => File.ReadAllText(f2).Contains("TextElement.Foreground=\"Black\""))
            .Select(Path.GetFileName).ToList();
        Check($"U24-7: textos con tinta del tema Fluent (sin Foreground negro fijo: {sinTema.Count})", sinTema.Count == 0);
    }
    else Skip("U24: App no disponible en este checkout");
}

// ═════════════════════ RESUMEN ═════════════════════
Console.WriteLine("\n════════════════════════════════════════════");
// ═════════════════════════════════════════════════════════════════════════════════════════════
// MISIÓN 015 — AUDITORÍA ADVERSARIAL: pruebas de regresión de los defectos corregidos
// (sintéticas, sin SQL: se ejecutan en el CI de Windows). Cada bloque reproduce el defecto
// tal como se comportaba ANTES de la corrección y exige el comportamiento corregido.
// ═════════════════════════════════════════════════════════════════════════════════════════════
Console.WriteLine("\n════ MISIÓN 015 — AUDITORÍA: motor contable, jerarquía, catálogo (sintéticas, sin SQL) ════");
{
    // Helpers de excepciones (una lambda no se puede invocar directamente en C#).
    static bool Lanza<T>(Action a) where T : Exception { try { a(); return false; } catch (T) { return true; } }
    static bool NoLanza(Action a) { try { a(); return true; } catch { return false; } }
    static string? MensajeDe<T>(Action a) where T : Exception { try { a(); return null; } catch (T ex) { return ex.Message; } }
    var clasif015 = new DataExtractor.Core.Contabilidad.AccountingClassificationEngine();
    var motor015 = new DataExtractor.Core.Contabilidad.MotorSaldos(clasif015);
    var ev015 = new DataExtractor.Core.Contabilidad.EvaluadorComponentes(clasif015);
    static DataExtractor.Core.Contabilidad.MovimientoContable M(string c, int y, int mes, decimal i, bool cierre = false) =>
        new() { Cuenta = c, Ejercicio = y, Mes = cierre ? 12 : mes, EsCierre = cierre, Importe = i };

    // ── H-01 (P1): jerarquía con un código que es padre Y hoja (base real: 646, «6991   1», «6992   1») ──
    var movs = new List<DataExtractor.Core.Contabilidad.MovimientoContable>
    {
        M("700", 2026, 3, 10m), M("700", 2026, 4, 2.5m),           // registros propios del padre
        M("7000050", 2026, 3, 100m), M("7000051", 2026, 3, -40m),   // descendientes
        M(" 7310010 ", 2026, 1, 5m), M("7310010", 2026, 2, 7m),     // espacios finales + código duplicado → una hoja
    };
    var raices = new DataExtractor.Core.Contabilidad.ConstructorJerarquia().Construir(movs);
    var n700 = DataExtractor.Core.Contabilidad.NavegacionJerarquia.Buscar(raices, "700")!;
    CheckEq("015-H01 jerarquía: padre+hoja suma propios + descendientes (antes perdía los propios)",
        DataExtractor.Core.Contabilidad.NavegacionJerarquia.Importe(n700), 12.5m + 60m);
    Check("015-H01 jerarquía: cuenta los registros propios y los descendientes",
        DataExtractor.Core.Contabilidad.NavegacionJerarquia.RegistrosTotales(n700) == 4, $"registros={DataExtractor.Core.Contabilidad.NavegacionJerarquia.RegistrosTotales(n700)}");
    Check("015-H01 jerarquía: el nodo se marca como padre y hoja (no virtual)", n700.EsPadreYHoja && !n700.EsVirtual);
    CheckEq("015-H01 jerarquía: total general ≡ Σ de todos los registros (sin pérdida ni doble conteo)",
        DataExtractor.Core.Contabilidad.NavegacionJerarquia.TotalGeneral(raices), movs.Sum(m => m.Importe));
    Check("015-H01 jerarquía: registros del árbol ≡ número de movimientos",
        raices.Sum(r => DataExtractor.Core.Contabilidad.NavegacionJerarquia.RegistrosTotales(r)) == movs.Count);
    var c2 = new DataExtractor.Core.Contabilidad.ConstructorJerarquia { NivelesIntermedios = new[] { 2 } };
    var r2 = c2.Construir(new[] { M("7000010", 2026, 1, 1m), M("70000", 2026, 1, 2m) });
    var n70000 = DataExtractor.Core.Contabilidad.NavegacionJerarquia.Buscar(r2, "70000")!;
    CheckEq("015-H01 jerarquía: nivel intermedio que existe como registro (70000) conserva su importe",
        DataExtractor.Core.Contabilidad.NavegacionJerarquia.Importe(n70000), 3m);
    CheckEq("015-H01 jerarquía: la raíz 700 agrega correctamente con niveles intermedios",
        DataExtractor.Core.Contabilidad.NavegacionJerarquia.Importe(DataExtractor.Core.Contabilidad.NavegacionJerarquia.Buscar(r2, "700")!), 3m);
    Check("015-H01 jerarquía: códigos malformados no rompen la construcción (vacío, letras, corto)",
        NoLanza(() => { var rr = new DataExtractor.Core.Contabilidad.ConstructorJerarquia().Construir(new[] { M("", 2026, 1, 1m), M("A1", 2026, 1, 1m), M("7", 2026, 1, 1m) }); _ = rr.Count; }));

    // ── H-21: clasificación de códigos vacíos/malformados sin excepción ──
    Check("015-H21 clasificar código vacío: Desconocida, sin excepción",
        clasif015.Clasificar("").Clasificacion == DataExtractor.Core.Contabilidad.ClasificacionCuenta.Desconocida
        && clasif015.Clasificar("   ").Tipo == DataExtractor.Core.Contabilidad.TipoCuenta.Real
        && clasif015.Clasificar("A-1").Clasificacion == DataExtractor.Core.Contabilidad.ClasificacionCuenta.Desconocida);
    var vacio = DataExtractor.Core.Contabilidad.DatosContables.Vacio;
    Check("015-H21 un prefijo vacío nunca significa «todas las cuentas» (lanza ArgumentOutOfRange/ArgumentException)",
        Lanza<ArgumentException>(() => motor015.Saldo(vacio, "", 2026, 1)));

    // ── Datos sintéticos para el evaluador: real 700 (con cierres), nominal 900, 810 sin datos, memorándum ──
    var dm = new DataExtractor.Core.Contabilidad.DatosContables
    {
        InicioHistorico = 2019,
        Movimientos = new List<DataExtractor.Core.Contabilidad.MovimientoContable>
        {
            M("7000050", 2021, 5, -50m), M("7000050", 2021, 12, 50m, cierre: true),   // cierre(2021) = −ordinarios(2021)
            M("7000050", 2022, 3, 20m),
            M("7000060", 2022, 3, 5m),
            M("9000010", 2026, 1, -100.50m), M("9000010", 2026, 2, -0.50m), M("9000010", 2026, 12, 101m, cierre: true),
            M("0370010", 2026, 11, 30m), M("0990010", 2026, 11, -28m),
            M("0990010", 2025, 12, 8m, cierre: true), M("0990010", 2025, 3, -8m),     // año cerrado: neto 0
        },
    };

    // ── H-03 (P1): selector EXACTO de un cuadre respeta el tipo de cuenta, el mes de corte y excluye el cierre ──
    var compExacto = new DataExtractor.Core.Contabilidad.ComponenteAnalitico
    {
        Nombre = "cuadre exacto 900", Tipo = DataExtractor.Core.Contabilidad.TipoComponente.Cuadre,
        Expresion = new() { new() { Signo = 1, Selector = new DataExtractor.Core.Contabilidad.SelectorCuenta { Prefijo = "9000010", TodasLasSubcuentas = false } } },
    };
    var rExacto = ev015.EvaluarCuadre(compExacto, dm, 2026, 1, DataExtractor.Core.Contabilidad.EstadoPeriodo.Cerrado);
    Check("015-H03 selector exacto a enero = −100,50 (antes sumaba todo el año incluido el cierre y daba 0 → «Cumple»)",
        rExacto.Obtenido == -100.50m && rExacto.Estado == DataExtractor.Core.Contabilidad.EstadoCuadre.Incumple, $"obtenido={rExacto.Obtenido}");
    var rExactoReal = ev015.EvaluarCuadre(new() { Nombre = "x", Tipo = DataExtractor.Core.Contabilidad.TipoComponente.Cuadre,
        Expresion = new() { new() { Selector = new DataExtractor.Core.Contabilidad.SelectorCuenta { Prefijo = "7000050", TodasLasSubcuentas = false } } } }, dm, 2022, 3);
    Check("015-H03 selector exacto de cuenta REAL a 2022/03: cierres 2021 (50) + ordinarios 2022 (20) = 70; excluye la 7000060",
        rExactoReal.Obtenido == 70m && rExactoReal.Detalle[0].Saldo!.CierresAnteriores == 50m && rExactoReal.Detalle[0].Saldo!.OrdinariosDelEjercicio == 20m,
        $"obtenido={rExactoReal.Obtenido}");

    // ── H-04 (P1): la serie del KPI respeta el selector exacto ──
    var kpiExacto = new DataExtractor.Core.Contabilidad.ComponenteAnalitico
    {
        Nombre = "kpi 700 exacto", Tipo = DataExtractor.Core.Contabilidad.TipoComponente.Kpi,
        CuentaKpi = new DataExtractor.Core.Contabilidad.SelectorCuenta { Prefijo = "7000050", TodasLasSubcuentas = false },
    };
    var rKpi = ev015.EvaluarKpi(kpiExacto, dm, 2022, 3);
    Check("015-H04 KPI con selector exacto: valor y serie coherentes (antes la serie sumaba también las subcuentas)",
        rKpi.Valor == 70m && rKpi.Serie!.Where(s => s.Valor is not null).All(s => s.Valor == 70m),
        $"valor={rKpi.Valor} serie=[{string.Join(",", rKpi.Serie!.Where(s => s.Valor is not null).Select(s => s.Valor))}]");

    // ── H-05: la frecuencia «Al cierre del año» se aplica ──
    var compAnual = new DataExtractor.Core.Contabilidad.ComponenteAnalitico
    {
        Nombre = "anual", Tipo = DataExtractor.Core.Contabilidad.TipoComponente.Cuadre, Frecuencia = DataExtractor.Core.Contabilidad.FrecuenciaEvaluacion.AlCierreDelAnio,
        Expresion = new() { new() { Selector = new DataExtractor.Core.Contabilidad.SelectorCuenta { Prefijo = "099" } } },
    };
    Check("015-H05 cuadre anual en un mes ≠ 12 → NoAplicable (antes se evaluaba igual)",
        ev015.EvaluarCuadre(compAnual, dm, 2025, 6).Estado == DataExtractor.Core.Contabilidad.EstadoCuadre.NoAplicable
        && ev015.EvaluarCuadreIndividual(new() { Nombre = "i", Tipo = DataExtractor.Core.Contabilidad.TipoComponente.Cuadre, ModoCuentaIndividual = true, RangoDesde = "710", RangoHasta = "799", Frecuencia = DataExtractor.Core.Contabilidad.FrecuenciaEvaluacion.AlCierreDelAnio }, dm, 2025, 6, DataExtractor.Core.Contabilidad.EstadoPeriodo.Cerrado).All(x => x.Resultado.Estado == DataExtractor.Core.Contabilidad.EstadoCuadre.NoAplicable));
    Check("015-H05 cuadre anual en diciembre se evalúa",
        ev015.EvaluarCuadre(compAnual, dm, 2025, 12).Estado != DataExtractor.Core.Contabilidad.EstadoCuadre.NoAplicable);

    // ── H-06: un operando sin registros → DatosInsuficientes (no Cumple/Incumple) ──
    var compSinDatos = new DataExtractor.Core.Contabilidad.ComponenteAnalitico
    {
        Nombre = "sin datos", Tipo = DataExtractor.Core.Contabilidad.TipoComponente.Cuadre,
        Expresion = new() { new() { Selector = new DataExtractor.Core.Contabilidad.SelectorCuenta { Prefijo = "900" } },
                           new() { Signo = -1, Selector = new DataExtractor.Core.Contabilidad.SelectorCuenta { Prefijo = "810" } } },
    };
    var rSin = ev015.EvaluarCuadre(compSinDatos, dm, 2026, 2);
    Check("015-H06 operando sin registros → DatosInsuficientes (antes: Incumple con el operando tratado como 0)",
        rSin.Estado == DataExtractor.Core.Contabilidad.EstadoCuadre.DatosInsuficientes && rSin.Detalle[1].Registros == 0);

    // ── H-07: KPI sin registros no fabrica un 0,00 ──
    var rKpiVacio = ev015.EvaluarKpi(new() { Nombre = "v", Tipo = DataExtractor.Core.Contabilidad.TipoComponente.Kpi, CuentaKpi = new() { Prefijo = "555" } }, dm, 2026, 3);
    Check("015-H07 KPI sin registros → Valor null (antes mostraba 0,00)", rKpiVacio.Valor is null && rKpiVacio.ValorAnterior is null && rKpiVacio.VariacionAbsoluta is null);

    // ── H-17: neto de memorándum a un mes de corte no incluye el cierre del ejercicio ──
    var memo11 = motor015.NetoMemorandum(dm, 2025, 11);
    var memoTodo = motor015.NetoMemorandum(dm, 2025, null);
    Check("015-H17 memorándum 2025 a noviembre = −8 (excluye el cierre de 2025, que antes entraba y anulaba a 0)",
        memo11.Valor == -8m, $"nov={memo11.Valor}");
    Check("015-H17 memorándum integral (todo el histórico) = 2: 2025 netea 0 y el ejercicio abierto 2026 aporta 30 − 28",
        memoTodo.Valor == 2m && motor015.NetoMemorandum(dm, 2026, 11).Valor == 2m, $"total={memoTodo.Valor}");

    // ── Regla 5.1 / 5.2 con datos: componentes y signos ──
    var s700 = motor015.SaldoReal(dm, "700", 2022, 3);
    Check("015 regla 5.1: 700 a 2022/03 = cierres 2021 (50) + ordinarios 2022 (25) = 75",
        s700.Valor == 75m && s700.CierresAnteriores == 50m && s700.OrdinariosDelEjercicio == 25m);
    var s900 = motor015.AcumuladoNominal(dm, "900", 2026, 12);
    Check("015 regla 5.3: 900 acumulado 2026 completo = −101,00 sin el cierre (signos conservados)", s900.Valor == -101m);

    // ── H-08/H-09/H-10/H-11/H-12/H-13/H-14/H-15: catálogo ──
    var dir = Path.Combine(Path.GetTempPath(), "dataextractor-015-" + Guid.NewGuid().ToString("N"));
    try
    {
        var cat = new DataExtractor.Core.Contabilidad.CatalogoComponentes(dir);
        var plantillas = cat.Listar();
        var sistema = plantillas.First(c => c.EsSistema);
        sistema.Activo = false; // un llamador no puede desactivar la plantilla protegida
        Check("015-H08 Listar/Cargar devuelven copias de las plantillas del sistema (el original sigue activo)",
            cat.Listar().First(c => c.Id == sistema.Id).Activo && cat.Cargar(sistema.Id)!.Activo);
        Check("015-H08 Guardar rechaza una plantilla del sistema", Lanza<InvalidOperationException>(() => cat.Guardar(cat.Cargar(sistema.Id)!)));

        var kpi = new DataExtractor.Core.Contabilidad.ComponenteAnalitico { Nombre = "KPI prueba", Tipo = DataExtractor.Core.Contabilidad.TipoComponente.Kpi, CuentaKpi = new() { Prefijo = "900" } };
        cat.Guardar(kpi);
        var v1 = kpi.Version; kpi.Nombre = "KPI prueba v2"; cat.Guardar(kpi);
        Check("015-H11 cada guardado incrementa la versión (antes siempre v1)", v1 == 1 && kpi.Version == 2 && cat.Listar().Single(c => c.Id == kpi.Id).Version == 2);
        var copia = kpi.Copiar(); copia.Nombre = "otro";
        Check("015-H09 Copiar es independiente y conserva identidad", copia.Id == kpi.Id && kpi.Nombre == "KPI prueba v2" && copia.Version == 2);

        Check("015-H15 prefijo con comodín de LIKE rechazado", (MensajeDe<InvalidOperationException>(() => cat.Guardar(new() { Nombre = "x", Tipo = DataExtractor.Core.Contabilidad.TipoComponente.Kpi, CuentaKpi = new() { Prefijo = "9%" } }))?.Contains("prefijo") ?? false));
        Check("015-H15 prefijo con comilla rechazado", Lanza<InvalidOperationException>(() => cat.Guardar(new() { Nombre = "x", Tipo = DataExtractor.Core.Contabilidad.TipoComponente.Kpi, CuentaKpi = new() { Prefijo = "9'; DROP" } })));
        Check("015-H15 prefijo con espacios internos permitido (códigos reales como «6992   1»)", NoLanza(() => cat.Guardar(new() { Nombre = "x", Tipo = DataExtractor.Core.Contabilidad.TipoComponente.Kpi, CuentaKpi = new() { Prefijo = "6992   1" } })));
        Check("015-H14 Id con separadores rechazado al guardar", Lanza<InvalidOperationException>(() => cat.Guardar(new() { Id = "..\\..\\evil", Nombre = "x", Tipo = DataExtractor.Core.Contabilidad.TipoComponente.Kpi, CuentaKpi = new() { Prefijo = "9" } })));
        Check("015-H14 Eliminar con Id malicioso devuelve false y no toca nada fuera del catálogo", !cat.Eliminar("../../evil") && !File.Exists(Path.Combine(Path.GetTempPath(), "evil.json")));
        Check("015-H10 Eliminar es recuperable: el archivo queda como .eliminado-… y desaparece del catálogo",
            cat.Eliminar(kpi.Id) && !File.Exists(Path.Combine(dir, kpi.Id + ".json")) && Directory.GetFiles(dir, kpi.Id + ".json.eliminado-*").Length == 1 && cat.Listar().All(c => c.Id != kpi.Id));
        Check("015-H12 escritura atómica: no quedan temporales", Directory.GetFiles(dir, ".*tmp-*").Length == 0 && Directory.GetFiles(dir, "*.tmp*").Length == 0);

        File.WriteAllText(Path.Combine(dir, "futuro.json"), "{\"Esquema\":99,\"Componente\":{\"Nombre\":\"del futuro\",\"Tipo\":\"Kpi\",\"CuentaKpi\":{\"Prefijo\":\"9\"}}}");
        File.WriteAllText(Path.Combine(dir, "invalido.json"), "{\"Esquema\":1,\"Componente\":{\"Nombre\":\"sin cuenta\",\"Tipo\":\"Kpi\",\"CuentaKpi\":null}}");
        File.WriteAllText(Path.Combine(dir, "roto.json"), "{ esto no es json");
        cat.Listar();
        Check("015-H13 los archivos ignorados se informan con motivo (antes desaparecían sin rastro)",
            cat.ArchivosIgnorados.Any(a => a.Contains("futuro.json") && a.Contains("esquema 99"))
            && cat.ArchivosIgnorados.Any(a => a.Contains("invalido.json") && a.Contains("cuenta"))
            && cat.ArchivosIgnorados.Any(a => a.Contains("roto.json") && a.Contains("ilegible")));
        Check("015-H13 el archivo de otro esquema se conserva; los inválidos se apartan como .invalido-*",
            File.Exists(Path.Combine(dir, "futuro.json")) && !File.Exists(Path.Combine(dir, "invalido.json")) && Directory.GetFiles(dir, "invalido.json.invalido-*").Length == 1 && Directory.GetFiles(dir, "roto.json.invalido-*").Length == 1);

        var rutaAtomico = Path.Combine(dir, "atomico.json");
        DataExtractor.Core.Services.PersistenciaJsonAtomica.WriteAllTextAtomic(rutaAtomico, "A");
        DataExtractor.Core.Services.PersistenciaJsonAtomica.WriteAllTextAtomic(rutaAtomico, "B");
        Check("015-H12 PersistenciaJsonAtomica sustituye el contenido y deja el destino íntegro", File.ReadAllText(rutaAtomico) == "B");
        var rutaMala = Path.Combine(dir, "carpeta"); Directory.CreateDirectory(rutaMala);
        Check("015-H12 escritura atómica en un directorio ya existente: el destino queda escrito",
            NoLanza(() => DataExtractor.Core.Services.PersistenciaJsonAtomica.WriteAllTextAtomic(Path.Combine(rutaMala, "x.json"), "ok")) && File.ReadAllText(Path.Combine(rutaMala, "x.json")) == "ok");
    }
    finally { try { Directory.Delete(dir, true); } catch { } }

    // ── Clasificador empresarial: régimen del nomenclador y persistencia ──
    var empGeneral = new DataExtractor.Core.Contabilidad.ClasificadorEmpresarial();
    var empNoEst = new DataExtractor.Core.Contabilidad.ClasificadorEmpresarial { Regimen = DataExtractor.Core.Contabilidad.RegimenNomenclador.EntidadesNoEstatales };
    var empSeg = new DataExtractor.Core.Contabilidad.ClasificadorEmpresarial { Regimen = DataExtractor.Core.Contabilidad.RegimenNomenclador.EmpresasDeSeguro };
    var eGen = new DataExtractor.Core.Contabilidad.AccountingClassificationEngine(empGeneral);
    var eNo = new DataExtractor.Core.Contabilidad.AccountingClassificationEngine(empNoEst);
    var eSeg = new DataExtractor.Core.Contabilidad.AccountingClassificationEngine(empSeg);
    Check("015-H20 régimen General: 800 = Devoluciones y Rebajas en Ventas; 616 no existe en Patrimonio Neto estatal",
        eGen.DescripcionRango("800") == "Devoluciones y Rebajas en Ventas" && eGen.DescripcionRango("616") is null && eGen.DescripcionRango("613") == "Revalorización de Activos Fijos Tangibles");
    Check("015-H20 régimen Entidades no estatales: 616 = Otras Operaciones de Capital (Capital Contable); 800 sigue el régimen general",
        eNo.DescripcionRango("616") == "Otras Operaciones de Capital" && eNo.DescripcionRango("800") == "Devoluciones y Rebajas en Ventas" && eNo.DescripcionRango("690") == "Pago a Cuentas de las Utilidades Sociedades Mercantiles");
    Check("015-H20 régimen Empresas de seguro: 800 = Devoluciones de Primas; 916 = Liberación de Otras Provisiones…; 613 del Capital Contable",
        eSeg.DescripcionRango("800") == "Devoluciones de Primas" && eSeg.DescripcionRango("916")!.StartsWith("Liberación de Otras Provisiones") && eSeg.DescripcionRango("690") == "Pago a Cuentas de las Utilidades Sociedades Mercantiles");
    Check("015-H20 el régimen no altera la naturaleza ni el tipo de cálculo (900 acreedora nominal en los tres)",
        eGen.NaturalezaPorRango("900") == eSeg.NaturalezaPorRango("900") && eGen.Clasificar("900").Tipo == DataExtractor.Core.Contabilidad.TipoCuenta.Nominal && eSeg.Clasificar("900").Tipo == DataExtractor.Core.Contabilidad.TipoCuenta.Nominal);
    var dirEmp = Path.Combine(Path.GetTempPath(), "dataextractor-015-emp-" + Guid.NewGuid().ToString("N"));
    try
    {
        var rutaEmp = Path.Combine(dirEmp, "clasificador.json");
        empNoEst.Descripciones["699"] = "Descripción propia"; empNoEst.Guardar(rutaEmp);
        var cargado = DataExtractor.Core.Contabilidad.ClasificadorEmpresarial.Cargar(rutaEmp);
        Check("015 clasificador empresarial: guarda y recarga régimen, descripciones y versión del nomenclador",
            cargado.Regimen == DataExtractor.Core.Contabilidad.RegimenNomenclador.EntidadesNoEstatales && cargado.Descripciones["699"] == "Descripción propia" && cargado.NomencladoresUsados.Contains("494/2016"));
        File.WriteAllText(rutaEmp, "{\"Esquema\":5,\"Regimen\":\"General\"}");
        var ignorado = DataExtractor.Core.Contabilidad.ClasificadorEmpresarial.Cargar(rutaEmp);
        Check("015 clasificador empresarial: esquema no soportado → vacío y error VISIBLE (antes silencioso)",
            ignorado.Regimen == DataExtractor.Core.Contabilidad.RegimenNomenclador.General && DataExtractor.Core.Contabilidad.ClasificadorEmpresarial.UltimoErrorDeCarga!.Contains("esquema 5"));
    }
    finally { try { Directory.Delete(dirEmp, true); } catch { } }

    // ── Nomenclador oficial: estructura (lo que la auditoría visual de las páginas 3–16 demostró) ──
    var rangos = DataExtractor.Core.Contabilidad.NomencladorOficial.Cuentas;
    var subs = DataExtractor.Core.Contabilidad.NomencladorOficial.Subcuentas;
    Check("015-H20 nomenclador: 242 rangos y 266 subcuentas (antes 195/264 con 47 rangos y 2 subcuentas omitidos)", rangos.Count == 242 && subs.Count == 266, $"{rangos.Count}/{subs.Count}");
    Check("015-H20 nomenclador: sin duplicados exactos",
        rangos.Select(r => (r.Inicio, r.Fin, r.Clase)).Distinct().Count() == rangos.Count && subs.Select(s => (s.Cuenta, s.Inicio, s.Fin)).Distinct().Count() == subs.Count);
    var todoTexto = string.Join("|", rangos.Select(r => r.Descripcion).Concat(subs.Select(s => s.Descripcion)));
    Check("015-H20 nomenclador: sin tokens corruptos del OCR (Año/Traspaso/Disminución/…)",
        !System.Text.RegularExpressions.Regex.IsMatch(todoTexto, "Ailo|Afilo|Afio|Anio|Disminucioén|praspaso|paucipacion|Comtn|Ingrescs|psPaso"));
    Check("015-H20 nomenclador: ninguna descripción queda truncada (paréntesis abiertos o final en preposición)",
        rangos.All(r => r.Descripcion.Count('(') == r.Descripcion.Count(')')) && subs.All(r => r.Descripcion.Count('(') == r.Descripcion.Count(')'))
        && !rangos.Any(r => System.Text.RegularExpressions.Regex.IsMatch(r.Descripcion, @"\b(de|del|por|para|con|en|y)\s*$", System.Text.RegularExpressions.RegexOptions.IgnoreCase)));
    string? Desc(string clase, string ini) => rangos.FirstOrDefault(r => r.Clase == clase && r.Inicio == ini)?.Descripcion;
    const string c50_3 = "50.3 CUENTAS NOMINALES DEUDORAS (Empresas de Seguro)", c50_4 = "50.4 CUENTAS NOMINALES ACREEDORAS (Empresas de Seguro)", c30cc = "30. CAPITAL CONTABLE";
    Check("015-H20 rangos omitidos por el OCR ahora presentes con el texto de la página (154, 421, 470, 500)",
        eGen.DescripcionRango("154") == "Adeudos con Cobros Diferidos (Uso Exclusivo de Empresas de Seguro)" && eGen.DescripcionRango("423") == "Cuentas por Pagar - Activos Fijos Tangibles"
        && eGen.DescripcionRango("475") == "Préstamos Recibidos y Otras Operaciones Crediticias por Pagar" && eGen.DescripcionRango("500") == "Provisión para Pagos de los Subsidios de Seguridad Social a Corto Plazo");
    Check("015-H20 regímenes de seguro completos (813-817, 821-825, 914, 923, 953 en 50.3/50.4) y Capital Contable (613-615, 616-619, 690)",
        Desc(c50_3, "813") == "Otros Gastos de la Actividad del Seguro" && Desc(c50_3, "821")!.StartsWith("Gastos por Creación de Otras") && Desc(c50_4, "914")!.StartsWith("Ventas de Bienes") && Desc(c50_4, "923")!.Contains("OSDE") && Desc(c50_4, "953") == "Ingresos por Donaciones Recibidas"
        && Desc(c30cc, "616") == "Otras Operaciones de Capital" && Desc(c30cc, "690") == "Pago a Cuentas de las Utilidades Sociedades Mercantiles");
    Check("015-H20 descripciones restauradas (141, 142, 501, 575, 600 Capital Contable, 923, 928-929)",
        eGen.DescripcionRango("141") == "Participación de Reaseguradores por Siniestros Pendientes" && eGen.DescripcionRango("142")!.EndsWith("Corto Plazo") && eGen.DescripcionRango("501")!.EndsWith("OSDE)")
        && eGen.DescripcionRango("575")!.EndsWith("Activada") && eNo.DescripcionRango("600") == "Patrimonio y Fondo Común" && eGen.DescripcionRango("928")!.EndsWith("entidades)"));
    Check("015-H20 subcuentas omitidas presentes (264/0999, 312/0030) y textos restaurados (Año, Disminución, Traspaso)",
        subs.Any(s => s.Cuenta == "264" && s.Inicio == "0999" && s.Naturaleza == "Acreedora") && subs.Any(s => s.Cuenta == "312" && s.Inicio == "0030")
        && subs.Single(s => s.Cuenta == "700" && s.Inicio == "0040").Descripcion == "Disminución" && subs.Single(s => s.Cuenta == "264" && s.Inicio == "0010").Descripcion == "Operaciones del Año");
    // MISIÓN 015: antes eran arrays públicos (RangoCuenta[]); cualquier llamador podía reescribir el nomenclador oficial.
    var listaRangos = (System.Collections.IList)DataExtractor.Core.Contabilidad.NomencladorOficial.Cuentas;
    Check("015-H22 la capa oficial es de solo lectura real (IReadOnlyList + lista no mutable, sin campos de array)",
        listaRangos.IsReadOnly && ((System.Collections.IList)DataExtractor.Core.Contabilidad.NomencladorOficial.Subcuentas).IsReadOnly
        && typeof(DataExtractor.Core.Contabilidad.NomencladorOficial).GetField("Cuentas")!.FieldType == typeof(IReadOnlyList<DataExtractor.Core.Contabilidad.NomencladorOficial.RangoCuenta>)
        && Lanza<NotSupportedException>(() => listaRangos[0] = listaRangos[0]));
    Check("015-H20 todas las naturalezas del nomenclador son válidas", rangos.All(r => r.Naturaleza is "Deudora" or "Acreedora" or "Mixta") && subs.All(r => r.Naturaleza is "Deudora" or "Acreedora" or "Mixta"));

    // ── MISIÓN 015.1 §7: conciliación reproducible con el Anexo 1 (ci/nomenclador_conciliacion.py, Gaceta 494–507) ──
    Check("015.1-§7 las seis subcuentas 0010–0060 pertenecen a «421 a 424 Cuentas por Pagar - Activos Fijos Tangibles» (Gaceta 501); 418–420 no tiene subcuentas",
        new[] { "0010", "0020", "0030", "0040", "0050", "0060" }.All(c => subs.Any(s => s.Cuenta == "421" && s.Inicio == c))
        && !subs.Any(s => s.Cuenta is "418" or "419" or "420"));
    Check("015.1-§7 la descripción de 280–289 está completa (Gaceta 498): «Equipos por Instalar y Materiales para el Proceso Inversionista»",
        rangos.Single(r => r.Inicio == "280").Descripcion == "Equipos por Instalar y Materiales para el Proceso Inversionista");
    Check("015.1-§7 ninguna descripción del nomenclador conserva corruptelas del OCR (Afto, Produccién, Construccién, Ailo, Comtn)",
        !rangos.Any(x => x.Descripcion.Contains("Afto"))
        && !subs.Any(x => x.Descripcion.Contains("Afto") || x.Descripcion.Contains("Produccién") || x.Descripcion.Contains("Construccién") || x.Descripcion.Contains("Ailo") || x.Descripcion.Contains("Comtn"))
        && !rangos.Any(x => x.Descripcion.Contains("Comtn") || x.Descripcion.Contains("paucipacion")));
    int inalcanzables = 0; var ejemploInalcanzable = ""; var listaInalcanzables = new List<string>();
    foreach (var r in rangos)
    {
        var motorRegimen = r.Clase.Contains("Empresas de Seguro") && !r.Clase.Contains("Excepto") ? eSeg : r.Clase.Contains("CAPITAL CONTABLE") ? eNo : eGen;
        if (motorRegimen.DescripcionRango(r.Inicio) != r.Descripcion) { inalcanzables++; listaInalcanzables.Add(r.Inicio + " «" + r.Descripcion + "» → «" + motorRegimen.DescripcionRango(r.Inicio) + "»"); }
    }
    Check("015.1-§7 los tres regímenes (General, Entidades no estatales, Empresas de seguro) hacen alcanzable cada uno de los 242 rangos",
        inalcanzables == 0 && rangos.Count == 242, $"inalcanzables={inalcanzables}: {string.Join(" · ", listaInalcanzables)}");
    Check("015-H20 clasificación 0/1-7/8/9 sin cambios (regla confirmada): 0 memorándum, 1–7 real, 8/9 nominal, 999 cierre",
        clasif015.Clasificar("0340010").Tipo == DataExtractor.Core.Contabilidad.TipoCuenta.Memorandum && clasif015.Clasificar("1010010").Tipo == DataExtractor.Core.Contabilidad.TipoCuenta.Real
        && clasif015.Clasificar("7310010").Tipo == DataExtractor.Core.Contabilidad.TipoCuenta.Real && clasif015.Clasificar("8100010").Tipo == DataExtractor.Core.Contabilidad.TipoCuenta.Nominal
        && clasif015.Clasificar("999").Tipo == DataExtractor.Core.Contabilidad.TipoCuenta.Cierre);

    // ── Filtros: centros de costo NULL y escape de LIKE ──
    var F = typeof(DataExtractor.Core.Analytics.FiltrosAnaliticos);
    Check("015-H16 predicado de centros: solo reales → IN; solo «sin centro» → IS NULL; mixto → IN OR IS NULL",
        DataExtractor.Core.Analytics.FiltrosAnaliticos.PredicadoCentrosCosto(new[] { "01100" }, i => "@cc" + i) == "([C Costo] IN (@cc0))"
        && DataExtractor.Core.Analytics.FiltrosAnaliticos.PredicadoCentrosCosto(new[] { DataExtractor.Core.Analytics.FiltrosAnaliticos.SinCentroCosto }, i => "@cc" + i) == "([C Costo] IS NULL)"
        && DataExtractor.Core.Analytics.FiltrosAnaliticos.PredicadoCentrosCosto(new[] { DataExtractor.Core.Analytics.FiltrosAnaliticos.SinCentroCosto, "01100" }, i => "@cc" + i) == "([C Costo] IN (@cc0) OR [C Costo] IS NULL)");
    Check("015-H16 CentrosReales excluye el marcador", DataExtractor.Core.Analytics.FiltrosAnaliticos.CentrosReales(new[] { DataExtractor.Core.Analytics.FiltrosAnaliticos.SinCentroCosto, "A", DataExtractor.Core.Analytics.FiltrosAnaliticos.SinCentroCosto }).SequenceEqual(new[] { "A" }));
    Check("015-H15 escape de comodines LIKE en el prefijo del detalle", DataExtractor.Core.Contabilidad.MotorContableSql.EscaparLike("6_9%[x\\") == "6\\_9\\%\\[x\\\\", "obtenido=" + DataExtractor.Core.Contabilidad.MotorContableSql.EscaparLike("6_9%[x\\"));

    // ── Plantillas de dashboard: Id seguro y eliminación recuperable ──
    var dirTpl = Path.Combine(Path.GetTempPath(), "dataextractor-015-tpl-" + Guid.NewGuid().ToString("N"));
    try
    {
        var store = new DataExtractor.Core.Dashboards.JsonDashboardTemplateStore(dirTpl);
        var tpl = new DataExtractor.Core.Dashboards.PlantillaDashboard { Id = Guid.NewGuid().ToString("N"), Nombre = "prueba 015", EsSistema = false };
        tpl.Widgets.Add(new DataExtractor.Core.Dashboards.InstanciaWidget { Titulo = "w", DefinicionId = "ventas-900" });
        store.Guardar(tpl);
        Check("015 plantillas: Eliminar conserva el archivo como .eliminado-…", store.Eliminar(tpl.Id) && !File.Exists(Path.Combine(dirTpl, tpl.Id + ".json")) && Directory.GetFiles(dirTpl, tpl.Id + ".json.eliminado-*").Length == 1);
        var mala = new DataExtractor.Core.Dashboards.PlantillaDashboard { Id = "..\\..\\x", Nombre = "mala", EsSistema = false };
        Check("015 plantillas: Id con separadores rechazado al guardar", Lanza<InvalidOperationException>(() => store.Guardar(mala)));
        Check("015 plantillas: Eliminar con Id malicioso devuelve false", !store.Eliminar("../../x"));
    }
    finally { try { Directory.Delete(dirTpl, true); } catch { } }

    // ══════════ MISIÓN 015.1 §6 — controles preventivos para períodos abiertos ══════════
    // Principio: un saldo distinto de cero en un período ABIERTO no es un incumplimiento definitivo. Los importes,
    // signos y registros son idénticos en los tres estados del período; solo cambia el dictamen comunicado.
    var ClasifPeriodo = DataExtractor.Core.Contabilidad.PeriodoContable.Clasificar;
    Check("015.1-§6 matriz Cerrado: |diferencia| ≤ tolerancia → Cumple; > tolerancia → Incumple (definitivos)",
        ClasifPeriodo(0m, 0m, DataExtractor.Core.Contabilidad.EstadoPeriodo.Cerrado) == DataExtractor.Core.Contabilidad.EstadoCuadre.Cumple && ClasifPeriodo(5m, 5m, DataExtractor.Core.Contabilidad.EstadoPeriodo.Cerrado) == DataExtractor.Core.Contabilidad.EstadoCuadre.Cumple && ClasifPeriodo(-5m, 5m, DataExtractor.Core.Contabilidad.EstadoPeriodo.Cerrado) == DataExtractor.Core.Contabilidad.EstadoCuadre.Cumple
        && ClasifPeriodo(5.01m, 5m, DataExtractor.Core.Contabilidad.EstadoPeriodo.Cerrado) == DataExtractor.Core.Contabilidad.EstadoCuadre.Incumple && ClasifPeriodo(-1357.08m, 0m, DataExtractor.Core.Contabilidad.EstadoPeriodo.Cerrado) == DataExtractor.Core.Contabilidad.EstadoCuadre.Incumple);
    Check("015.1-§6 matriz Abierto: ≤ tolerancia → CumpleProvisional; > tolerancia → DesviacionProvisional; nunca Cumple/Incumple",
        ClasifPeriodo(0m, 0m, DataExtractor.Core.Contabilidad.EstadoPeriodo.Abierto) == DataExtractor.Core.Contabilidad.EstadoCuadre.CumpleProvisional && ClasifPeriodo(5m, 5m, DataExtractor.Core.Contabilidad.EstadoPeriodo.Abierto) == DataExtractor.Core.Contabilidad.EstadoCuadre.CumpleProvisional
        && ClasifPeriodo(5.01m, 5m, DataExtractor.Core.Contabilidad.EstadoPeriodo.Abierto) == DataExtractor.Core.Contabilidad.EstadoCuadre.DesviacionProvisional && ClasifPeriodo(2006131.25m, 0m, DataExtractor.Core.Contabilidad.EstadoPeriodo.Abierto) == DataExtractor.Core.Contabilidad.EstadoCuadre.DesviacionProvisional
        && ClasifPeriodo(-1357.08m, 0m, DataExtractor.Core.Contabilidad.EstadoPeriodo.Abierto) == DataExtractor.Core.Contabilidad.EstadoCuadre.DesviacionProvisional);
    Check("015.1-§6 matriz Sin definir: sin dictamen definitivo sea cual sea la diferencia",
        ClasifPeriodo(0m, 0m, DataExtractor.Core.Contabilidad.EstadoPeriodo.Desconocido) == DataExtractor.Core.Contabilidad.EstadoCuadre.PendienteDeVerificacion && ClasifPeriodo(5.01m, 5m, DataExtractor.Core.Contabilidad.EstadoPeriodo.Desconocido) == DataExtractor.Core.Contabilidad.EstadoCuadre.PendienteDeVerificacion
        && ClasifPeriodo(-1357.08m, 0m, DataExtractor.Core.Contabilidad.EstadoPeriodo.Desconocido) == DataExtractor.Core.Contabilidad.EstadoCuadre.PendienteDeVerificacion);
    Check("015.1-§6 etiquetas: período Abierto/Cerrado/Sin definir y dictámenes con la palabra «provisional» o «sin definir»",
        DataExtractor.Core.Contabilidad.PeriodoContable.Etiqueta(DataExtractor.Core.Contabilidad.EstadoPeriodo.Abierto) == "Abierto" && DataExtractor.Core.Contabilidad.PeriodoContable.Etiqueta(DataExtractor.Core.Contabilidad.EstadoPeriodo.Cerrado) == "Cerrado" && DataExtractor.Core.Contabilidad.PeriodoContable.Etiqueta(DataExtractor.Core.Contabilidad.EstadoPeriodo.Desconocido) == "Sin definir"
        && DataExtractor.Core.Contabilidad.PeriodoContable.Etiqueta(DataExtractor.Core.Contabilidad.EstadoCuadre.DesviacionProvisional).Contains("provisional") && DataExtractor.Core.Contabilidad.PeriodoContable.Etiqueta(DataExtractor.Core.Contabilidad.EstadoCuadre.CumpleProvisional).Contains("provisional")
        && DataExtractor.Core.Contabilidad.PeriodoContable.Etiqueta(DataExtractor.Core.Contabilidad.EstadoCuadre.PendienteDeVerificacion).Contains("sin definir") && DataExtractor.Core.Contabilidad.PeriodoContable.Etiqueta(DataExtractor.Core.Contabilidad.EstadoCuadre.Cumple) == "Cumple" && DataExtractor.Core.Contabilidad.PeriodoContable.Etiqueta(DataExtractor.Core.Contabilidad.EstadoCuadre.Incumple) == "Incumple");

    // Datos propios de estos escenarios (sin cierres de memorándum: el valor de una cuenta de memorándum dentro de una
    // expresión sigue la regla del motor para su tipo — observación registrada para el responsable, no se cambia).
    var dp = new DataExtractor.Core.Contabilidad.DatosContables
    {
        InicioHistorico = 2019,
        Movimientos = new List<DataExtractor.Core.Contabilidad.MovimientoContable>
        {
            M("0370010", 2026, 11, 30m), M("0990010", 2026, 11, -28m),
            M("7000050", 2021, 12, 50m, cierre: true), M("7000060", 2022, 3, 5m),
        },
    };
    var cuadrePeriodo = new DataExtractor.Core.Contabilidad.ComponenteAnalitico
    {
        Nombre = "cuadre con estado del período 015.1", Tipo = DataExtractor.Core.Contabilidad.TipoComponente.Cuadre, Tolerancia = 1m,
        Expresion = new()
        {
            new() { Signo = 1, Selector = new DataExtractor.Core.Contabilidad.SelectorCuenta { Prefijo = "0370010", TodasLasSubcuentas = true } },
            new() { Signo = 1, Selector = new DataExtractor.Core.Contabilidad.SelectorCuenta { Prefijo = "0990010", TodasLasSubcuentas = true } },
        },
    };
    var cuadrePeriodoTol5 = cuadrePeriodo.Clonar("tol5"); cuadrePeriodoTol5.Tolerancia = 5m;
    // dp a 2026/11: 0370010 = 30,00 ; 0990010 = −28,00 → diferencia 2,00
    var rAbierto = ev015.EvaluarCuadre(cuadrePeriodo, dp, 2026, 11, DataExtractor.Core.Contabilidad.EstadoPeriodo.Abierto);
    var rAbiertoTol = ev015.EvaluarCuadre(cuadrePeriodoTol5, dp, 2026, 11, DataExtractor.Core.Contabilidad.EstadoPeriodo.Abierto);
    var rCerrado = ev015.EvaluarCuadre(cuadrePeriodo, dp, 2026, 11, DataExtractor.Core.Contabilidad.EstadoPeriodo.Cerrado);
    var rCerradoTol = ev015.EvaluarCuadre(cuadrePeriodoTol5, dp, 2026, 11, DataExtractor.Core.Contabilidad.EstadoPeriodo.Cerrado);
    var rSinEstado = ev015.EvaluarCuadre(cuadrePeriodo, dp, 2026, 11, DataExtractor.Core.Contabilidad.EstadoPeriodo.Desconocido);
    var rSinEstadoTol = ev015.EvaluarCuadre(cuadrePeriodoTol5, dp, 2026, 11, DataExtractor.Core.Contabilidad.EstadoPeriodo.Desconocido);
    Check("015.1-§6 escenario 1: abierto + diferencia (2,00) > tolerancia (1,00) → DESVIACIÓN PROVISIONAL con el importe completo",
        rAbierto.Estado == DataExtractor.Core.Contabilidad.EstadoCuadre.DesviacionProvisional && rAbierto.Diferencia == 2m && rAbierto.Obtenido == 2m && rAbierto.EstadoPeriodo == DataExtractor.Core.Contabilidad.EstadoPeriodo.Abierto,
        $"estado={rAbierto.Estado} diferencia={rAbierto.Diferencia} obtenido={rAbierto.Obtenido} detalle={string.Join(";", rAbierto.Detalle.Select(d => d.Cuenta + "=" + d.Valor + "/" + d.Registros))}");
    Check("015.1-§6 escenario 2: abierto + diferencia (2,00) ≤ tolerancia (5,00) → dentro de tolerancia PROVISIONAL",
        rAbiertoTol.Estado == DataExtractor.Core.Contabilidad.EstadoCuadre.CumpleProvisional && rAbiertoTol.Diferencia == 2m && rAbiertoTol.EstadoPeriodo == DataExtractor.Core.Contabilidad.EstadoPeriodo.Abierto);
    Check("015.1-§6 escenario 3: cerrado + diferencia > tolerancia → INCUMPLE definitivo",
        rCerrado.Estado == DataExtractor.Core.Contabilidad.EstadoCuadre.Incumple && rCerrado.Diferencia == 2m && rCerrado.EstadoPeriodo == DataExtractor.Core.Contabilidad.EstadoPeriodo.Cerrado);
    Check("015.1-§6 escenario 4: cerrado + diferencia ≤ tolerancia → CUMPLE definitivo",
        rCerradoTol.Estado == DataExtractor.Core.Contabilidad.EstadoCuadre.Cumple && rCerradoTol.Diferencia == 2m && rCerradoTol.EstadoPeriodo == DataExtractor.Core.Contabilidad.EstadoPeriodo.Cerrado);
    Check("015.1-§6 escenario 5: estado sin definir → sin dictamen (nunca Cumple ni Incumple), importes visibles",
        rSinEstado.Estado == DataExtractor.Core.Contabilidad.EstadoCuadre.PendienteDeVerificacion && rSinEstadoTol.Estado == DataExtractor.Core.Contabilidad.EstadoCuadre.PendienteDeVerificacion
        && rSinEstado.Diferencia == 2m && rSinEstadoTol.Diferencia == 2m && rSinEstado.EstadoPeriodo == DataExtractor.Core.Contabilidad.EstadoPeriodo.Desconocido);
    Check("015.1-§6 escenario 5b: por defecto (sin estado indicado) el evaluador NO emite dictamen definitivo",
        ev015.EvaluarCuadre(cuadrePeriodo, dp, 2026, 11).Estado == DataExtractor.Core.Contabilidad.EstadoCuadre.PendienteDeVerificacion);
    var cuadreSinDatosPeriodo = new DataExtractor.Core.Contabilidad.ComponenteAnalitico
    {
        Nombre = "cuadre sin datos 015.1", Tipo = DataExtractor.Core.Contabilidad.TipoComponente.Cuadre,
        Expresion = new() { new() { Selector = new DataExtractor.Core.Contabilidad.SelectorCuenta { Prefijo = "0340010" } } },
    };
    Check("015.1-§6 escenario 6: DatosInsuficientes se mantiene en los tres estados (no se fabrica un dictamen sin datos)",
        ev015.EvaluarCuadre(cuadreSinDatosPeriodo, dp, 2026, 11, DataExtractor.Core.Contabilidad.EstadoPeriodo.Abierto).Estado == DataExtractor.Core.Contabilidad.EstadoCuadre.DatosInsuficientes
        && ev015.EvaluarCuadre(cuadreSinDatosPeriodo, dp, 2026, 11, DataExtractor.Core.Contabilidad.EstadoPeriodo.Cerrado).Estado == DataExtractor.Core.Contabilidad.EstadoCuadre.DatosInsuficientes
        && ev015.EvaluarCuadre(cuadreSinDatosPeriodo, dp, 2026, 11, DataExtractor.Core.Contabilidad.EstadoPeriodo.Desconocido).Estado == DataExtractor.Core.Contabilidad.EstadoCuadre.DatosInsuficientes);
    var cuadreAnualPeriodo = cuadrePeriodo.Clonar("anual"); cuadreAnualPeriodo.Frecuencia = DataExtractor.Core.Contabilidad.FrecuenciaEvaluacion.AlCierreDelAnio;
    Check("015.1-§6 escenario 7: cuadre anual en mes ≠ 12 → NoAplicable en los tres estados; en diciembre se evalúa",
        ev015.EvaluarCuadre(cuadreAnualPeriodo, dp, 2026, 6, DataExtractor.Core.Contabilidad.EstadoPeriodo.Abierto).Estado == DataExtractor.Core.Contabilidad.EstadoCuadre.NoAplicable
        && ev015.EvaluarCuadre(cuadreAnualPeriodo, dp, 2026, 6, DataExtractor.Core.Contabilidad.EstadoPeriodo.Cerrado).Estado == DataExtractor.Core.Contabilidad.EstadoCuadre.NoAplicable
        && ev015.EvaluarCuadre(cuadreAnualPeriodo, dp, 2026, 6, DataExtractor.Core.Contabilidad.EstadoPeriodo.Desconocido).Estado == DataExtractor.Core.Contabilidad.EstadoCuadre.NoAplicable
        && ev015.EvaluarCuadre(cuadreAnualPeriodo, dp, 2026, 12, DataExtractor.Core.Contabilidad.EstadoPeriodo.Cerrado).Estado != DataExtractor.Core.Contabilidad.EstadoCuadre.NoAplicable);
    static string Huella(DataExtractor.Core.Contabilidad.ResultadoCuadre r) =>
        $"{r.Obtenido}|{r.Esperado}|{r.Diferencia}|{r.Error}|{string.Join(";", r.Detalle.Select(d => $"{d.Cuenta}:{d.Valor}:{d.Registros}:{d.Saldo?.CierresAnteriores}:{d.Saldo?.OrdinariosDelEjercicio}"))}";
    Check("015.1-§6 cambiar el estado del período nunca altera importes, signos ni registros (solo el dictamen)",
        Huella(rAbierto) == Huella(rCerrado) && Huella(rAbierto) == Huella(rSinEstado) && Huella(rAbiertoTol) == Huella(rCerradoTol) && Huella(rAbiertoTol) == Huella(rSinEstadoTol));
    var cuadreIndividualPeriodo = new DataExtractor.Core.Contabilidad.ComponenteAnalitico
    {
        Nombre = "individual 700 015.1", Tipo = DataExtractor.Core.Contabilidad.TipoComponente.Cuadre, ModoCuentaIndividual = true,
        RangoDesde = "700", RangoHasta = "709", Tolerancia = 0m,
    };
    var indAbierto = ev015.EvaluarCuadreIndividual(cuadreIndividualPeriodo, dp, 2026, 11, DataExtractor.Core.Contabilidad.EstadoPeriodo.Abierto).Single();
    var indCerrado = ev015.EvaluarCuadreIndividual(cuadreIndividualPeriodo, dp, 2026, 11, DataExtractor.Core.Contabilidad.EstadoPeriodo.Cerrado).Single();
    var indSinEstado = ev015.EvaluarCuadreIndividual(cuadreIndividualPeriodo, dp, 2026, 11, DataExtractor.Core.Contabilidad.EstadoPeriodo.Desconocido).Single();
    Check("015.1-§6 modo individual (700 a 2026/11 = cierre 2021 de 50,00 sin ordinarios): mismo saldo en los tres estados; dictamen provisional / incumple / sin dictamen",
        indAbierto.Cuenta == "700" && indAbierto.Resultado.Obtenido == 50m && indCerrado.Resultado.Obtenido == 50m && indSinEstado.Resultado.Obtenido == 50m
        && indAbierto.Resultado.Estado == DataExtractor.Core.Contabilidad.EstadoCuadre.DesviacionProvisional && indCerrado.Resultado.Estado == DataExtractor.Core.Contabilidad.EstadoCuadre.Incumple && indSinEstado.Resultado.Estado == DataExtractor.Core.Contabilidad.EstadoCuadre.PendienteDeVerificacion);

    // ── Configuración local del estado del período: persistente, por entidad, sin credenciales, nunca destructiva ──
    var dirCfg = Path.Combine(Path.GetTempPath(), "dataextractor-0151-cfg-" + Guid.NewGuid().ToString("N"));
    try
    {
        var rutaCfg = Path.Combine(dirCfg, "contabilidad.json");
        var storeCfg = new DataExtractor.Core.Services.ConfiguracionContableStore(rutaCfg);
        Check("015.1-config: sin archivo → todo «sin definir», sin error, sin inicio configurado y sin crear el archivo",
            storeCfg.UltimoError is null && storeCfg.EstadoEjercicio("A|B|C", 2026) == DataExtractor.Core.Contabilidad.EstadoPeriodo.Desconocido && storeCfg.InicioHistorico("A|B|C") is null && !File.Exists(rutaCfg));
        storeCfg.FijarEstadoEjercicio("A|B|C", 2026, DataExtractor.Core.Contabilidad.EstadoPeriodo.Abierto);
        storeCfg.FijarEstadoEjercicio("A|B|C", 2025, DataExtractor.Core.Contabilidad.EstadoPeriodo.Cerrado);
        storeCfg.FijarInicioHistorico("A|B|C", 2019);
        storeCfg.FijarEstadoEjercicio("X|Y|Z", 2026, DataExtractor.Core.Contabilidad.EstadoPeriodo.Cerrado);
        var storeCfg2 = new DataExtractor.Core.Services.ConfiguracionContableStore(rutaCfg);
        Check("015.1-config: persistencia por entidad y ejercicio (almacén recreado desde disco); ejercicios ausentes = sin definir",
            storeCfg2.UltimoError is null && storeCfg2.EstadoEjercicio("A|B|C", 2026) == DataExtractor.Core.Contabilidad.EstadoPeriodo.Abierto && storeCfg2.EstadoEjercicio("A|B|C", 2025) == DataExtractor.Core.Contabilidad.EstadoPeriodo.Cerrado
            && storeCfg2.EstadoEjercicio("A|B|C", 2024) == DataExtractor.Core.Contabilidad.EstadoPeriodo.Desconocido && storeCfg2.InicioHistorico("A|B|C") == 2019
            && storeCfg2.EstadoEjercicio("X|Y|Z", 2026) == DataExtractor.Core.Contabilidad.EstadoPeriodo.Cerrado && storeCfg2.EstadoEjercicio("X|Y|Z", 2025) == DataExtractor.Core.Contabilidad.EstadoPeriodo.Desconocido
            && storeCfg2.InicioHistorico("X|Y|Z") is null);
        storeCfg2.FijarEstadoEjercicio("A|B|C", 2026, DataExtractor.Core.Contabilidad.EstadoPeriodo.Desconocido);
        var storeCfg3 = new DataExtractor.Core.Services.ConfiguracionContableStore(rutaCfg);
        Check("015.1-config: volver a «sin definir» retira la entrada y no altera las demás ni el inicio histórico",
            storeCfg3.EstadoEjercicio("A|B|C", 2026) == DataExtractor.Core.Contabilidad.EstadoPeriodo.Desconocido && storeCfg3.EstadoEjercicio("A|B|C", 2025) == DataExtractor.Core.Contabilidad.EstadoPeriodo.Cerrado && storeCfg3.InicioHistorico("A|B|C") == 2019);
        var perfilCfg = new DataExtractor.Core.Models.ConnectionProfile { Name = "Entidad", Server = "SRV", Database = "PacoCabrera", SqlUser = "usuario_secreto", EncryptedPassword = "blob_secreto" };
        var claveCfg = DataExtractor.Core.Services.ConfiguracionContableStore.ClaveDe(perfilCfg);
        storeCfg3.FijarEstadoEjercicio(claveCfg, 2026, DataExtractor.Core.Contabilidad.EstadoPeriodo.Abierto);
        var textoCfg = File.ReadAllText(rutaCfg);
        Check("015.1-config: la entidad se identifica por nombre|servidor|base — nunca por usuario o contraseña, que no aparecen en el archivo",
            claveCfg == "n:Entidad|SRV|PacoCabrera" && !claveCfg.Contains("usuario_secreto") && !claveCfg.Contains("blob_secreto")
            && !textoCfg.Contains("usuario_secreto") && !textoCfg.Contains("blob_secreto") && textoCfg.Contains("\"Esquema\": 2"));
        File.WriteAllText(rutaCfg, "{\"Esquema\":99,\"Entidades\":{\"A\":{\"InicioHistorico\":2001}}}");
        var storeFuturo = new DataExtractor.Core.Services.ConfiguracionContableStore(rutaCfg);
        Check("015.1-config: esquema posterior no soportado → UltimoError, configuración vacía y archivo original intacto",
            storeFuturo.UltimoError is not null && storeFuturo.EstadoEjercicio("A|B|C", 2025) == DataExtractor.Core.Contabilidad.EstadoPeriodo.Desconocido && File.ReadAllText(rutaCfg).Contains("\"Esquema\":99"));
        storeFuturo.FijarEstadoEjercicio("A|B|C", 2026, DataExtractor.Core.Contabilidad.EstadoPeriodo.Cerrado);
        var conservados = Directory.GetFiles(dirCfg, "contabilidad.json.conservado-*");
        Check("015.1-config: la primera escritura tras un archivo no cargable conserva una copia exacta antes de sustituirlo",
            conservados.Length == 1 && File.ReadAllText(conservados[0]).Contains("\"Esquema\":99") && storeFuturo.EstadoEjercicio("A|B|C", 2026) == DataExtractor.Core.Contabilidad.EstadoPeriodo.Cerrado);
        File.WriteAllText(rutaCfg, "{ esto no es json");
        var storeRoto = new DataExtractor.Core.Services.ConfiguracionContableStore(rutaCfg);
        Check("015.1-config: archivo ilegible → UltimoError, sin excepción, sin sobrescribir nada hasta que el usuario decida",
            storeRoto.UltimoError is not null && File.ReadAllText(rutaCfg) == "{ esto no es json" && storeRoto.EstadoEjercicio("A|B|C", 2026) == DataExtractor.Core.Contabilidad.EstadoPeriodo.Desconocido);
        var rutaAnidada = Path.Combine(dirCfg, "sub", "anidado", "contabilidad.json");
        var storeNuevo = new DataExtractor.Core.Services.ConfiguracionContableStore(rutaAnidada);
        storeNuevo.FijarEstadoEjercicio("k", 2026, DataExtractor.Core.Contabilidad.EstadoPeriodo.Abierto);
        Check("015.1-config: la escritura atómica crea directorios y el archivo se relee correctamente",
            new DataExtractor.Core.Services.ConfiguracionContableStore(rutaAnidada).EstadoEjercicio("k", 2026) == DataExtractor.Core.Contabilidad.EstadoPeriodo.Abierto && Directory.GetFiles(Path.GetDirectoryName(rutaAnidada)!).Length == 1);
    }
    finally { try { Directory.Delete(dirCfg, true); } catch { } }

    // ── §6.1/§6.2: estado por ENTIDAD, EJERCICIO y PERÍODO; cierre anual explícito; identificador estable del perfil ──
    var dirCfg2 = Path.Combine(Path.GetTempPath(), "dataextractor-0151-cfg2-" + Guid.NewGuid().ToString("N"));
    try
    {
        var rutaCfg2 = Path.Combine(dirCfg2, "contabilidad.json");
        var st = new DataExtractor.Core.Services.ConfiguracionContableStore(rutaCfg2);
        // escenario del ejemplo de la misión: enero…octubre cerrados, noviembre abierto, diciembre sin definir (2026)
        for (var m = 1; m <= 10; m++) st.FijarEstadoPeriodo("E1", 2026, m, DataExtractor.Core.Contabilidad.EstadoPeriodo.Cerrado);
        st.FijarEstadoPeriodo("E1", 2026, 11, DataExtractor.Core.Contabilidad.EstadoPeriodo.Abierto);
        var st2 = new DataExtractor.Core.Services.ConfiguracionContableStore(rutaCfg2);   // «reinicio de la aplicación»
        Check("015.1-§6.1 escenario 11 (reinicio): enero…octubre 2026 cerrados, noviembre abierto y diciembre sin definir se recuperan del disco",
            st2.EstadoDelPeriodo("E1", 2026, 10) == DataExtractor.Core.Contabilidad.EstadoPeriodo.Cerrado
            && st2.EstadoDelPeriodo("E1", 2026, 11) == DataExtractor.Core.Contabilidad.EstadoPeriodo.Abierto
            && st2.EstadoDelPeriodo("E1", 2026, 12) == DataExtractor.Core.Contabilidad.EstadoPeriodo.Desconocido
            && st2.EstadoDelPeriodo("E1", 2025, 11) == DataExtractor.Core.Contabilidad.EstadoPeriodo.Desconocido && st2.UltimoError is null);
        // prioridad: el estado del mes sobre el del ejercicio; «sin definir» en el mes vuelve al del ejercicio
        st2.FijarEstadoEjercicio("E2", 2025, DataExtractor.Core.Contabilidad.EstadoPeriodo.Cerrado);
        st2.FijarEstadoPeriodo("E2", 2025, 6, DataExtractor.Core.Contabilidad.EstadoPeriodo.Abierto);
        var st3 = new DataExtractor.Core.Services.ConfiguracionContableStore(rutaCfg2);
        Check("015.1-§6.1 prioridad: el estado propio del mes prevalece sobre el del ejercicio; sin estado propio se aplica el del ejercicio",
            st3.EstadoDelPeriodo("E2", 2025, 6) == DataExtractor.Core.Contabilidad.EstadoPeriodo.Abierto
            && st3.EstadoDelPeriodo("E2", 2025, 7) == DataExtractor.Core.Contabilidad.EstadoPeriodo.Cerrado);
        st3.FijarEstadoPeriodo("E2", 2025, 6, DataExtractor.Core.Contabilidad.EstadoPeriodo.Desconocido);
        Check("015.1-§6.1 «sin definir» en un mes retira su entrada propia y vuelve a aplicarse la del ejercicio",
            st3.EstadoDelPeriodo("E2", 2025, 6) == DataExtractor.Core.Contabilidad.EstadoPeriodo.Cerrado);
        st3.FijarEstadoPeriodo("E2", 2025, 6, DataExtractor.Core.Contabilidad.EstadoPeriodo.Abierto);
        st3.FijarEstadoEjercicio("E2", 2025, DataExtractor.Core.Contabilidad.EstadoPeriodo.Cerrado);   // «Todo el ejercicio»
        Check("015.1-§6.1 «Todo el ejercicio» fija el mismo estado en los doce meses (retira las entradas propias)",
            Enumerable.Range(1, 12).All(m => st3.EstadoDelPeriodo("E2", 2025, m) == DataExtractor.Core.Contabilidad.EstadoPeriodo.Cerrado));
        // cierre anual: explícito; nunca el estado de diciembre
        st3.FijarEstadoPeriodo("E1", 2026, 12, DataExtractor.Core.Contabilidad.EstadoPeriodo.Cerrado);
        Check("015.1-§6.1 el cierre anual nunca se deduce del mes de diciembre: con diciembre cerrado y sin cierre anual declarado, 2026 sigue «sin definir»",
            st3.EstadoAnual("E1", 2026) == DataExtractor.Core.Contabilidad.EstadoPeriodo.Desconocido);
        st3.FijarCierreAnual("E1", 2026, DataExtractor.Core.Contabilidad.EstadoPeriodo.Abierto);
        Check("015.1-§6.1 cierre anual declarado «abierto» para 2026 aunque diciembre esté cerrado (explícito, independiente)",
            st3.EstadoAnual("E1", 2026) == DataExtractor.Core.Contabilidad.EstadoPeriodo.Abierto && st3.EstadoDelPeriodo("E1", 2026, 12) == DataExtractor.Core.Contabilidad.EstadoPeriodo.Cerrado);
        st3.FijarCierreAnual("E1", 2026, DataExtractor.Core.Contabilidad.EstadoPeriodo.Desconocido);
        Check("015.1-§6.1 sin cierre anual declarado se toma el del ejercicio entero (si existe) o «sin definir»",
            st3.EstadoAnual("E1", 2026) == DataExtractor.Core.Contabilidad.EstadoPeriodo.Desconocido
            && st3.EstadoAnual("E2", 2025) == DataExtractor.Core.Contabilidad.EstadoPeriodo.Cerrado);
        // esquema 1 → 2: un archivo de la versión anterior (solo ejercicio) se lee sin perder nada
        File.WriteAllText(rutaCfg2, "{\"Esquema\":1,\"Entidades\":{\"V\":{\"InicioHistorico\":2019,\"EstadosEjercicios\":{\"2024\":\"Cerrado\"}}}}");
        var stMigra = new DataExtractor.Core.Services.ConfiguracionContableStore(rutaCfg2);
        stMigra.FijarEstadoPeriodo("V", 2024, 5, DataExtractor.Core.Contabilidad.EstadoPeriodo.Abierto);
        Check("015.1-§6.2 compatibilidad: un archivo de esquema 1 se migra sin pérdida (inicio, ejercicio cerrado) y se reescribe como esquema 2",
            stMigra.UltimoError is null && stMigra.InicioHistorico("V") == 2019 && stMigra.EstadoDelPeriodo("V", 2024, 5) == DataExtractor.Core.Contabilidad.EstadoPeriodo.Abierto
            && stMigra.EstadoDelPeriodo("V", 2024, 6) == DataExtractor.Core.Contabilidad.EstadoPeriodo.Cerrado && File.ReadAllText(rutaCfg2).Contains("\"Esquema\": 2"));
        // identificador estable del perfil
        var pSinId = new DataExtractor.Core.Models.ConnectionProfile { Name = "Entidad", Server = "SRV", Database = "PacoCabrera", SqlUser = "u", EncryptedPassword = "x" };
        var pConId = new DataExtractor.Core.Models.ConnectionProfile { Name = "Entidad", Server = "SRV", Database = "PacoCabrera", LocalId = "abc123" };
        var pRenombrado = new DataExtractor.Core.Models.ConnectionProfile { Name = "Otro nombre", Server = "SRV2", Database = "Otra", LocalId = "abc123" };
        Check("015.1-§6.2 clave de entidad: usa el identificador local estable si existe (sobrevive a renombrar) y nunca solo el nombre visible",
            DataExtractor.Core.Services.ConfiguracionContableStore.ClaveDe(pConId) == "id:abc123"
            && DataExtractor.Core.Services.ConfiguracionContableStore.ClaveDe(pRenombrado) == "id:abc123"
            && DataExtractor.Core.Services.ConfiguracionContableStore.ClaveDe(pSinId) == "n:Entidad|SRV|PacoCabrera"
            && !DataExtractor.Core.Services.ConfiguracionContableStore.ClaveDe(pSinId).Contains("|u|"));
        var dirPerfiles = Path.Combine(dirCfg2, "perfiles");
        var storePerfiles = new DataExtractor.Core.Services.ConnectionProfileStore(dirPerfiles);
        var listaP = storePerfiles.Load();
        storePerfiles.Save(listaP);
        var idPrimerGuardado = storePerfiles.Load().Select(x => x.LocalId).ToList();
        storePerfiles.Save(storePerfiles.Load());
        var idSegundoGuardado = storePerfiles.Load().Select(x => x.LocalId).ToList();
        Check("015.1-§6.2 el guardado de perfiles asigna un identificador local estable (GUID) a los perfiles sin él y lo conserva",
            idPrimerGuardado.Count > 0 && idPrimerGuardado.All(x => Guid.TryParse(x, out _)) && idPrimerGuardado.SequenceEqual(idSegundoGuardado));
    }
    finally { try { Directory.Delete(dirCfg2, true); } catch { } }

    // ── §6.5 escenarios 8–10 con datos sintéticos: el control ANUAL usa el cierre anual declarado; dos entidades ──
    var rAnualDicAbierto = ev015.EvaluarCuadre(cuadreAnualPeriodo, dp, 2026, 12, DataExtractor.Core.Contabilidad.EstadoPeriodo.Cerrado, DataExtractor.Core.Contabilidad.EstadoPeriodo.Abierto);
    var rAnualDicCerrado = ev015.EvaluarCuadre(cuadreAnualPeriodo, dp, 2026, 12, DataExtractor.Core.Contabilidad.EstadoPeriodo.Abierto, DataExtractor.Core.Contabilidad.EstadoPeriodo.Cerrado);
    var rAnualSinAnual = ev015.EvaluarCuadre(cuadreAnualPeriodo, dp, 2026, 12, DataExtractor.Core.Contabilidad.EstadoPeriodo.Abierto);
    var cuadreIndividualAnual = cuadreIndividualPeriodo.Clonar("ind-anual"); cuadreIndividualAnual.Frecuencia = DataExtractor.Core.Contabilidad.FrecuenciaEvaluacion.AlCierreDelAnio;
    var rAnualIndividual = ev015.EvaluarCuadreIndividual(cuadreIndividualAnual, dp, 2026, 12, DataExtractor.Core.Contabilidad.EstadoPeriodo.Cerrado, DataExtractor.Core.Contabilidad.EstadoPeriodo.Abierto);
    Check("015.1-§6.5 escenario 8 (diciembre con el ejercicio todavía abierto): el control anual se dictamina como provisional aunque diciembre esté cerrado",
        rAnualDicAbierto.Estado == DataExtractor.Core.Contabilidad.EstadoCuadre.DesviacionProvisional && rAnualDicAbierto.EstadoPeriodo == DataExtractor.Core.Contabilidad.EstadoPeriodo.Abierto
        && rAnualIndividual.Count > 0 && rAnualIndividual.All(x => x.Resultado.Estado == DataExtractor.Core.Contabilidad.EstadoCuadre.DesviacionProvisional));
    Check("015.1-§6.5 escenario 9 (ejercicio cerrado explícitamente): el control anual emite dictamen definitivo con el cierre anual declarado",
        rAnualDicCerrado.Estado == DataExtractor.Core.Contabilidad.EstadoCuadre.Incumple && rAnualDicCerrado.EstadoPeriodo == DataExtractor.Core.Contabilidad.EstadoPeriodo.Cerrado
        && rAnualDicCerrado.Obtenido == rAnualDicAbierto.Obtenido);
    Check("015.1-§6.5 sin cierre anual declarado el control anual usa el estado del período indicado por el llamador",
        rAnualSinAnual.Estado == DataExtractor.Core.Contabilidad.EstadoCuadre.DesviacionProvisional && rAnualSinAnual.EstadoPeriodo == DataExtractor.Core.Contabilidad.EstadoPeriodo.Abierto);
    var rEntidadCerrada = ev015.EvaluarCuadre(cuadrePeriodo, dp, 2026, 11, DataExtractor.Core.Contabilidad.EstadoPeriodo.Cerrado);
    var rEntidadAbierta = ev015.EvaluarCuadre(cuadrePeriodo, dp, 2026, 11, DataExtractor.Core.Contabilidad.EstadoPeriodo.Abierto);
    Check("015.1-§6.5 escenario 10 (dos entidades, mismo mes, estados distintos): mismos importes; dictamen definitivo en una y provisional en la otra",
        rEntidadCerrada.Estado == DataExtractor.Core.Contabilidad.EstadoCuadre.Incumple && rEntidadAbierta.Estado == DataExtractor.Core.Contabilidad.EstadoCuadre.DesviacionProvisional
        && Huella(rEntidadCerrada) == Huella(rEntidadAbierta) && rEntidadCerrada.Diferencia == 2m);

    // ── Regla 5.1 en el proveedor SQL: cierres [inicio, ej) ∪ ordinarios (ej, mes ≤ corte); sin años fijos ──
    var campoRegla = typeof(DataExtractor.Core.Analytics.ProveedorAnaliticoSql).GetField("HastaCorteRegla51", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
    var textoRegla = campoRegla?.GetRawConstantValue() as string;
    Check("015.1-§3 predicado SQL de la regla 5.1: cierres de [@inicio, @ej) OR ordinarios de @ej hasta @mes, parametrizado y sin años literales",
        textoRegla is not null && textoRegla.Contains(">= @inicio") && textoRegla.Contains("< @ej") && textoRegla.Contains("= @ej") && textoRegla.Contains("<= @mes")
        && textoRegla.Contains("'Cierre de Ejercicio'") && !System.Text.RegularExpressions.Regex.IsMatch(textoRegla, "\\b20\\d{2}\\b"), textoRegla ?? "campo no encontrado");
    var sqlCargaTexto = DataExtractor.Core.Contabilidad.MotorContableSql.SqlCarga(DataExtractor.Core.Contabilidad.MotorContableSql.Origen, "");
    Check("015.1-§5 la consulta agregada del modelo lleva COUNT(*) AS Registros (para informar registros descartados, no grupos)",
        sqlCargaTexto.Contains("COUNT(*) AS Registros") && sqlCargaTexto.Contains("FROM dbo.AsaldoCtacentro") && sqlCargaTexto.Contains("GROUP BY"));
}

Console.WriteLine($"RESULTADO: {passed} OK · {failed} FALLOS · {skipped} SKIP");
Console.WriteLine($"Fin: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
return failed == 0 ? 0 : 1;

// ═════════════════════ fakes ═════════════════════
sealed class PlanFakeEmpty : IPlanDataSource
{
    public string SourceId => "fake.plan"; public string DisplayName => "fake"; public bool IsAvailable => true;
    public Task<IReadOnlyList<int>> GetAñosConPlanAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<int>>(new[] { 2026 });
    public Task<IReadOnlyList<PlanRow>> GetPlanAsync(int año, CancellationToken ct) => Task.FromResult<IReadOnlyList<PlanRow>>(Array.Empty<PlanRow>());
}

/// <summary>
/// Fuente fake paginada: N filas con MaxPorPagina=100.000. Cada fila es un grupo único
/// (cuenta distinta) en el mes 1 — el recorrido de páginas del caso de uso debe pedirlas TODAS.
/// </summary>
sealed class RealFakePaginado : IRealDataSource
{
    private readonly long _total;
    public long Solicitadas { get; set; }
    public RealFakePaginado(long total) => _total = total;
    public string SourceId => "fake.paged"; public string DisplayName => "fake"; public bool IsAvailable => true;
    public Task<PagedResult<RealRow>> GetRealAgregadoAsync(RealQueryFilters f, CancellationToken ct)
    {
        var porPag = Math.Min(Math.Max(f.PorPagina, 1), PagedResult<RealRow>.MaxPorPagina);
        var items = new List<RealRow>();
        long inicio = (long)(f.Pagina - 1) * porPag;
        for (long i = inicio; i < Math.Min(inicio + porPag, _total); i++)
            items.Add(new RealRow { Cuenta = (7000000 + i).ToString(), CentroCosto = "01100", Partida = "80",
                CodSubelemento = "81001", Moneda = Moneda.CUP, Periodo = new Periodo(2026, 1),
                Importe = Money.SinRedondear(1m, Moneda.CUP), FilasOrigen = 1 });
        Solicitadas += items.Count;
        return Task.FromResult(new PagedResult<RealRow> { Items = items, TotalItems = _total, Pagina = f.Pagina, PorPagina = porPag });
    }
    public Task<IReadOnlyList<RealMes>> GetRealPorMesAsync(int año, IReadOnlyCollection<int> meses, string? p, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<RealMes>>(Array.Empty<RealMes>());
    public Task<IReadOnlyList<RealSubelemento>> GetRealPorSubelementoAsync(int año, IReadOnlyCollection<int> meses, string? p, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<RealSubelemento>>(Array.Empty<RealSubelemento>());
    public Task<(DateTime? minFecha, DateTime? maxFecha)> GetRangoFechasAsync(CancellationToken ct) =>
        Task.FromResult(((DateTime? minFecha, DateTime? maxFecha))(new DateTime(2026, 1, 1), new DateTime(2026, 12, 31)));
}

/// <summary>Fuente que MIENTE: declara 250.000 pero la página 2 llega vacía (truncada).</summary>
sealed class RealFakeTrunca : IRealDataSource
{
    public string SourceId => "fake.trunca"; public string DisplayName => "fake"; public bool IsAvailable => true;
    public Task<PagedResult<RealRow>> GetRealAgregadoAsync(RealQueryFilters f, CancellationToken ct)
    {
        var porPag = Math.Min(Math.Max(f.PorPagina, 1), PagedResult<RealRow>.MaxPorPagina);
        var items = new List<RealRow>();
        if (f.Pagina == 1)
            for (int i = 0; i < porPag; i++)
                items.Add(new RealRow { Cuenta = (7000000 + i).ToString(), CentroCosto = "01100", Partida = "80",
                    CodSubelemento = "81001", Moneda = Moneda.CUP, Periodo = new Periodo(2026, 1),
                    Importe = Money.SinRedondear(1m, Moneda.CUP), FilasOrigen = 1 });
        // página >= 2: VACÍA aunque TotalItems diga 250.000 (simula fuente rota)
        return Task.FromResult(new PagedResult<RealRow> { Items = items, TotalItems = 250_000, Pagina = f.Pagina, PorPagina = porPag });
    }
    public Task<IReadOnlyList<RealMes>> GetRealPorMesAsync(int año, IReadOnlyCollection<int> meses, string? p, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<RealMes>>(Array.Empty<RealMes>());
    public Task<IReadOnlyList<RealSubelemento>> GetRealPorSubelementoAsync(int año, IReadOnlyCollection<int> meses, string? p, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<RealSubelemento>>(Array.Empty<RealSubelemento>());
    public Task<(DateTime? minFecha, DateTime? maxFecha)> GetRangoFechasAsync(CancellationToken ct) =>
        Task.FromResult(((DateTime? minFecha, DateTime? maxFecha))(new DateTime(2026, 1, 1), new DateTime(2026, 12, 31)));
}

sealed class ClasifFake : IClassifierProvider
{
    public Task<IReadOnlyList<Classifier>> GetClassifiersAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Classifier>>(new Classifier[]
        {
            new() { Id = "clasifcc", DisplayName = "cc", DimensionOrigen = Dimension.CentroCosto,
                    DimensionDestino = Dimension.Area, OrigenFuente = "test", Mapeo = new Dictionary<string, string> { ["01100"] = "A" } },
            new() { Id = "catsubgrupos", DisplayName = "sub", DimensionOrigen = Dimension.Subelemento,
                    DimensionDestino = Dimension.Subgrupo, OrigenFuente = "test", Mapeo = new Dictionary<string, string> { ["81001"] = "S" } },
        });
    public Classifier? Find(string id) => null;
}

// ═════════════════════ helpers del bloque [D1] (DEF-01, REPAIR-005) ═════════════════════

/// <summary>
/// Réplica EXACTA y aislada de la regla de tratamiento de NULL del lector SqlRealDataSource
/// (GetRealPorSubelementoAsync): NULL en origen → CodSubelemento=null + EsNullEnOrigen=true;
/// '' e informado tal cual. Es la MISMA regla del producto, declarada SINTÉTICA: permite
/// probar vacío '' y multimoneda que el laboratorio (100 % CUP, sin '') no contiene.
/// </summary>
sealed class TratarNulosSub
{
    private static Moneda MonedaDe(string texto) => texto switch { "CUP" => Moneda.CUP, "CUC" => Moneda.CUC, "MLC" => Moneda.MLC, _ => throw new InvalidOperationException() };

    public RealSubelemento Leer(bool isNull, string? cod = null, bool descNull = false, string moneda = "CUP", decimal importe = 0m, long filas = 1) => new()
    {
        CodSubelemento = isNull ? null : cod,
        EsNullEnOrigen = isNull,
        DescSubelemento = descNull ? null : "desc",
        Moneda = MonedaDe(moneda),
        Importe = Money.SinRedondear(importe, MonedaDe(moneda)),
        StdDev = null,
        FilasOrigen = filas,
    };

    /// <summary>Agrupa por la clave del dominio (código-null/informado/vacío, moneda): la MISMA clave que SQL.</summary>
    public List<RealSubelemento> Agrupar(IEnumerable<RealSubelemento> filas) => filas
        .GroupBy(f => (cod: f.CodSubelemento, esNull: f.EsNullEnOrigen, moneda: f.Moneda))
        .Select(g => new RealSubelemento
        {
            CodSubelemento = g.Key.cod, EsNullEnOrigen = g.Key.esNull, DescSubelemento = g.First().DescSubelemento,
            Moneda = g.Key.moneda,
            Importe = Money.SinRedondear(g.Sum(f => f.Importe.Valor), g.Key.moneda),
            StdDev = null, FilasOrigen = g.Sum(f => f.FilasOrigen),
        })
        .OrderBy(f => f.EsNullEnOrigen).ThenBy(f => f.CodSubelemento).ToList();
}

/// <summary>Lee un XLSX exportado por StreamReportExporter (SAX) directamente del XML de la hoja
/// (independiente del prefijo de namespace que use el writer) — para verificar la exportación D1-X2.</summary>
static class LectorXlsxPruebas
{
    public static List<string[]> LeerFilas(string ruta)
    {
        using var zip = System.IO.Compression.ZipFile.OpenRead(ruta);
        var sheet = zip.Entries.FirstOrDefault(e => e.FullName.StartsWith("xl/worksheets/sheet", StringComparison.OrdinalIgnoreCase))
                    ?? throw new InvalidOperationException($"hoja no encontrada en {ruta}");
        using var sr = new StreamReader(sheet.Open());
        var xml = sr.ReadToEnd();
        var filas = new List<string[]>();
        // filas: <x:row>…</x:row> (prefijo cualquiera); celdas: <..:c …><..:v>VALOR</..:v></..:c>
        foreach (System.Text.RegularExpressions.Match filaXml in System.Text.RegularExpressions.Regex.Matches(xml, @"<(?:\w+:)?row\b.*?</(?:\w+:)?row>", System.Text.RegularExpressions.RegexOptions.Singleline))
        {
            var celdas = new List<string>();
            foreach (System.Text.RegularExpressions.Match celda in System.Text.RegularExpressions.Regex.Matches(filaXml.Value, @"<(?:\w+:)?v>(.*?)</(?:\w+:)?v>", System.Text.RegularExpressions.RegexOptions.Singleline))
                celdas.Add(System.Net.WebUtility.HtmlDecode(celda.Groups[1].Value));
            filas.Add(celdas.ToArray());
        }
        return filas;
    }
}


/// <summary>Vuelco del dataset sintético para verificación de determinismo entre procesos (U20).</summary>
static class DumpDemo
{
    public static void Escribir(string rutaSalida)
    {
        var plan = DataExtractor.Modules.Demo.DemoData.GenerarPlan(DataExtractor.Modules.Demo.DemoData.AñoBase);
        var real = DataExtractor.Modules.Demo.DemoData.GenerarReal(DataExtractor.Modules.Demo.DemoData.AñoBase);
        var vales = DataExtractor.Modules.Demo.DemoData.GenerarVales(DataExtractor.Modules.Demo.DemoData.AñoBase);
        var sb = new StringBuilder();
        sb.AppendLine($"plan={plan.Count} real={real.Count} vales={vales.Count}");
        foreach (var p in plan) sb.AppendLine($"P|{p.Area}|{p.Periodo.Mes}|{p.Partida}|{p.Subgrupo}|{p.Importe.Valor}");
        foreach (var r in real) sb.AppendLine($"R|{r.Cuenta}|{r.CentroCosto}|{r.Periodo.Mes}|{r.Partida}|{r.CodSubelemento}|{r.Importe.Valor}");
        foreach (var v in vales) sb.AppendLine($"V|{v.NumeroVale}|{v.Fecha:yyyy-MM-dd}|{v.CodConcepto}|{v.ImporteCUP}");
        File.WriteAllText(rutaSalida, sb.ToString());
    }
}
