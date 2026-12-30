using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using DataExtractor.Core.Services;

namespace DataExtractor.Core.Contabilidad;

// ═════════════════════════════════════════════════════════════════════════════
// MISIÓN 014 §6 — CATÁLOGO ÚNICO DE COMPONENTES ANALÍTICOS (AnalyticalComponentCatalog).
// KPI y Cuadre comparten arquitectura (persistencia, filtros, períodos,
// presentación, integración con el Dashboard) pero NO semántica (§9: un KPI no
// se comporta como un Cuadre ni viceversa).
//
// El «lenguaje de expresiones» es un MODELO TIPADO CONTROLADO (misión §6.2):
// una lista de operandos con signo y selectores de cuenta/prefijo. NO hay
// SQL arbitrario, NO hay evaluación de código del usuario, NO hay strings
// interpretadas. La validación ocurre al guardar y al evaluar.
// ═════════════════════════════════════════════════════════════════════════════

/// <summary>Tipo de componente (misión §6: se elige al crear).</summary>
public enum TipoComponente
{
    Kpi,
    Cuadre,
}

/// <summary>Selector de cuentas de un operando: prefijo exacto o «todas las de un prefijo».</summary>
public sealed class SelectorCuenta
{
    /// <summary>Prefijo de cuenta (p. ej. "731", "0", "900"). Texto, nunca numérico.</summary>
    public string Prefijo { get; set; } = "";
    /// <summary>true = todas las cuentas que EMPIEZAN por el prefijo; false = solo el prefijo completo como cuenta general.</summary>
    public bool TodasLasSubcuentas { get; set; } = true;
}

/// <summary>Operando de la expresión de un cuadre: signo (+/−) + selector de cuentas.</summary>
public sealed class OperandoCuadre
{
    /// <summary>+1 suma, −1 resta.</summary>
    public int Signo { get; set; } = 1;
    public SelectorCuenta Selector { get; set; } = new();
    /// <summary>Nombre legible del operando (opcional).</summary>
    public string? Etiqueta { get; set; }
}

/// <summary>Frecuencia de evaluación (misión §6.2).</summary>
public enum FrecuenciaEvaluacion
{
    Mensual,
    AlCierreDelAnio,
}

/// <summary>Severidad del incumplimiento (misión §6.3).</summary>
public enum SeveridadCuadre
{
    Informativa,
    Advertencia,
    Critica,
}

/// <summary>Estado de un cuadre (misión §6.3: distinguir SIEMPRE, incluida la ausencia de datos).
/// MISIÓN 015.1: un saldo distinto de cero en un período ABIERTO es una desviación provisional pendiente de
/// cierre, no un incumplimiento definitivo; si el estado del período no se conoce, no se emite dictamen.</summary>
public enum EstadoCuadre
{
    /// <summary>Período cerrado y diferencia dentro de la tolerancia (definitivo).</summary>
    Cumple,
    /// <summary>Período cerrado y diferencia fuera de la tolerancia (definitivo).</summary>
    Incumple,
    DatosInsuficientes,
    NoAplicable,
    ErrorCalculo,
    /// <summary>Período ABIERTO y diferencia fuera de la tolerancia: desviación provisional pendiente de cierre.</summary>
    DesviacionProvisional,
    /// <summary>Período ABIERTO y diferencia dentro de la tolerancia: situación provisional al corte.</summary>
    CumpleProvisional,
    /// <summary>Estado del período SIN DEFINIR: la condición de cierre no está verificada; no hay dictamen definitivo.</summary>
    PendienteDeVerificacion,
}

/// <summary>Estado de cierre de un ejercicio/período contable (MISIÓN 015.1). Es explícito, configurable y
/// persistente por entidad y ejercicio; nunca se deduce de la fecha del ordenador ni de la existencia de datos.</summary>
public enum EstadoPeriodo
{
    /// <summary>Sin definir (valor por defecto): la condición de cierre no está verificada.</summary>
    Desconocido = 0,
    /// <summary>Período de trabajo abierto: las desviaciones son provisionales.</summary>
    Abierto = 1,
    /// <summary>Período cerrado: los controles se evalúan de forma definitiva.</summary>
    Cerrado = 2,
}

