using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using DataExtractor.Core.Contabilidad;
using DataExtractor.Core.Models;

namespace DataExtractor.Core.Services;

/// <summary>
/// Configuración contable de una entidad, asociada a un perfil de conexión (MISIÓN 015.1).
/// Contiene únicamente decisiones del responsable: el inicio histórico configurado (si existe) y el estado
/// de cierre de cada período. Nunca credenciales: la entidad se identifica por datos no secretos del perfil.
/// Los importes, signos y registros de la fuente no se ven afectados por nada de lo aquí guardado.
/// </summary>
public sealed class ConfiguracionContableEntidad
{
    /// <summary>Inicio histórico efectivo fijado por el usuario; null = el que detecten los datos.</summary>
    public int? InicioHistorico { get; set; }

    /// <summary>Estado por defecto de un ejercicio ENTERO (esquema 1). Se aplica a los meses sin estado propio
    /// y, si no hay cierre anual explícito, a los controles anuales.</summary>
    public Dictionary<int, EstadoPeriodo> EstadosEjercicios { get; set; } = new();

    /// <summary>Estado propio de cada período «ejercicio|mes» (esquema 2). Tiene prioridad sobre el del ejercicio:
    /// permite «enero…octubre cerrados, noviembre abierto, diciembre sin definir» dentro del mismo ejercicio.</summary>
    public Dictionary<string, EstadoPeriodo> EstadosPeriodos { get; set; } = new(StringComparer.Ordinal);

    /// <summary>Cierre anual EXPLÍCITO por ejercicio, para los controles con frecuencia anual. Nunca se deduce
    /// de los meses ni de los datos: solo de lo que el responsable declare aquí.</summary>
    public Dictionary<int, EstadoPeriodo> CierresAnuales { get; set; } = new();

    public static string ClavePeriodo(int ejercicio, int mes) => ejercicio + "|" + mes;

    /// <summary>Estado por defecto del ejercicio (lo declarado para todo el ejercicio; «sin definir» si no hay).</summary>
    public EstadoPeriodo EstadoDe(int ejercicio) =>
        EstadosEjercicios.TryGetValue(ejercicio, out var e) ? e : EstadoPeriodo.Desconocido;

    /// <summary>Estado de un período concreto: el del mes si se fijó; si no, el del ejercicio; si no, «sin definir».</summary>
    public EstadoPeriodo EstadoDe(int ejercicio, int mes) =>
        EstadosPeriodos.TryGetValue(ClavePeriodo(ejercicio, mes), out var p) ? p : EstadoDe(ejercicio);

    /// <summary>Estado del cierre anual de un ejercicio: el explícito si existe; si no, el declarado para el
    /// ejercicio entero. El estado del mes de diciembre NO se usa nunca para esta pregunta.</summary>
    public EstadoPeriodo EstadoAnual(int ejercicio) =>
        CierresAnuales.TryGetValue(ejercicio, out var a) ? a : EstadoDe(ejercicio);
}

