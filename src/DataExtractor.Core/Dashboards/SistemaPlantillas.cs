using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

using DataExtractor.Core.Services;

namespace DataExtractor.Core.Dashboards;

/// <summary>Tipo de visualización de widget (misión §6.E — familias mínimas).</summary>
public enum WidgetTipo
{
    KpiTarjeta,
    GraficoColumnas,
    GraficoLineas,
    Matriz,
    Tabla,
}

/// <summary>Capacidades declaradas por tipo de widget: limitan qué configura el editor (misión §6.D).</summary>
public sealed class CapacidadesWidget
{
    public bool PermiteTitulo { get; init; } = true;
    public bool PermiteSubtitulo { get; init; } = true;
    public bool PermiteLeyenda { get; init; }
    public bool PermiteEtiquetas { get; init; }
    public bool PermiteDecimales { get; init; } = true;
    public bool PermiteUmbralAlerta { get; init; }
    /// <summary>Tipos a los que puede conmutar la visualización sin cambiar la definición.</summary>
    public IReadOnlyList<WidgetTipo> Conversiones { get; init; } = new List<WidgetTipo>();
}

/// <summary>
/// Registro extensible de tipos de widget (misión §6.E): altas declarativas,
/// sin condicionales repartidos por dashboard. Añadir una familia = una entrada aquí
/// + un DataTemplate en la capa WPF.
/// </summary>
public static class CatalogoWidgets
{
    public static readonly Dictionary<WidgetTipo, CapacidadesWidget> Capacidades = new()
    {
        [WidgetTipo.KpiTarjeta] = new CapacidadesWidget
        {
            PermiteDecimales = true,
            PermiteUmbralAlerta = true,
            Conversiones = new List<WidgetTipo> { WidgetTipo.Tabla },
        },
        [WidgetTipo.GraficoColumnas] = new CapacidadesWidget
        {
            PermiteLeyenda = false, PermiteEtiquetas = true, PermiteDecimales = true,
            Conversiones = new List<WidgetTipo> { WidgetTipo.GraficoLineas, WidgetTipo.Tabla },
        },
        [WidgetTipo.GraficoLineas] = new CapacidadesWidget
        {
            PermiteLeyenda = false, PermiteEtiquetas = true, PermiteDecimales = true,
            Conversiones = new List<WidgetTipo> { WidgetTipo.GraficoColumnas, WidgetTipo.Tabla },
        },
        [WidgetTipo.Matriz] = new CapacidadesWidget
        {
            PermiteEtiquetas = true, PermiteDecimales = true,
            Conversiones = new List<WidgetTipo> { WidgetTipo.Tabla },
        },
        [WidgetTipo.Tabla] = new CapacidadesWidget
        {
            PermiteDecimales = true,
            Conversiones = new List<WidgetTipo>(),
        },
    };

    public static string Etiqueta(WidgetTipo t) => t switch
    {
        WidgetTipo.KpiTarjeta => "Tarjeta KPI",
        WidgetTipo.GraficoColumnas => "Gráfico de columnas",
        WidgetTipo.GraficoLineas => "Gráfico de líneas",
        WidgetTipo.Matriz => "Matriz",
        WidgetTipo.Tabla => "Tabla de detalle",
        _ => t.ToString(),
    };

    public static WidgetTipo? DesdeEtiqueta(string? e) => Capacidades.Keys.FirstOrDefault(k => Etiqueta(k) == e);
}

/// <summary>Instancia de un widget dentro de una plantilla (composición, posición y presentación).</summary>
public sealed class InstanciaWidget
{
    /// <summary>Identificador estable (GUID); no cambia al duplicar la plantilla.</summary>
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    /// <summary>Referencia a una definición analítica registrada — nunca SQL.
    /// MISIÓN 014: si se fija ComponenteId, el widget renderiza un COMPONENTE del
    /// catálogo unificado (KPI o Cuadre) y DefinicionId vale «componente».</summary>
    public string DefinicionId { get; set; } = "";
    /// <summary>Componente del catálogo unificado que renderiza este widget (misión 014 §9).</summary>
    public string? ComponenteId { get; set; }
    public WidgetTipo Visualizacion { get; set; } = WidgetTipo.KpiTarjeta;
    public string Titulo { get; set; } = "";
    public string? Subtitulo { get; set; }
    /// <summary>Columna de la cuadrícula (0–11; 12 columnas).</summary>
    public int Columna { get; set; }
    /// <summary>Fila de la cuadrícula (0–n).</summary>
    public int Fila { get; set; }
    /// <summary>Ancho en columnas de la cuadrícula (1–12).</summary>
    public int AnchoColumnas { get; set; } = 3;
    /// <summary>Alto en filas de la cuadrícula (1–n).</summary>
    public int AltoFilas { get; set; } = 1;
    public bool Visible { get; set; } = true;
    /// <summary>Configuración visual permitida por las capacidades del tipo.</summary>
    public ConfigVisualizacion Config { get; set; } = new();
}