public static class PeriodoContable
{
    public static string Etiqueta(this EstadoPeriodo e) => e switch
    {
        EstadoPeriodo.Abierto => "Abierto",
        EstadoPeriodo.Cerrado => "Cerrado",
        _ => "Sin definir",
    };

    /// <summary>Etiqueta de un estado de cuadre orientada al responsable contable.</summary>
    public static string Etiqueta(this EstadoCuadre e) => e switch
    {
        EstadoCuadre.Cumple => "Cumple",
        EstadoCuadre.Incumple => "Incumple",
        EstadoCuadre.DatosInsuficientes => "Datos insuficientes",
        EstadoCuadre.NoAplicable => "No aplicable",
        EstadoCuadre.ErrorCalculo => "Error de cálculo",
        EstadoCuadre.DesviacionProvisional => "Desviación provisional (período abierto)",
        EstadoCuadre.CumpleProvisional => "Dentro de tolerancia (provisional, período abierto)",
        EstadoCuadre.PendienteDeVerificacion => "Sin dictamen (estado del período sin definir)",
        _ => e.ToString(),
    };

    /// <summary>Clasificación de una diferencia según el estado del período. NO altera importes ni signos:
    /// solo decide la condición comunicada. Los estados de datos (insuficientes / no aplicable / error) los
    /// decide el evaluador antes de llamar aquí.</summary>
    public static EstadoCuadre Clasificar(decimal diferencia, decimal tolerancia, EstadoPeriodo estadoPeriodo)
    {
        var dentro = Math.Abs(diferencia) <= tolerancia;
        return (estadoPeriodo, dentro) switch
        {
            (EstadoPeriodo.Cerrado, true) => EstadoCuadre.Cumple,
            (EstadoPeriodo.Cerrado, false) => EstadoCuadre.Incumple,
            (EstadoPeriodo.Abierto, true) => EstadoCuadre.CumpleProvisional,
            (EstadoPeriodo.Abierto, false) => EstadoCuadre.DesviacionProvisional,
            _ => EstadoCuadre.PendienteDeVerificacion,
        };
    }
}

/// <summary>Componente analítico unificado (KPI o Cuadre).</summary>
public sealed class ComponenteAnalitico
{
    public const int EsquemaActual = 1;

    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Nombre { get; set; } = "";
    public string Descripcion { get; set; } = "";
    public TipoComponente Tipo { get; set; }
    public bool EsSistema { get; set; }
    public string? DerivadaDe { get; set; }
    public bool Activo { get; set; } = true;
    public string? UltimaModificacion { get; set; }
    public int Version { get; set; } = 1;

    // ── configuración KPI ──
    /// <summary>Cuenta o prefijo que mide el KPI (regla de cálculo según su tipo contable).</summary>
    public SelectorCuenta? CuentaKpi { get; set; }
    /// <summary>Visual inicial: tarjeta | tarjeta-variación | linea | barras | columnas | dona | tabla | cumplimiento.</summary>
    public string Visual { get; set; } = "tarjeta";

    // ── configuración Cuadre ──
    /// <summary>Expresión controlada: operandos con signo. Ej.: SUM(0*) = 0 se modela como
    /// [operando +1 selector "0"] = 0. La misión §7.2 exige evaluación INDIVIDUAL por
    /// cuenta general: ModoCuentaIndividual lo activa con un rango de cuentas.</summary>
    public List<OperandoCuadre>? Expresion { get; set; }
    /// <true> si el cuadre evalúa CADA cuenta general del rango por separado (misión §7.2).</true>
    public bool ModoCuentaIndividual { get; set; }
    /// <summary>Rango de cuentas generales para el modo individual (p. ej. "710" a "799").</summary>
    public string? RangoDesde { get; set; }
    public string? RangoHasta { get; set; }
    public decimal Tolerancia { get; set; }
    public FrecuenciaEvaluacion Frecuencia { get; set; } = FrecuenciaEvaluacion.Mensual;
    public SeveridadCuadre Severidad { get; set; } = SeveridadCuadre.Advertencia;

    /// <summary>Copia profunda que CONSERVA identidad, versión y procedencia (MISIÓN 015): el editor trabaja
    /// sobre una copia y solo la confirma al guardar; «Cancelar» no deja rastros en el objeto vivo.</summary>
    public ComponenteAnalitico Copiar() =>
        JsonSerializer.Deserialize<ComponenteAnalitico>(JsonSerializer.Serialize(this, CatalogoComponentes.Json), CatalogoComponentes.Json)!;