/// <summary>
/// Almacén local (JSON versionado, escritura atómica) de la configuración contable por entidad:
/// <c>%LOCALAPPDATA%\DataExtractor\contabilidad.json</c>. La base contable de origen nunca se modifica.
/// Esquema 1: estado por ejercicio. Esquema 2: además estado por período y cierre anual explícito.
/// </summary>
public sealed class ConfiguracionContableStore
{
    public const int EsquemaActual = 2;

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() },
    };

    private sealed class Envoltorio
    {
        public int Esquema { get; set; } = EsquemaActual;
        public Dictionary<string, ConfiguracionContableEntidad> Entidades { get; set; } = new(StringComparer.Ordinal);
    }

    private readonly string _file;
    private readonly object _candado = new();
    private Envoltorio _datos = new();
    /// <summary>True cuando el archivo existente no se pudo cargar (esquema posterior o ilegible): antes de la primera
    /// escritura se conserva una copia exacta, de modo que nunca se pierde en silencio lo que había.</summary>
    private bool _conservarOriginal;

    /// <summary>Motivo del último problema de carga (esquema no soportado, archivo ilegible). Null si todo fue bien.
    /// Ante un problema se trabaja con una configuración vacía y el archivo original se conserva.</summary>
    public string? UltimoError { get; private set; }

    public ConfiguracionContableStore() : this(RutaProduccion()) { }

    /// <summary>Constructor SOLO para pruebas: archivo aislado bajo temp.</summary>
    internal ConfiguracionContableStore(string rutaArchivo)
    {
        _file = rutaArchivo;
        Cargar();
    }

    private static string RutaProduccion() => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DataExtractor", "contabilidad.json");

    /// <summary>Identifica la entidad con datos NO secretos del perfil. Prefiere el identificador local estable del
    /// perfil (sobrevive a renombrar la conexión); para perfiles antiguos sin identificador usa nombre|servidor|base,
    /// nunca solo el nombre visible. La base contable de origen no se toca y no se guarda ninguna credencial.</summary>
    public static string ClaveDe(ConnectionProfile perfil) =>
        !string.IsNullOrWhiteSpace(perfil.LocalId) ? "id:" + perfil.LocalId.Trim()
        : "n:" + (perfil.Name ?? "").Trim() + "|" + (perfil.Server ?? "").Trim() + "|" + (perfil.Database ?? "").Trim();

    private void Cargar()
    {
        UltimoError = null;
        _datos = new Envoltorio();
        if (!File.Exists(_file)) return;
        try
        {
            var envoltorio = JsonSerializer.Deserialize<Envoltorio>(File.ReadAllText(_file), Json);
            if (envoltorio is null) { UltimoError = "contabilidad.json vacío o sin estructura."; _conservarOriginal = true; return; }
            if (envoltorio.Esquema > EsquemaActual)
            {
                UltimoError = $"contabilidad.json usa el esquema {envoltorio.Esquema}; esta versión soporta hasta el {EsquemaActual}. Se ignora (archivo conservado).";
                _conservarOriginal = true;
                return;
            }
            _datos = envoltorio;
            if (_datos.Entidades is null) _datos.Entidades = new(StringComparer.Ordinal);
            // esquema 1 → 2: las colecciones nuevas simplemente no existían
            foreach (var e in _datos.Entidades.Values)
            {
                e.EstadosEjercicios ??= new();
                e.EstadosPeriodos ??= new(StringComparer.Ordinal);
                e.CierresAnuales ??= new();
            }
        }
        catch (Exception ex)
        {
            // archivo ilegible: no se borra ni se sobrescribe en silencio; se informa y se arranca vacío
            UltimoError = "contabilidad.json ilegible (" + ex.Message + "); se ignora (archivo conservado).";
            _conservarOriginal = true;
        }
    }

    public ConfiguracionContableEntidad? Obtener(string clave) =>
        _datos.Entidades.TryGetValue(clave, out var c) ? c : null;

    /// <summary>Estado por defecto del ejercicio (esquema 1): «sin definir» si no hay entidad ni entrada.</summary>
    public EstadoPeriodo EstadoEjercicio(string clave, int ejercicio) =>
        Obtener(clave)?.EstadoDe(ejercicio) ?? EstadoPeriodo.Desconocido;

    /// <summary>Estado del período (ejercicio, mes): el del mes, o el del ejercicio, o «sin definir».</summary>
    public EstadoPeriodo EstadoDelPeriodo(string clave, int ejercicio, int mes) =>
        Obtener(clave)?.EstadoDe(ejercicio, mes) ?? EstadoPeriodo.Desconocido;

    /// <summary>Estado del cierre anual del ejercicio (explícito, o el del ejercicio entero; nunca el de diciembre).</summary>
    public EstadoPeriodo EstadoAnual(string clave, int ejercicio) =>
        Obtener(clave)?.EstadoAnual(ejercicio) ?? EstadoPeriodo.Desconocido;

    public int? InicioHistorico(string clave) => Obtener(clave)?.InicioHistorico;

    /// <summary>Fija el estado de UN período (ejercicio, mes). «Sin definir» retira la entrada propia del mes y deja
    /// aplicarse la del ejercicio (si existe).</summary>
    public void FijarEstadoPeriodo(string clave, int ejercicio, int mes, EstadoPeriodo estado)
    {
        lock (_candado)
        {
            var e = Entidad(clave);
            var k = ConfiguracionContableEntidad.ClavePeriodo(ejercicio, mes);
            if (estado == EstadoPeriodo.Desconocido) e.EstadosPeriodos.Remove(k);
            else e.EstadosPeriodos[k] = estado;
            Guardar();
        }
    }

    /// <summary>Declara el cierre ANUAL de un ejercicio (controles con frecuencia anual). «Sin definir» lo retira.</summary>
    public void FijarCierreAnual(string clave, int ejercicio, EstadoPeriodo estado)
    {
        lock (_candado)
        {
            var e = Entidad(clave);
            if (estado == EstadoPeriodo.Desconocido) e.CierresAnuales.Remove(ejercicio);
            else e.CierresAnuales[ejercicio] = estado;
            Guardar();
        }
    }

    /// <summary>Fija el estado de un ejercicio ENTERO: pasa a ser el estado por defecto de todos sus meses (se retiran
    /// las entradas propias de cada mes) y, si no hay cierre anual explícito, también el de sus controles anuales.</summary>
    public void FijarEstadoEjercicio(string clave, int ejercicio, EstadoPeriodo estado)
    {
        lock (_candado)
        {
            var e = Entidad(clave);
            if (estado == EstadoPeriodo.Desconocido) e.EstadosEjercicios.Remove(ejercicio);
            else e.EstadosEjercicios[ejercicio] = estado;
            for (var mes = 1; mes <= 12; mes++) e.EstadosPeriodos.Remove(ConfiguracionContableEntidad.ClavePeriodo(ejercicio, mes));
            Guardar();
        }
    }

    public void FijarInicioHistorico(string clave, int? inicio)
    {
        lock (_candado)
        {
            var e = Entidad(clave);
            e.InicioHistorico = inicio;
            Guardar();
        }
    }

    private ConfiguracionContableEntidad Entidad(string clave) =>
        _datos.Entidades.TryGetValue(clave, out var c) ? c : _datos.Entidades[clave] = new ConfiguracionContableEntidad();

    private void Guardar()
    {
        var directorio = Path.GetDirectoryName(Path.GetFullPath(_file))!;
        Directory.CreateDirectory(directorio);
        if (_conservarOriginal && File.Exists(_file))
        {
            // el original no se pierde: copia exacta junto al archivo antes de sustituirlo por la configuración vigente
            File.Copy(_file, _file + ".conservado-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"), overwrite: false);
            _conservarOriginal = false;
        }
        _datos.Esquema = EsquemaActual;
        PersistenciaJsonAtomica.WriteAllTextAtomic(_file, JsonSerializer.Serialize(_datos, Json));
    }
}
