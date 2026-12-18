using System.Diagnostics;
using System.Threading;
using DataExtractor.Core.Data;
using DataExtractor.Core.Models;

namespace DataExtractor.Modules.Demo;

/// <summary>
/// Proveedor de VALES/Consultas/Diagnóstico sintético (contrato
/// <see cref="IValesProvider"/> extraído del ValesRepository real en PR #5).
/// In-memory, determinista, SIN SQL. El catálogo se reconoce por las cadenas
/// SQL whitelisted que lanzan las vistas (mismo contrato que el repo real);
/// el resto de consultas devuelve el catálogo correspondiente del dataset.
/// </summary>
public sealed class DemoValesProvider : IValesProvider
{
    private readonly List<ValeSalida> _vales;
    private readonly int _año;

    public DemoValesProvider(int año = DemoData.AñoBase)
    {
        _año = año;
        _vales = DemoData.GenerarVales(año);
    }

    public void Dispose() { }

    // ─────────── consultas de la vista de Vales ───────────

    public Task<List<ValeSalida>> GetValesAsync(ValesFiltros f, CancellationToken ct)
    {
        var q = Filtrar(f);
        // REM-001/C2: orden equivalente al OrdenMap real (claves exactas que envía la
        // vista) con los mismos desempates del SQL (fecha+numero / iddocumento).
        IEnumerable<ValeSalida> ordenadas = (f.Orden ?? "fecha").ToLowerInvariant() switch
        {
            "numero" => f.OrdenDesc ? q.OrderByDescending(v => v.NumeroVale).ThenBy(v => v.IdDocumento)
                                    : q.OrderBy(v => v.NumeroVale).ThenBy(v => v.IdDocumento),
            "recurso" => f.OrdenDesc ? q.OrderByDescending(v => v.CodRecurso).ThenBy(v => v.IdDocumento)
                                     : q.OrderBy(v => v.CodRecurso).ThenBy(v => v.IdDocumento),
            "cantidad" => f.OrdenDesc ? q.OrderByDescending(v => v.Cantidad).ThenBy(v => v.IdDocumento)
                                      : q.OrderBy(v => v.Cantidad).ThenBy(v => v.IdDocumento),
            "importecup" or "importe" => f.OrdenDesc ? q.OrderByDescending(v => v.ImporteCUP).ThenBy(v => v.IdDocumento)
                                                     : q.OrderBy(v => v.ImporteCUP).ThenBy(v => v.IdDocumento),
            "almacen" => f.OrdenDesc ? q.OrderByDescending(v => v.CodAlmacen).ThenBy(v => v.IdDocumento)
                                     : q.OrderBy(v => v.CodAlmacen).ThenBy(v => v.IdDocumento),
            "concepto" => f.OrdenDesc ? q.OrderByDescending(v => v.CodConcepto).ThenBy(v => v.IdDocumento)
                                      : q.OrderBy(v => v.CodConcepto).ThenBy(v => v.IdDocumento),
            "area" => f.OrdenDesc ? q.OrderByDescending(v => v.CodAreaDestino).ThenBy(v => v.IdDocumento)
                                  : q.OrderBy(v => v.CodAreaDestino).ThenBy(v => v.IdDocumento),
            _ => f.OrdenDesc ? q.OrderByDescending(v => v.Fecha).ThenBy(v => v.NumeroVale)
                             : q.OrderBy(v => v.Fecha).ThenBy(v => v.NumeroVale),
        };
        var pag = Math.Clamp(f.PorPagina, 1, 5000);
        var pagina = Math.Max(1, f.Pagina);
        return Task.FromResult(ordenadas.Skip((pagina - 1) * pag).Take(pag).ToList());
    }

    public Task<ValesTotales> GetTotalesAsync(ValesFiltros f, CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        var q = Filtrar(f).ToList();
        var t = new ValesTotales
        {
            Lineas = q.Count,
            Vales = q.Select(v => v.IdDocumento).Distinct().Count(),
            Recursos = q.Select(v => v.CodRecurso).Distinct().Count(),
            TotalCantidad = q.Sum(v => v.Cantidad),
            TotalCUP = q.Sum(v => v.ImporteCUP),
            TotalMLC = q.Sum(v => v.ImporteMLC),
        };
        sw.Stop();
        t.Duracion = sw.Elapsed;
        return Task.FromResult(t);
    }

