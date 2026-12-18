using DataExtractor.Core.Models;
using DataExtractor.Platform.Application;
using DataExtractor.Platform.Domain;

namespace DataExtractor.Modules.Demo;

/// <summary>
/// Dataset SINTÉTICO determinista del modo Demo (semilla fija 42).
/// Genera Plan + Real coherentes (12 meses × 3 áreas × 6 partidas × 4 subgrupos,
/// casos extremos incluidos y TOTALES que cuadran) y ~500 vales en 12 meses.
/// PROHIBIDO por diseño (spec §3.2): SQL, 02-GE.xlsm, connections.json, DPAPI,
/// credenciales, rutas reales. Todo en memoria; misma salida en cada ejecución.
/// El motor contable REAL (PlanVsRealUseCase) procesa estas filas; aquí NO se
/// calcula ninguna desviación (no se duplica la lógica contable).
/// </summary>
public static class DemoData
{
    // ─────────── aleatoriedad DETERMINISTA entre procesos (REM-001 Fase E) ───────────
    // SplitMix32 con semilla explícita: secuencia idéntica en cualquier proceso y
    // versión (System.Random NO garantiza estabilidad entre versiones; HashCode.Combine
    // es aleatorizado POR PROCESO y jamás fue determinismo real).
    private static uint SplitMix(ref uint state)
    {
        state += 0x9E3779B9u;
        var z = state;
        z ^= z >> 16; z *= 0x21F0AAABu;
        z ^= z >> 15; z *= 0x735A2D97u;
        z ^= z >> 15;
        return z;
    }

    /// <summary>Entero uniforme en [0, maxExclusive) a partir del estado dado.</summary>
    private static int NextInt(ref uint state, int maxExclusive) =>
        (int)(SplitMix(ref state) % (uint)maxExclusive);

    /// <summary>Decimal uniforme en [0,1) con 9 decimales estables.</summary>
    private static decimal NextUnit(ref uint state) =>
        Math.Round(SplitMix(ref state) / 4294967296m, 9, MidpointRounding.AwayFromZero);

    /// <summary>FNV-1a 32 bits (estable entre procesos): hash completo.</summary>
    private static uint FnvFull(string s)
    {
        unchecked
        {
            var h = 2166136261u;
            foreach (var b in System.Text.Encoding.UTF8.GetBytes(s))
            {
                h ^= b;
                h *= 16777619u;
            }
            return h;
        }
    }

    /// <summary>Índice determinista [0,89) de una clave textual (FNV-1a, sin Math.Abs).</summary>
    private static int Idx(string s) => (int)(FnvFull(s) % 89u);

    public const int Semilla = 42;
    public const int AñoBase = 2026;

    /// <summary>Áreas del dataset (nombres de CATCAreas reales como referencia).</summary>
    public static readonly string[] Areas = { "01-Estructura", "02-Producción", "03-Comercial" };

    /// <summary>Partidas contables del dataset.</summary>
    public static readonly string[] Partidas = { "10", "20", "30", "40", "50", "80" };

    /// <summary>Subgrupos del dataset (mismos nombres de BDPlan).</summary>
    public static readonly string[] Subgrupos =
        { "Materias Primas", "Mano de Obra", "Portadores", "Otros Gastos" };

    /// <summary>Almacenes de los vales.</summary>
    public static readonly (string cod, string nombre)[] Almacenes =
        { ("ALM-01", "Almacén Central"), ("ALM-02", "Almacén Producción"), ("ALM-03", "Almacén Comercial") };

    /// <summary>Conceptos de salida (catálogo demo; Extra = tipo doc).</summary>
    public static readonly (int id, string cod, string desc)[] Conceptos =
    {
        (101, "CON-01", "Salida a producción"),
        (102, "CON-02", "Consumo interno"),
        (103, "CON-03", "Traslado entre almacenes"),
        (104, "CON-04", "Baja por deterioro"),
        (105, "CON-05", "Venta minorista"),
    };


    // ─────────── Plan ───────────