    public ComponenteAnalitico Clonar(string nuevoNombre)
    {
        var copia = JsonSerializer.Deserialize<ComponenteAnalitico>(JsonSerializer.Serialize(this, CatalogoComponentes.Json), CatalogoComponentes.Json)!;
        copia.Id = Guid.NewGuid().ToString("N");
        copia.Nombre = nuevoNombre;
        copia.EsSistema = false;
        copia.DerivadaDe = Id;
        copia.Activo = true;
        copia.Version = 1;
        copia.UltimaModificacion = DateTimeOffset.Now.ToString("o");
        return copia;
    }
}

/// <summary>Resultado de evaluar un cuadre (con trazabilidad de operandos, misión §6.2/§16).</summary>
public sealed class ResultadoCuadre
{
    public EstadoCuadre Estado { get; init; }
    public decimal Diferencia { get; init; }
    public decimal Esperado { get; init; }
    public decimal Obtenido { get; init; }
    public string? Error { get; init; }
    /// <summary>Estado del período con el que se clasificó el resultado (MISIÓN 015.1). Los importes no dependen de él.</summary>
    public EstadoPeriodo EstadoPeriodo { get; init; } = EstadoPeriodo.Desconocido;
    /// <summary>Detalle por operando/cuenta para el drill-down.</summary>
    public List<DetalleOperando> Detalle { get; init; } = new();
}

public sealed class DetalleOperando
{
    public string Etiqueta { get; init; } = "";
    public string Cuenta { get; init; } = "";
    public decimal Valor { get; init; }
    public int Registros { get; init; }
    /// <summary>Saldo desglosado (cierres/ordinarios) cuando procede.</summary>
    public ResultadoSaldo? Saldo { get; init; }
}

/// <summary>Resultado de evaluar un KPI en un período.</summary>
public sealed class ResultadoKpi
{
    public decimal? Valor { get; init; }
    public decimal? ValorAnterior { get; init; }
    public decimal? VariacionAbsoluta => Valor is { } v && ValorAnterior is { } a ? v - a : null;
    public decimal? VariacionPorcentual => Valor is { } v && ValorAnterior is { } a && a != 0m ? (v - a) / Math.Abs(a) * 100m : null;
    public List<(int Mes, decimal? Valor, int Registros, bool MesConDatos)>? Serie { get; init; }
    public string? Error { get; init; }
    /// <summary>Registros originales agregados que intervienen en el valor del período (trazabilidad, MISIÓN 015).</summary>
    public int RegistrosConsiderados { get; init; }
}

// ═════════════════════════════════════════════════════════════════════════════
// Evaluador: aplica las reglas del MotorSaldos según el tipo de cada componente.
// ═════════════════════════════════════════════════════════════════════════════
public sealed class EvaluadorComponentes
{
    private readonly AccountingClassificationEngine _clasificador;
    private readonly MotorSaldos _motor;

    public EvaluadorComponentes(AccountingClassificationEngine? clasificador = null)
    {
        _clasificador = clasificador ?? new AccountingClassificationEngine();
        _motor = new MotorSaldos(_clasificador);
    }

    /// <summary>Evalúa un KPI: usa la regla de saldos del TIPO contable de su cuenta (misión §5).</summary>
    public ResultadoKpi EvaluarKpi(ComponenteAnalitico c, DatosContables datos, int ejercicio, int mes)
    {
        if (c.Tipo != TipoComponente.Kpi || c.CuentaKpi is null)
            return new ResultadoKpi { Error = "El componente no es un KPI configurado." };
        var sel = c.CuentaKpi;
        // el KPI mide la CUENTA/prefijo con la regla de su tipo contable (misión §5):
        // con «todas las subcuentas» agrega todo el subárbol del prefijo.
        var cuenta = sel.Prefijo.Trim();
        var exacto = !sel.TodasLasSubcuentas;
        var actual = _motor.Saldo(datos, cuenta, ejercicio, mes, exacto);
        var anterior = mes > 1 ? _motor.Saldo(datos, cuenta, ejercicio, mes - 1, exacto)
                        : _motor.Saldo(datos, cuenta, ejercicio - 1, 12, exacto);
        // MISIÓN 015: la serie respeta el mismo selector que el valor (antes ignoraba «exacto» y mezclaba
        // el valor de la cuenta con la serie de todas sus subcuentas). Y sin registros no hay valor: no se
        // fabrica un 0,00 para una cuenta/prefijo sin datos en la base.
        var serie = _motor.SerieMensual(datos, cuenta, ejercicio, exacto)
            .Select(t => (t.Mes, t.Valor, t.Registros, t.MesConDatosEnLaFuente))
            .ToList();
        return new ResultadoKpi
        {
            Valor = actual.RegistrosConsiderados == 0 ? null : actual.Valor,
            ValorAnterior = anterior.RegistrosConsiderados == 0 ? null : anterior.Valor,
            Serie = serie,
            RegistrosConsiderados = actual.RegistrosConsiderados,
        };
    }