/// <summary>
/// Configuración de presentación de un widget (nunca semántica del KPI).
/// MISIÓN 013 P2 (esquema v2): umbrales visuales min/max con modo dentro/fuera
/// (presentación neutra: NO atribuye significado contable), herencia de filtros
/// globales frente a selección específica de centros de costo, y contexto de
/// exportación. Los campos nuevos tienen valores por defecto que preservan la
/// compatibilidad de las plantillas guardadas con esquema v1.
/// </summary>
public sealed class ConfigVisualizacion
{
    public int Decimales { get; set; } = 2;
    public bool Leyenda { get; set; }
    public bool Etiquetas { get; set; } = true;

    /// <summary>Umbral visual mínimo (null = sin límite inferior). Presentación únicamente.</summary>
    public decimal? UmbralMin { get; set; }
    /// <summary>Umbral visual máximo (null = sin límite superior).</summary>
    public decimal? UmbralMax { get; set; }
    /// <summary>Modo del umbral: true = resalta valores DENTRO del rango; false = FUERA. Neutro contablemente.</summary>
    public bool UmbralDentro { get; set; }

    /// <summary>Umbral único heredado del esquema v1 (mantenido por compatibilidad; UmbralMin/Max lo sustituyen).</summary>
    public decimal? UmbralAlerta { get; set; }

    /// <summary>El widget hereda los filtros globales del dashboard (true) o usa los suyos específicos.</summary>
    public bool HeredaFiltrosGlobales { get; set; } = true;
    /// <summary>Centros de costo específicos del widget cuando no hereda los globales.</summary>
    public List<string>? CentrosCostoEspecificos { get; set; }

    /// <summary>Incluir encabezado de contexto (plantilla, widget, ejercicio, filtros, fecha) al exportar.</summary>
    public bool ExportarContexto { get; set; } = true;
}

/// <summary>Plantilla de dashboard (misión §5.A) y su versión de esquema JSON.</summary>
public sealed class PlantillaDashboard
{
    /// <summary>MISIÓN 013: esquema v2 — umbrales min/max, herencia de filtros y contexto de exportación.</summary>
    public const int EsquemaActual = 2;

    public string Id { get; set; } = "";
    public string Nombre { get; set; } = "";
    public string Descripcion { get; set; } = "";
    public string Categoria { get; set; } = "General";
    public string Version { get; set; } = "1.0";
    /// <summary>Plantilla del sistema: protegida contra modificación y borrado.</summary>
    public bool EsSistema { get; set; }
    /// <summary>Id de la plantilla de la que deriva (duplicados), si procede.</summary>
    public string? DerivadaDe { get; set; }
    public string? UltimaModificacion { get; set; }
    /// <summary>Ejercicio predeterminado (regla del usuario: 2026 para la primera plantilla).</summary>
    public int EjercicioPorDefecto { get; set; } = 2026;
    /// <summary>Período inicial (1–12; 12 = cierre/diciembre).</summary>
    public int PeriodoPorDefecto { get; set; } = 12;
    /// <summary>Filtros globales heredables por todos los widgets compatibles.</summary>
    public List<string> FiltrosGlobales { get; set; } = new() { "ejercicio", "periodo", "moneda" };
    public List<InstanciaWidget> Widgets { get; set; } = new();