    public Task ReadValesStreamAsync(ValesFiltros f, Action<ValeSalida> onRow, Action<long>? onProgress, CancellationToken ct)
    {
        long n = 0;
        foreach (var v in Filtrar(f))
        {
            ct.ThrowIfCancellationRequested();
            onRow(v);
            n++;
            if (onProgress is not null && n % 100 == 0) onProgress(n);
        }
        onProgress?.Invoke(n);
        return Task.CompletedTask;
    }

    // ─────────── catálogos (por SQL whitelist de las vistas) ───────────

    public Task<List<CatalogoItem>> GetCatalogoAsync(string sql, CancellationToken ct)
    {
        // El repo real recibe las consultas fijas de SqlQueries; el demo resuelve
        // por contenido de la cadena (sin ejecutar SQL). Reconocimiento por claves.
        // REM-001/C10: whitelist EXACTA por referencia (no por Contains) — una SQL
        // no reconocida FALLA VISIBLE en Demo (como el SqlException del repo real),
        // jamás una colección vacía silenciosa.
        var s = sql ?? "";
        List<CatalogoItem> items;
        if (string.Equals(s, SqlQueries.Estados, StringComparison.Ordinal))
            items = DemoData.CatalogoEstados();
        else if (string.Equals(s, SqlQueries.Centros, StringComparison.Ordinal))
            items = DemoData.CatalogoCentros();
        else if (string.Equals(s, SqlQueries.Usuarios, StringComparison.Ordinal))
            items = DemoData.CatalogoUsuarios();
        else if (string.Equals(s, SqlQueries.Almacenes, StringComparison.Ordinal))
            items = DemoData.CatalogoAlmacenes();
        else if (string.Equals(s, SqlQueries.ConceptosSalida, StringComparison.Ordinal))
            items = DemoData.CatalogoConceptos();
        else
            throw new InvalidOperationException("Consulta de catálogo no reconocida en Demo (SQL whitelist): " + s[..Math.Min(60, s.Length)]);
        return Task.FromResult(items);
    }

    public Task<(DateTime? min, DateTime? max)> GetRangoFechasAsync(CancellationToken ct)
    {
        if (_vales.Count == 0) return Task.FromResult<(DateTime?, DateTime?)>((null, null));
        return Task.FromResult<(DateTime?, DateTime?)>((_vales.Min(v => v.Fecha), _vales.Max(v => v.Fecha)));
    }

    // ─────────── diagnóstico ───────────

    public Task<EngineInfo> GetEngineInfoAsync(CancellationToken ct) => Task.FromResult(new EngineInfo
    {
        // Identidad del entorno sintético (spec §3.4): Edition=DEMO la usa el badge.
        Version = "Demo Engine 2026.1 (dataset sintético en memoria)",
        Edition = "DEMO",
        Database = "DemoData (sintético)",
        ConnectedUser = "usuario-demo",
        ServerName = "(sin SQL Server)",
        CompatibilityLevel = 160,
        Collation = "—",
    });

    public Task<List<TablaCheck>> GetEsquemaCheckAsync(CancellationToken ct)
    {
        // El «esquema» del demo: las estructuras sintéticas que el dataset garantiza.
        var list = new List<TablaCheck>
        {
            new() { Tabla = "Demo.Plan (72 celdas/mes × 12)", Existe = true, Filas = 72 * 12 },
            new() { Tabla = "Demo.Real (agregado mensual)", Existe = true, Filas = _vales.Count },
            new() { Tabla = "Demo.Vales (500 líneas)", Existe = true, Filas = 500 },
            new() { Tabla = "Demo.ClasifCC (3 CC → 3 áreas)", Existe = true, Filas = 3 },
            new() { Tabla = "SQL Server (AImportaciones y vistas)", Existe = false, Filas = 0 },
        };
        return Task.FromResult(list);
    }