    /// <summary>Evalúa un cuadre AGREGADO: Σ(signo · valor del selector) = 0 dentro de la tolerancia.</summary>
    public ResultadoCuadre EvaluarCuadre(ComponenteAnalitico c, DatosContables datos, int ejercicio, int mes, EstadoPeriodo estadoPeriodo = EstadoPeriodo.Desconocido, EstadoPeriodo? estadoAnual = null)
    {
        if (c.Tipo != TipoComponente.Cuadre || c.Expresion is not { Count: > 0 })
            return new ResultadoCuadre { Estado = EstadoCuadre.ErrorCalculo, Error = "El componente no es un cuadre con expresión." };
        // MISIÓN 015: la frecuencia configurada se aplica (antes «Al cierre del año» se evaluaba en cualquier mes).
        if (c.Frecuencia == FrecuenciaEvaluacion.AlCierreDelAnio && mes < 12)
            return new ResultadoCuadre { Estado = EstadoCuadre.NoAplicable, Error = "Cuadre de cierre anual: se evalúa en diciembre.", Detalle = new List<DetalleOperando>() };
        // MISIÓN 015.1 §6.1: un control ANUAL se dictamina con el estado del CIERRE ANUAL declarado para el ejercicio
        // (nunca con el del mes de diciembre ni con el del período consultado).
        if (c.Frecuencia == FrecuenciaEvaluacion.AlCierreDelAnio && estadoAnual is { } anual) estadoPeriodo = anual;
        try
        {
            decimal total = 0m;
            var detalle = new List<DetalleOperando>();
            foreach (var op in c.Expresion)
            {
                var v = ValorSelector(op.Selector, datos, ejercicio, mes);
                total += op.Signo * v.Valor;
                detalle.Add(new DetalleOperando
                {
                    Etiqueta = op.Etiqueta ?? (op.Selector.Prefijo + (op.Selector.TodasLasSubcuentas ? "*" : "")),
                    Cuenta = op.Selector.Prefijo,
                    Valor = v.Valor,
                    Registros = v.RegistrosConsiderados,
                    Saldo = v,
                });
            }
            // MISIÓN 015: si ALGÚN operando no tiene registros, la relación no puede evaluarse — antes se
            // trataba ese operando como 0 y se informaba «Cumple» o «Incumple» con un dato inexistente.
            var estado = detalle.Any(d => d.Registros == 0)
                ? EstadoCuadre.DatosInsuficientes
                : PeriodoContable.Clasificar(total, c.Tolerancia, estadoPeriodo); // MISIÓN 015.1: dictamen según el estado del período
            return new ResultadoCuadre
            {
                Estado = estado,
                EstadoPeriodo = estadoPeriodo,
                Diferencia = total,
                Esperado = 0m,
                Obtenido = total,
                Detalle = detalle,
            };
        }
        catch (Exception ex)
        {
            return new ResultadoCuadre { Estado = EstadoCuadre.ErrorCalculo, Error = ex.Message };
        }
    }

