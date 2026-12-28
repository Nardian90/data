using System;
using System.Collections.Generic;
using System.Linq;

namespace DataExtractor.Core.Contabilidad;

// ═════════════════════════════════════════════════════════════════════════════
// MISIÓN 014 §5 — MOTOR DE CÁLCULO DE SALDOS (reglas confirmadas por el usuario).
// Trabaja sobre MovimientoContable (origen SQL o sintético) ya clasificados.
//
// Semántica verificada en la base real (inspección 014, evidencia en el informe):
//   cierre(N) = −Σ ordinarios(N)  — la fila «Cierre de Ejercicio» del año N es
//   el asiento que ANULA los movimientos ordinarios de ese año. Con la regla
//   5.1 (cierres anteriores + ordinarios del ejercicio) los totales resultan
//   exactamente los que el usuario validó en Excel.
//
// EL INICIO HISTÓRICO NO ES FIJO (misión §5.1): se determina dinámicamente del
// mínimo ejercicio con registros disponibles y puede corregirse por configuración.
// Los SIGNOS ORIGINALES se conservan siempre (misión §3.1/§5.2).
// ═════════════════════════════════════════════════════════════════════════════

/// <summary>Datos contables en memoria: todos los movimientos agregados por (cuenta, año, mes, cierre) —
/// una única fuente compartida por KPI, cuadres, jerarquía y drill-down (misión §13: reutilización).</summary>
public sealed class DatosContables
{
    public required IReadOnlyList<MovimientoContable> Movimientos { get; init; }
    /// <summary>Inicio histórico detectado (mínimo ejercicio con registros).</summary>
    public int InicioHistorico { get; init; }
    /// <summary>Corrección configurable del inicio histórico (misión §5.1: el usuario puede fijarlo).</summary>
    public int? InicioHistoricoConfigurado { get; set; }
    public int InicioEfectivo => InicioHistoricoConfigurado ?? InicioHistorico;
    /// <summary>Filas de la fuente que el cargador no pudo interpretar (año no numérico, cuenta NULL). En la base
    /// real es 0; si no lo es, la UI debe avisar: el modelo NO las contiene (MISIÓN 015).</summary>
    public int RegistrosIgnorados { get; init; }

    public static DatosContables Vacio { get; } = new() { Movimientos = Array.Empty<MovimientoContable>(), InicioHistorico = 0 };

    public IEnumerable<MovimientoContable> De(string? prefijoCuenta, bool exacto = false)
    {
        if (prefijoCuenta is { Length: 0 } || (prefijoCuenta is not null && string.IsNullOrWhiteSpace(prefijoCuenta)))
            throw new ArgumentException("El prefijo de cuenta no puede estar vacío (null = todos los movimientos).", nameof(prefijoCuenta));
        foreach (var m in Movimientos)
        {
            if (prefijoCuenta is { Length: > 0 })
            {
                var c = m.Cuenta.Trim();
                if (exacto ? c != prefijoCuenta : !c.StartsWith(prefijoCuenta, StringComparison.Ordinal)) continue;
            }
            yield return m;
        }
    }
}

/// <summary>Saldo calculado con su trazabilidad (misión §16: resultado trazable a registros).</summary>
public sealed class ResultadoSaldo
{
    public decimal Valor { get; init; }
    /// <summary>Componentes del cálculo (cierres anteriores / ordinarios del ejercicio) para auditoría.</summary>
    public decimal CierresAnteriores { get; init; }
    public decimal OrdinariosDelEjercicio { get; init; }
    public int RegistrosConsiderados { get; init; }
}

/// <summary>
/// Motor de cálculo (misión §5). REGLA 5.1 (reales 1–7):
///   Saldo(Y, M) = Σ cierres(años &lt; Y) + Σ ordinarios(año Y, mes ≤ M).
/// REGLA 5.2 (nominales 8–9): Acumulado(Y, M) = Σ ordinarios(Y, 1..M), EXCLUYendo cierres.
/// REGLA 5.3 (memorándum 0): neto = Σ todo (configurable como cuadre con tolerancia).
/// </summary>
public sealed class MotorSaldos
{
    private readonly AccountingClassificationEngine _clasificador;

    public MotorSaldos(AccountingClassificationEngine? clasificador = null)
    {
        _clasificador = clasificador ?? new AccountingClassificationEngine();
    }

    /// <summary>Aplica la regla correcta según el tipo de la cuenta (misión §5).</summary>
    public ResultadoSaldo Saldo(DatosContables datos, string cuenta, int ejercicio, int mes, bool exacto = false)
    {
        var tipo = _clasificador.Clasificar(cuenta).Tipo;
        return tipo switch
        {
            TipoCuenta.Nominal => AcumuladoNominal(datos, cuenta, ejercicio, mes, exacto),
            _ => SaldoReal(datos, cuenta, ejercicio, mes, exacto), // reales, memorándum y cierre usan el histórico
        };
    }

