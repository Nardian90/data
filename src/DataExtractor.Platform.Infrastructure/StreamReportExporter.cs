using System.Globalization;
using System.Text;
using DataExtractor.Platform.Application;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace DataExtractor.Platform.Infrastructure;

/// <summary>
/// Exportador de resultados en FLUJO (patrón Exporters de Core): CSV por bloques y
/// XLSX con OpenXML SAX. No carga la consulta completa en memoria.
///
/// REM-002 Fase D:
/// - Celdas TIPADAS (CeldaExport): el exportador NUNCA parsea texto para adivinar
///   números (sin dependencia cultural). Los decimales viajan como decimal hasta la
///   celda y se escriben como número REAL de Excel con formato «0,00» (estilos).
/// - Textos (códigos con ceros iniciales, áreas, descripciones) se escriben como
///   texto (t="str"/inline) y JAMÁS se convierten a número.
/// - CSV: separador «;», decimales con punto invariante, escape estándar de comillas
///   y separadores internos, y NEUTRALIZACIÓN de fórmulas en campos textuales
///   (prefijo apostrofo: una celda que empieza por =, +, -, @ queda como texto inocuo).
/// </summary>
public sealed class StreamReportExporter : IReportExporter
{
    /// <summary>
    /// REM-003 Fase E: la escritura XLSX (CPU+IO intensiva) se ejecuta FUERA del hilo
    /// llamante (Task.Run) y sobre un archivo TEMPORAL que solo sustituye al destino si
    /// la exportación termina completa: una exportación cancelada o fallida JAMÁS deja
    /// un archivo incompleto como si fuera exitoso. CSV ya escribe en flujo asíncrono.
    /// </summary>
    public async Task<long> ExportAsync<T>(string ruta, IReadOnlyList<string> cabeceras,
                                            IEnumerable<T> filas, Func<T, CeldaExport[]> filaACeldas, CancellationToken ct)
    {
        var ext = Path.GetExtension(ruta).ToLowerInvariant();
        switch (ext)
        {
            case ".csv":
                return await ExportCsvAsync(ruta, cabeceras, filas, filaACeldas, ct);
            case ".xlsx":
            {
                var tmp = ruta + ".partial";
                try
                {
                    // fuera del hilo llamante (en WPF: no bloquea la UI)
                    var n = await Task.Run(() => ExportXlsx(tmp, cabeceras, filas, filaACeldas, ct), ct);
                    File.Move(tmp, ruta, overwrite: true);   // solo al completarse: atómico
                    return n;
                }
                catch
                {
                    TryBorrar(tmp);   // sin archivo incompleto
                    throw;
                }
                finally
                {
                    TryBorrar(tmp);
                }
            }
            default:
                throw new NotSupportedException($"Formato de exportación no soportado: {ext} (use .csv o .xlsx)");
        }
    }

    private static void TryBorrar(string ruta)
    {
        try { if (File.Exists(ruta)) File.Delete(ruta); } catch { /* mejor esfuerzo */ }
    }