    /// <summary>MISIÓN §7.2 — evaluación INDIVIDUAL por cuenta general dentro del rango.
    /// Cada cuenta se evalúa por separado: si 731 cumple y 725 incumple, ambos
    /// resultados se devuelven separados (jamás una suma global).</summary>
    public List<(string Cuenta, ResultadoCuadre Resultado)> EvaluarCuadreIndividual(
        ComponenteAnalitico c, DatosContables datos, int ejercicio, int mes, EstadoPeriodo estadoPeriodo = EstadoPeriodo.Desconocido, EstadoPeriodo? estadoAnual = null)
    {
        var resultados = new List<(string, ResultadoCuadre)>();
        if (c.Frecuencia == FrecuenciaEvaluacion.AlCierreDelAnio && mes < 12)
        {
            resultados.Add(("", new ResultadoCuadre { Estado = EstadoCuadre.NoAplicable, Error = "Cuadre de cierre anual: se evalúa en diciembre." }));
            return resultados;
        }
        if (c.Frecuencia == FrecuenciaEvaluacion.AlCierreDelAnio && estadoAnual is { } anual) estadoPeriodo = anual; // MISIÓN 015.1 §6.1
        if (c.RangoDesde is null || c.RangoHasta is null)
        {
            resultados.Add(("", new ResultadoCuadre { Estado = EstadoCuadre.NoAplicable, Error = "Cuadre individual sin rango configurado." }));
            return resultados;
        }
        // cuentas generales presentes en los datos dentro del rango (de la FUENTE, no inventadas)
        var presentes = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var m in datos.Movimientos)
        {
            var g = m.Cuenta.Trim();
            if (g.Length >= 3) g = g[..3];
            if (string.CompareOrdinal(g, c.RangoDesde) >= 0 && string.CompareOrdinal(g, c.RangoHasta) <= 0)
                presentes.Add(g);
        }
        foreach (var cuenta in presentes)
        {
            // regla confirmada (misión §7.2): saldo de la cuenta al cierre del mes = Σ de sus subcuentas.
            // Se calcula con la regla del motor según el TIPO contable de la cuenta.
            var saldo = _motor.Saldo(datos, cuenta, ejercicio, mes);
            var estado = saldo.RegistrosConsiderados == 0
                ? EstadoCuadre.DatosInsuficientes
                : PeriodoContable.Clasificar(saldo.Valor, c.Tolerancia, estadoPeriodo); // MISIÓN 015.1
            resultados.Add((cuenta, new ResultadoCuadre
            {
                Estado = estado,
                EstadoPeriodo = estadoPeriodo,
                Diferencia = saldo.Valor,
                Esperado = 0m,
                Obtenido = saldo.Valor,
                Detalle = new List<DetalleOperando>
                {
                    new() { Etiqueta = $"Cuenta {cuenta}", Cuenta = cuenta, Valor = saldo.Valor, Registros = saldo.RegistrosConsiderados, Saldo = saldo },
                },
            }));
        }
        return resultados;
    }

    private ResultadoSaldo ValorSelector(SelectorCuenta sel, DatosContables datos, int ejercicio, int mes)
    {
        // Misión §6.2: el selector agrega por CUENTA GENERAL bajo el prefijo, aplicando
        // la regla del TIPO contable de cada una (misión §5) — cada registro UNA sola vez.
        decimal total = 0m;
        int registros = 0;
        decimal cierres = 0m, ordinarios = 0m;
        var prefijo = sel.Prefijo.Trim();
        if (!sel.TodasLasSubcuentas)
        {
            // Selector EXACTO: la regla del motor para el TIPO de esa cuenta al mes de corte (MISIÓN 015, P1).
            // La versión anterior sumaba todas las filas del ejercicio — incluidos el cierre de ejercicio y los
            // meses posteriores al corte — lo que hacía que un cuadre [900] − [810] cumpliera siempre por
            // cancelación de cierres y quebrantaba la regla 5.3 (excluir el cierre).
            var s = _motor.Saldo(datos, prefijo, ejercicio, mes, exacto: true);
            return new ResultadoSaldo { Valor = s.Valor, CierresAnteriores = s.CierresAnteriores, OrdinariosDelEjercicio = s.OrdinariosDelEjercicio, RegistrosConsiderados = s.RegistrosConsiderados };
        }
        var generales = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var m in datos.De(prefijo))
            generales.Add(m.Cuenta.Trim() is { Length: >= 3 } c ? c[..3] : m.Cuenta.Trim());
        foreach (var g in generales)
        {
            var s = _motor.Saldo(datos, g, ejercicio, mes);
            total += s.Valor; cierres += s.CierresAnteriores; ordinarios += s.OrdinariosDelEjercicio;
            registros += s.RegistrosConsiderados;
        }
        return new ResultadoSaldo { Valor = total, CierresAnteriores = cierres, OrdinariosDelEjercicio = ordinarios, RegistrosConsiderados = registros };
    }
}

