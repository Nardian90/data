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
/// </summary>
public sealed class StreamReportExporter : IReportExporter
{
    public async Task<long> ExportAsync<T>(string ruta, IReadOnlyList<string> cabeceras,
                                            IEnumerable<T> filas, Func<T, string[]> filaATexto, CancellationToken ct)
    {
        var ext = Path.GetExtension(ruta).ToLowerInvariant();
        return ext switch
        {
            ".csv" => await ExportCsvAsync(ruta, cabeceras, filas, filaATexto, ct),
            ".xlsx" => await ExportXlsxAsync(ruta, cabeceras, filas, filaATexto, ct),
            _ => throw new NotSupportedException($"Formato de exportación no soportado: {ext} (use .csv o .xlsx)"),
        };
    }

    private static async Task<long> ExportCsvAsync<T>(string ruta, IReadOnlyList<string> cabeceras,
        IEnumerable<T> filas, Func<T, string[]> filaATexto, CancellationToken ct)
    {
        long n = 0;
        await using var sw = new StreamWriter(ruta, append: false, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        await sw.WriteLineAsync(string.Join(";", cabeceras.Select(Escapar)).AsMemory(), ct);
        foreach (var fila in filas)
        {
            ct.ThrowIfCancellationRequested();
            await sw.WriteLineAsync(string.Join(";", filaATexto(fila).Select(Escapar)).AsMemory(), ct);
            n++;
        }
        return n;
    }

    private static async Task<long> ExportXlsxAsync<T>(string ruta, IReadOnlyList<string> cabeceras,
        IEnumerable<T> filas, Func<T, string[]> filaATexto, CancellationToken ct)
    {
        long n = 0;
        using var doc = SpreadsheetDocument.Create(ruta, SpreadsheetDocumentType.Workbook);
        var wbPart = doc.AddWorkbookPart();
        wbPart.Workbook = new Workbook();
        var wsPart = wbPart.AddNewPart<WorksheetPart>();
        var openXmlWriter = OpenXmlWriter.Create(wsPart);
        openXmlWriter.WriteStartElement(new Worksheet());
        openXmlWriter.WriteStartElement(new SheetData());

        // cabecera
        openXmlWriter.WriteStartElement(new Row());
        foreach (var h in cabeceras)
            EscribirCelda(openXmlWriter, h, celdaCabecera: true);
        openXmlWriter.WriteEndElement(); // Row

        foreach (var fila in filas)
        {
            ct.ThrowIfCancellationRequested();
            openXmlWriter.WriteStartElement(new Row());
            foreach (var v in filaATexto(fila))
                EscribirCelda(openXmlWriter, v, celdaCabecera: false);
            openXmlWriter.WriteEndElement();
            n++;
            if (n % 1000 == 0) await Task.Yield();   // ceder el hilo periódicamente en exportaciones largas
        }

        openXmlWriter.WriteEndElement(); // SheetData
        openXmlWriter.WriteEndElement(); // Worksheet
        openXmlWriter.Dispose();

        var sheets = new Sheets();
        var sheet = new Sheet { Id = wbPart.GetIdOfPart(wsPart), SheetId = 1, Name = "Datos" };
        sheets.Append(sheet);
        wbPart.Workbook.AppendChild(sheets);
        wbPart.Workbook.Save();
        return n;
    }

    private static void EscribirCelda(OpenXmlWriter w, string? valor, bool celdaCabecera)
    {
        decimal num = 0m;
        var esNumero = !string.IsNullOrEmpty(valor) &&
                       decimal.TryParse(valor, NumberStyles.Any, CultureInfo.InvariantCulture, out num) &&
                       !valor.Contains('"');
        // celda numérica sin atributo t (número) o texto explícito con t="str"
        w.WriteStartElement(new Cell(), esNumero
            ? Array.Empty<OpenXmlAttribute>()
            : new[] { new OpenXmlAttribute("t", string.Empty, "str") });
        w.WriteElement(new CellValue { Text = esNumero ? num.ToString("0.####", CultureInfo.InvariantCulture) : valor ?? "" });
        w.WriteEndElement();
    }

    private static string Escapar(string? s)
    {
        s ??= "";
        return s.Contains(';') || s.Contains('"') || s.Contains('\n') ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
    }
}
