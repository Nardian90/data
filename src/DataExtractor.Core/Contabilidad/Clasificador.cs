using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using DataExtractor.Core.Services;

namespace DataExtractor.Core.Contabilidad;

// ═════════════════════════════════════════════════════════════════════════════
// MISIÓN 014 §3 — AccountingClassificationEngine: clasificador contable
// INDEPENDIENTE (sin SQL, sin UI, sin Dashboard). Interpreta códigos y produce
// una clasificación normalizada consumible por cualquier módulo.
//
// Dos capas separadas (misión §3.2):
//  · Capa A — NomencladorOficial (Resolución 494/2016): SOLO LECTURA, versionado.
//  · Capa B — ClasificadorEmpresarial: personalización JSON (subcuentas propias,
//    descripciones, agrupaciones, excepciones, reglas particulares). Precedencia
//    empresarial > oficial; NUNCA modifica la capa oficial y sobrevive a
//    actualizaciones del nomenclador.
//
// La naturaleza contable (deudora/acreedora/mixta) y el signo ALMACENADO son
// conceptos distintos: el clasificador jamás transforma signos (misión §3.1).
// ═════════════════════════════════════════════════════════════════════════════

/// <summary>Clasificación contable del código (misión §3.1).</summary>
public enum ClasificacionCuenta
{
    Activo,
    Pasivo,
    Patrimonio,          // incluye capital contable (6xx no estatal)
    GastoProduccion,     // 7xx
    NominalDeudora,      // 8xx
    NominalAcreedora,    // 9xx (excepto 999)
    Cierre,              // 999
    Memorandum,          // 0xx
    Desconocida,
}

/// <summary>Naturaleza contable declarada (independiente del signo almacenado).</summary>
public enum NaturalezaCuenta
{
    Deudora,
    Acreedora,
    Mixta,
    NoDefinida,
}

/// <summary>Tipo de cuenta para el motor de saldos (misión §5): define la REGLA de cálculo.</summary>
public enum TipoCuenta
{
    Real,       // 1–7: saldo = cierres históricos anteriores + movimientos ordinarios del ejercicio
    Nominal,    // 8–9: acumulado = movimientos ordinarios del ejercicio, EXCLUYENDO el cierre
    Memorandum, // 0: neto de control (regla configurable)
    Cierre,     // 999: cuenta de cierre
}

/// <summary>Resultado normalizado de la clasificación de un código contable.</summary>
public sealed class InfoCuenta
{
    public required string Codigo { get; init; }
    /// <summary>Cuenta general (agrupadora) de 3 dígitos derivada del código integral.</summary>
    public required string CuentaGeneral { get; init; }
    public ClasificacionCuenta Clasificacion { get; init; }
    public ClasificacionCuenta? ClasificacionOficial { get; init; }
    public NaturalezaCuenta Naturaleza { get; init; }
    public NaturalezaCuenta? NaturalezaOficial { get; init; }
    public TipoCuenta Tipo { get; init; }
    /// <summary>Origen de la naturaleza: oficial / empresarial / prefijo-regla configurable.</summary>
    public string OrigenNaturaleza { get; init; } = "";
    /// <summary>Descripción del nomenclador oficial si el rango fue localizado.</summary>
    public string? DescripcionOficial { get; init; }
    /// <summary>Descripción aportada por la personalización empresarial.</summary>
    public string? DescripcionEmpresarial { get; init; }
}

/// <summary>
/// Régimen del nomenclador oficial aplicable a la entidad (MISIÓN 015, auditoría del Anexo 1).
/// El Anexo 1 de la Resolución 494/2016 define regímenes que COMPARTEN códigos:
/// 30. PATRIMONIO NETO (Entidades Estatales) / 30. CAPITAL CONTABLE (resto) y
/// 50.1–50.2 (Excepto Empresas de Seguro) / 50.3–50.4 (Empresas de Seguro).
/// Es configuración de la capa empresarial (Capa B): la capa oficial no se toca.
/// </summary>
public enum RegimenNomenclador
{
    /// <summary>Entidades estatales: 30. PATRIMONIO NETO y 50.1–50.2 (valor por defecto; es el
    /// comportamiento previo a la MISIÓN 015, donde siempre ganaba la primera coincidencia).</summary>
    General,
    /// <summary>Entidades no estatales, sociedades mercantiles, cooperativas y sector privado:
    /// 30. CAPITAL CONTABLE y 50.1–50.2.</summary>
    EntidadesNoEstatales,
    /// <summary>Empresas de seguro: 30. CAPITAL CONTABLE y 50.3–50.4.</summary>
    EmpresasDeSeguro,
}