    /// <summary>
    /// REGLA 5.1 — saldos de cuentas reales (1–7) a una fecha (misión §5.1):
    /// cierres históricos ANTERIORES al ejercicio consultado + movimientos
    /// ordinarios del ejercicio hasta el mes seleccionado.
    /// El inicio histórico es dinámico: los cierres se toman desde el primer
    /// ejercicio disponible de los DATOS (o del configurado), nunca de un año fijo.
    /// </summary>
    public ResultadoSaldo SaldoReal(DatosContables datos, string cuenta, int ejercicio, int mes, bool exacto = false)
    {
        decimal cierres = 0m, ordinarios = 0m;
        int registros = 0;
        var inicio = datos.InicioEfectivo;
        foreach (var m in datos.De(cuenta, exacto))
        {
            if (m.Ejercicio >= inicio && m.Ejercicio < ejercicio && m.EsCierre)
            {
                cierres += m.Importe; registros++;
            }
            else if (m.Ejercicio == ejercicio && !m.EsCierre && m.Mes <= mes)
            {
                ordinarios += m.Importe; registros++;
            }
        }
        return new ResultadoSaldo { Valor = cierres + ordinarios, CierresAnteriores = cierres, OrdinariosDelEjercicio = ordinarios, RegistrosConsiderados = registros };
    }

    /// <summary>
    /// REGLA 5.2 — acumulado de cuentas nominales (8–9): movimientos ordinarios del
    /// ejercicio desde enero hasta el mes seleccionado, EXCLUYENDO «Cierre de
    /// Ejercicio» (misión §5.2). Los signos originales se conservan.
    /// </summary>
    public ResultadoSaldo AcumuladoNominal(DatosContables datos, string cuenta, int ejercicio, int mes, bool exacto = false)
    {
        decimal total = 0m;
        int registros = 0;
        foreach (var m in datos.De(cuenta, exacto))
        {
            if (m.Ejercicio == ejercicio && !m.EsCierre && m.Mes <= mes)
            {
                total += m.Importe; registros++;
            }
        }
        return new ResultadoSaldo { Valor = total, OrdinariosDelEjercicio = total, RegistrosConsiderados = registros };
    }

    /// <summary>REGLA 5.3 — neto de memorándum: Σ de todos los importes de cuentas 0xx (configurable
    /// como cuadre con tolerancia a través del catálogo de componentes, misión §6.2).</summary>
    public ResultadoSaldo NetoMemorandum(DatosContables datos, int ejercicio, int? mes)
    {
        decimal total = 0m;
        int registros = 0;
        foreach (var m in datos.Movimientos)
        {
            var t = _clasificador.Clasificar(m.Cuenta).Tipo;
            if (t != TipoCuenta.Memorandum) continue;
            // A un mes de corte dado, lo posterior al corte no entra: los movimientos ordinarios de meses
            // posteriores NI el cierre del ejercicio (que se registra con Mes = 12). MISIÓN 015: antes el
            // cierre del ejercicio consultado se incluía para cualquier mes.
            // Un corte (ejercicio, mes) también excluye los movimientos de ejercicios POSTERIORES al corte
            // (antes solo recortaba dentro del ejercicio consultado: al pedir 2025/05 con 2026 cargado, el
            // neto de memorándum incluía los movimientos de 2026).
            if (mes.HasValue && (m.Ejercicio > ejercicio || (m.Ejercicio == ejercicio && m.Mes > mes.Value))) continue;
            total += m.Importe; registros++;
        }
        return new ResultadoSaldo { Valor = total, RegistrosConsiderados = registros };
    }

    /// <summary>Serie mensual de una cuenta con la regla de su tipo: para cada mes 1..12 el saldo
    /// acumulado a ese mes (reales) o el acumulado del ejercicio (nominales). Meses sin datos se
    /// marcan como ausentes (misión 012 §26: nunca ceros fabricados).</summary>
    public List<(int Mes, decimal? Valor, int Registros, bool MesConDatosEnLaFuente)> SerieMensual(
        DatosContables datos, string cuenta, int ejercicio, bool exacto = false)
    {
        var tipo = _clasificador.Clasificar(cuenta).Tipo;
        var porMes = new Dictionary<int, (decimal importe, int registros)>();
        int maxMesFuente = 0;
        foreach (var m in datos.De(cuenta, exacto))
        {
            if (m.Ejercicio != ejercicio || m.EsCierre) continue;
            if (tipo == TipoCuenta.Nominal)
            {
                porMes.TryGetValue(m.Mes, out var v);
                porMes[m.Mes] = (v.importe + m.Importe, v.registros + 1);
            }
            else
            {
                // reales: solo marcamos la PRESENCIA del mes; el valor acumulado se calcula
                // con SaldoReal (cierres anteriores + ordinarios hasta el mes)
                porMes[m.Mes] = (0m, 1);
            }
            maxMesFuente = Math.Max(maxMesFuente, m.Mes);
        }
        var resultado = new List<(int, decimal?, int, bool)>();
        for (var mes = 1; mes <= 12; mes++)
        {
            var tiene = porMes.ContainsKey(mes);
            if (tipo == TipoCuenta.Nominal)
            {
                decimal? v = null; int n = 0;
                if (tiene) { v = Enumerable.Range(1, mes).Sum(mm => porMes.TryGetValue(mm, out var x) ? x.importe : 0m); n = Enumerable.Range(1, mes).Sum(mm => porMes.TryGetValue(mm, out var x) ? x.registros : 0); }
                resultado.Add((mes, v, n, tiene));
            }
            else
            {
                if (tiene)
                {
                    var s = SaldoReal(datos, cuenta, ejercicio, mes, exacto);
                    resultado.Add((mes, s.Valor, s.RegistrosConsiderados, true));
                }
                else resultado.Add((mes, null, 0, mes <= maxMesFuente));
            }
        }
        return resultado;
    }
}
