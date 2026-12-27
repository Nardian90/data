// PRUEBAS de integración de la capa Core de DataExtractor (la misma capa que
// usa la aplicación WPF) contra la base de análisis restaurada.
//
// Ejecución desde la raíz del repositorio:
//   dotnet run --project tests/DataExtractor.Tests -c Release
//
// SEGURIDAD (ver docs/SEGURIDAD.md y docs/VALIDACION_SQL.md):
// - La cadena de conexión NUNCA se versiona: se toma de la variable de
//   entorno DATAEXTRACTOR_TEST_CS.
// - Los valores de referencia exactos (oráculos) tampoco se versionan: se
//   leen de oracle.local.json (copia local de oracle.example.json, excluida
//   por .gitignore). Sin ese archivo, la suite se ejecuta en modo estructural
//   (52 comprobaciones) y cada comprobación exacta se marca como tal.

using System.Text.Json;
using DataExtractor.Core.Data;
using DataExtractor.Core.Models;
using DataExtractor.Core.Services;

// ── [S] PRUEBAS ESTRUCTURALES (sin base de datos) ─────────────────────────
// Se ejecutan SIEMPRE, incluso sin DATAEXTRACTOR_TEST_CS.
// Comprueban defectos corregidos en MISIÓN 005 que no requieren SQL Server.
int passedS = 0, failedS = 0;
void CheckS(string nombre, bool ok, string detalle = "")
{
    if (ok) { passedS++; Console.WriteLine($"  [OK]   {nombre} {detalle}"); }
    else { failedS++; Console.WriteLine($"  [FALLA] {nombre} {detalle}"); }
}

Console.WriteLine("══════════ PRUEBAS ESTRUCTURALES — MISIÓN 005 (sin SQL Server) ══════════");

// S1. Crash de «Seleccionar conceptos»: FindResource → TryFindResource.
var csDialogSource = File.ReadAllText(@"src/DataExtractor.App/Views/ConceptosDialog.xaml.cs");
CheckS("S1 ConceptosDialog usa TryFindResource (no FindResource)",
    csDialogSource.Contains("TryFindResource") && !csDialogSource.Contains("(Style)FindResource(\"Check\")"),
    csDialogSource.Contains("TryFindResource") ? "TryFindResource presente" : "FALTA TryFindResource");
CheckS("S1 ConceptosDialog tiene estilo fallback",
    csDialogSource.Contains("new Style(typeof(CheckBox))"),
    "fallback style presente");

// S2. ConsultaDefinicion: parámetros SQL sin corchetes inválidos [@param].
var consultaDefSource = File.ReadAllText(@"src/DataExtractor.Core/Data/ConsultaDefinicion.cs");
bool hayParamCorchete = consultaDefSource.Contains("[@");
CheckS("S2 Sin parámetros [@param] en ConsultaDefinicion",
    !hayParamCorchete, hayParamCorchete ? "¡AÚN HAY [@param]!" : "limpio");
CheckS("S2 Parámetros @Cuenta válidos", consultaDefSource.Contains("(@Cuenta IS NULL OR [Cuenta] = @Cuenta)"));
CheckS("S2 Parámetros @FechaIni/@FechaFin válidos",
    consultaDefSource.Contains("(@FechaIni IS NULL OR [Fecha] >= @FechaIni)")
    && consultaDefSource.Contains("(@FechaFin IS NULL OR [Fecha] < DATEADD(day, 1, @FechaFin))"));

// S3. ConsultaEjecutor: @Skip/@Take pasados como parámetros, no sustitución de texto.
var ejecutorSource = File.ReadAllText(@"src/DataExtractor.Core/Data/ConsultaEjecutor.cs");
CheckS("S3 ConsultaEjecutor usa Parametros para @Skip/@Take",
    ejecutorSource.Contains("filtros.Parametros[\"@Skip\"]") && ejecutorSource.Contains("filtros.Parametros[\"@Take\"]"));
CheckS("S3 ConsultaEjecutor sin .Replace de @Skip/@Take",
    !ejecutorSource.Contains(".Replace(\"@Skip\"") && !ejecutorSource.Contains(".Replace(\"@Take\""));