// ═════════════════════════════════════════════════════════════════════════════
// Catálogo con persistencia JSON versionada + plantillas predefinidas (misión §7).
// ═════════════════════════════════════════════════════════════════════════════
public sealed class CatalogoComponentes
{
    internal static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly string _directorio;
    private readonly List<ComponenteAnalitico> _sistema;
    /// <summary>Archivos ignorados por la última operación de listado/carga y el motivo (MISIÓN 015: los errores
    /// de persistencia son visibles; antes un componente ilegible o de otro esquema desaparecía sin rastro).</summary>
    public List<string> ArchivosIgnorados { get; } = new();

    /// <summary>Identificador seguro para construir rutas (sin separadores ni «..»).</summary>
    internal static bool IdSeguro(string? id) =>
        !string.IsNullOrEmpty(id) && id.Length <= 64 && id.All(c => char.IsAsciiLetterOrDigit(c) || c == '-' || c == '_');

    /// <summary>Prefijo de cuenta utilizable por los selectores: letras, dígitos y espacios (los códigos de la
    /// fuente pueden llevar espacios internos). Rechaza los metacaracteres de LIKE/SQL («%», «_», «[», comillas):
    /// un prefijo ambiguo nunca debe ampliar silenciosamente la selección (misión §6.2 / prueba H).</summary>
    internal static bool PrefijoSeguro(string? prefijo)
    {
        var t = prefijo?.Trim() ?? "";
        return t.Length > 0 && t.Length <= 40 && t.All(c => char.IsAsciiLetterOrDigit(c) || c == ' ');
    }

    public CatalogoComponentes(string? directorio = null)
    {
        _directorio = directorio ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DataExtractor", "Componentes");
        _sistema = PlantillasSistema();
    }

    /// <summary>Plantillas del sistema (misión §7.1–7.5) — viven en el código, protegidas.</summary>
    public static List<ComponenteAnalitico> PlantillasSistema() => new()
    {
        new()
        {
            Id = "cuadre-memorandum", EsSistema = true, Tipo = TipoComponente.Cuadre,
            Nombre = "Cuadre general de cuentas de memorándum",
            Descripcion = "SUM(todas las cuentas cuyo código comienza por 0) = 0. Evaluación mensual con detalle por cuenta y subcuenta (misión §7.1).",
            Expresion = new List<OperandoCuadre> { new() { Signo = 1, Etiqueta = "Memorándum (0*)", Selector = new SelectorCuenta { Prefijo = "0", TodasLasSubcuentas = true } } },
            Tolerancia = 0m, Frecuencia = FrecuenciaEvaluacion.Mensual, Severidad = SeveridadCuadre.Advertencia,
        },
        new()
        {
            Id = "cuadre-710-799", EsSistema = true, Tipo = TipoComponente.Cuadre,
            Nombre = "Control de saldo mensual de cuentas 710–799",
            Descripcion = "Cada cuenta general entre 710 y 799 debe tener saldo cero al cierre de cada mes (suma de sus subcuentas), evaluada INDIVIDUALMENTE (misión §7.2: nunca una suma global).",
            ModoCuentaIndividual = true, RangoDesde = "710", RangoHasta = "799",
            Tolerancia = 0m, Frecuencia = FrecuenciaEvaluacion.Mensual, Severidad = SeveridadCuadre.Critica,
        },
        new()
        {
            Id = "kpi-900", EsSistema = true, Tipo = TipoComponente.Kpi,
            Nombre = "Evolución de cuenta 900",
            Descripcion = "Resultado acumulado y evolución mensual de la 900 con la regla de nominales (ordinarios del ejercicio, sin cierre, signos originales — misión §7.3).",
            CuentaKpi = new SelectorCuenta { Prefijo = "900", TodasLasSubcuentas = true },
            Visual = "tarjeta-variacion",
        },
        new()
        {
            Id = "kpi-reales", EsSistema = true, Tipo = TipoComponente.Kpi,
            Nombre = "Evolución de saldos reales",
            Descripcion = "Saldo histórico (cierres anteriores + ordinarios del ejercicio) de cuentas reales 1–7, navegable por jerarquía (misión §7.4).",
            CuentaKpi = new SelectorCuenta { Prefijo = "1", TodasLasSubcuentas = true },
            Visual = "linea",
        },
        new()
        {
            Id = "kpi-nominales", EsSistema = true, Tipo = TipoComponente.Kpi,
            Nombre = "Resultado acumulado de cuentas nominales",
            Descripcion = "Movimientos ordinarios de cuentas 8 y 9 del ejercicio, excluyendo el cierre (misión §7.5).",
            CuentaKpi = new SelectorCuenta { Prefijo = "8", TodasLasSubcuentas = true },
            Visual = "columnas",
        },
    };

