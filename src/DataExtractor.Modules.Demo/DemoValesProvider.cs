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
        IEnumerable<ValeSalida> ordenadas = f.Orden switch
        {
            "numero" => f.OrdenDesc ? q.OrderByDescending(v => v.NumeroVale) : q.OrderBy(v => v.NumeroVale),
            "recurso" => f.OrdenDesc ? q.OrderByDescending(v => v.Recurso) : q.OrderBy(v => v.Recurso),
            "importe" => f.OrdenDesc ? q.OrderByDescending(v => v.ImporteCUP) : q.OrderBy(v => v.ImporteCUP),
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
        var s = sql ?? "";
        // REM-001 Fase F: TODOS los catálogos que consumen las vistas devuelven datos
        // sintéticos coherentes (nunca vacíos con datos existentes) con IDs que
        // corresponden a los registros del dataset (DemoData.Id*De).
        List<CatalogoItem> items;
        if (s.Contains("inv_documentoestado"))
            items = DemoData.CatalogoEstados();
        else if (s.Contains("cos_centro"))
            items = DemoData.CatalogoCentros();
        else if (s.Contains("gen_usuario"))
            items = DemoData.CatalogoUsuarios();
        else if (s.Contains("Almacen") || s.Contains("almacen"))
            items = DemoData.CatalogoAlmacenes();
        else if (s.Contains("Concepto") || s.Contains("concepto") || s.Contains("AConceptos"))
            items = DemoData.CatalogoConceptos();
        else
            items = new List<CatalogoItem>();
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
            .Skip(Math.Max(0, skip)).Take(Math.Max(1, take))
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
        if (!string.IsNullOrWhiteSpace(f.AlmacenCodigo)) q = q.Where(v => v.CodAlmacen == f.AlmacenCodigo.Trim());
        if (f.IdEstado is { } est) q = q.Where(v => DemoData.IdEstadoDe(v) == est);
        if (f.IdCentro is { } cen) q = q.Where(v => DemoData.IdCentroDe(v) == cen);
        if (f.IdUsuario is { } usr) q = q.Where(v => DemoData.IdUsuarioDe(v) == usr);
        if (f.IdConceptos.Count > 0)
            q = q.Where(v => f.IdConceptos.Contains(DemoData.Conceptos.First(c => c.cod == v.CodConcepto).id));
        return q;
    }
}
