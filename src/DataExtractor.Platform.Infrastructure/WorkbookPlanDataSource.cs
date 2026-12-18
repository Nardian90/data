using System.Globalization;
using System.Xml.Linq;
using DataExtractor.Platform.Application;
using DataExtractor.Platform.Domain;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace DataExtractor.Platform.Infrastructure;

/// <summary>
/// Lectura del libro empresarial (02-GE.xlsm) en modo de solo lectura con OpenXML:
/// hoja BDPlan (fuente Plan) y clasificadores (ClasifCC, CATCAreas, ClasfSubelementos).
///
/// Verificado contra el libro real (misiones 002/005):
/// - BDPlan: tabla A1:N2665; cabecera Areas|Plan|Año|Meses|Nombre|Partida|Cod|Real|Subgrupo|…|Key|Fecha;
///   solo año 2026; Real vacío; Key = Areas &amp; Partida &amp; Subgrupo (2.664/2.664).
/// - ClasifCC: A=Cod CC, C=Areas (56 CC → 18 áreas) — clasificador validado CC→Área.
/// - CATCAreas: A=Areas, C=Cod Subelemento, E=Subgrupos — dimensión Subgrupo por subelemento.
///   ACTUALIZADO (REM-002): la hoja FÍSICA actual contiene 86 mapeos e INCLUYE el 81047
///   (→ INTERRUPCIONES COVID / Otros); la dimensión incompleta (83 items, sin 81047)
///   documentada en la misión 005 era la del MODELO Power Pivot congelado, no esta hoja.
///   Regla de negocio invariante: cualquier subelemento SIN mapeo ⇒ estado visible
///   «Subgrupo pendiente», nunca oculto ni descartado.
/// </summary>
public sealed class WorkbookPlanDataSource : IPlanDataSource, IClassifierProvider
{
    private readonly string _workbookPath;
    private readonly object _lock = new();
    private List<Classifier>? _classifiers;
    private List<PlanRow>? _planCache;

    public WorkbookPlanDataSource(string workbookPath) => _workbookPath = workbookPath;

    public string SourceId => "workbook.bdplan";
    public string DisplayName => "02-GE.xlsm — hoja BDPlan";
    public bool IsAvailable => File.Exists(_workbookPath);

    // ══════════════════════ IPlanDataSource ══════════════════════

    public async Task<IReadOnlyList<PlanRow>> GetPlanAsync(int año, CancellationToken ct)
    {
        await Task.Yield();
        lock (_lock)
        {
            _planCache ??= LeerPlan();
            return _planCache.Where(p => p.Periodo.Año == año).ToList();
        }
    }

    public async Task<IReadOnlyList<int>> GetAñosConPlanAsync(CancellationToken ct)
    {
        await Task.Yield();
        lock (_lock)
        {
            _planCache ??= LeerPlan();
            return _planCache.Select(p => p.Periodo.Año).Distinct().OrderBy(a => a).ToList();
        }
    }

    // ══════════════════════ IClassifierProvider ══════════════════════

    public Task<IReadOnlyList<Classifier>> GetClassifiersAsync(CancellationToken ct)
    {
        lock (_lock)
        {
            _classifiers ??= LeerClasificadores();
            return Task.FromResult<IReadOnlyList<Classifier>>(_classifiers);
        }
    }

    public Classifier? Find(string id)
    {
        lock (_lock)
        {
            _classifiers ??= LeerClasificadores();
            return _classifiers.FirstOrDefault(c => c.Id == id);
        }
    }

    // ══════════════════════ Lectura OpenXML (solo lectura, sin macros ni conexiones) ══════════════════════

