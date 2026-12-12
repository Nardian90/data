using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using DataExtractor.Core.Models;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace DataExtractor.Core.Services;

/// <summary>
/// Exportadores en flujo (streaming) — no cargan la consulta completa en memoria:
/// XLSX con OpenXML SAX y CSV por bloques. Respetan los filtros de la consulta.
/// </summary>
public static class Exporters
{
    private static readonly string[] Cabeceras =
    {
        "Fecha", "Nº Vale", "Control manual", "Concepto", "Descripción concepto", "Tipo documento",
        "Estado", "Cód. recurso", "Recurso", "UM", "Cantidad", "Precio", "Importe CUP", "Importe MLC",
        "Cód. almacén", "Almacén", "Cód. área", "Área destino", "Responsable", "Confirmado por"
    };

    private static string[] RowToArray(ValeSalida v) => new[]
    {
        v.Fecha.ToString("dd/MM/yyyy"),
        v.NumeroVale.ToString(CultureInfo.InvariantCulture),
        v.ControlManual, v.CodConcepto, v.Concepto, v.TipoDocumento, v.Estado,
        v.CodRecurso, v.Recurso, v.UM,
        v.Cantidad.ToString("0.####", CultureInfo.InvariantCulture),
        v.Precio.ToString("0.######", CultureInfo.InvariantCulture),
        v.ImporteCUP.ToString("0.####", CultureInfo.InvariantCulture),
        v.ImporteMLC.ToString("0.####", CultureInfo.InvariantCulture),
        v.CodAlmacen, v.Almacen, v.CodAreaDestino, v.AreaDestino, v.Responsable, v.ConfirmadoPor,
    };

    // ───────────────────────── CSV (StreamWriter por bloques) ─────────────────────────

    public static async Task<long> ExportCsvAsync(
        Func<Action<ValeSalida>, Action<long>?, CancellationToken, Task> reader,
        string path, CancellationToken ct)
    {
        long n = 0;
        await using var fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true);
        await using var sw = new StreamWriter(fs, new UTF8Encoding(true), 81920); // BOM: Excel friendly
        await sw.WriteLineAsync(string.Join(";", Cabeceras)).ConfigureAwait(false);
        var sb = new StringBuilder(320);
        await reader(v =>
        {
            sb.Clear();
            var cells = RowToArray(v);
            for (int i = 0; i < cells.Length; i++)
            {
                if (i > 0) sb.Append(';');
                var c = cells[i];
                if (c.IndexOfAny(new[] { ';', '"', '\n' }) >= 0)
                    sb.Append('"').Append(c.Replace("\"", "\"\"")).Append('"');
                else sb.Append(c);
            }
            sw.WriteLine(sb.ToString());
            Interlocked.Increment(ref n);
        }, null, ct).ConfigureAwait(false);
        await sw.FlushAsync(ct).ConfigureAwait(false);
        return n;
    }

    // ───────────────────────── XLSX (OpenXML SAX: memoria constante) ─────────────────────────

    public static async Task<long> ExportXlsxAsync(
        Func<Action<ValeSalida>, Action<long>?, CancellationToken, Task> reader,
        string path, string hojaTitulo, CancellationToken ct)
    {
        long count = 0;

        // El writer SAX de OpenXml es síncrono: ejecutamos el consumidor en un hilo propio
        // y la lectura de datos sigue siendo asíncrona por dentro (el lector SQL es async).
        await Task.Run(() =>
        {
            using var doc = SpreadsheetDocument.Create(path, SpreadsheetDocumentType.Workbook);
            var wb = doc.AddWorkbookPart();
            var ws = wb.AddNewPart<WorksheetPart>();

            using (var writer = OpenXmlWriter.Create(ws))
            {
                writer.WriteStartElement(new Worksheet());
                writer.WriteStartElement(new SheetData());

                WriteRow(writer, 1U, Cabeceras, bold: true);
                uint row = 2;

                reader(v =>
                {
                    WriteRow(writer, row++, RowToArray(v), bold: false);
                    Interlocked.Increment(ref count);
                }, null, ct).GetAwaiter().GetResult();

                writer.WriteEndElement(); // SheetData
                writer.WriteEndElement(); // Worksheet
            }

            // workbook.xml con la hoja
            using (var sw = OpenXmlWriter.Create(wb))
            {
                sw.WriteStartElement(new Workbook());
                sw.WriteStartElement(new Sheets());
                sw.WriteElement(new Sheet
                {
                    Id = wb.GetIdOfPart(ws),
                    SheetId = 1U,
                    Name = hojaTitulo,
                });
                sw.WriteEndElement();
                sw.WriteEndElement();
            }
        }, ct).ConfigureAwait(false);

        return count;
    }

    private static void WriteRow(OpenXmlWriter writer, uint rowIndex, string[] values, bool bold)
    {
        writer.WriteStartElement(new Row { RowIndex = rowIndex });
        foreach (var val in values)
        {
            writer.WriteStartElement(new Cell { DataType = CellValues.InlineString });
            // InlineString evita SharedStringsTable (memoria constante)
            writer.WriteStartElement(new InlineString());
            writer.WriteElement(new Text(val));
            writer.WriteEndElement();
            writer.WriteEndElement();
        }
        writer.WriteEndElement();
    }
}