    public PlantillaDashboard Clonar(string nuevoId, string nuevoNombre, string categoriaUsuario)
    {
        var copia = new PlantillaDashboard
        {
            Id = nuevoId,
            Nombre = nuevoNombre,
            Descripcion = Descripcion,
            Categoria = categoriaUsuario,
            Version = "1.0",
            EsSistema = false,
            DerivadaDe = Id,
            UltimaModificacion = DateTimeOffset.Now.ToString("o"),
            EjercicioPorDefecto = EjercicioPorDefecto,
            PeriodoPorDefecto = PeriodoPorDefecto,
            FiltrosGlobales = new List<string>(FiltrosGlobales),
            Widgets = new List<InstanciaWidget>(Widgets.Select(w => new InstanciaWidget
            {
                Id = Guid.NewGuid().ToString("N"),
                DefinicionId = w.DefinicionId,
                Visualizacion = w.Visualizacion,
                Titulo = w.Titulo,
                Subtitulo = w.Subtitulo,
                Columna = w.Columna,
                Fila = w.Fila,
                AnchoColumnas = w.AnchoColumnas,
                AltoFilas = w.AltoFilas,
                Visible = w.Visible,
                Config = new ConfigVisualizacion
                {
                    Decimales = w.Config.Decimales,
                    Leyenda = w.Config.Leyenda,
                    Etiquetas = w.Config.Etiquetas,
                    UmbralAlerta = w.Config.UmbralAlerta,
                    UmbralMin = w.Config.UmbralMin,
                    UmbralMax = w.Config.UmbralMax,
                    UmbralDentro = w.Config.UmbralDentro,
                    HeredaFiltrosGlobales = w.Config.HeredaFiltrosGlobales,
                    CentrosCostoEspecificos = w.Config.CentrosCostoEspecificos is null ? null : new List<string>(w.Config.CentrosCostoEspecificos),
                    ExportarContexto = w.Config.ExportarContexto,
                },
            })),
        };
        return copia;
    }

    internal static readonly JsonSerializerOptions OpcionesJson = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() },
    };
}

/// <summary>Plantillas del sistema: viven en el código, no en disco (misión §7 — protección).</summary>
public static class PlantillasSistema
{
    public const string IdSeguimientoContable = "seguimiento-contable-versat";

    public static List<PlantillaDashboard> Todas()
    {
        var t = new PlantillaDashboard
        {
            Id = IdSeguimientoContable,
            Nombre = "Seguimiento Contable Versat",
            Descripcion = "Indicadores contables de Versat: ventas (cuenta 900), salarios (subelementos 50*), control de cuentas 700–731 en cero por período, saldo acumulado de la 731 y cuentas nominales 800–900.",
            Categoria = "Contabilidad",
            Version = "1.0",
            EsSistema = true,
            EjercicioPorDefecto = 2026,
            PeriodoPorDefecto = 12,
            Widgets = new List<InstanciaWidget>
            {
                new() { DefinicionId = "ventas-900", Visualizacion = WidgetTipo.KpiTarjeta, Titulo = "Ventas — cuenta 900", Subtitulo = "Acumulado del ejercicio · variación mensual", Columna = 0, Fila = 0, AnchoColumnas = 3, AltoFilas = 1 },
                new() { DefinicionId = "salarios-50", Visualizacion = WidgetTipo.KpiTarjeta, Titulo = "Gastos de salarios — 50*", Subtitulo = "Acumulado del ejercicio · variación mensual", Columna = 3, Fila = 0, AnchoColumnas = 3, AltoFilas = 1 },
                new() { DefinicionId = "control-700-731", Visualizacion = WidgetTipo.KpiTarjeta, Titulo = "Incidencias de control", Subtitulo = "Cuentas 700–731 con saldo ≠ 0 por período", Columna = 6, Fila = 0, AnchoColumnas = 3, AltoFilas = 1 },
                new() { DefinicionId = "saldo-731", Visualizacion = WidgetTipo.KpiTarjeta, Titulo = "Saldo acumulado 731", Subtitulo = "Acumulado desde el inicio · fecha de corte", Columna = 9, Fila = 0, AnchoColumnas = 3, AltoFilas = 1 },
                new() { DefinicionId = "ventas-900", Visualizacion = WidgetTipo.GraficoColumnas, Titulo = "Ventas por mes — cuenta 900", Subtitulo = "Ejercicio seleccionado", Columna = 0, Fila = 1, AnchoColumnas = 6, AltoFilas = 2 },
                new() { DefinicionId = "salarios-50", Visualizacion = WidgetTipo.GraficoColumnas, Titulo = "Gastos de salarios por mes — 50*", Subtitulo = "Ejercicio seleccionado", Columna = 6, Fila = 1, AnchoColumnas = 6, AltoFilas = 2 },
                new() { DefinicionId = "control-700-731", Visualizacion = WidgetTipo.Matriz, Titulo = "Control de cuentas 700–731", Subtitulo = "Cero real · incidencia ≠ 0 · sin datos", Columna = 0, Fila = 3, AnchoColumnas = 8, AltoFilas = 3 },
                new() { DefinicionId = "nominales-800-900", Visualizacion = WidgetTipo.Tabla, Titulo = "Cuentas nominales 800–900", Subtitulo = "Acumulado del ejercicio (se reinicia anualmente)", Columna = 8, Fila = 3, AnchoColumnas = 4, AltoFilas = 3 },
            },
        };
        return new List<PlantillaDashboard> { t };
    }
}