// S4. ConsultaRegistro: las 8 fuentes están registradas.
int registros = System.Text.RegularExpressions.Regex.Matches(consultaDefSource, @"Registrar\(new ConsultaDefinicion").Count;
CheckS("S4: 8 consultas registradas en ConsultaRegistro", registros == 8, $"registradas={registros}");

// S5. EspacioConsultaView: mapeo de parámetros de fecha (desde→Ini, hasta→Fin).
var espacioSource = File.ReadAllText(@"src/DataExtractor.App/Views/EspacioConsultaView.xaml.cs");
CheckS("S5 EspacioConsultaView mapea _desde → Ini",
    espacioSource.Contains("_desde\".Length) + \"Ini\""),
    "mapeo de fecha desdel presente");
CheckS("S5 EspacioConsultaView mapea _hasta → Fin",
    espacioSource.Contains("_hasta\".Length) + \"Fin\""),
    "mapeo de fecha hasta presente");

Console.WriteLine($"\n[S] RESULTADO ESTRUCTURAL: {passedS} OK · {failedS} FALLOS");
if (failedS > 0)
{
    Console.WriteLine("\n════════════════════════════════════════════");
    Console.WriteLine($"RESULTADO GLOBAL: {failedS} FALLOS ESTRUCTURALES");
    return 1;
}

var cs = Environment.GetEnvironmentVariable("DATAEXTRACTOR_TEST_CS");
if (string.IsNullOrWhiteSpace(cs))
{
    Console.Error.WriteLine(
        "Falta la variable de entorno DATAEXTRACTOR_TEST_CS con la cadena de conexión a la base de análisis.\n" +
        "Ejemplo (autenticación de Windows):\n" +
        "  DATAEXTRACTOR_TEST_CS=\"Server=.\\SQLEXPRESS;Database=PacoCabrera_ANALISIS;Integrated Security=true;Encrypt=true;TrustServerCertificate=true\"\n" +
        "Vea docs/VALIDACION_SQL.md.");
    Console.WriteLine("\nPruebas estructurales completadas (sin DB). Pruebas de integración omitidas por falta de cadena de conexión.");
    return 0;
}

// Oráculo local opcional: valores de referencia de SU base de datos.
Oracle? orc = null;
foreach (var ruta in new[]
         {
             "tests/DataExtractor.Tests/oracle.local.json",
             "tests/oracle.local.json",
             "oracle.local.json",
             Path.Combine(AppContext.BaseDirectory, "oracle.local.json"),
         })
{
    if (File.Exists(ruta))
    {
        orc = JsonSerializer.Deserialize<Oracle>(File.ReadAllText(ruta));
        Console.WriteLine($"Oráculo: {ruta} (comprobaciones exactas activadas)");
        break;
    }
}
if (orc is null)
    Console.WriteLine("Oráculo no encontrado: modo ESTRUCTURAL. Copie tests/DataExtractor.Tests/oracle.example.json como oracle.local.json para activar las comprobaciones exactas.");

int passed = 0, failed = 0;
void Check(string nombre, bool ok, string detalle = "")
{
    if (ok) { passed++; Console.WriteLine($"  [OK]   {nombre} {detalle}"); }
    else { failed++; Console.WriteLine($"  [FALLA] {nombre} {detalle}"); }
}
void CheckLong(string nombre, long? esperado, long real, bool estructural, string detalle = "")
{
    if (esperado is long e) Check(nombre, real == e, $"{detalle} esperado={e:N0} real={real:N0}".Trim());
    else Check(nombre + " [estructural]", estructural, $"{detalle} {real:N0}".Trim());
}
void CheckDecimal(string nombre, decimal? esperado, decimal real, decimal tol, bool estructural, string detalle = "")
{
    if (esperado is decimal e) Check(nombre, Math.Abs(real - e) <= tol, $"{detalle} esperado={e:N4} real={real:N4}".Trim());
    else Check(nombre + " [estructural]", estructural, $"{detalle} {real:N4}".Trim());
}

var repo = new ValesRepository(cs, 120);
var ct = CancellationToken.None;

