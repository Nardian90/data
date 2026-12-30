using System;
using System.Collections.Generic;
using System.Linq;

namespace DataExtractor.Core.Contabilidad;

// ═════════════════════════════════════════════════════════════════════════════
// MISIÓN 014 §4 — CONSTRUCCIÓN DE LA JERARQUÍA CONTABLE
// La vista dbo.AsaldoCtacentro aporta códigos INTEGRALES de longitud variable
// (medido en la base real: 3 a 20 dígitos, con espacios finales en algunos
// códigos). Las cuentas padre NO existen como registros: se construyen como
// NODOS VIRTUALES agregando sus descendientes.
//
// REGLA CRÍTICA (misión §4): una cuenta padre calculada nunca se suma de nuevo
// a sus subcuentas en un total general. La agregación opera SOBRE los registros
// originales una única vez: los totales se calculan desde las hojas.
// ═════════════════════════════════════════════════════════════════════════════

/// <summary>Nodo de la jerarquía contable (real si tiene registros propios; virtual si es agregado de descendientes).</summary>
public sealed class NodoJerarquia
{
    public required string Codigo { get; init; }
    /// <summary>Cuenta general de 3 dígitos (raíz del subárbol).</summary>
    public required string CuentaGeneral { get; init; }
    public string? Descripcion { get; init; }
    public bool EsVirtual => RegistrosPropios == 0 && Hijos.Count > 0;
    /// <summary>Código que existe como registro Y tiene descendientes (padre y hoja a la vez): sus registros
    /// propios se suman una sola vez, en este nodo (MISIÓN 015).</summary>
    public bool EsPadreYHoja => RegistrosPropios > 0 && Hijos.Count > 0;
    /// <summary>Registros ORIGINALES colgando exactamente de este código (no de sus hijos).</summary>
    public int RegistrosPropios { get; internal set; }
    /// <summary>Importe agregado de los registros propios (se usa solo en el nivel hoja; los padres agregan descendientes).</summary>
    public decimal ImportePropio { get; internal set; }
    public List<NodoJerarquia> Hijos { get; } = new();
    public NodoJerarquia? Padre { get; internal set; }
    public int Profundidad { get; internal set; }
}

/// <summary>Registro contable mínimo que alimenta la jerarquía (origen SQL o sintético).</summary>
public sealed class MovimientoContable
{
    public required string Cuenta { get; init; }          // código integral (texto)
    public int Ejercicio { get; init; }
    public int Mes { get; init; }                          // 1–12 (Cierre de Ejercicio = 12 en la fuente)
    public bool EsCierre { get; init; }                    // Mes == 'Cierre de Ejercicio'
    public decimal Importe { get; init; }                  // SIGNO ORIGINAL conservado
    public string? CentroCosto { get; init; }
    public string? Moneda { get; init; }
}

/// <summary>
/// Constructor de la jerarquía (misión §4). Estrategia de niveles:
///  · Nivel 0: cuenta general (primeros 3 caracteres del código integral).
///  · Hoja: código integral completo.
///  · Niveles intermedios: CONFIGURABLES por la empresa (máscaras de longitud
///    del sufijo); por defecto no se crean niveles intermedios inventados —
///    solo los que los datos justifican (códigos que son prefijo exacto de otros).
/// No asume longitud fija: los niveles se derivan del sufijo real de cada código.
/// </summary>
public sealed class ConstructorJerarquia
{
    /// <summary>Longitudes de sufijo para niveles intermedios opcionales (p. ej. {1, 2} crearía
    /// 700 → 7000 → 70000 → 7000020). Vacío = solo general + hoja. Configuración empresarial.</summary>
    public IReadOnlyList<int> NivelesIntermedios { get; set; } = Array.Empty<int>();

    /// <summary>Raíces (cuentas generales) del último árbol construido.</summary>
    public List<NodoJerarquia> Raices { get; private set; } = new();
    /// <summary>Índice de TODOS los nodos por código (navegación directa, misión §4.7).</summary>
    public Dictionary<string, NodoJerarquia> Nodos { get; private set; } = new(StringComparer.Ordinal);