    /// <summary>
    /// Plan por (área, partida, subgrupo, mes): importes redondos con estructura
    /// predecible por semilla. TODOS los renglones son PlanInformado=true salvo
    /// los marcados como no informados (celdas vacías del libro real).
    /// </summary>
    public static List<PlanRow> GenerarPlan(int año)
    {
        var filas = new List<PlanRow>();
        foreach (var area in Areas)
        foreach (var partida in Partidas)
        foreach (var subgrupo in Subgrupos)
        {
            // Base mensual del renglón: determinista por combinación.
            var baseMensual = 1_000m + (Idx(area) * 3_700m) + (Idx(partida) * 911m) + (Idx(subgrupo) * 173m);
            for (var mes = 1; mes <= 12; mes++)
            {
                // Variación mensual estacional determinista (sin ruido aleatorio:
                // el Real será quien se desvíe del Plan).
                var estacional = 1m + (mes % 3) * 0.05m;
                // REM-001/A2: dos grupos SIN plan para los casos extremos del cruce:
                // (a) «Otros Gastos»/80 sin planificar en el 2º semestre (celdas vacías
                //     reales ⇒ ausencia de plan, no cero);
                // (b) «Portadores»/50 en 03-Comercial sin plan NUNCA — las filas «solo
                //     Real» de GenerarReal usan esa clave: si el plan la contuviera,
                //     al emparejar el cruce sumarían duplicadas (REM-002 B4 roto).
                var noInformado = (subgrupo == "Otros Gastos" && partida == "80" && mes >= 7)
                               || (subgrupo == "Portadores" && partida == "50" && area == "03-Comercial");
                if (noInformado) continue;
                filas.Add(new PlanRow
                {
                    Area = area,
                    Periodo = new Periodo(año, mes),
                    Partida = partida,
                    Subgrupo = subgrupo,
                    Importe = Money.SinRedondear(Math.Round(baseMensual * estacional, 2, MidpointRounding.AwayFromZero), Moneda.CUP),
                    Key = $"{area} & {partida} & {subgrupo}",
                    PlanInformado = true,
                });
            }
        }
        return filas;
    }

    // ─────────── Real ───────────