    /// <summary>Copia defensiva de una plantilla del sistema: quien la recibe puede marcarla, editarla o
    /// desactivarla sin tocar el original protegido (MISIÓN 015: «Desactivar» dejaba la plantilla inactiva
    /// en memoria durante toda la sesión aunque el aviso dijera lo contrario).</summary>
    private ComponenteAnalitico CopiaDeSistema(ComponenteAnalitico s)
    {
        var copia = s.Copiar();
        copia.EsSistema = true;
        return copia;
    }

    public List<ComponenteAnalitico> Listar()
    {
        ArchivosIgnorados.Clear();
        var lista = new List<ComponenteAnalitico>(_sistema.Select(CopiaDeSistema));
        if (Directory.Exists(_directorio))
            foreach (var f in Directory.EnumerateFiles(_directorio, "*.json"))
            {
                var c = LeerSeguro(f);
                if (c != null) lista.Add(c);
            }
        return lista.OrderBy(c => c.Tipo).ThenBy(c => c.Nombre, StringComparer.Ordinal).ToList();
    }

    public ComponenteAnalitico? Cargar(string id)
    {
        var sys = _sistema.FirstOrDefault(c => c.Id == id);
        if (sys != null) return CopiaDeSistema(sys);
        if (!IdSeguro(id) || !Directory.Exists(_directorio)) return null;
        ArchivosIgnorados.Clear();
        return Directory.EnumerateFiles(_directorio, "*.json").Select(LeerSeguro).FirstOrDefault(c => c?.Id == id);
    }

    public void Guardar(ComponenteAnalitico c)
    {
        var error = Validar(c);
        if (error != null) throw new InvalidOperationException(error);
        if (c.EsSistema || _sistema.Any(s => s.Id == c.Id))
            throw new InvalidOperationException("Las plantillas del sistema están protegidas: duplíquela para personalizarla.");
        if (!IdSeguro(c.Id))
            throw new InvalidOperationException("El identificador del componente contiene caracteres no permitidos.");
        Directory.CreateDirectory(_directorio);
        var ruta = Path.Combine(_directorio, c.Id + ".json");
        // Versionado real (MISIÓN 015): cada guardado sobre un componente existente incrementa la versión.
        var anterior = File.Exists(ruta) ? LeerSeguro(ruta) : null;
        c.Version = anterior is null ? 1 : anterior.Version + 1; // una entrada nueva empieza en v1 (también las copias)
        c.UltimaModificacion = DateTimeOffset.Now.ToString("o");
        var envoltorio = new Envoltorio { Esquema = ComponenteAnalitico.EsquemaActual, Componente = c };
        PersistenciaJsonAtomica.WriteAllTextAtomic(ruta, JsonSerializer.Serialize(envoltorio, Json));
    }

    /// <summary>Elimina de forma RECUPERABLE (MISIÓN 015): el archivo se renombra a «.eliminado-<marca de
    /// tiempo>» en lugar de borrarse; el catálogo deja de listararlo. La UI pide confirmación antes.</summary>
    public bool Eliminar(string id)
    {
        if (!IdSeguro(id) || _sistema.Any(s => s.Id == id)) return false;
        var f = Path.Combine(_directorio, id + ".json");
        if (!File.Exists(f)) return false;
        File.Move(f, f + ".eliminado-" + DateTime.Now.ToString("yyyyMMddHHmmssfff"));
        return true;
    }

    /// <summary>Restaura una plantilla original: devuelve la definición del sistema intacta (copia).</summary>
    public ComponenteAnalitico? RestaurarPlantilla(string id) => _sistema.FirstOrDefault(s => s.Id == id) is { } s ? CopiaDeSistema(s) : null;