/// <summary>
/// Capa B — personalización empresarial (misión §3.2). Persistida como JSON
/// versionado junto al perfil; nunca toca la capa oficial.
/// </summary>
public sealed class ClasificadorEmpresarial
{
    /// <summary>Último error de carga (archivo dañado o esquema no soportado). Visible para la UI (MISIÓN 015:
    /// los errores no se silencian; antes el archivo dañado desaparecía sin rastro).</summary>
    public static string? UltimoErrorDeCarga { get; private set; }
    public const int EsquemaActual = 1;

    public int Esquema { get; set; } = EsquemaActual;
    /// <summary>Régimen del nomenclador oficial aplicable a la entidad (MISIÓN 015; por defecto General).</summary>
    public RegimenNomenclador Regimen { get; set; } = RegimenNomenclador.General;
    /// <summary>Versiones del nomenclador oficial con las que esta personalización se ha usado.</summary>
    public List<string> NomencladoresUsados { get; set; } = new();

    /// <summary>Excepciones por código exacto: naturaleza o clasificación propias.</summary>
    public Dictionary<string, ReglaCuenta> Excepciones { get; set; } = new();

    /// <summary>Descripciones propias por código (no sobrescriben las oficiales: las complementan).</summary>
    public Dictionary<string, string> Descripciones { get; set; } = new();

    /// <summary>Reglas por prefijo configurable (misión §3.1: el tratamiento de 0/8/9 es configurable).</summary>
    public ReglasPrefijo? ReglasDePrefijo { get; set; }

    /// <summary>Agrupaciones empresariales (nombre → códigos/prefijos) para cuadres y KPI.</summary>
    public Dictionary<string, List<string>> Agrupaciones { get; set; } = new();

    public sealed class ReglaCuenta
    {
        public NaturalezaCuenta? Naturaleza { get; set; }
        public ClasificacionCuenta? Clasificacion { get; set; }
        public TipoCuenta? Tipo { get; set; }
    }

    public sealed class ReglasPrefijo
    {
        /// <summary>Tratamiento del prefijo 0: memorándum por defecto (regla inicial de la misión §3.1).</summary>
        public TipoCuenta? TipoPrefijo0 { get; set; } = TipoCuenta.Memorandum;
        public TipoCuenta? TipoPrefijos1a7 { get; set; } = TipoCuenta.Real;
        public TipoCuenta? TipoPrefijo8 { get; set; } = TipoCuenta.Nominal;
        public TipoCuenta? TipoPrefijo9 { get; set; } = TipoCuenta.Nominal;
    }

    internal static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static ClasificadorEmpresarial Cargar(string ruta)
    {
        UltimoErrorDeCarga = null;
        try
        {
            if (File.Exists(ruta))
            {
                var p = JsonSerializer.Deserialize<ClasificadorEmpresarial>(File.ReadAllText(ruta), Json);
                if (p != null)
                {
                    if (p.Esquema < 1 || p.Esquema > EsquemaActual)
                    {
                        // Esquema de OTRA versión: no se interpreta ni se borra; se usa uno vacío y se informa.
                        UltimoErrorDeCarga = $"Clasificador empresarial ignorado: esquema {p.Esquema} no soportado por esta versión (soporta 1–{EsquemaActual}). Archivo: {Path.GetFileName(ruta)}";
                        return new ClasificadorEmpresarial();
                    }
                    return p;
                }
            }
        }
        catch (Exception ex) { UltimoErrorDeCarga = $"Clasificador empresarial ilegible ({Path.GetFileName(ruta)}): {ex.Message}. Se usó una personalización vacía; el archivo no se modificó."; }
        return new ClasificadorEmpresarial();
    }

    public void Guardar(string ruta)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(ruta)!);
        if (!NomencladoresUsados.Contains(NomencladorOficial.Version))
            NomencladoresUsados.Add(NomencladorOficial.Version);
        // Escritura atómica (MISIÓN 015): nunca se deja un JSON a medias si el proceso cae a mitad de escritura.
        PersistenciaJsonAtomica.WriteAllTextAtomic(ruta, JsonSerializer.Serialize(this, Json));
    }
}