    /// <summary>
    /// Real agregado por (Cuenta, CC, Partida, CodSub, Moneda, Mes): inmediato a
    /// partir del PLAN con desviaciones porcentuales REALISTAS y casos extremos:
    /// 60 % ±5 %, 25 % ±20 %, 10 % especiales (0/ausencias/negativos), 5 % extremos.
    /// Cada renglón de Real lleva la CUENTA contable y el CENTRO DE COSTO cuyo
    /// clasificador CC→Área reproduce el área del plan (los totales cuadran porque
    /// el UseCase agrupa por la MISMA clave).
    /// </summary>
    public static List<RealRow> GenerarReal(int año)
    {
        var filas = new List<RealRow>();
        uint rnd = unchecked((uint)Semilla);   // SplitMix32: secuencia idéntica entre procesos
        foreach (var plan in GenerarPlan(año))
        {
            var area = plan.Area;
            var partida = plan.Partida;
            var subgrupo = plan.Subgrupo;
            var mes = plan.Periodo.Mes;

            var cc = CcDe(area);
            var (cuenta, codSub) = CuentaSubDe(partida, subgrupo);
            var importe = plan.Importe.Valor;
            long filasOrigen = 3 + NextInt(ref rnd, 12);

            var tirada = NextInt(ref rnd, 100);
            decimal real;
            if (tirada < 60) real = Desviar(importe, 0.05m);            // ±5 % (marcha normal)
            else if (tirada < 85) real = Desviar(importe, 0.20m);        // ±20 % (moderada)
            else if (tirada < 95)                                        // casos especiales
            {
                var caso = NextInt(ref rnd, 4);
                real = caso switch
                {
                    0 => 0m,                                             // real 0 con plan > 0
                    1 => importe * 1.35m,                                // sobregiro notable
                    2 => -importe * 0.12m,                                // negativo por ajuste/devolución
                    _ => importe,                                         // exacto
                };
            }
            else real = Desviar(importe, 0.85m);                         // extremo

            filas.Add(new RealRow
            {
                Cuenta = cuenta,
                CentroCosto = cc,
                DescCentroCosto = DescCc(cc),
                Partida = partida,
                CodSubelemento = codSub,
                DescSubelemento = subgrupo,
                Moneda = Moneda.CUP,
                Periodo = new Periodo(año, mes),
                Importe = Money.SinRedondear(Math.Round(real, 2, MidpointRounding.AwayFromZero), Moneda.CUP),
                FilasOrigen = filasOrigen,
            });
        }

        // Caso «solo Real» (sin plan): Portadores/50/03-Comercial NO está planificado
        // (excluido en GenerarPlan) pero TIENE real (REM-002 B4). Con CuentaSubDe el
        // clasificador catsubgrupos lo clasifica y el cruce lo reporta como «Real sin
        // plan», no como pendiente de clasificación.
        var (cuentaSR, codSubSR) = CuentaSubDe("50", "Portadores");
        foreach (var mes in Enumerable.Range(1, 12))
            filas.Add(new RealRow
            {
                Cuenta = cuentaSR,
                CentroCosto = CcDe("03-Comercial"),
                DescCentroCosto = DescCc(CcDe("03-Comercial")),
                Partida = "50",
                CodSubelemento = codSubSR,
                DescSubelemento = "Portadores",
                Moneda = Moneda.CUP,
                Periodo = new Periodo(año, mes),
                Importe = Money.SinRedondear(240m + mes * 7m, Moneda.CUP),
                FilasOrigen = 1 + mes % 5,
            });

        // Moneda NO comparable (REM-003 C): una fila en CUC (visible, jamás sumada al plan).
        var (cuentaCuc, codSubCuc) = CuentaSubDe("30", "Mano de Obra");
        filas.Add(new RealRow
        {
            Cuenta = cuentaCuc,
            CentroCosto = CcDe("02-Producción"),
            DescCentroCosto = DescCc(CcDe("02-Producción")),
            Partida = "30",
            CodSubelemento = codSubCuc,
            DescSubelemento = "Mano de Obra",
            Moneda = Moneda.CUC,
            Periodo = new Periodo(año, 6),
            Importe = Money.SinRedondear(1_250m, Moneda.CUC),
            FilasOrigen = 2,
        });

        return filas;
    }

    // ─────────── Vales (≈500 líneas en 12 meses) ───────────

    /// <summary>~500 líneas de vales sintéticas distribuidas en 12 meses del año base.</summary>
    public static List<ValeSalida> GenerarVales(int año)
    {
        uint rnd = unchecked((uint)Semilla);   // SplitMix32: secuencia idéntica entre procesos
        var filas = new List<ValeSalida>();
        var recursos = _recursos;
        for (var i = 0; i < 500; i++)
        {
            var mes = 1 + i % 12;
            var dia = 1 + NextInt(ref rnd, 27);
            var (almCod, almNom) = Almacenes[i % Almacenes.Length];
            var (cId, cCod, cDesc) = Conceptos[NextInt(ref rnd, Conceptos.Length)];
            var recurso = recursos[NextInt(ref rnd, recursos.Length)];
            var cantidad = Math.Round(1m + NextUnit(ref rnd) * 40m, 2, MidpointRounding.AwayFromZero);
            var precio = Math.Round(2.50m + NextUnit(ref rnd) * 120m, 2, MidpointRounding.AwayFromZero);
            filas.Add(new ValeSalida
            {
                IdDocumento = 10_000 + i / 2,
                IdMovimiento = 100_000 + i,
                NumeroVale = 500 + i / 2,
                ControlManual = $"CTRL-{año}-{(i / 2) + 1:D5}",
                Fecha = new DateTime(año, mes, dia),
                Estado = i % 37 == 0 ? "PENDIENTE" : "CONFIRMADO",   // caso excepcional
                CodConcepto = cCod,
                Concepto = cDesc,
                TipoDocumento = "VALE_SALIDA",
                CodAlmacen = almCod,
                Almacen = almNom,
                CodRecurso = recurso.cod,
                Recurso = recurso.desc,
                UM = recurso.um,
                Cantidad = cantidad,
                Precio = precio,
                ImporteCUP = Math.Round(cantidad * precio, 2, MidpointRounding.AwayFromZero),
                ImporteMLC = 0m,
                CodAreaDestino = Areas[i % Areas.Length][..2],
                AreaDestino = Areas[i % Areas.Length],
                Responsable = Responsables[i % Responsables.Length],
                ConfirmadoPor = i % 37 == 0 ? "" : Responsables[i % Responsables.Length],
            });
        }
        return filas;
    }