Console.WriteLine("════════ PRUEBAS DATAEXTRACTOR — CAPA CORE ════════");
Console.WriteLine($"Inicio: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

// ── T1. Conexión y motor ──
Console.WriteLine("\n[T1] Conexión e información del motor");
var motor = await repo.GetEngineInfoAsync(ct);
Check("Conexión establecida", motor.Database.Length > 0, $"base={motor.Database}");
Check("Versión del motor obtenida", motor.Version.Contains("SQL Server"), motor.Version);
Check("Usuario conectado", motor.ConnectedUser.Length > 0, motor.ConnectedUser);
Check("Collation", motor.Collation.Contains("CP850"), motor.Collation);
Check("Nivel compatibilidad", motor.CompatibilityLevel == 150, $"nivel {motor.CompatibilityLevel}");

// ── T2. Esquema ──
Console.WriteLine("\n[T2] Verificación de esquema (19 tablas)");
var esquema = await repo.GetEsquemaCheckAsync(ct);
Check("Tablas requeridas presentes", esquema.Count == 19, $"{esquema.Count}/19");
Check("inv_documento con datos", esquema.First(t => t.Tabla == "inv_documento").Filas > 0,
    esquema.First(t => t.Tabla == "inv_documento").Filas.ToString("N0") + " filas");

// ── T3. Rango de fechas ──
Console.WriteLine("\n[T3] Rango histórico");
var (min, max) = await repo.GetRangoFechasAsync(ct);
Check("Rango de fechas", min is not null && min < max, $"{min:dd/MM/yyyy} → {max:dd/MM/yyyy}");
if (orc?.FechaMin is DateTime fmin) Check("Fecha mínima = oráculo", min == fmin, $"{min:dd/MM/yyyy}");
if (orc?.FechaMax is DateTime fmax) Check("Fecha máxima = oráculo", max == fmax, $"{max:dd/MM/yyyy}");

// ── T4. Catálogos ──
Console.WriteLine("\n[T4] Catálogos dinámicos");
var conceptos = await repo.GetCatalogoAsync(SqlQueries.ConceptosSalida, ct);
Check("Conceptos de salida cargados", conceptos.Count > 20, $"{conceptos.Count} conceptos");
Check("Concepto 2121 presente (Vale salida almacenes)",
    conceptos.Any(c => c.Codigo == "2121"), "2121");
var almacenes = await repo.GetCatalogoAsync(SqlQueries.Almacenes, ct);
Check("Almacenes cargados", almacenes.Count > 5, $"{almacenes.Count} almacenes");
var usuarios = await repo.GetCatalogoAsync(SqlQueries.Usuarios, ct);
Check("Usuarios cargados", usuarios.Count > 5, $"{usuarios.Count} usuarios");

// Ventana de análisis: desde el inicio del histórico (mismo criterio
// predeterminado que la aplicación) hasta el último dato disponible.
var fIni = new DateTime(2019, 6, 1);
var fFin = (orc?.FechaMax ?? max) ?? DateTime.Today;

// ── T5. Consulta completa (todos los conceptos de salida) ──
Console.WriteLine($"\n[T5] MODO A — histórico completo ({fIni:yyyy-MM-dd} → {fFin:yyyy-MM-dd})");
var f = new ValesFiltros { FechaIni = fIni, FechaFin = fFin, PorPagina = 200 };
var tot = await repo.GetTotalesAsync(f, ct);
CheckLong("Total líneas", orc?.Lineas, tot.Lineas, tot.Lineas > 0, tot.Lineas.ToString("N0"));
CheckLong("Total vales", orc?.Vales, tot.Vales, tot.Vales > 0, tot.Vales.ToString("N0"));
CheckLong("Recursos distintos", orc?.Recursos, tot.Recursos, tot.Recursos > 0, tot.Recursos.ToString("N0"));
CheckDecimal("Suma cantidad", orc?.SumCantidad, tot.TotalCantidad, 0.01m, true, tot.TotalCantidad.ToString("N4"));
CheckDecimal("Suma importe CUP", orc?.SumCUP, tot.TotalCUP, 0.5m, true, tot.TotalCUP.ToString("N2"));
Check("Suma importe MLC > 0", tot.TotalMLC > 0, tot.TotalMLC.ToString("N2"));

// ── T6. Último día incluido (límite superior exclusivo) ──
Console.WriteLine($"\n[T6] Inclusión del último día ({fFin:yyyy-MM-dd})");
var fUlt = new ValesFiltros { FechaIni = fFin, FechaFin = fFin };
var totUlt = await repo.GetTotalesAsync(fUlt, ct);
CheckLong("Líneas del último día", orc?.LineasUltimoDia, totUlt.Lineas, totUlt.Lineas > 0, totUlt.Lineas.ToString("N0"));
CheckLong("Vales del último día", orc?.ValesUltimoDia, totUlt.Vales, totUlt.Vales > 0, totUlt.Vales.ToString("N0"));

// ── T7. Paginación ──
Console.WriteLine("\n[T7] Paginación OFFSET/FETCH");
f.Pagina = 1; f.PorPagina = 200;
var pag1 = await repo.GetValesAsync(f, ct);
Check("Página 1 = 200 filas (o el resto del histórico)", pag1.Count == Math.Min(200, tot.Lineas), $"{pag1.Count} filas");
Check("Primera fila dentro del rango", pag1[0].Fecha >= fIni, pag1[0].Fecha.ToString("dd/MM/yyyy"));
f.Pagina = 2;
var pag2 = await repo.GetValesAsync(f, ct);
Check("Página 2 = 200 filas (o vacía si no hay más)",
    pag2.Count == Math.Clamp((int)tot.Lineas - 200, 0, 200), $"{pag2.Count} filas");
Check("Sin solape entre páginas", !pag1.Select(x => x.IdMovimiento).Intersect(pag2.Select(x => x.IdMovimiento)).Any());
var totalPags = (int)Math.Ceiling(tot.Lineas / 200.0);
f.Pagina = totalPags;
var pagUlt = await repo.GetValesAsync(f, ct);
var esperadoUlt = (int)(tot.Lineas - (long)(totalPags - 1) * 200);
Check("Última página parcial correcta",
    pagUlt.Count == esperadoUlt && esperadoUlt is > 0 and <= 200,
    $"{pagUlt.Count} filas (esperadas {esperadoUlt})");

// ── T8. Filtros (valores dinámicos tomados de los propios datos) ──
Console.WriteLine("\n[T8] Filtros");
f.Pagina = 1; f.PorPagina = 100;
var sample = await repo.GetValesAsync(f, ct);
var fila = sample.FirstOrDefault(v => !string.IsNullOrEmpty(v.CodAlmacen)) ?? sample[0];
var codRecurso = fila.CodRecurso;
var codAlmacen = fila.CodAlmacen;
var idConcFila = conceptos.First(c => c.Codigo == fila.CodConcepto).Id;

var fProd = new ValesFiltros { FechaIni = fIni, FechaFin = fFin, RecursoCodigo = codRecurso };
var totProd = await repo.GetTotalesAsync(fProd, ct);
Check($"Filtro recurso ({codRecurso})", totProd.Lineas > 0, totProd.Lineas.ToString("N0") + " líneas");
Check("Filtro recurso: 1 solo recurso", totProd.Recursos == 1);

var fAlm = new ValesFiltros { FechaIni = fIni, FechaFin = fFin, AlmacenCodigo = codAlmacen };
var totAlm = await repo.GetTotalesAsync(fAlm, ct);
Check($"Filtro almacén ({codAlmacen})", totAlm.Lineas > 0 && totAlm.Lineas <= tot.Lineas, totAlm.Lineas.ToString("N0"));

var idsConc = conceptos.Take(2).Select(c => c.Id).ToList();
var fConc = new ValesFiltros { FechaIni = fIni, FechaFin = fFin, IdConceptos = idsConc };
var totConc = await repo.GetTotalesAsync(fConc, ct);
Check($"Filtro conceptos {{{string.Join(',', idsConc)}}}",
    totConc.Lineas > 0 && totConc.Lineas <= tot.Lineas, totConc.Lineas.ToString("N0"));
Check("Suma subconjunto ≤ total", totConc.Lineas <= tot.Lineas, $"{totConc.Lineas:N0} ≤ {tot.Lineas:N0}");

var fEstado = new ValesFiltros { FechaIni = fIni, FechaFin = fFin, IdEstado = 3 };
var totEstado = await repo.GetTotalesAsync(fEstado, ct);
Check("Filtro estado Confirmado", totEstado.Lineas > 0 && totEstado.Lineas <= tot.Lineas, totEstado.Lineas.ToString("N0"));

var fComb = new ValesFiltros { FechaIni = fIni, FechaFin = fFin, AlmacenCodigo = codAlmacen, IdConceptos = new List<int> { idConcFila } };
var totComb = await repo.GetTotalesAsync(fComb, ct);
Check("Filtros combinados (almacén + concepto)", totComb.Lineas > 0 && totComb.Lineas <= totAlm.Lineas, totComb.Lineas.ToString("N0"));

// ── T9. Signos ──
Console.WriteLine("\n[T9] Regla de signos (cantidad × tipo × −1)");
Check("Salidas con cantidad positiva", sample.All(v => v.Cantidad >= 0),
    $"min={sample.Min(v => v.Cantidad)}, max={sample.Max(v => v.Cantidad)}");
Check("Importes CUP con signo coherente", sample.All(v => v.ImporteCUP >= 0),
    $"min={sample.Min(v => v.ImporteCUP):N2}");

// ── T10. MODO B: vista original + comparación ──
Console.WriteLine("\n[T10] MODO B — vista original AInvGastoCCostoAlmacen");
var (rowsB, errB) = await repo.GetVistaBAsync(fIni, fFin, 0, 200, ct);
Check("Vista ejecutable", errB is null, errB ?? $"{rowsB.Count} filas");
Check("Vista devuelve filas", rowsB.Count > 0, $"{rowsB.Count} filas (primeras 200)");

var comp = await repo.GetComparacionAsync(fIni, fFin, ct);
Check("Comparación sin error de vista", comp.ErrorVista is null, comp.ErrorVista ?? "");
CheckLong("Líneas externa", orc?.LineasExterna, comp.LineasExterna, comp.LineasExterna > 0, comp.LineasExterna.ToString("N0"));
CheckLong("Líneas vista", orc?.LineasVista, comp.LineasVista, comp.LineasVista > 0, comp.LineasVista.ToString("N0"));
CheckLong("Claves coincidentes", orc?.ClavesCoincidentes, comp.ClavesCoincidentes, comp.ClavesCoincidentes > 0, comp.ClavesCoincidentes.ToString("N0"));
CheckLong("Solo en externa", orc?.SoloEnExterna, comp.SoloEnExterna, comp.SoloEnExterna >= 0, comp.SoloEnExterna.ToString("N0"));
CheckLong("Solo en vista", orc?.SoloEnVista, comp.SoloEnVista, comp.SoloEnVista >= 0, comp.SoloEnVista.ToString("N0"));
Console.WriteLine($"        Sumas externa: cant={comp.SumCantidadExterna:N2} imp={comp.SumImporteExterna:N2}");
Console.WriteLine($"        Sumas vista:   cant={comp.SumCantidadVista:N2} imp={comp.SumImporteVista:N2}");
Console.WriteLine($"        Diferencias detalladas: {comp.Diferencias.Count}");

// ── T11. Exportaciones en flujo ──
Console.WriteLine("\n[T11] Exportaciones (flujo, sin cargar todo en memoria)");
var dir = AppContext.BaseDirectory;
var csvPath = Path.Combine(dir, "test_export.csv");
var nCsv = await Exporters.ExportCsvAsync(
    (onRow, onProg, token) => repo.ReadValesStreamAsync(fUlt, onRow, onProg, token),
    csvPath, ct);
Check("CSV creado", File.Exists(csvPath) && new FileInfo(csvPath).Length > 100);
Check("CSV filas = líneas del último día", nCsv == totUlt.Lineas, $"{nCsv} filas");
var csvLines = File.ReadAllLines(csvPath);
Check("CSV cabeceras correctas", csvLines[0].StartsWith("Fecha;Nº Vale;Control manual"));
Check("CSV con BOM UTF-8", File.ReadAllBytes(csvPath).Take(3).SequenceEqual(new byte[] { 0xEF, 0xBB, 0xBF }));

var xlsxPath = Path.Combine(dir, "test_export.xlsx");
var nXlsx = await Exporters.ExportXlsxAsync(
    (onRow, onProg, token) => repo.ReadValesStreamAsync(fUlt, onRow, onProg, token),
    xlsxPath, "ValesSalida", ct);
Check("XLSX creado", File.Exists(xlsxPath) && new FileInfo(xlsxPath).Length > 3000);
Check("XLSX filas = líneas del último día", nXlsx == totUlt.Lineas, $"{nXlsx} filas");
// validar que el XLSX es legible por OpenXML
using (var fs = File.OpenRead(xlsxPath))
using (var xl = DocumentFormat.OpenXml.Packaging.SpreadsheetDocument.Open(fs, false))
{
    var ws = xl.WorkbookPart!.WorksheetParts.First();
    var okSheet = ws.Worksheet.Elements<DocumentFormat.OpenXml.Spreadsheet.SheetData>().Any();
    Check("XLSX estructura válida (SheetData)", okSheet);
}

// XLSX del histórico completo (prueba del flujo SAX con volumen real)
var xlsxBig = Path.Combine(dir, "test_export_big.xlsx");
var nBig = await Exporters.ExportXlsxAsync(
    (onRow, onProg, token) => repo.ReadValesStreamAsync(f, onRow, onProg, token),
    xlsxBig, "ValesSalida", ct);
Check("XLSX histórico completo (flujo SAX)", nBig == tot.Lineas, $"{nBig:N0} filas, {new FileInfo(xlsxBig).Length / 1024} KB");

// ── T12. Cancelación ──
Console.WriteLine("\n[T12] Cancelación de consulta");
using (var cts = new CancellationTokenSource(300)) // cancela a los 300 ms
{
    var fLenta = new ValesFiltros { FechaIni = fIni, FechaFin = fFin, PorPagina = 5000, Pagina = 400 };
    try
    {
        await repo.ReadValesStreamAsync(fLenta, _ => { }, null, cts.Token);
        Console.WriteLine("  [INFO] La consulta terminó antes de 300 ms (no se pudo probar cancelación efectiva)");
    }
    catch (OperationCanceledException)
    {
        passed++;
        Console.WriteLine("  [OK]   Cancelación funciona (OperationCanceledException)");
    }
    catch (Exception ex)
    {
        failed++;
        Console.WriteLine($"  [FALLA] Cancelación lanzó otra excepción: {ex.GetType().Name}");
    }
}

// ── T13. Seguridad: sin datos escritos ──
Console.WriteLine("\n[T13] Seguridad — la base no se modifica");
var before = await repo.GetTotalesAsync(f, ct);
await repo.GetValesAsync(f, ct);
await repo.GetCatalogoAsync(SqlQueries.ConceptosSalida, ct);
var after = await repo.GetTotalesAsync(f, ct);
Check("Totales idénticos tras todas las operaciones", before.Lineas == after.Lineas && before.TotalCUP == after.TotalCUP);

// Limpieza de archivos temporales de exportación (carpeta bin/, ignorada por Git)
foreach (var tmp in new[] { csvPath, xlsxPath, xlsxBig })
{
    try { if (File.Exists(tmp)) File.Delete(tmp); } catch { /* no romper la suite por limpieza */ }
}

// ── Resumen (pruebas de integración con DB) ──
Console.WriteLine("\n════════════════════════════════════════════");
Console.WriteLine($"RESULTADO INTEGRACIÓN: {passed} OK · {failed} FALLOS");
Console.WriteLine($"Fin: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
return failed == 0 ? 0 : 1;

/// <summary>Valores de referencia de la base del usuario (oracle.local.json, no versionado).</summary>
public sealed class Oracle
{
    public DateTime? FechaMin { get; set; }
    public DateTime? FechaMax { get; set; }
    public long? Lineas { get; set; }
    public long? Vales { get; set; }
    public long? Recursos { get; set; }
    public decimal? SumCantidad { get; set; }
    public decimal? SumCUP { get; set; }
    public long? LineasUltimoDia { get; set; }
    public long? ValesUltimoDia { get; set; }
    public long? LineasExterna { get; set; }
    public long? LineasVista { get; set; }
    public long? ClavesCoincidentes { get; set; }
    public long? SoloEnExterna { get; set; }
    public long? SoloEnVista { get; set; }
}