    private List<PlanRow> LeerPlan()
    {
        using var doc = SpreadsheetDocument.Open(_workbookPath, isEditable: false);
        var wbPart = doc.WorkbookPart!;
        var sst = GetSharedStrings(doc);
        var (wsPart, _) = GetSheet(wbPart, "BDPlan") ?? throw new InvalidOperationException("El libro no contiene la hoja BDPlan.");
        var rows = ReadRows(wsPart, sst);
        if (rows.Count == 0) return new List<PlanRow>();

        // cabecera -> índice de columnas (por nombre, robusto ante reordenaciones)
        var head = rows[0];
        int iArea = ColOf(head, "Areas"), iPlan = ColOf(head, "Plan"), iAño = ColOf(head, "Año"),
            iMes = ColOf(head, "Meses"), iPartida = ColOf(head, "Partida"),
            iSubgrupo = ColOf(head, "Subgrupo"), iKey = ColOf(head, "Key");
        if (iArea < 0 || iPlan < 0 || iAño < 0 || iMes < 0 || iPartida < 0 || iSubgrupo < 0)
            throw new InvalidOperationException("BDPlan: cabecera inesperada (faltan columnas Areas/Plan/Año/Meses/Partida/Subgrupo).");

        var salida = new List<PlanRow>(rows.Count - 1);
        for (int r = 1; r < rows.Count; r++)
        {
            var row = rows[r];
            var area = Get(row, iArea);
            if (string.IsNullOrEmpty(area)) continue;
            if (!TryNum(Get(row, iAño), out var añoVal) || !TryNum(Get(row, iMes), out var mesVal)) continue;
            // REM-002 B4: celda Plan VACÍA ≠ plan 0. Solo las filas con celda informada
            // (aunque sea 0,00) se consideran plan informado. La distinción la conserva el
            // modelo (PlanRow.PlanInformado) y el motor la respeta en los indicadores.
            bool planInformado = TryNum(Get(row, iPlan), out var planVal);
            // REM-002 B3: sin redondeo por fila; la precisión de BDPlan se preserva hasta la
            // granularidad de comparación, donde el motor redondea UNA sola vez.
            salida.Add(new PlanRow
            {
                Area = area,
                Periodo = new Periodo((int)añoVal, (int)mesVal),
                Partida = Get(row, iPartida) ?? "",
                Subgrupo = Get(row, iSubgrupo) ?? "",
                Importe = Money.SinRedondear(planInformado ? planVal : 0m, Moneda.CUP),   // BDPlan no declara moneda: implícita CUP (documentado)
                PlanInformado = planInformado,
                Key = iKey >= 0 ? Get(row, iKey) ?? "" : area + (Get(row, iPartida) ?? "") + (Get(row, iSubgrupo) ?? ""),
            });
        }
        return salida;
    }

    private List<Classifier> LeerClasificadores()
    {
        using var doc = SpreadsheetDocument.Open(_workbookPath, isEditable: false);
        var wbPart = doc.WorkbookPart!;
        var sst = GetSharedStrings(doc);

        // ClasifCC: Cod CC (A) -> Areas (C)
        var clasifCC = new Classifier
        {
            Id = "clasifcc",
            DisplayName = "Centro de costo → Área (ClasifCC del libro)",
            DimensionOrigen = Domain.Dimension.CentroCosto,
            DimensionDestino = Domain.Dimension.Area,
            OrigenFuente = "02-GE.xlsm!ClasifCC",
            ValorSinClasificar = "Sin clasificar",
            Mapeo = ReadMap(wbPart, sst, "ClasifCC", colClave: 0, colValor: 2),
        };

        // CATCAreas: Cod Subelemento (C) -> Subgrupos (E)
        var catSub = new Classifier
        {
            Id = "catsubgrupos",
            DisplayName = "Subelemento → Subgrupo (CATCAreas del libro)",
            DimensionOrigen = Domain.Dimension.Subelemento,
            DimensionDestino = Domain.Dimension.Subgrupo,
            OrigenFuente = "02-GE.xlsm!CATCAreas",
            ValorSinClasificar = "Subgrupo pendiente",
            Mapeo = ReadMap(wbPart, sst, "CATCAreas", colClave: 2, colValor: 4),
        };

        return new List<Classifier> { clasifCC, catSub };
    }

