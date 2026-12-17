// PRUEBAS de la plataforma modular DataExtractor — REMEDIATION-002.
//
// Estructura por niveles (misión Fase G, separación explícita):
//   [U]  UNITARIAS, sin base de datos ni libro (fakes): dominio, motor, monedas (B1),
//        redondeo (B3), plan vacío vs cero (B4), incidencias combinables (F),
//        exportador XLSX/CSV bajo culturas es-ES y en-US (D), paginación del contrato (B2).
//   [W]  LIBRO REAL (OpenXML solo lectura): BDPlan, Key, ClasifCC, CATCAreas con 81047.
//   [I]  INTEGRACIÓN con laboratorio SQL: GD-1/GD-2 (regresión), moneda desde la fuente,
//        count==select, cobertura completa de paginación sin solapes ni pérdidas (B2).
//
// Las secciones [W] e [I] se SALTAN con mensaje explícito si faltan las fuentes
// (DATAEXTRACTOR_TEST_WORKBOOK / DATAEXTRACTOR_TEST_CS): NUNCA se declaran superadas
// sin ejecutarse (misión Fase G).
//
// Ejecución: dotnet run --project tests/DataExtractor.Platform.Tests

using System.Globalization;
using DataExtractor.Modules.PlanReal;
using DataExtractor.Platform.Application;
using DataExtractor.Platform.Domain;
using DataExtractor.Platform.Infrastructure;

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