    /// <summary>Catálogo de conceptos para el selector de la vista de Vales.</summary>
    public static List<CatalogoItem> CatalogoConceptos() =>
        Conceptos.Select(c => new CatalogoItem { Id = c.id, Codigo = c.cod, Descripcion = c.desc, Extra = "SALIDA" }).ToList();

    /// <summary>Catálogo de almacenes (IDs = 1000+i; coherentes con los vales).</summary>
    public static List<CatalogoItem> CatalogoAlmacenes() =>
        Almacenes.Select((a, i) => new CatalogoItem { Id = 1000 + i, Codigo = a.cod, Descripcion = a.nombre }).ToList();

    /// <summary>
    /// REM-001 Fase F — catálogos COMPLETOS con identificadores que corresponden a
    /// registros reales del dataset: el proveedor asigna IdCentro/IdUsuario/IdEstado
    /// a cada vale con la MISMA función determinista que genera estos catálogos.
    /// </summary>

    /// <summary>Estados de documento (1=CONFIRMADO, 0=PENDIENTE — igual que el dataset).</summary>
    public static List<CatalogoItem> CatalogoEstados() => new()
    {
        new CatalogoItem { Id = 1, Codigo = "CONFIRMADO", Descripcion = "Documento confirmado" },
        new CatalogoItem { Id = 0, Codigo = "PENDIENTE", Descripcion = "Documento pendiente" },
    };

    /// <summary>Centros de costo (2001..2003, uno por área del dataset).</summary>
    public static List<CatalogoItem> CatalogoCentros() => new()
    {
        new CatalogoItem { Id = 2001, Codigo = "01", Descripcion = Areas[0] },
        new CatalogoItem { Id = 2002, Codigo = "02", Descripcion = Areas[1] },
        new CatalogoItem { Id = 2003, Codigo = "03", Descripcion = Areas[2] },
    };

    /// <summary>Usuarios responsables (301..305, uno por responsable del dataset).</summary>
    public static List<CatalogoItem> CatalogoUsuarios() => new()
    {
        new CatalogoItem { Id = 301, Codigo = "malvarez", Descripcion = Responsables[0] },
        new CatalogoItem { Id = 302, Codigo = "rbetancourt", Descripcion = Responsables[1] },
        new CatalogoItem { Id = 303, Codigo = "lcabrera", Descripcion = Responsables[2] },
        new CatalogoItem { Id = 304, Codigo = "jdominguez", Descripcion = Responsables[3] },
        new CatalogoItem { Id = 305, Codigo = "tescalona", Descripcion = Responsables[4] },
    };

    /// <summary>IdEstado efectivo de un vale (contrato del filtro real: int).</summary>
    public static int IdEstadoDe(ValeSalida v) => v.Estado == "CONFIRMADO" ? 1 : 0;

    /// <summary>
    /// IdCentro determinista de un vale: 2001..2003 alineado con el Área destino del
    /// propio vale (mismo índice modular con que se generó AreaDestino).
    /// </summary>
    public static int IdCentroDe(ValeSalida v)
    {
        var idx = Array.FindIndex(Areas, a => a == v.AreaDestino);
        return 2001 + (idx < 0 ? 0 : idx);
    }

    /// <summary>IdUsuario determinista de un vale: 301..305 por responsable del vale.</summary>
    public static int IdUsuarioDe(ValeSalida v)
    {
        var idx = Array.FindIndex(Responsables, r => r == v.Responsable);
        return 301 + (idx < 0 ? 0 : idx);
    }

    public static readonly string[] Responsables =
        { "M. Álvarez", "R. Betancourt", "L. Cabrera", "J. Domínguez", "T. Escalona" };