    /// <summary>Validación del modelo controlado (misión §6.2: sin SQL ni código arbitrario).</summary>
    internal static string? Validar(ComponenteAnalitico c)
    {
        if (string.IsNullOrWhiteSpace(c.Nombre)) return "El componente necesita nombre.";
        if (c.Tipo == TipoComponente.Kpi && (c.CuentaKpi is null || c.CuentaKpi.Prefijo.Trim().Length == 0))
            return "El KPI necesita una cuenta o prefijo.";
        if (c.Tipo == TipoComponente.Kpi && c.CuentaKpi is not null && !PrefijoSeguro(c.CuentaKpi.Prefijo))
            return "El prefijo del KPI solo admite letras, dígitos y espacios (sin %, _, [, comillas).";
        if (c.Tipo == TipoComponente.Cuadre)
        {
            if (c.ModoCuentaIndividual)
            {
                if (string.IsNullOrWhiteSpace(c.RangoDesde) || string.IsNullOrWhiteSpace(c.RangoHasta))
                    return "El cuadre individual necesita rango de cuentas (desde/hasta).";
                if (string.CompareOrdinal(c.RangoDesde, c.RangoHasta) > 0)
                    return "El rango del cuadre individual es invertido.";
                if (!PrefijoSeguro(c.RangoDesde) || !PrefijoSeguro(c.RangoHasta))
                    return "El rango del cuadre individual solo admite letras, dígitos y espacios.";
            }
            else if (c.Expresion is not { Count: > 0 })
                return "El cuadre necesita al menos un operando en su expresión.";
            if (c.Tolerancia < 0) return "La tolerancia no puede ser negativa.";
            foreach (var op in c.Expresion ?? new List<OperandoCuadre>())
            {
                if (op.Selector is null || op.Selector.Prefijo.Trim().Length == 0)
                    return "Cada operando necesita un prefijo de cuenta.";
                if (!PrefijoSeguro(op.Selector.Prefijo))
                    return "El prefijo de un operando solo admite letras, dígitos y espacios (sin %, _, [, comillas).";
                if (op.Signo is not (1 or -1)) return "El signo del operando debe ser +1 o −1.";
            }
        }
        return null;
    }

    private sealed class Envoltorio
    {
        public int Esquema { get; set; } = ComponenteAnalitico.EsquemaActual;
        public ComponenteAnalitico Componente { get; set; } = new();
    }

    private ComponenteAnalitico? LeerSeguro(string archivo)
    {
        try
        {
            var env = JsonSerializer.Deserialize<Envoltorio>(File.ReadAllText(archivo), Json);
            if (env?.Componente == null) { ArchivosIgnorados.Add($"{Path.GetFileName(archivo)}: sin componente"); return null; }
            if (env.Esquema < 1 || env.Esquema > ComponenteAnalitico.EsquemaActual)
            {
                // Esquema de OTRA versión: no se interpreta ni se renombra (pertenece a una versión distinta).
                ArchivosIgnorados.Add($"{Path.GetFileName(archivo)}: esquema {env.Esquema} no soportado (esta versión: {ComponenteAnalitico.EsquemaActual})");
                return null;
            }
            var motivo = Validar(env.Componente);
            if (motivo != null)
            {
                // Contenido legible pero inválido: se aparta como los dañados y se informa del motivo.
                ArchivosIgnorados.Add($"{Path.GetFileName(archivo)}: {motivo}");
                Apartar(archivo);
                return null;
            }
            if (!IdSeguro(env.Componente.Id))
            {
                ArchivosIgnorados.Add($"{Path.GetFileName(archivo)}: identificador no permitido");
                Apartar(archivo);
                return null;
            }
            env.Componente.EsSistema = false;
            return env.Componente;
        }
        catch (Exception ex)
        {
            ArchivosIgnorados.Add($"{Path.GetFileName(archivo)}: ilegible ({ex.GetType().Name})");
            Apartar(archivo);
            return null;
        }
    }

    private static void Apartar(string archivo)
    {
        try
        {
            var destino = archivo + ".invalido-" + DateTime.Now.ToString("yyyyMMddHHmmssfff");
            if (!File.Exists(destino)) File.Move(archivo, destino);
        }
        catch { /* sin permisos: se ignora y no se lista */ }
    }
}
