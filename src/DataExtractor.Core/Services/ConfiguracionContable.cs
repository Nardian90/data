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
/// de cierre de cada ejercicio. Nunca credenciales: la entidad se identifica por datos no secretos del perfil.
/// Los importes, signos y registros de la fuente no se ven afectados por nada de lo aquí guardado.
/// </summary>
public sealed class ConfiguracionContableEntidad
{
    /// <summary>Inicio histórico efectivo fijado por el usuario; null = el que detecten los datos.</summary>
    public int? InicioHistorico { get; set; }
    /// <summary>Estado de cierre por ejercicio. Los ejercicios ausentes son «sin definir».</summary>
    public Dictionary<int, EstadoPeriodo> EstadosEjercicios { get; set; } = new();

    public EstadoPeriodo EstadoDe(int ejercicio) =>
        EstadosEjercicios.TryGetValue(ejercicio, out var e) ? e : EstadoPeriodo.Desconocido;
}

/// <summary>
/// Almacén local (JSON versionado, escritura atómica) de la configuración contable por entidad:
/// <c>%LOCALAPPDATA%\DataExtractor\contabilidad.json</c>. La base contable de origen nunca se modifica.
/// </summary>
public sealed class ConfiguracionContableStore
{
    public const int EsquemaActual = 1;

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

    /// <summary>Identifica la entidad con datos NO secretos del perfil (nombre, servidor, base). La base contable
    /// de origen no se toca y no se guarda ninguna credencial.</summary>
    public static string ClaveDe(ConnectionProfile perfil) =>
        (perfil.Name ?? "").Trim() + "|" + (perfil.Server ?? "").Trim() + "|" + (perfil.Database ?? "").Trim();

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

    public EstadoPeriodo EstadoEjercicio(string clave, int ejercicio) =>
        Obtener(clave)?.EstadoDe(ejercicio) ?? EstadoPeriodo.Desconocido;

    public int? InicioHistorico(string clave) => Obtener(clave)?.InicioHistorico;

    public void FijarEstadoEjercicio(string clave, int ejercicio, EstadoPeriodo estado)
    {
        lock (_candado)
        {
            var e = _datos.Entidades.TryGetValue(clave, out var c) ? c : _datos.Entidades[clave] = new ConfiguracionContableEntidad();
            if (estado == EstadoPeriodo.Desconocido) e.EstadosEjercicios.Remove(ejercicio);
            else e.EstadosEjercicios[ejercicio] = estado;
            Guardar();
        }
    }

    public void FijarInicioHistorico(string clave, int? inicio)
    {
        lock (_candado)
        {
            var e = _datos.Entidades.TryGetValue(clave, out var c) ? c : _datos.Entidades[clave] = new ConfiguracionContableEntidad();
            e.InicioHistorico = inicio;
            Guardar();
        }
    }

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
        PersistenciaJsonAtomica.WriteAllTextAtomic(_file, JsonSerializer.Serialize(_datos, Json));
    }
}