    // ─────────── MODO B (vista original) ───────────

    public Task<(List<VistaBRow> rows, string? error)> GetVistaBAsync(DateTime fechaIni, DateTime fechaFin, int skip, int take, CancellationToken ct)
    {
        // La «vista original» del demo es el MISMO dataset visto con la forma de
        // AInvGastoCCostoAlmacen (filas por recurso): coherente por construcción.
        var filas = Filtrar(new ValesFiltros { FechaIni = fechaIni, FechaFin = fechaFin })
            .OrderBy(v => v.Fecha).ThenBy(v => v.NumeroVale).ThenBy(v => v.CodRecurso)
            .Skip(Math.Max(0, skip)).Take(Math.Clamp(Math.Max(0, take), 0, 5000))
            .Select(v => new VistaBRow
            {
                Fecha = v.Fecha,
                Numero = v.NumeroVale,
                CodCC = v.CodAreaDestino,
                DescCC = v.AreaDestino,
                Codigo = v.CodRecurso,
                DescProducto = v.Recurso,
                Cantidad = v.Cantidad,
                ImporteCUP = v.ImporteCUP,
                ImporteCUC = v.ImporteMLC,
                Almacen = v.Almacen,
                UM = v.UM,
                Estado = v.Estado,
                NumCtrl = v.ControlManual,
            })
            .ToList();
        return Task.FromResult<(List<VistaBRow>, string?)>((filas, null));
    }

    public Task<ComparacionResultado> GetComparacionAsync(DateTime fechaIni, DateTime fechaFin, CancellationToken ct)
    {
        // Comparación A↔B coherente: ambas «vistas» salen del mismo dataset ⇒
        // coincidencia exacta (la comparación del demo demuestra el mecanismo, no
        // simula discrepancias reales).
        var f = new ValesFiltros { FechaIni = fechaIni, FechaFin = fechaFin };
        var q = Filtrar(f).ToList();
        var res = new ComparacionResultado
        {
            LineasExterna = q.Count,
            LineasVista = q.Count,
            ClavesCoincidentes = q.Select(v => $"{v.Fecha:yyyyMMdd}|{v.NumeroVale}|{v.CodRecurso}").Distinct().Count(),
            SoloEnExterna = 0,
            SoloEnVista = 0,
            SumCantidadExterna = q.Sum(v => v.Cantidad),
            SumCantidadVista = q.Sum(v => v.Cantidad),
            SumImporteExterna = q.Sum(v => v.ImporteCUP),
            SumImporteVista = q.Sum(v => v.ImporteCUP),
            ErrorVista = null,
        };
        return Task.FromResult(res);
    }

    // ─────────── filtro común (misma semántica del repo real) ───────────

    private IEnumerable<ValeSalida> Filtrar(ValesFiltros f)
    {
        IEnumerable<ValeSalida> q = _vales.Where(v => v.Fecha >= f.FechaIni && v.Fecha <= f.FechaFin);
        if (!string.IsNullOrWhiteSpace(f.RecursoCodigo)) q = q.Where(v => v.CodRecurso.Contains(f.RecursoCodigo.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(f.RecursoDescripcion)) q = q.Where(v => v.Recurso.Contains(f.RecursoDescripcion.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(f.AlmacenCodigo))
            // REM-001/C1: case-insensitive como el SQL real (collation CI).
            q = q.Where(v => string.Equals(v.CodAlmacen, f.AlmacenCodigo.Trim(), StringComparison.OrdinalIgnoreCase));
        if (f.IdEstado is { } est) q = q.Where(v => DemoData.IdEstadoDe(v) == est);
        if (f.IdCentro is { } cen) q = q.Where(v => DemoData.IdCentroDe(v) == cen);
        if (f.IdUsuario is { } usr) q = q.Where(v => DemoData.IdUsuarioDe(v) == usr);
        if (f.IdConceptos.Count > 0)
            q = q.Where(v => f.IdConceptos.Contains(DemoData.Conceptos.First(c => c.cod == v.CodConcepto).id));
        return q;
    }
}