/// <summary>
/// MISIÓN 014 §3 — AccountingClassificationEngine. Componente INDEPENDIENTE:
/// consume códigos contables y produce la clasificación normalizada.
/// Resolución de precedencia: empresarial (excepción exacta) → nomenclador
/// oficial (rango) → reglas de prefijo configurables (misión §3.1).
/// </summary>
public sealed class AccountingClassificationEngine
{
    private readonly ClasificadorEmpresarial _empresarial;
    private readonly IReadOnlyList<NomencladorOficial.RangoCuenta> _rangos;

    public AccountingClassificationEngine(ClasificadorEmpresarial? empresarial = null, IReadOnlyList<NomencladorOficial.RangoCuenta>? rangosOficiales = null)
    {
        _empresarial = empresarial ?? new ClasificadorEmpresarial();
        _rangos = rangosOficiales ?? NomencladorOficial.Cuentas;
    }

    public string VersionNomenclador => NomencladorOficial.Version;
    public ClasificadorEmpresarial Empresarial => _empresarial;

    /// <summary>Clasifica un código integral. El código se trata como TEXTO (misión §14.A de la 012).</summary>
    public InfoCuenta Clasificar(string codigoIntegral)
    {
        var codigo = (codigoIntegral ?? "").Trim();
        var general = codigo.Length >= 3 ? codigo[..3] : codigo;

        // 1) excepción empresarial EXACTA (precedencia máxima)
        ClasificacionCuenta clasOficial = ClasificacionPorRango(general);
        NaturalezaCuenta natOficial = NaturalezaPorRango(general);
        var clas = clasOficial;
        var nat = natOficial;
        string origen = "oficial";
        var descEmpresarial = _empresarial.Descripciones.TryGetValue(codigo, out var de) ? de
                           : _empresarial.Descripciones.TryGetValue(general, out var dg) ? dg : null;
        if (descEmpresarial != null) origen = "empresarial";

        if (_empresarial.Excepciones.TryGetValue(codigo, out var regla) ||
            _empresarial.Excepciones.TryGetValue(general, out regla))
        {
            if (regla.Naturaleza.HasValue) { nat = regla.Naturaleza.Value; origen = "empresarial"; }
            if (regla.Clasificacion.HasValue) { clas = regla.Clasificacion.Value; origen = "empresarial"; }
        }

        var tipo = TipoPorPrefijo(general, clas);
        if (_empresarial.Excepciones.TryGetValue(codigo, out var regla2) && regla2.Tipo.HasValue)
            tipo = regla2.Tipo.Value;

        return new InfoCuenta
        {
            Codigo = codigo,
            CuentaGeneral = general,
            Clasificacion = clas,
            ClasificacionOficial = clasOficial,
            Naturaleza = nat,
            NaturalezaOficial = natOficial,
            Tipo = tipo,
            OrigenNaturaleza = origen,
            DescripcionOficial = DescripcionRango(general),
            DescripcionEmpresarial = descEmpresarial,
        };
    }

    /// <summary>Clasificación por rango del nomenclador oficial (494/2016).</summary>
    public ClasificacionCuenta ClasificacionPorRango(string cuentaGeneral)
    {
        var r = RangoDe(cuentaGeneral);
        if (r == null) return ClasificacionPorDefecto(cuentaGeneral);
        return r.Clase switch
        {
            var c when c.StartsWith("10.") => ClasificacionCuenta.Activo,
            var c when c.StartsWith("20.") => ClasificacionCuenta.Pasivo,
            var c when c.StartsWith("30.") => ClasificacionCuenta.Patrimonio,
            var c when c.StartsWith("40.") => ClasificacionCuenta.GastoProduccion,
            var c when c.StartsWith("50.1") => ClasificacionCuenta.NominalDeudora,
            var c when c.StartsWith("50.2") => ClasificacionCuenta.NominalAcreedora,
            var c when c.StartsWith("50.3") => ClasificacionCuenta.NominalDeudora,   // seguros (deudoras)
            var c when c.StartsWith("50.4") => ClasificacionCuenta.NominalAcreedora, // seguros (acreedoras)
            var c when c.StartsWith("60.") => ClasificacionCuenta.Cierre,
            _ => ClasificacionPorDefecto(cuentaGeneral),
        };
    }

    public NaturalezaCuenta NaturalezaPorRango(string cuentaGeneral) =>
        RangoDe(cuentaGeneral)?.Naturaleza switch
        {
            "Deudora" => NaturalezaCuenta.Deudora,
            "Acreedora" => NaturalezaCuenta.Acreedora,
            "Mixta" => NaturalezaCuenta.Mixta,
            _ => NaturalezaCuenta.NoDefinida,
        };