/// <summary>Abstracción de persistencia (misión §7): hoy JSON en el perfil, mañana una base de datos.</summary>
public interface IDashboardTemplateStore
{
    /// <summary>Plantillas visibles en la galería: sistema + personalizadas ordenadas por categoría/nombre.</summary>
    List<PlantillaDashboard> Listar();
    PlantillaDashboard? Cargar(string id);
    /// <summary>Guarda una plantilla personalizada (validación de esquema y referencias). Lanza si es del sistema o inválida.</summary>
    void Guardar(PlantillaDashboard plantilla);
    /// <summary>Elimina una plantilla personalizada; devuelve false si es del sistema.</summary>
    bool Eliminar(string id);
    /// <summary>Exporta a JSON portátil (con esquema versionado) para importación controlada.</summary>
    string Exportar(PlantillaDashboard plantilla);
    /// <summary>Importa un JSON: valida esquema, ids y referencias; asigna id nuevo si existe. Devuelve null + error si no pasa la validación.</summary>
    (PlantillaDashboard? plantilla, string? error) Importar(string json);
}

/// <summary>
/// Persistencia JSON versionada en %LocalAppData%/DataExtractor/Dashboards (misión §7).
/// - Los JSON de usuario solo referencian identificadores registrados (definiciones/widgets): sin SQL, sin credenciales.
/// - Archivo dañado → se renombra a *.invalido y la galería sigue (recuperación).
/// - Migración de esquema: versiones antiguas se actualizan en carga.
/// </summary>
public sealed class JsonDashboardTemplateStore : IDashboardTemplateStore
{
    private readonly string _directorio;
    private readonly List<PlantillaDashboard> _sistema;

    public JsonDashboardTemplateStore(string? directorio = null, List<PlantillaDashboard>? sistema = null)
    {
        _directorio = directorio ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DataExtractor", "Dashboards");
        _sistema = sistema ?? PlantillasSistema.Todas();
    }

    public string Directorio => _directorio;

    public List<PlantillaDashboard> Listar()
    {
        var lista = new List<PlantillaDashboard>(_sistema);
        foreach (var archivo in ArchivosPersonalizados())
        {
            var p = LeerSeguro(archivo);
            if (p != null) lista.Add(p);
        }
        lista.Sort((a, b) => a.EsSistema != b.EsSistema ? (a.EsSistema ? -1 : 1) : string.Compare(a.Nombre, b.Nombre, StringComparison.Ordinal));
        return lista;
    }

    public PlantillaDashboard? Cargar(string id)
    {
        var sys = _sistema.FirstOrDefault(t => t.Id == id);
        if (sys != null) return sys;
        foreach (var archivo in ArchivosPersonalizados())
        {
            var p = LeerSeguro(archivo);
            if (p != null && p.Id == id) return p;
        }
        return null;
    }

    public void Guardar(PlantillaDashboard plantilla)
    {
        var error = Validar(plantilla);
        if (error != null) throw new InvalidOperationException(error);
        if (plantilla.EsSistema || EsIdDeSistema(plantilla.Id))
            throw new InvalidOperationException("Las plantillas del sistema están protegidas: duplíquela para personalizarla.");
        if (!IdSeguro(plantilla.Id))
            throw new InvalidOperationException("El identificador de la plantilla contiene caracteres no permitidos.");
        Directory.CreateDirectory(_directorio);
        plantilla.UltimaModificacion = DateTimeOffset.Now.ToString("o");
        var sobre = Path.Combine(_directorio, plantilla.Id + ".json");
        var envoltorio = new Envoltorio { Esquema = PlantillaDashboard.EsquemaActual, Plantilla = plantilla };
        PersistenciaJsonAtomica.WriteAllTextAtomic(sobre, JsonSerializer.Serialize(envoltorio, PlantillaDashboard.OpcionesJson)); // MISIÓN 015: atómico
    }