    /// <summary>Construye el árbol para un conjunto de movimientos (misión §4.1–4.6).</summary>
    public List<NodoJerarquia> Construir(IEnumerable<MovimientoContable> movimientos)
    {
        // 1) por cada código integral: registra el importe agregado de SUS registros (una sola vez)
        var porCodigo = new Dictionary<string, (decimal importe, int registros)>(StringComparer.Ordinal);
        foreach (var m in movimientos)
        {
            var c = m.Cuenta.Trim();
            if (!porCodigo.TryGetValue(c, out var v)) porCodigo[c] = (m.Importe, 1);
            else porCodigo[c] = (v.importe + m.Importe, v.registros + 1);
        }

        // 2) árbol por inserción de rutas: general → [niveles intermedios] → hoja
        var raices = new Dictionary<string, NodoJerarquia>(StringComparer.Ordinal);
        var todos = new Dictionary<string, NodoJerarquia>(StringComparer.Ordinal);
        foreach (var (codigo, (importe, registros)) in porCodigo)
        {
            var general = codigo.Length >= 3 ? codigo[..3] : codigo;
            var raiz = ObtenerOCrear(raices, general, general, null, 0);
            todos[raiz.Codigo] = raiz;
            var nodo = raiz;
            var prefijo = general;
            foreach (var nivel in NivelesIntermedios)
            {
                if (codigo.Length < prefijo.Length + nivel) break;
                prefijo = codigo[..(prefijo.Length + nivel)];
                if (prefijo == codigo) break; // el propio código ES este nivel: se completa abajo
                nodo = ObtenerOCrearEn(nodo, prefijo, general);
            }
            // hoja: el código integral completo. Si coincide con un nodo ya existente
            // (p. ej. código de 3 dígitos == su propia cuenta general), su importe
            // queda en ese nodo como registros propios.
            var hoja = nodo.Hijos.FirstOrDefault(h => h.Codigo == codigo);
            if (hoja == null)
            {
                if (nodo.Codigo == codigo) hoja = nodo;
                else
                {
                    hoja = Crear(codigo, general);
                    hoja.Padre = nodo;
                    hoja.Profundidad = nodo.Profundidad + 1;
                    nodo.Hijos.Add(hoja);
                }
            }
            hoja.ImportePropio += importe;      // el importe vive SOLO en la hoja (registro original)
            hoja.RegistrosPropios += registros; // los padres agregan, nunca vuelven a sumar
        }

        Raices = raices.Values.OrderBy(r => r.Codigo, StringComparer.Ordinal).ToList();
        // índice completo: raíces, niveles intermedios y hojas (recorrido del árbol real)
        Nodos = new Dictionary<string, NodoJerarquia>(StringComparer.Ordinal);
        foreach (var r in Raices) Indexar(r, Nodos);
        return Raices;
    }

    private static void Indexar(NodoJerarquia nodo, Dictionary<string, NodoJerarquia> indice)
    {
        indice[nodo.Codigo] = nodo;
        foreach (var h in nodo.Hijos) Indexar(h, indice);
    }

    private static NodoJerarquia Crear(string codigo, string general) => new()
    {
        Codigo = codigo,
        CuentaGeneral = general,
    };

    private static NodoJerarquia ObtenerOCrear(Dictionary<string, NodoJerarquia> raices, string codigo, string general, NodoJerarquia? padre, int profundidad)
    {
        if (!raices.TryGetValue(codigo, out var n))
        {
            n = Crear(codigo, general);
            raices[codigo] = n;
        }
        return n;
    }

    private static NodoJerarquia ObtenerOCrearEn(NodoJerarquia padre, string codigo, string general)
    {
        var n = padre.Hijos.FirstOrDefault(h => h.Codigo == codigo);
        if (n == null)
        {
            n = Crear(codigo, general);
            n.Padre = padre;
            n.Profundidad = padre.Profundidad + 1;
            padre.Hijos.Add(n);
        }
        return n;
    }
}

/// <summary>Navegación jerárquica (misión §4.7: desde la cuenta general hasta el último nivel).</summary>
public static class NavegacionJerarquia
{
    /// <summary>Importe agregado de un nodo: sus registros PROPIOS (si el código existe físicamente como
    /// registro) más la agregación de sus descendientes. Cada registro original entra UNA sola vez.
    /// MISIÓN 015 (hallazgo P1): la versión anterior devolvía solo la suma de los hijos cuando el nodo
    /// tenía hijos, descartando los registros propios de un código que es a la vez padre y hoja
    /// (en la base real: 646, «6991   1» y «6992   1» → 179 registros omitidos).</summary>
    public static decimal Importe(NodoJerarquia nodo)
    {
        decimal t = nodo.ImportePropio;
        foreach (var h in nodo.Hijos) t += Importe(h);
        return t;
    }

    /// <summary>Total general sin doble contabilización: agrega las RAÍCES (cuentas generales),
    /// cuyos valores ya provienen exclusivamente de hojas.</summary>
    public static decimal TotalGeneral(IEnumerable<NodoJerarquia> raices)
    {
        decimal t = 0m;
        foreach (var r in raices) t += Importe(r);
        return t;
    }

    /// <summary>Cuenta el número total de registros originales representados en el árbol.</summary>
    public static int RegistrosTotales(NodoJerarquia nodo)
    {
        int n = nodo.RegistrosPropios;
        foreach (var h in nodo.Hijos) n += RegistrosTotales(h);
        return n;
    }

    /// <summary>Ruta desde la raíz hasta el nodo (para drill-down misión §4.7/§9).</summary>
    public static IEnumerable<NodoJerarquia> Ruta(NodoJerarquia nodo)
    {
        var pila = new Stack<NodoJerarquia>();
        var actual = nodo;
        while (actual != null) { pila.Push(actual); actual = actual.Padre!; }
        while (pila.Count > 0) yield return pila.Pop();
    }

    /// <summary>Busca un nodo por código exacto en el bosque.</summary>
    public static NodoJerarquia? Buscar(IEnumerable<NodoJerarquia> raices, string codigo)
    {
        foreach (var r in raices)
        {
            if (r.Codigo == codigo) return r;
            var hallado = BuscarEn(r, codigo);
            if (hallado != null) return hallado;
        }
        return null;
    }

    private static NodoJerarquia? BuscarEn(NodoJerarquia nodo, string codigo)
    {
        foreach (var h in nodo.Hijos)
        {
            if (h.Codigo == codigo) return h;
            var hallado = BuscarEn(h, codigo);
            if (hallado != null) return hallado;
        }
        return null;
    }
}