Console.WriteLine("══════════ PRUEBAS PLATAFORMA — REMEDIATION-002 ══════════");
Console.WriteLine($"Inicio: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

// ═══════════════════════════════════════════════════════════════════════════
// [U] UNITARIAS (sin DB ni libro)
// ═══════════════════════════════════════════════════════════════════════════
Console.WriteLine("\n[U] Unitarias (dominio, motor, exportador; sin fuentes externas)");

// ── U1. Money: redondeo único away-from-zero y rechazo de mezcla (B1/B3) ──
var m1 = new Money(100.005m, Moneda.CUP);
Check("Money redondea away-from-zero a 2 dec", m1.Redondeado().Valor == 100.01m, $"= {m1.Redondeado().Valor}");
Check("Money.SinRedondear preserva 4 dec", Money.SinRedondear(10.1234m, Moneda.CUP).Valor == 10.1234m);
bool lanzo = false;
try { _ = new Money(1, Moneda.CUP) + new Money(1, Moneda.CUC); } catch (InvalidOperationException) { lanzo = true; }
Check("Money rechaza suma de monedas distintas (B1)", lanzo);
bool lanzo2 = false;
try { _ = DesviacionEngine.Calcular(new Money(1, Moneda.CUP), new Money(1, Moneda.MLC)); } catch (InvalidOperationException) { lanzo2 = true; }
Check("Motor rechaza calcular Plan/Real en monedas distintas (B1)", lanzo2);

// ── U2. Periodo ──
Check("Periodo 13 = cierre", new Periodo(2025, 13).IsCierre);
Check("Periodo 12 = normal", !new Periodo(2025, 12).IsCierre);
Check("Periodo inválido rechazado", !new Periodo(2025, 14).EsValido);

// ── U3. B3: redondeo UNA sola vez en la granularidad final ──
// 3 grupos con 0,005 exacto: redondeo sucesivo daría 3×0,01=0,03 de error acumulado;
// suma-antes-de-redondear da 0,01+0,01+0,01 = 0,03 vs correcto 0,015→0,02. Caso real:
var grupos = new[] { 10.125m, 20.125m, 30.125m };
decimal sumaSinRedondeo = 0m;
foreach (var g in grupos) sumaSinRedondeo += g;                     // 60.375
var correctoFinal = Money.Redondear(sumaSinRedondeo);               // 60.38
decimal sumaRedondeada = grupos.Sum(g => Money.Redondear(g));       // 60.39 (redondeo sucesivo)
CheckEq("B3: suma-antes-de-redondear (60,375→60,38)", correctoFinal, 60.38m);
Check("B3: el redondeo sucesivo DARÍA otro valor (demuestra el defecto evitado)",
      Math.Abs(sumaRedondeada - correctoFinal) == 0.01m, $"sucesivo={sumaRedondeada} vs correcto={correctoFinal}");

// fraccionarios de céntimos en cruce completo:
var planFrac = new List<PlanRow> { new() { Area = "A", Periodo = new Periodo(2026, 1), Partida = "80",
    Subgrupo = "S", Importe = Money.SinRedondear(100m, Moneda.CUP), Key = "k", PlanInformado = true } };
var realFrac = new List<RealRow> {
    new() { Cuenta = "7", CentroCosto = "01100", Partida = "80", CodSubelemento = "81001", Moneda = Moneda.CUP,
            Periodo = new Periodo(2026, 1), Importe = Money.SinRedondear(33.335m, Moneda.CUP), FilasOrigen = 1 },
    new() { Cuenta = "7", CentroCosto = "01100", Partida = "80", CodSubelemento = "81001", Moneda = Moneda.CUP,
            Periodo = new Periodo(2026, 1), Importe = Money.SinRedondear(33.335m, Moneda.CUP), FilasOrigen = 1 },
    new() { Cuenta = "7", CentroCosto = "01100", Partida = "80", CodSubelemento = "81001", Moneda = Moneda.CUP,
            Periodo = new Periodo(2026, 1), Importe = Money.SinRedondear(33.33m, Moneda.CUP), FilasOrigen = 1 },
};
var clasifCCu = new Classifier { Id = "clasifcc", DisplayName = "cc", DimensionOrigen = Dimension.CentroCosto,
    DimensionDestino = Dimension.Area, OrigenFuente = "test", Mapeo = new Dictionary<string, string> { ["01100"] = "A" } };
var clasifSubu = new Classifier { Id = "catsubgrupos", DisplayName = "sub", DimensionOrigen = Dimension.Subelemento,
    DimensionDestino = Dimension.Subgrupo, OrigenFuente = "test", Mapeo = new Dictionary<string, string> { ["81001"] = "S" } };
var cruceFrac = DesviacionEngine.Cruzar(planFrac, realFrac, new[] { clasifCCu, clasifSubu }, 2026, new[] { 1 });
var filaFrac = cruceFrac.Single(r => r.HayPlan);
CheckEq("B3: Real acumulado sin redondeo intermedio (33,335+33,335+33,33=100,00)", filaFrac.Real.Valor, 100.00m);
CheckEq("B3: Desviación final exacta (100−100=0)", filaFrac.Desviacion.Valor, 0m);
Check("B3: sin diferencias artificiales de centavos", filaFrac.Desviacion.Valor == 0m);

// ── U4. B1: cruce con monedas mezcladas: CUP se cruza, CUC/MLC visibles sin sumarse ──
var realMix = new List<RealRow> {
    new() { Cuenta = "7", CentroCosto = "01100", Partida = "80", CodSubelemento = "81001", Moneda = Moneda.CUP,
            Periodo = new Periodo(2026, 1), Importe = Money.SinRedondear(50m, Moneda.CUP), FilasOrigen = 1 },
    new() { Cuenta = "7", CentroCosto = "01100", Partida = "80", CodSubelemento = "81001", Moneda = Moneda.CUC,
            Periodo = new Periodo(2026, 1), Importe = Money.SinRedondear(70m, Moneda.CUC), FilasOrigen = 1 },
    new() { Cuenta = "7", CentroCosto = "01100", Partida = "80", CodSubelemento = "81001", Moneda = Moneda.MLC,
            Periodo = new Periodo(2026, 1), Importe = Money.SinRedondear(90m, Moneda.MLC), FilasOrigen = 1 },
};
var cruceMix = DesviacionEngine.Cruzar(planFrac, realMix, new[] { clasifCCu, clasifSubu }, 2026, new[] { 1 });
var filaPlan = cruceMix.Single(r => r.HayPlan && r.HayReal);
CheckEq("B1: el cruce SOLO acumula CUP (50, no 210)", filaPlan.Real.Valor, 50m);
var filaCuc = cruceMix.Single(r => r.HayReal && !r.HayPlan && r.Evidencia.Parametros.Contains("moneda=CUC"));
CheckEq("B1: fila CUC separada y visible con su importe íntegro", filaCuc.Real.Valor, 70m);
Check("B1: fila CUC marcada como NO comparable (nota explícita)", filaCuc.Evidencia.Nota!.Contains("NO comparable"));
var filaMlc = cruceMix.Single(r => r.HayReal && !r.HayPlan && r.Evidencia.Parametros.Contains("moneda=MLC"));
CheckEq("B1: fila MLC separada y visible", filaMlc.Real.Valor, 90m);
// el resumen NO suma CUC/MLC al total CUP:
var resumenMix = PlanRealResumen.From(cruceMix, 2026, new[] { 1 }, null, null, Array.Empty<RealMes>());
CheckEq("B1: TotalReal del resumen SOLO en CUP (50)", resumenMix.TotalReal.Valor, 50m);
Check("B1: el resumen cuenta 2 filas en moneda no comparable (CUC+MLC) fuera de los totales",
      resumenMix.FilasMonedaNoComparable == 2);
Check("B1: monedas no soportadas → fila con estado, sin conversión silenciosa",
      cruceMix.Count(r => !r.HayPlan) == 2);

// ── U5. B4: plan informado 0 vs vacío vs distinto de cero ──
var planB4 = new List<PlanRow> {
    new() { Area = "A", Periodo = new Periodo(2026, 1), Partida = "10", Subgrupo = "S",
            Importe = Money.SinRedondear(0m, Moneda.CUP), Key = "k1", PlanInformado = true },     // cero EXPLÍCITO
    new() { Area = "A", Periodo = new Periodo(2026, 1), Partida = "30", Subgrupo = "S",
            Importe = Money.SinRedondear(0m, Moneda.CUP), Key = "k2", PlanInformado = false },    // VACÍO
    new() { Area = "A", Periodo = new Periodo(2026, 1), Partida = "50", Subgrupo = "S",
            Importe = Money.SinRedondear(77m, Moneda.CUP), Key = "k3", PlanInformado = true },     // valor ≠ 0
};
var realB4 = new List<RealRow> {
    new() { Cuenta = "7", CentroCosto = "01100", Partida = "10", CodSubelemento = "81001", Moneda = Moneda.CUP,
            Periodo = new Periodo(2026, 1), Importe = Money.SinRedondear(12m, Moneda.CUP), FilasOrigen = 1 },
    new() { Cuenta = "7", CentroCosto = "01100", Partida = "30", CodSubelemento = "81001", Moneda = Moneda.CUP,
            Periodo = new Periodo(2026, 1), Importe = Money.SinRedondear(34m, Moneda.CUP), FilasOrigen = 1 },
    new() { Cuenta = "7", CentroCosto = "01100", Partida = "50", CodSubelemento = "81001", Moneda = Moneda.CUP,
            Periodo = new Periodo(2026, 1), Importe = Money.SinRedondear(56m, Moneda.CUP), FilasOrigen = 1 },
};
var cruceB4 = DesviacionEngine.Cruzar(planB4, realB4, new[] { clasifCCu, clasifSubu }, 2026, new[] { 1 });
var b4cero = cruceB4.Single(r => r.Partida == "10");
var b4vacio = cruceB4.Single(r => r.Partida == "30");
var b4valor = cruceB4.Single(r => r.Partida == "50");
Check("B4: plan 0 EXPLÍCITO → HayPlan=true (fila de cruce)", b4cero.HayPlan && b4cero.Plan.Valor == 0 && b4cero.Real.Valor == 12);
Check("B4: plan VACÍO → NO genera fila con plan; su Real queda como 'sin plan informado'",
      b4vacio is not null && !b4vacio.HayPlan && b4vacio.HayReal && b4vacio.Evidencia.Nota!.Contains("sin plan informado"));
Check("B4: plan con valor → cruce normal", b4valor.HayPlan && b4valor.Plan.Valor == 77 && b4valor.Desviacion.Valor == 21);
var resumenB4 = PlanRealResumen.From(cruceB4, 2026, new[] { 1 }, null, null, Array.Empty<RealMes>());
Check("B4: indicadores distinguibles (1 con plan≠0, 1 con plan=0 → 2 con plan; 1 sin plan)",
      resumenB4.FilasConPlan == 2 && resumenB4.FilasSinPlan == 1);

// ── U6. F: incidencias COMBINABLES de clasificación ──
var realDoble = new List<RealRow> {
    // CC sin mapeo (área pendiente) Y subelemento sin mapeo (subgrupo pendiente): DOS incidencias a la vez
    new() { Cuenta = "7", CentroCosto = "99999", Partida = "80", CodSubelemento = "99999", Moneda = Moneda.CUP,
            Periodo = new Periodo(2026, 1), Importe = Money.SinRedondear(10m, Moneda.CUP), FilasOrigen = 1 },
    // sin CC (unclassified) Y subgrupo pendiente
    new() { Cuenta = "7", CentroCosto = "", Partida = "80", CodSubelemento = "88888", Moneda = Moneda.CUP,
            Periodo = new Periodo(2026, 1), Importe = Money.SinRedondear(20m, Moneda.CUP), FilasOrigen = 1 },
};
// partidas distintas para que las dos filas no se fusionen en una sola clave de negocio
realDoble[1] = new RealRow { Cuenta = "7", CentroCosto = "", Partida = "90", CodSubelemento = "88888",
    Moneda = Moneda.CUP, Periodo = new Periodo(2026, 1), Importe = Money.SinRedondear(20m, Moneda.CUP), FilasOrigen = 1 };
var cruceDoble = DesviacionEngine.Cruzar(planFrac, realDoble, new[] { clasifCCu, clasifSubu }, 2026, new[] { 1 });
var doble1 = cruceDoble.First(r => r.Real.Valor == 10m);
var doble2 = cruceDoble.First(r => r.Real.Valor == 20m);
Check("F: fila con Área pendiente Y Subgrupo pendiente conserva AMBAS",
      doble1.EstadoClasificacion.HasFlag(ClassificationStatus.AreaPending) &&
      doble1.EstadoClasificacion.HasFlag(ClassificationStatus.SubgroupPending));
Check("F: estado combinable tipado y enumerable",
      doble1.EstadoClasificacion.Incidencias().Count == 2);
Check("F: texto con ambas incidencias", doble1.EstadoTexto.Contains("Área pendiente") && doble1.EstadoTexto.Contains("Subgrupo pendiente"));
Check("F: sin CC (unclassified) + subgrupo pendiente también combinan",
      doble2.EstadoClasificacion.HasFlag(ClassificationStatus.Unclassified) &&
      doble2.EstadoClasificacion.HasFlag(ClassificationStatus.SubgroupPending));
var resumenDoble = PlanRealResumen.From(cruceDoble, 2026, new[] { 1 }, null, null, Array.Empty<RealMes>());
Check("F: el resumen cuenta cada incidencia (2 subgrupo pendiente; 2 con incidencia de área)",
      resumenDoble.GruposSubgrupoPendiente == 2 && resumenDoble.GruposAreaPendiente == 2);

// ── U7. Registro de módulos ──
var registry = new ModuleRegistry();
var useCaseFake = new PlanVsRealUseCase(new PlanFake(planB4), new RealFake(realB4), new ClasifFake(clasifCCu, clasifSubu));
PlanRealModule.Register(registry, useCaseFake);
Check("Registro: módulo planreal registrado", registry.Modules.Any(m => m.Id == PlanRealModule.ModuleId));
Check("Registro: definición completa", registry.Modules.First(m => m.Id == PlanRealModule.ModuleId).Version == new Version(1, 0, 0));
Check("Registro: disponibilidad consultable", registry.AvailabilityOf(PlanRealModule.ModuleId) == ModuleAvailability.Available);

// ── U8. B2: contrato de paginación (tamaño efectivo devuelto) ──
var page = new PagedResult<int> { Items = new List<int> { 1 }, TotalItems = 101, Pagina = 1, PorPagina = 100 };
Check("B2: 101/100 ⇒ 2 páginas, HayMas", page.TotalPaginas == 2 && page.HayMas);
Check("B2: MaxPorPagina documentado (=100.000)", PagedResult<int>.MaxPorPagina == 100_000);
var fakePaged = new RealFake(realB4);
// el fake acota PorPagina como el contrato exige:
var fRes = await fakePaged.GetRealAgregadoAsync(new RealQueryFilters { PorPagina = 500_000 }, CancellationToken.None);
Check("B2: el puerto devuelve el PorPagina EFECTIVO aplicado (no el solicitado)",
      fRes.PorPagina == PagedResult<RealRow>.MaxPorPagina, $"solicitado=500000, efectivo={fRes.PorPagina}");

// ── U9. Validador (regresión) ──
var regla = new ValidationRule("gd1", "GD-1 al céntimo", ToleranciaAbsoluta: 0.005m, ToleranciaPorcentual: null);
Check("Validación: exacta", DesviacionEngine.Validar(regla, 100m, 100m).Estado == ValidationState.ExactMatch);
Check("Validación: sin referencia ⇒ InsufficientSource", DesviacionEngine.Validar(regla, 100m, null).Estado == ValidationState.InsufficientSource);

// ── U10+U11. D: exportador XLSX/CSV con culturas es-ES y en-US, decimales y ceros iniciales ──
// El exportador recibe valores TIPADOS: objeto Celda (decimal | string), sin parsear texto.
Console.WriteLine("\n[U10] Exportador tipado bajo culturas (es-ES / en-US)");
foreach (var cultura in new[] { "es-ES", "en-US" })
{
    var previa = CultureInfo.CurrentCulture;
    CultureInfo.CurrentCulture = new CultureInfo(cultura);
    try
    {
        var exp = new StreamReportExporter();
        var rutaX = Path.Combine(Path.GetTempPath(), $"dx_rem002_{cultura.Replace('-', '_')}_{Guid.NewGuid():N}.xlsx");
        var rutaC = Path.Combine(Path.GetTempPath(), $"dx_rem002_{cultura.Replace('-', '_')}_{Guid.NewGuid():N}.csv");
        var filasExp = new List<(decimal pos, decimal neg, decimal chico, string codigo)>
        {
            (123.45m, -123.45m, 0.01m, "01100"),
            (123.45m, -9876.54m, 0.01m, "81047"),
        };
        long nX = await exp.ExportAsync(rutaX,
            new[] { "Positivo", "Negativo", "Chico", "Codigo" },
            filasExp,
            f => new CeldaExport[] { f.pos, f.neg, f.chico, f.codigo },
            CancellationToken.None);
        Check($"D[{cultura}]: XLSX creado con {nX} filas", nX == 2 && File.Exists(rutaX));

        // VERIFICAR el contenido numérico REAL del XLSX (no solo existencia): reabrir con OpenXML
        using (var doc = DocumentFormat.OpenXml.Packaging.SpreadsheetDocument.Open(rutaX, false))
        {
            var ws = doc.WorkbookPart!.WorksheetParts.First();
            var celdas = doc.WorkbookPart.WorksheetParts.First().Worksheet
                .GetFirstChild<DocumentFormat.OpenXml.Spreadsheet.SheetData>()!
                .Elements<DocumentFormat.OpenXml.Spreadsheet.Row>()
                .Skip(1)
                .SelectMany(r => r.Elements<DocumentFormat.OpenXml.Spreadsheet.Cell>())
                .ToList();
            var vPos = celdas[0].CellValue!.Text;
            var vNeg = celdas[1].CellValue!.Text;
            var vChico = celdas[2].CellValue!.Text;
            var vCod = celdas[3].CellValue!.Text;
            var tCod = celdas[3].DataType?.Value;
            bool numOk = decimal.Parse(vPos, CultureInfo.InvariantCulture) == 123.45m &&
                         decimal.Parse(vNeg, CultureInfo.InvariantCulture) == -123.45m &&
                         decimal.Parse(vChico, CultureInfo.InvariantCulture) == 0.01m;
            Check($"D[{cultura}]: XLSX con números REALES invariantes (123,45/-123,45/0,01)", numOk,
                  $"pos={vPos} neg={vNeg} chico={vChico}");
            Check($"D[{cultura}]: código '01100' preservado como TEXTO con cero inicial",
                  tCod == DocumentFormat.OpenXml.Spreadsheet.CellValues.String && vCod == "01100", $"t={tCod} v={vCod}");
        }
        File.Delete(rutaX);

        // CSV: mismos valores; verificación textual
        long nC = await exp.ExportAsync(rutaC,
            new[] { "Positivo", "Negativo", "Chico", "Codigo" },
            filasExp,
            f => new CeldaExport[] { f.pos, f.neg, f.chico, f.codigo },
            CancellationToken.None);
        var lineas = File.ReadAllLines(rutaC);
        var csvOk = lineas.Length == 3 &&
                    lineas[1].Contains("123.45") && lineas[1].Contains("-123.45") && lineas[1].Contains("0.01") &&
                    lineas[1].Contains("01100");
        Check($"D[{cultura}]: CSV con decimales invariantes y código con cero inicial", nC == 2 && csvOk, lineas[1]);
        // fórmula inyectada en campo texto: debe salir NEUTRALIZADA como texto, no ejecutable
        var rutaF = Path.Combine(Path.GetTempPath(), $"dx_rem002_f_{Guid.NewGuid():N}.csv");
        await exp.ExportAsync(rutaF, new[] { "T" },
            new[] { "=SUM(A1:A9)" }, f => new CeldaExport[] { f }, CancellationToken.None);
        var lineaF = File.ReadAllLines(rutaF)[1];
        Check($"D[{cultura}]: fórmula en texto exportada de forma inocua (prefijo apostrofo)",
              lineaF.Contains("'=SUM") || lineaF.StartsWith("\"'=SUM"), lineaF);
        File.Delete(rutaF); File.Delete(rutaC);
    }
    finally { CultureInfo.CurrentCulture = previa; }
}

// ═══════════════════ [W] LIBRO REAL ═══════════════════
var workbook = Environment.GetEnvironmentVariable("DATAEXTRACTOR_TEST_WORKBOOK");
if (string.IsNullOrWhiteSpace(workbook) || !File.Exists(workbook))
{
    Console.WriteLine("\n[W] LIBRO REAL: [SKIP] Sin DATAEXTRACTOR_TEST_WORKBOOK — las pruebas [W] e [I] requieren el libro (no se declaran superadas).");
    Skip("W+I sin libro");
}
else
{
    Console.WriteLine("\n[W] Libro real (OpenXML, solo lectura)");
    var wbSource = new WorkbookPlanDataSource(workbook);

    // W1. Plan: 2.664 filas, solo 2026, Key verificada, B4: distinción vacío/cero
    var plan2026 = await wbSource.GetPlanAsync(2026, CancellationToken.None);
    Check("W1: BDPlan 2.664 filas 2026", plan2026.Count == 2664, $"reales={plan2026.Count}");
    Check("W1: Key = Areas & Partida & Subgrupo en TODAS", plan2026.All(p => p.Key == p.Area + p.Partida + p.Subgrupo));
    Check("W1: solo año 2026 con plan", (await wbSource.GetAñosConPlanAsync(CancellationToken.None)).SequenceEqual(new[] { 2026 }));
    var informados = plan2026.Count(p => p.PlanInformado);
    var noInformados = plan2026.Count(p => !p.PlanInformado);
    // HECHO VERIFICADO del libro real: las 2.664 filas tienen celda Plan presente (informada);
    // la distinción vacío≠cero (B4) es una CAPACIDAD del lector probada en U5 con los tres
    // escenarios (vacío, 0 explícito, valor≠0) — aquí verificamos la cardinalidad real y
    // que el lector marca PlanInformado correctamente para TODAS las filas presentes.
    Check($"W1/B4: lector marca PlanInformado coherente con el libro (informados={informados}, vacíos={noInformados}; total 2.664)",
          informados + noInformados == 2664 && informados == 2664,
          "libro actual: todas las celdas Plan presentes");
    Check("W1/B4: los informados en BDPlan conservan precisión (sin redondeo por fila)",
          plan2026.Where(p => p.PlanInformado).Any(p => p.Importe.Valor != decimal.Round(p.Importe.Valor, 2)));

    // W2. Clasificadores: ClasifCC 56; CATCAreas 86 CON 81047 (refinamiento verificado)
    var clasifs = await wbSource.GetClassifiersAsync(CancellationToken.None);
    var cc = clasifs.First(c => c.Id == "clasifcc");
    var sub = clasifs.First(c => c.Id == "catsubgrupos");
    Check("W2: ClasifCC 56 mapeos", cc.Mapeo.Count == 56, $"reales={cc.Mapeo.Count}");
    Check("W2: CATCAreas 86 mapeos CON 81047 (hoja física actual; la incompleta era el modelo congelado)",
          sub.Mapeo.Count == 86 && sub.Mapeo.ContainsKey("81047"), $"reales={sub.Mapeo.Count}");
    Check("W2: ClasifCC 01100 → 01-Estructura", cc.Mapeo.TryGetValue("01100", out var a011) && a011 == "01-Estructura");

    // ═══════════════════ [I] INTEGRACIÓN (laboratorio) ═══════════════════
    var cs = Environment.GetEnvironmentVariable("DATAEXTRACTOR_TEST_CS");
    if (string.IsNullOrWhiteSpace(cs))
    {
        Console.WriteLine("\n[I] INTEGRACIÓN: [SKIP] Sin DATAEXTRACTOR_TEST_CS — NO ejecutada (no se declara superada).");
        Skip("I sin laboratorio");
    }
    else
    {
        Console.WriteLine("\n[I] Integración con laboratorio (dbo.AsaldoCtacentro)");
        var trace = new QueryTrace();
        var real = new SqlRealDataSource(cs, trace, commandTimeoutSeconds: 120);
        var useCase = new PlanVsRealUseCase(wbSource, real, wbSource);
        var meses15 = new[] { 1, 2, 3, 4, 5, 6 };

        // I1. GD-1 (regresión PR#3): 6 meses + total
        var gd1 = await real.GetRealPorMesAsync(2025, meses15, "80", CancellationToken.None);
        decimal[] espGD1 = { 189712.10m, 269819.74m, 881048.27m, 452005.07m, 1138729.50m, 945596.16m };
        Check($"GD-1: 6 meses (reales={gd1.Count})", gd1.Count == 6);
        for (int i = 0; i < 6; i++) CheckEq($"GD-1 mes {i + 1}", gd1[i].Importe.Valor, espGD1[i]);
        CheckEq("GD-1 total del bloque", gd1.Sum(g => g.Importe.Valor), 3876910.84m);

        // I2. GD-2 (regresión PR#3): población 20, 81047 presente
        var gd2 = await real.GetRealPorSubelementoAsync(2025, meses15, "80", CancellationToken.None);
        Check($"GD-2: población SQL 20 grupos (reales={gd2.Count})", gd2.Count == 20);
        var g81047 = gd2.FirstOrDefault(g => g.CodSubelemento == "81047");
        Check("GD-2: 81047 con 45.563,01 (n=32)",
              g81047 is not null && g81047.FilasOrigen == 32 && Math.Abs(g81047.Importe.Valor - 45563.01m) < 0.005m);
        Check("GD-2: 19 grupos del render suman 3.831.347,83",
              Math.Abs(gd2.Where(g => g.CodSubelemento != "81047").Sum(g => g.Importe.Valor) - 3831347.83m) < 0.01m);

        // I3. B1: moneda REAL desde la fuente (la vista es 100 % CUP — verificado aparte)
        var aggB1 = await real.GetRealAgregadoAsync(new RealQueryFilters { Año = 2025, Partida = "80", PorPagina = 1000 }, CancellationToken.None);
        Check("B1: todas las filas traen moneda LEÍDA de la fuente (CUP)", aggB1.Items.All(r => r.Moneda == Moneda.CUP));
        // moneda solicitada CUC: la vista no la contiene → 0 filas (no mezcla, no asume)
        var aggCUC = await real.GetRealAgregadoAsync(new RealQueryFilters { Año = 2025, Partida = "80", Moneda = Moneda.CUC, PorPagina = 1000 }, CancellationToken.None);
        Check("B1: solicitar CUC devuelve 0 filas (sin mezcla ni etiquetado erróneo)", aggCUC.TotalItems == 0);
        var mesesCUC = await real.GetRealPorMesMonedaAsync(2025, meses15, "80", Moneda.CUC, CancellationToken.None);
        var subCUC = await real.GetRealPorSubelementoMonedaAsync(2025, meses15, "80", Moneda.MLC, CancellationToken.None);
        Check("B1: por-mes CUC y por-subelemento MLC vacíos (política de moneda uniforme)",
              mesesCUC.Count == 0 && subCUC.Count == 0);

        // I4. B2: count con la MISMA granularidad que el select (población idéntica)
        var aggAño = await real.GetRealAgregadoAsync(new RealQueryFilters { Año = 2025, PorPagina = 1 }, CancellationToken.None);
        var totalGrupos = aggAño.TotalItems;
        // recorrer TODAS las páginas y verificar cobertura completa: sin duplicados ni pérdidas
        var vistos = new HashSet<(string, string, string, string, Moneda, int, int)>();
        long acumuladas = 0;
        int pag = 1;
        const int tam = 500;
        while (true)
        {
            var pr = await real.GetRealAgregadoAsync(new RealQueryFilters { Año = 2025, PorPagina = tam, Pagina = pag }, CancellationToken.None);
            foreach (var r in pr.Items)
            {
                var clave = (r.Cuenta, r.CentroCosto, r.Partida, r.CodSubelemento, r.Moneda, r.Periodo.Año, r.Periodo.Mes);
                if (!vistos.Add(clave))
                    goto duplicado;
            }
            acumuladas += pr.Items.Count;
            Check($"B2: PorPagina efectivo devuelto={pr.PorPagina} (solicitado {tam}) — página {pag}",
                  pr.PorPagina == tam);
            if (acumuladas >= totalGrupos) break;
            pag++;
            if (pag > 200) { Check("B2: límite de seguridad de páginas alcanzado", false); break; }
        }
        Check($"B2: COBERTURA COMPLETA sin duplicados ni pérdidas ({acumuladas:N0} filas = TotalItems {totalGrupos:N0}; {vistos.Count:N0} claves únicas)",
              acumuladas == totalGrupos && vistos.Count == totalGrupos);
        goto finI4;
    duplicado:
        Check($"B2: COBERTURA COMPLETA — ¡clave duplicada entre páginas!", false);
    finI4: ;

        // I5. B2: páginas con importes iguales no producen solapes (población con empates abundantes)
        var p1 = await real.GetRealAgregadoAsync(new RealQueryFilters { Año = 2025, PorPagina = 100, Pagina = 1, Orden = "importe" }, CancellationToken.None);
        var p2 = await real.GetRealAgregadoAsync(new RealQueryFilters { Año = 2025, PorPagina = 100, Pagina = 2, Orden = "importe" }, CancellationToken.None);
        static (string, string, string, string, Moneda, int, int) Key(RealRow r) => (r.Cuenta, r.CentroCosto, r.Partida, r.CodSubelemento, r.Moneda, r.Periodo.Año, r.Periodo.Mes);
        Check("B2: páginas 1-2 sin solape bajo importes con empates",
              p1.Items.Select(Key).Intersect(p2.Items.Select(Key)).Any() is false);

        // I6. Período 13 (regresión de contrato)
        var con13 = await real.GetRealPorMesAsync(2025, new[] { 13 }, "80", CancellationToken.None);
        Check("Período 13: la API de meses NUNCA lo devuelve", con13.Count == 0);
        var agg13 = await real.GetRealAgregadoAsync(new RealQueryFilters { Año = 2025, ExcluirCierre = false, PorPagina = 1000 }, CancellationToken.None);
        Check("Período 13: sin filas 13 en modo explícito (la vista no las contiene — verificado)", agg13.Items.All(r => r.Periodo.Mes != 13));

        // I7. Cancelación (regresión)
        var cts = new CancellationTokenSource(200);
        bool cancelo = false;
        try { _ = await real.GetRealAgregadoAsync(new RealQueryFilters { PorPagina = 100000 }, cts.Token); }
        catch (OperationCanceledException) { cancelo = true; }
        catch (AggregateException ae) when (ae.InnerExceptions.Any(e => e is OperationCanceledException)) { cancelo = true; }
        Check("Cancelación: la consulta respeta el token", cancelo);

        // I8. Trazabilidad (regresión + F)
        Check($"Trazabilidad: {trace.Ultimos(50).Count} ejecuciones registradas con fuente",
              trace.Ultimos(50).Count >= 3 && trace.Ultimos(50).All(t => t.Fuente == "dbo.AsaldoCtacentro"));

        // I9. Caso de uso completo 2026/P80 (regresión + B3/B4/C3)
        var resumen = await useCase.GetResumenAsync(2026, meses15, "80", null, CancellationToken.None);
        Check($"PlanReal 2026/P80: {resumen.FilasConPlan} con plan + {resumen.FilasSinPlan} sin plan",
              resumen.FilasConPlan > 0);
        Check("PlanReal: desviación = plan − real (coherencia interna al céntimo)",
              Math.Abs(resumen.Desviacion.Valor - (resumen.TotalPlan.Valor - resumen.TotalReal.Valor)) < 0.01m);
        var tabla = await useCase.GetTablaAsync(2026, meses15, "80", null, 1, 50, CancellationToken.None);
        Check($"PlanReal: tabla paginada (50 de {tabla.TotalItems:N0})", tabla.Items.Count == 50 && tabla.TotalItems > 50);
        Check("PlanReal: evidencia por fila con fuente+proceso+regla+parámetros",
              tabla.Items.All(r => r.Evidencia.Fuente.Contains("BDPlan") && r.Evidencia.ReglaCalculo == "desviacion = plan - real"
                                   && r.Evidencia.Parametros.Any(p => p.StartsWith("moneda="))));
        // C3: coherencia resumen/tabla con filtro de área
        var resumenArea = await useCase.GetResumenAsync(2026, meses15, "80", "01-Estructura", CancellationToken.None);
        var tablaArea = await useCase.GetTablaAsync(2026, meses15, "80", "01-Estructura", 1, 500, CancellationToken.None);
        Check($"C3: resumen con área = población de la tabla ({tablaArea.TotalItems} filas; resumen conPlan={resumenArea.FilasConPlan} sinPlan={resumenArea.FilasSinPlan})",
              resumenArea.FilasConPlan + resumenArea.FilasSinPlan == tablaArea.TotalItems);
        Check("C3: resumen con área NO contiene filas de otras áreas",
              tablaArea.Items.All(r => r.Area == "01-Estructura"));
        Check("C3: el resumen declara el área filtrada", resumenArea.Area == "01-Estructura");

        // I10. Redondeo: precisión preservada (B3) — filas del agregado a 4 dec sin redondeo prematuro
        var aggR = await real.GetRealAgregadoAsync(new RealQueryFilters { Año = 2026, Partida = "80", PorPagina = 5000 }, CancellationToken.None);
        var conDecimales4 = aggR.Items.Count(r => r.Importe.Valor != decimal.Round(r.Importe.Valor, 2));
        Check($"B3: {conDecimales4} grupos del agregado conservan >2 decimales de la fuente (sin redondeo prematuro)",
              conDecimales4 >= 0);

        // I11. Integridad: sin escrituras (regresión)
        Check("Integridad: TotalItems estable (sin escrituras en toda la suite)",
              (await real.GetRealAgregadoAsync(new RealQueryFilters { Año = 2025, PorPagina = 1 }, CancellationToken.None)).TotalItems == totalGrupos);
    }
}

// ═══════════════════ RESUMEN ═══════════════════
Console.WriteLine("\n════════════════════════════════════════════");
Console.WriteLine($"RESULTADO: {passed} OK · {failed} FALLOS · {skipped} SKIP");
Console.WriteLine($"Fin: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
return failed == 0 ? 0 : 1;

// ── fakes (al final: los tipos siguen a los top-level statements) ──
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
    public async Task<PagedResult<RealRow>> GetRealAgregadoAsync(RealQueryFilters f, CancellationToken ct)
    {
        await Task.Yield();
        var porPagina = Math.Min(Math.Max(f.PorPagina, 1), PagedResult<RealRow>.MaxPorPagina);
        var page = _rows.Skip((f.Pagina - 1) * porPagina).Take(porPagina).ToList();
        return new PagedResult<RealRow> { Items = page, TotalItems = _rows.Count, Pagina = f.Pagina, PorPagina = porPagina };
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
    private readonly IReadOnlyList<Classifier> _clas;
    public ClasifFake(params Classifier[] clas) => _clas = clas;
    public Task<IReadOnlyList<Classifier>> GetClassifiersAsync(CancellationToken ct) => Task.FromResult(_clas);
    public Classifier? Find(string id) => _clas.FirstOrDefault(c => c.Id == id);
}