    /// <summary>Identificador seguro para construir rutas (sin separadores ni «..»): evita escribir o borrar
    /// fuera del directorio de plantillas si un archivo importado trae un Id malicioso (MISIÓN 015).</summary>
    internal static bool IdSeguro(string? id) =>
        !string.IsNullOrEmpty(id) && id.Length <= 64 && id.All(c => char.IsAsciiLetterOrDigit(c) || c == '-' || c == '_');

    /// <summary>Elimina una plantilla personalizada de forma RECUPERABLE (MISIÓN 015): el archivo se renombra
    /// a «.eliminado-<marca de tiempo>» en lugar de borrarse; la galería deja de listararlo.</summary>
    public bool Eliminar(string id)
    {
        if (!IdSeguro(id) || EsIdDeSistema(id)) return false;
        var sobre = Path.Combine(_directorio, id + ".json");
        if (!File.Exists(sobre)) return false;
        File.Move(sobre, sobre + ".eliminado-" + DateTime.Now.ToString("yyyyMMddHHmmssfff"));
        return true;
    }

    public string Exportar(PlantillaDashboard plantilla)
    {
        var exportable = plantilla.Clonar(Guid.NewGuid().ToString("N"), plantilla.Nombre + " (exportada)", plantilla.Categoria);
        exportable.DerivadaDe = plantilla.Id;
        var envoltorio = new Envoltorio { Esquema = PlantillaDashboard.EsquemaActual, Plantilla = exportable };
        return JsonSerializer.Serialize(envoltorio, PlantillaDashboard.OpcionesJson);
    }

    public (PlantillaDashboard?, string?) Importar(string json)
    {
        Envoltorio? envoltorio;
        try { envoltorio = JsonSerializer.Deserialize<Envoltorio>(json, PlantillaDashboard.OpcionesJson); }
        catch (JsonException ex) { return (null, "JSON inválido: " + ex.Message); }
        if (envoltorio?.Plantilla is null) return (null, "El archivo no contiene una plantilla.");
        var p = Migrar(envoltorio.Esquema, envoltorio.Plantilla, out var err);
        if (p == null) return (null, err);
        var error = Validar(p);
        if (error != null) return (null, error);
        p.EsSistema = false;
        if (Cargar(p.Id) != null || EsIdDeSistema(p.Id)) p.Id = Guid.NewGuid().ToString("N");
        return (p, null);
    }

    // ───────── interno ─────────

    private sealed class Envoltorio
    {
        public int Esquema { get; set; } = PlantillaDashboard.EsquemaActual;
        public PlantillaDashboard Plantilla { get; set; } = new();
    }

    private IEnumerable<string> ArchivosPersonalizados()
    {
        return Directory.Exists(_directorio)
            ? Directory.EnumerateFiles(_directorio, "*.json")
            : Enumerable.Empty<string>();
    }

    private PlantillaDashboard? LeerSeguro(string archivo)
    {
        try
        {
            var envoltorio = JsonSerializer.Deserialize<Envoltorio>(File.ReadAllText(archivo), PlantillaDashboard.OpcionesJson);
            if (envoltorio?.Plantilla is null) return null;
            var p = Migrar(envoltorio.Esquema, envoltorio.Plantilla, out _);
            return p;
        }
        catch (Exception)
        {
            // Recuperación ante archivo dañado (misión §7): se conserva renombrado y la galería sigue.
            try
            {
                var destino = archivo + ".invalido-" + DateTime.Now.ToString("yyyyMMddHHmmss");
                if (!File.Exists(destino)) File.Move(archivo, destino);
            }
            catch { /* sin permisos: se ignora y no se lista */ }
            return null;
        }
    }