    private static readonly (string cod, string desc, string um)[] _recursos =
    {
        ("REC-001", "Tornillo galvanizado 1\"", "UND"),
        ("REC-002", "Pintura esmalte blanca 5L", "BAL"),
        ("REC-003", "Cable eléctrico 2.5mm", "M"),
        ("REC-004", "Guantes de trabajo", "PAR"),
        ("REC-005", "Lámina de acero galvanizado", "L"),
        ("REC-006", "Aceite lubricante 20W50", "L"),
        ("REC-007", "Papel bond A4", "RES"),
        ("REC-008", "Tinta de impresión", "UND"),
    };

    // ─────────── helpers deterministas ───────────


    private static decimal Desviar(decimal baseImporte, decimal amplitud)
    {
        // REM-001 Fase E: semilla estable desde los VALORES (FNV-1a invariante + SplitMix).
        var clave = $"{baseImporte.ToString(System.Globalization.CultureInfo.InvariantCulture)}|{amplitud.ToString(System.Globalization.CultureInfo.InvariantCulture)}|{Semilla}";
        var estado = FnvFull(clave);
        var tirada = NextUnit(ref estado);
        var factor = 1m + (tirada * 2m - 1m) * amplitud;
        return baseImporte * factor;
    }

    /// <summary>Centro de costo cuyo clasificador CC→Área resuelve el área dada.</summary>
    public static string CcDe(string area) => area switch
    {
        "01-Estructura" => "01100",
        "02-Producción" => "01200",
        _ => "01300",
    };

    public static string DescCc(string cc) => cc switch
    {
        "01100" => "Dirección Estructura",
        "01200" => "Producción Principal",
        _ => "Comercial y Ventas",
    };

    /// <summary>
    /// Cuenta contable y código de subelemento por (partida, subgrupo) — únicos por
    /// combinación (REM-001/C5): índice de tabla explícito del subgrupo (0..3) con
    /// desplazamiento ×4 en la codificación, sin colisiones entre subgrupos (el
    /// anterior Idx()%4 fusionaba Materias Primas y Portadores).
    /// </summary>
    public static (string cuenta, string codSub) CuentaSubDe(string partida, string subgrupo)
    {
        var p = int.Parse(partida);
        var idxSub = Array.IndexOf(Subgrupos, subgrupo);
        if (idxSub < 0) idxSub = 0;
        var cuenta = $"{p * 100 + 10 + idxSub * 4:00000}";
        return (cuenta, cuenta);
    }

    /// <summary>
    /// Clasificador SUBGRUPOS (REM-001/A1): CodSubelemento → Subgrupo con la MISMA
    /// función que generó los renglones. Sin él el cruce Plan↔Real no empareja
    /// (todas las filas Real quedan «Sin clasificar» y el plan muestra Real=0).
    /// </summary>
    public static Classifier ClasificadorSubgrupos()
    {
        var mapeo = new Dictionary<string, string>();
        foreach (var partida in Partidas)
        foreach (var subgrupo in Subgrupos)
            mapeo[CuentaSubDe(partida, subgrupo).codSub] = subgrupo;
        return new Classifier
        {
            Id = "catsubgrupos",
            DisplayName = "Subelemento → Subgrupo",
            DimensionOrigen = new Dimension("subelemento", "Subelemento"),
            DimensionDestino = new Dimension("subgrupo", "Subgrupo"),
            OrigenFuente = "demo://catsubgrupos",
            Mapeo = mapeo,
            ValorSinClasificar = "Sin clasificar",
        };
    }

    /// <summary>Clasificador CC→Área (contrato IClassifierProvider del módulo).</summary>
    public static Classifier ClasificadorAreas() => new()
    {
        Id = "clasifcc",
        DisplayName = "Centro de costo → Área",
        DimensionOrigen = new Dimension("cc", "Centro de costo"),
        DimensionDestino = new Dimension("area", "Área"),
        OrigenFuente = "demo://clasifcc",
        Mapeo = new Dictionary<string, string>
        {
            ["01100"] = "01-Estructura",
            ["01200"] = "02-Producción",
            ["01300"] = "03-Comercial",
        },
        ValorSinClasificar = "Sin clasificar",
    };
}