    /// <summary>Lee un mapeo clave→valor de una hoja (columnas 0-based, saltando la cabecera).</summary>
    private static Dictionary<string, string> ReadMap(WorkbookPart wbPart, IReadOnlyList<string> sst, string sheetName, int colClave, int colValor)
    {
        var sheet = GetSheet(wbPart, sheetName);
        if (sheet is null) return new Dictionary<string, string>();
        var rows = ReadRows(sheet.Value.wsPart, sst);
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (int r = 1; r < rows.Count; r++)
        {
            var k = Get(rows[r], colClave);
            var v = Get(rows[r], colValor);
            if (!string.IsNullOrWhiteSpace(k) && !string.IsNullOrWhiteSpace(v))
                map[k] = v;
        }
        return map;
    }

    // ─────────── helpers de acceso OOXML ───────────

    private static List<string> GetSharedStrings(SpreadsheetDocument doc)
    {
        var list = new List<string>();
        var sstPart = doc.WorkbookPart!.GetPartsOfType<SharedStringTablePart>().FirstOrDefault();
        if (sstPart is null) return list;
        foreach (var si in sstPart.SharedStringTable.Elements<SharedStringItem>())
            list.Add(si.InnerText);
        return list;
    }

    private static (WorksheetPart wsPart, Worksheet sheet)? GetSheet(WorkbookPart wbPart, string name)
    {
        var sheet = wbPart.Workbook.Descendants<Sheet>().FirstOrDefault(s =>
            string.Equals(s.Name?.Value, name, StringComparison.OrdinalIgnoreCase));
        if (sheet is null) return null;
        var sheetId = sheet.Id?.InnerText;
        if (sheetId is null || !wbPart.TryGetPartById(sheetId, out var partRaw) || partRaw is not WorksheetPart part)
            return null;
        return (part, part.Worksheet);
    }

    /// <summary>Lee TODAS las filas como listas de celdas (índice → texto), sin cargar estilos.</summary>
    private static List<List<string?>> ReadRows(WorksheetPart wsPart, IReadOnlyList<string> sst)
    {
        var salida = new List<List<string?>>();
        var sheetData = wsPart.Worksheet.GetFirstChild<SheetData>();
        if (sheetData is null) return salida;
        foreach (var row in sheetData.Elements<Row>())
        {
            var cells = new List<string?>();
            foreach (var c in row.Elements<Cell>())
            {
                var idx = CellIndex(c.CellReference);
                while (cells.Count <= idx) cells.Add(null);
                cells[idx] = c.DataType is not null && c.DataType.Value == CellValues.SharedString
                             && int.TryParse(c.CellValue?.Text, out var s)
                    ? (s < sst.Count ? sst[s] : null)
                    : c.CellValue?.Text;
            }
            salida.Add(cells);
        }
        return salida;
    }

    private static int CellIndex(string? reference)
    {
        if (string.IsNullOrEmpty(reference)) return 0;
        int n = 0;
        foreach (var ch in reference)
        {
            if (ch is >= 'A' and <= 'Z') n = n * 26 + (ch - 'A' + 1);
            else break;
        }
        return Math.Max(0, n - 1);
    }

    private static string? Get(List<string?> row, int idx) => idx >= 0 && idx < row.Count ? row[idx] : null;

    private static int ColOf(List<string?> header, string name)
    {
        for (int i = 0; i < header.Count; i++)
            if (string.Equals(header[i]?.Trim(), name, StringComparison.OrdinalIgnoreCase)) return i;
        return -1;
    }

    private static bool TryNum(string? text, out decimal value)
    {
        value = 0m;
        return !string.IsNullOrWhiteSpace(text) &&
               decimal.TryParse(text.Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out value);
    }
}