    public string? DescripcionRango(string cuentaGeneral) => RangoDe(cuentaGeneral)?.Descripcion;

    private NomencladorOficial.RangoCuenta? RangoDe(string cuentaGeneral)
    {
        foreach (var r in _rangos)
            if (CompatibleConRegimen(r) && string.CompareOrdinal(r.Inicio, cuentaGeneral) <= 0 && string.CompareOrdinal(cuentaGeneral, r.Fin) <= 0)
                return r;
        return null;
    }

    /// <summary>Un rango pertenece al régimen configurado (MISIÓN 015): las clases 30 y 50 del Anexo 1
    /// existen en dos regímenes con los mismos códigos; el resto de clases es común.</summary>
    private bool CompatibleConRegimen(NomencladorOficial.RangoCuenta r)
    {
        const string capitalContable = "30. CAPITAL CONTABLE", patrimonioNeto = "30. PATRIMONIO NETO";
        var clase = r.Clase;
        var esSeguro = clase.Contains("(Empresas de Seguro)", StringComparison.Ordinal);
        switch (_empresarial.Regimen)
        {
            case RegimenNomenclador.EntidadesNoEstatales:
                return !esSeguro && !clase.StartsWith(patrimonioNeto, StringComparison.Ordinal);
            case RegimenNomenclador.EmpresasDeSeguro:
                return !(clase.StartsWith("50.", StringComparison.Ordinal) && !esSeguro) && !clase.StartsWith(patrimonioNeto, StringComparison.Ordinal);
            default:
                return !esSeguro && !clase.StartsWith(capitalContable, StringComparison.Ordinal);
        }
    }

    /// <summary>Clasificación de reserva por prefijo cuando el rango oficial no cubre el código
    /// (códigos empresariales propios o fuera del OCR legible).</summary>
    private static ClasificacionCuenta ClasificacionPorDefecto(string g) => g.Length == 0 ? ClasificacionCuenta.Desconocida : g[0] switch
    {
        '0' => ClasificacionCuenta.Memorandum,
        '1' => ClasificacionCuenta.Activo,
        '2' => ClasificacionCuenta.Activo,        // activos fijos (10.3) — OCR: 240-292 Deudora
        '3' => ClasificacionCuenta.Activo,        // activos diferidos (10.4) — OCR: 300-307
        '4' => ClasificacionCuenta.Pasivo,        // pasivos circulantes (20.1) — OCR: 400-469
        '5' => ClasificacionCuenta.Pasivo,        // pasivos largo plazo (20.2)
        '6' => ClasificacionCuenta.Patrimonio,    // capital contable (30) — OCR: 600-699
        '7' => ClasificacionCuenta.GastoProduccion,
        '8' => ClasificacionCuenta.NominalDeudora,
        '9' => ClasificacionCuenta.NominalAcreedora,
        _ => ClasificacionCuenta.Desconocida,
    };

    /// <summary>Tipo (regla de cálculo) por prefijo — CONFIGURABLE (misión §3.1: 0/8/9 específicos).</summary>
    private TipoCuenta TipoPorPrefijo(string general, ClasificacionCuenta clas)
    {
        if (general.Length == 0) return TipoCuenta.Real; // código vacío/malformado: nunca lanza (MISIÓN 015, prueba D)
        if (general == "999") return TipoCuenta.Cierre;
        var reglas = _empresarial.ReglasDePrefijo;
        return general[0] switch
        {
            '0' => reglas?.TipoPrefijo0 ?? TipoCuenta.Memorandum,
            '8' => reglas?.TipoPrefijo8 ?? TipoCuenta.Nominal,
            '9' => reglas?.TipoPrefijo9 ?? TipoCuenta.Nominal,
            _ when clas is ClasificacionCuenta.NominalDeudora or ClasificacionCuenta.NominalAcreedora
                => TipoCuenta.Nominal,
            _ => reglas?.TipoPrefijos1a7 ?? TipoCuenta.Real,
        };
    }
}

/// <summary>
/// Extensiones de consulta sobre clasificaciones (consumibles por cualquier módulo).
/// </summary>
public static class ExtensionesClasificacion
{
    /// <summary>El prefijo indicado es de memorándum según las reglas activas.</summary>
    public static bool EsMemorandum(this AccountingClassificationEngine motor, string codigo) =>
        motor.Clasificar(codigo).Tipo == TipoCuenta.Memorandum;
}