    /// <summary>Migraciones de esquema versionado: hoy solo existe la v1; las futuras se encadenan aquí.</summary>
    private static PlantillaDashboard? Migrar(int esquema, PlantillaDashboard p, out string? error)
    {
        error = null;
        if (esquema < 1 || esquema > PlantillaDashboard.EsquemaActual)
        {
            error = $"Versión de esquema no soportada: {esquema} (actual: {PlantillaDashboard.EsquemaActual}).";
            return null;
        }
        if (esquema < PlantillaDashboard.EsquemaActual)
        {
            // v1 → v2 (MISIÓN 013): los campos nuevos de ConfigVisualizacion tienen valores
            // por defecto compatibles; se normalizan explícitamente y se sube la versión.
            if (esquema == 1)
            {
                foreach (var w in p.Widgets)
                {
                    w.Config.HeredaFiltrosGlobales = true;
                    w.Config.ExportarContexto = true;
                    if (w.Config.UmbralAlerta.HasValue && !w.Config.UmbralMin.HasValue && !w.Config.UmbralMax.HasValue)
                    {
                        // el umbral único de v1 se conserva; el modo neutro por defecto es «fuera»
                        w.Config.UmbralMax = w.Config.UmbralAlerta;
                        w.Config.UmbralDentro = false;
                    }
                }
                esquema = 2;
            }
        }
        return p;
    }

    /// <summary>Validación de configuración (misión §7): referencias registradas, cuadrícula y tamaños coherentes.</summary>
    internal static string? Validar(PlantillaDashboard p)
    {
        if (string.IsNullOrWhiteSpace(p.Id) || string.IsNullOrWhiteSpace(p.Nombre)) return "La plantilla necesita id y nombre.";
        if (p.Widgets.Count == 0) return "La plantilla no tiene widgets.";
        foreach (var w in p.Widgets)
        {
            if (w.ComponenteId is { Length: > 0 }) continue; // widget de componente: se valida contra el catálogo al renderizar
            if (Analytics.DefinicionesAnaliticas.PorId(w.DefinicionId) is null)
                return $"El widget «{w.Titulo}» referencia la definición no registrada «{w.DefinicionId}».";
            var caps = CatalogoWidgets.Capacidades[w.Visualizacion];
            if (w.Config.Decimales is < 0 or > 6) return "Decimales debe estar entre 0 y 6.";
            if (w.AnchoColumnas is < 1 or > 12) return "AnchoColumnas debe estar entre 1 y 12.";
            if (w.AltoFilas is < 1 or > 6) return "AltoFilas debe estar entre 1 y 6.";
            if (w.Columna is < 0 or > 11 || w.Columna + w.AnchoColumnas > 12) return "Columna fuera de la cuadrícula de 12.";
            if (w.Fila < 0) return "Fila negativa.";
            if (w.Config.UmbralAlerta.HasValue && !caps.PermiteUmbralAlerta) return "Umbral de alerta no soportado por este widget.";
            if (w.Config.UmbralMin.HasValue && w.Config.UmbralMax.HasValue && w.Config.UmbralMin.Value > w.Config.UmbralMax.Value)
                return $"Umbral mínimo ({w.Config.UmbralMin}) mayor que el máximo ({w.Config.UmbralMax}) en «{w.Titulo}».";
            if (!w.Config.HeredaFiltrosGlobales && w.Config.CentrosCostoEspecificos?.Count == 0)
                return $"El widget «{w.Titulo}» no hereda los filtros globales pero no tiene centros de costo específicos.";
            // La visualización debe estar entre las que la definición declara (integridad del indicador).
            var def = Analytics.DefinicionesAnaliticas.PorId(w.DefinicionId)!;
            var idVis = VisualizacionId(w.Visualizacion);
            if (!def.Visualizaciones.Contains(idVis))
                return $"La definición «{w.DefinicionId}» no admite la visualización {idVis}.";
        }
        return null;
    }

    internal static string VisualizacionId(WidgetTipo t) => t switch
    {
        WidgetTipo.KpiTarjeta => "kpi-tarjeta",
        WidgetTipo.GraficoColumnas => "grafico-columnas",
        WidgetTipo.GraficoLineas => "grafico-lineas",
        WidgetTipo.Matriz => "matriz",
        _ => "tabla",
    };

    private bool EsIdDeSistema(string id) => _sistema.Any(t => t.Id == id);
}