    // ═════════════════════════ CSV ═════════════════════════
    private static async Task<long> ExportCsvAsync<T>(string ruta, IReadOnlyList<string> cabeceras,
        IEnumerable<T> filas, Func<T, CeldaExport[]> filaACeldas, CancellationToken ct)
    {
        var tmp = ruta + ".partial";
        long n = 0;
        try
        {
            await using (var sw = new StreamWriter(tmp, append: false, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true)))
            {
                await sw.WriteLineAsync(string.Join(";", cabeceras.Select(EscaparCsv)).AsMemory(), ct);
                foreach (var fila in filas)
                {
                    ct.ThrowIfCancellationRequested();
                    await sw.WriteLineAsync(string.Join(";", filaACeldas(fila).Select(CeldaATextoCsv)).AsMemory(), ct);
                    n++;
                }
            }
            File.Move(tmp, ruta, overwrite: true);
            return n;
        }
        catch
        {
            TryBorrar(tmp);
            throw;
        }
    }

    /// <summary>Decimal invariante (punto) o texto escapado con fórmulas neutralizadas.</summary>
    private static string CeldaATextoCsv(CeldaExport c)
    {
        if (c.Numero is { } n)
            return n.ToString("0.00", CultureInfo.InvariantCulture);     // importe contable: 2 dec, punto
        var texto = c.Texto ?? "";
        return EscaparCsv(NeutralizarFormula(texto));
    }

    /// <summary>Neutraliza fórmulas de Excel en campos de texto (=, +, -, @ iniciales).</summary>
    private static string NeutralizarFormula(string s)
    {
        if (!string.IsNullOrEmpty(s) && s[0] is '=' or '+' or '-' or '@')
            return "'" + s;   // el lector verá el apostrofo como marcador de texto, no como parte del valor
        return s;
    }

    private static string EscaparCsv(string? s)
    {
        s ??= "";
        return s.Contains(';') || s.Contains('"') || s.Contains('\n') || s.Contains('\r')
            ? "\"" + s.Replace("\"", "\"\"") + "\""
            : s;
    }

    // ═════════════════════════ XLSX (SAX) ═════════════════════════
    private static long ExportXlsx<T>(string ruta, IReadOnlyList<string> cabeceras,
        IEnumerable<T> filas, Func<T, CeldaExport[]> filaACeldas, CancellationToken ct)
    {
        long n = 0;
        using var doc = SpreadsheetDocument.Create(ruta, SpreadsheetDocumentType.Workbook);
        var wbPart = doc.AddWorkbookPart();
        wbPart.Workbook = new Workbook();

        // Estilos: [0] por defecto (texto) · [1] numérico contable 0,00 (REM-002 D)
        var stylesPart = wbPart.AddNewPart<WorkbookStylesPart>();
        var stylesheet = new Stylesheet(
            new NumberingFormats(new NumberingFormat { NumberFormatId = 164, FormatCode = "0.00" }),
            new Fonts(new Font()),
            new Fills(new Fill(new PatternFill { PatternType = PatternValues.None })),
            new Borders(new Border()),
            new CellFormats(
                new CellFormat { FormatId = 0, NumberFormatId = 0, FontId = 0, FillId = 0, BorderId = 0 },   // 0: general/texto
                new CellFormat { FormatId = 1, NumberFormatId = 164, FontId = 0, FillId = 0, BorderId = 0, ApplyNumberFormat = true }) // 1: 0,00
        );
        stylesPart.Stylesheet = stylesheet;

        var wsPart = wbPart.AddNewPart<WorksheetPart>();
        var w = OpenXmlWriter.Create(wsPart);
        w.WriteStartElement(new Worksheet());
        w.WriteStartElement(new SheetData());

        // cabecera (texto)
        w.WriteStartElement(new Row());
        foreach (var h in cabeceras)
            EscribirTexto(w, h);
        w.WriteEndElement();

        foreach (var fila in filas)
        {
            ct.ThrowIfCancellationRequested();
            w.WriteStartElement(new Row());
            foreach (var c in filaACeldas(fila))
            {
                if (c.Numero is { } num)
                    EscribirNumero(w, num);       // decimal NATIVO, estilo 0,00 — sin cultura
                else
                    EscribirTexto(w, c.Texto ?? "");
            }
            w.WriteEndElement();
            n++;
        }

        w.WriteEndElement(); // SheetData
        w.WriteEndElement(); // Worksheet
        w.Dispose();

        var sheets = new Sheets();
        sheets.Append(new Sheet { Id = wbPart.GetIdOfPart(wsPart), SheetId = 1, Name = "Datos" });
        wbPart.Workbook.AppendChild(sheets);
        wbPart.Workbook.Save();
        return n;
    }

    /// <summary>Celda numérica: valor decimal nativo (invariante) + estilo contable 0,00.</summary>
    private static void EscribirNumero(OpenXmlWriter w, decimal valor)
    {
        w.WriteStartElement(new Cell(), new[] { new OpenXmlAttribute("s", string.Empty, "1") });   // estilo 1 = 0,00
        w.WriteElement(new CellValue { Text = valor.ToString("0.####", CultureInfo.InvariantCulture) });
        w.WriteEndElement();
    }

    /// <summary>Celda de texto (t="str"): preserva ceros iniciales y descripciones; fórmulas neutralizadas.</summary>
    private static void EscribirTexto(OpenXmlWriter w, string valor)
    {
        valor = NeutralizarFormula(valor);
        w.WriteStartElement(new Cell(), new[] { new OpenXmlAttribute("t", string.Empty, "str") });
        w.WriteElement(new CellValue { Text = valor });
        w.WriteEndElement();
    }
}
