using System.Collections.Generic;

namespace DataExtractor.Core.Data;

/// <summary>
/// Definición de una consulta SQL de lectura integrada en DataExtractor.
/// Las definiciones residen dentro de la aplicación: no requieren instalar
/// vistas, procedimientos ni scripts en la base de datos.
/// </summary>
public sealed class ConsultaDefinicion
{
    /// <summary>Identificador estable de la consulta (único en la aplicación).</summary>
    public string Id { get; init; } = "";

    /// <summary>Nombre de presentación mostrado al usuario.</summary>
    public string Nombre { get; init; } = "";

    /// <summary>Clave del icono vectorial para la tarjeta (recurso Icons.xaml).</summary>
    public string IconoKey { get; init; } = "Icon.Datos.Tabla";

    /// <summary>Descripción breve basada en columnas/metadatos reales del objeto.</summary>
    public string Descripcion { get; init; } = "";

    /// <summary>Objeto SQL completo (tabla o vista, con calificación de base de datos si aplica).</summary>
    public string ObjetoSql { get; init; } = "";

    /// <summary>Tipo de origen: Tabla o Vista.</summary>
    public string TipoOrigen { get; init; } = "Tabla";

    /// <summary>Indicador de disponibilidad (texto neutro, nunca promete datos).</summary>
    public string Disponibilidad { get; init; } = "Requiere conexión SQL";

    /// <summary>Columnas identificadas del esquema (puede estar vacía si no se pudo inspeccionar).</summary>
    public IReadOnlyList<string> Columnas { get; init; } = new List<string>();

    /// <summary>Campos filtrables detectados en el esquema.</summary>
    public IReadOnlyList<string> CamposFiltrables { get; init; } = new List<string>();

    /// <summary>SQL SELECT parametrizado (solo lectura, cláusula WHERE con parámetros).</summary>
    public string SqlSelect { get; init; } = "";

    /// <summary>SQL COUNT para paginación.</summary>
    public string SqlCount { get; init; } = "";

    /// <summary>Columnas de ordenación permitidas (whitelist para ORDER BY).</summary>
    public IReadOnlyList<string> ColumnasOrden { get; init; } = new List<string>();

    /// <summary>Tamaño de página por defecto.</summary>
    public int PaginaPorDefecto { get; init; } = 200;

    /// <summary>
    /// Nombres de parámetro SQL de todos los campos filtrables (valor null).
    /// Corrige el error 137 «Must declare the scalar variable» cuando el usuario
    /// no fija todos los filtros: el ejecutor declara los parámetros aunque el
    /// usuario no filtre. Convención de la vista: los campos de fecha generan
    /// @CampoIni/@CampoFin (DatePicker Desde/Hasta) y el resto @Campo.
    /// </summary>
    public Dictionary<string, object?> ParametrosNulos()
    {
        var pars = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        foreach (var campo in CamposFiltrables)
        {
            if (campo.Equals("Fecha", StringComparison.OrdinalIgnoreCase) ||
                campo.EndsWith("Fecha", StringComparison.OrdinalIgnoreCase))
            {
                pars["@" + campo + "Ini"] = null;
                pars["@" + campo + "Fin"] = null;
            }
            else
            {
                pars["@" + campo] = null;
            }
        }
        return pars;
    }
}

/// <summary>
/// Registro central de consultas SQL integradas en DataExtractor.
/// Todas son SELECT de solo lectura con parámetros.
///
/// MISIÓN 011 — D-011-1: las definiciones ahora reflejan el ESQUEMA REAL de la
/// base PacoCabrera (SQL Server 2019, restaurada en 2022; objetos dbo.A* del
/// catálogo de la empresa, verificados con sys.objects/sys.columns). Antes de
/// esta corrección las 8 consultas referenciaban columnas inventadas que no
/// existen en ninguna vista (error 207 «Invalid column name») y fallaban con
/// error 137 al no declarar los parámetros de filtros vacíos; la evidencia
/// «antes» está en artifacts/evidencias/011/asis_*.txt.
/// Reglas del esquema real aplicadas:
///  - Los 8 objetos dbo.A* son VISTAS (no tablas) → TipoOrigen = "Vista".
///  - Nombres de 2 partes [dbo].X: funcionan con cualquier perfil de conexión
///    cuya base contenga las vistas (la calificación rígida [PacoCabrera] solo
///    funcionaba si la base restaurada se llamaba exactamente así).
///  - ORDER BY sobre TODAS las columnas de salida: orden total determinista
///    (dos filas solo empatan si su contenido visible es idéntico → ninguna
///    fila puede duplicarse u omitirse al paginar).
///  - Los filtros de fecha usan el límite superior exclusivo del proyecto
///    (fecha &lt; DATEADD(day, 1, @Fin)); ADisponta y AnonTodoADconCuenta no
///    exponen filtros de fecha porque sus vistas NO tienen columna de fecha.
///  - Filtros numéricos escritos por el usuario en cuadros de texto usan
///    TRY_CONVERT (degradación controlada sin excepción, mismo patrón que
///    SqlQueries.ValesFiltros).
/// </summary>
public static class ConsultaRegistro
{
    private static readonly List<ConsultaDefinicion> _consultas = new();

    public static IReadOnlyList<ConsultaDefinicion> Consultas => _consultas.AsReadOnly();

    static ConsultaRegistro()
    {
        RegistrarTodas();
    }

    public static ConsultaDefinicion? PorId(string id) =>
        _consultas.Find(c => c.Id == id);

    private static void Registrar(ConsultaDefinicion d) => _consultas.Add(d);

    private static void RegistrarTodas()
    {
        // ════════════════════════════════════════════════════════════════════════════
        // 1. Saldo de cuenta y centro — dbo.AsaldoCtacentro (VISTA, 15 columnas)
        // ════════════════════════════════════════════════════════════════════════════
        Registrar(new ConsultaDefinicion
        {
            Id = "saldocuentacentro",
            Nombre = "Saldo de cuenta y centro",
            IconoKey = "Icon.Origen.Saldo",
            ObjetoSql = "dbo.AsaldoCtacentro",
            TipoOrigen = "Vista",
            Disponibilidad = "Requiere conexión SQL (catálogo configurado)",
            Descripcion = "Saldo contable por cuenta, partida y centro de costo con su moneda. Vista dbo.AsaldoCtacentro (real): incluye el mes de cierre de ejercicio.",
            Columnas = new List<string> { "Cuenta", "CentroCosto", "DescCentroCosto", "Partida", "Moneda", "Importe", "Ano", "Mes" },
            CamposFiltrables = new List<string> { "Cuenta", "CentroCosto", "Moneda", "Ano" },
            SqlSelect = @"
SELECT [Cuenta], [C Costo] AS [CentroCosto], [Desc C Costo] AS [DescCentroCosto],
       [Partida], [Moneda], [Importe], [Año] AS [Ano], [Mes]
FROM [dbo].[AsaldoCtacentro]
WHERE (@Cuenta IS NULL OR [Cuenta] = @Cuenta)
  AND (@CentroCosto IS NULL OR [C Costo] = @CentroCosto)
  AND (@Moneda IS NULL OR [Moneda] = @Moneda)
  AND (@Ano IS NULL OR [Año] = @Ano)
ORDER BY [Cuenta], [CentroCosto], [DescCentroCosto], [Partida], [Moneda], [Importe], [Ano], [Mes]
OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;",
            SqlCount = @"
SELECT COUNT_BIG(*) FROM [dbo].[AsaldoCtacentro]
WHERE (@Cuenta IS NULL OR [Cuenta] = @Cuenta)
  AND (@CentroCosto IS NULL OR [C Costo] = @CentroCosto)
  AND (@Moneda IS NULL OR [Moneda] = @Moneda)
  AND (@Ano IS NULL OR [Año] = @Ano);",
            ColumnasOrden = new List<string> { "Cuenta", "CentroCosto", "Partida", "Importe", "Ano", "Mes" },
            PaginaPorDefecto = 200,
        });

        // ════════════════════════════════════════════════════════════════════════════
        // 2. Actas de conciliación de producción — dbo.AactaConcProducc (VISTA, 25 columnas)
        // ════════════════════════════════════════════════════════════════════════════
        Registrar(new ConsultaDefinicion
        {
            Id = "actaconcproducc",
            Nombre = "Actas de conciliación de producción",
            IconoKey = "Icon.Origen.Acta",
            ObjetoSql = "dbo.AactaConcProducc",
            TipoOrigen = "Vista",
            Disponibilidad = "Requiere conexión SQL (base con la vista AactaConcProducc)",
            Descripcion = "Actas de conciliación de producción con almacén, producto, cantidades e importes en CUP y CUC. Vista dbo.AactaConcProducc (real, esquema Versat).",
            Columnas = new List<string> { "Acta", "Fecha", "Numero", "CodAlmacen", "Almacen", "CodProducto", "Producto", "UM", "Cantidad", "ImporteCUP", "ImporteCUC", "CodCentroCosto", "CentroCosto" },
            CamposFiltrables = new List<string> { "Acta", "Fecha", "CodAlmacen" },
            SqlSelect = @"
SELECT [Acta], [fecha] AS [Fecha], [numero] AS [Numero], [CodAlm] AS [CodAlmacen],
       [NomAlm] AS [Almacen], [codigo] AS [CodProducto], [descripcion] AS [Producto],
       [clave] AS [UM], [cant] AS [Cantidad], [impCUP] AS [ImporteCUP],
       [impCUC] AS [ImporteCUC], [CodCentroC] AS [CodCentroCosto], [DesCCosto] AS [CentroCosto]
FROM [dbo].[AactaConcProducc]
WHERE (@Acta IS NULL OR [Acta] = @Acta)
  AND (@FechaIni IS NULL OR [Fecha] >= @FechaIni)
  AND (@FechaFin IS NULL OR [Fecha] < DATEADD(day, 1, @FechaFin))
  AND (@CodAlmacen IS NULL OR [CodAlm] = @CodAlmacen)
ORDER BY [Fecha], [Acta], [Numero], [CodAlmacen], [Almacen], [CodProducto], [Producto],
         [UM], [Cantidad], [ImporteCUP], [ImporteCUC], [CodCentroCosto], [CentroCosto]
OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;",
            SqlCount = @"
SELECT COUNT_BIG(*) FROM [dbo].[AactaConcProducc]
WHERE (@Acta IS NULL OR [Acta] = @Acta)
  AND (@FechaIni IS NULL OR [Fecha] >= @FechaIni)
  AND (@FechaFin IS NULL OR [Fecha] < DATEADD(day, 1, @FechaFin))
  AND (@CodAlmacen IS NULL OR [CodAlm] = @CodAlmacen);",
            ColumnasOrden = new List<string> { "Fecha", "Acta", "CodAlmacen", "CodProducto", "Cantidad", "ImporteCUP" },
            PaginaPorDefecto = 200,
        });

        // ════════════════════════════════════════════════════════════════════════════
        // 3. Inventario y gastos por centro de costo — dbo.AInvGastoCCosto (VISTA, 24 columnas)
        // ════════════════════════════════════════════════════════════════════════════
        Registrar(new ConsultaDefinicion
        {
            Id = "invgastoccosto",
            Nombre = "Inventario y gastos por centro de costo",
            IconoKey = "Icon.Origen.Inventario",
            ObjetoSql = "dbo.AInvGastoCCosto",
            TipoOrigen = "Vista",
            Disponibilidad = "Requiere conexión SQL (base con la vista AInvGastoCCosto)",
            Descripcion = "Consumos de inventario y gastos por centro de costo, almacén y producto, con importes CUP/CUC y estado del documento. Vista dbo.AInvGastoCCosto (real).",
            Columnas = new List<string> { "Fecha", "CodCentroCosto", "CentroCosto", "CodProducto", "Producto", "UM", "Cantidad", "ImporteCUP", "ImporteCUC", "Almacen", "NumeroVale", "Estado" },
            CamposFiltrables = new List<string> { "Fecha", "CodCentroCosto", "Producto", "Almacen" },
            SqlSelect = @"
SELECT [fecha] AS [Fecha], [Cod CC] AS [CodCentroCosto], [Desc CC] AS [CentroCosto],
       [codigo] AS [CodProducto], [Desc Producto] AS [Producto], [UM], [Cantidad],
       [Importe CUP] AS [ImporteCUP], [Importe CUC] AS [ImporteCUC], [Almacen],
       [numero] AS [NumeroVale], [Estado]
FROM [dbo].[AInvGastoCCosto]
WHERE (@FechaIni IS NULL OR [Fecha] >= @FechaIni)
  AND (@FechaFin IS NULL OR [Fecha] < DATEADD(day, 1, @FechaFin))
  AND (@CodCentroCosto IS NULL OR [Cod CC] = @CodCentroCosto)
  AND (@Producto IS NULL OR [Desc Producto] LIKE '%' + @Producto + '%')
  AND (@Almacen IS NULL OR [Almacen] = @Almacen)
ORDER BY [Fecha], [CodCentroCosto], [CentroCosto], [CodProducto], [Producto], [UM],
         [Cantidad], [ImporteCUP], [ImporteCUC], [Almacen], [NumeroVale], [Estado]
OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;",
            SqlCount = @"
SELECT COUNT_BIG(*) FROM [dbo].[AInvGastoCCosto]
WHERE (@FechaIni IS NULL OR [Fecha] >= @FechaIni)
  AND (@FechaFin IS NULL OR [Fecha] < DATEADD(day, 1, @FechaFin))
  AND (@CodCentroCosto IS NULL OR [Cod CC] = @CodCentroCosto)
  AND (@Producto IS NULL OR [Desc Producto] LIKE '%' + @Producto + '%')
  AND (@Almacen IS NULL OR [Almacen] = @Almacen);",
            ColumnasOrden = new List<string> { "Fecha", "CodCentroCosto", "CodProducto", "Cantidad", "ImporteCUP", "Almacen" },
            PaginaPorDefecto = 200,
        });

        // ════════════════════════════════════════════════════════════════════════════
        // 4. Finanzas 80000 — dbo.Afzas80000 (VISTA, 22 columnas)
        // ════════════════════════════════════════════════════════════════════════════
        Registrar(new ConsultaDefinicion
        {
            Id = "afzas80000",
            Nombre = "Finanzas 80000",
            IconoKey = "Icon.Origen.Finanzas",
            ObjetoSql = "dbo.Afzas80000",
            TipoOrigen = "Vista",
            Disponibilidad = "Requiere conexión SQL (base con la vista Afzas80000)",
            Descripcion = "Registros financieros del grupo contable 80000 por cuenta, documento, entidad, moneda y estado. Vista dbo.Afzas80000 (real); la fecha usada es la de procesamiento.",
            Columnas = new List<string> { "Cuenta", "Fecha", "NumeroDoc", "Entidad", "Descripcion", "Importe", "Moneda", "CodCentroCosto", "Estado", "TipoDoc", "IdOperacion" },
            CamposFiltrables = new List<string> { "Cuenta", "Fecha", "Moneda", "Estado" },
            SqlSelect = @"
SELECT [Cuenta], [fechaprocesam] AS [Fecha], [nrodoc] AS [NumeroDoc],
       [Nombre Entidad] AS [Entidad], [descripcion] AS [Descripcion], [Importe],
       [MONEDA] AS [Moneda], [Cod CC] AS [CodCentroCosto], [Estado Dcto] AS [Estado],
       [T Dcto] AS [TipoDoc], [idoperacion] AS [IdOperacion]
FROM [dbo].[Afzas80000]
WHERE (@Cuenta IS NULL OR [Cuenta] = @Cuenta)
  AND (@FechaIni IS NULL OR [fechaprocesam] >= @FechaIni)
  AND (@FechaFin IS NULL OR [fechaprocesam] < DATEADD(day, 1, @FechaFin))
  AND (@Moneda IS NULL OR [MONEDA] = @Moneda)
  AND (@Estado IS NULL OR [Estado Dcto] = @Estado)
ORDER BY [Fecha], [Cuenta], [NumeroDoc], [Entidad], [Descripcion], [Importe],
         [Moneda], [CodCentroCosto], [Estado], [TipoDoc], [IdOperacion]
OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;",
            SqlCount = @"
SELECT COUNT_BIG(*) FROM [dbo].[Afzas80000]
WHERE (@Cuenta IS NULL OR [Cuenta] = @Cuenta)
  AND (@FechaIni IS NULL OR [fechaprocesam] >= @FechaIni)
  AND (@FechaFin IS NULL OR [fechaprocesam] < DATEADD(day, 1, @FechaFin))
  AND (@Moneda IS NULL OR [MONEDA] = @Moneda)
  AND (@Estado IS NULL OR [Estado Dcto] = @Estado);",
            ColumnasOrden = new List<string> { "Fecha", "Cuenta", "NumeroDoc", "Importe", "Estado" },
            PaginaPorDefecto = 200,
        });

        // ════════════════════════════════════════════════════════════════════════════
        // 5. Ventas — dbo.Aventas (VISTA, 27 columnas)
        // ════════════════════════════════════════════════════════════════════════════
        Registrar(new ConsultaDefinicion
        {
            Id = "ventas",
            Nombre = "Ventas",
            IconoKey = "Icon.Origen.Ventas",
            ObjetoSql = "dbo.Aventas",
            TipoOrigen = "Vista",
            Disponibilidad = "Requiere conexión SQL (base con la vista Aventas)",
            Descripcion = "Líneas de ventas con número consecutivo, cliente, producto, cantidades e importes CUP/CUC por almacén. Vista dbo.Aventas (real, esquema de facturación).",
            Columnas = new List<string> { "Fecha", "NumeroVenta", "Cliente", "CodProducto", "Producto", "UM", "Cantidad", "ImporteCUP", "ImporteCUC", "CodAlmacen", "Estado" },
            CamposFiltrables = new List<string> { "Fecha", "NumeroVenta", "Cliente", "Producto", "Almacen" },
            SqlSelect = @"
SELECT [fecha] AS [Fecha], [NumCons] AS [NumeroVenta], [nombre] AS [Cliente],
       [Codigo] AS [CodProducto], [Descripcion] AS [Producto], [UM], [Cantidad],
       [ImporteCUP], [ImporteCUC], [ALMAC] AS [CodAlmacen], [Estado]
FROM [dbo].[Aventas]
WHERE (@FechaIni IS NULL OR [Fecha] >= @FechaIni)
  AND (@FechaFin IS NULL OR [Fecha] < DATEADD(day, 1, @FechaFin))
  AND (@NumeroVenta IS NULL OR [NumCons] = @NumeroVenta)
  AND (@Cliente IS NULL OR [nombre] LIKE '%' + @Cliente + '%')
  AND (@Producto IS NULL OR [Descripcion] LIKE '%' + @Producto + '%')
  AND (@Almacen IS NULL OR [ALMAC] = @Almacen)
ORDER BY [Fecha], [NumeroVenta], [Cliente], [CodProducto], [Producto], [UM], [Cantidad],
         [ImporteCUP], [ImporteCUC], [CodAlmacen], [Estado]
OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;",
            SqlCount = @"
SELECT COUNT_BIG(*) FROM [dbo].[Aventas]
WHERE (@FechaIni IS NULL OR [Fecha] >= @FechaIni)
  AND (@FechaFin IS NULL OR [Fecha] < DATEADD(day, 1, @FechaFin))
  AND (@NumeroVenta IS NULL OR [NumCons] = @NumeroVenta)
  AND (@Cliente IS NULL OR [nombre] LIKE '%' + @Cliente + '%')
  AND (@Producto IS NULL OR [Descripcion] LIKE '%' + @Producto + '%')
  AND (@Almacen IS NULL OR [ALMAC] = @Almacen);",
            ColumnasOrden = new List<string> { "Fecha", "NumeroVenta", "Cliente", "Cantidad", "ImporteCUP", "CodAlmacen" },
            PaginaPorDefecto = 200,
        });

        // ════════════════════════════════════════════════════════════════════════════
        // 6. Disponibilidad — dbo.ADisponta (VISTA, 14 columnas)
        // ════════════════════════════════════════════════════════════════════════════
        Registrar(new ConsultaDefinicion
        {
            Id = "disponibilidad",
            Nombre = "Disponibilidad",
            IconoKey = "Icon.Origen.Disponibilidad",
            ObjetoSql = "dbo.ADisponta",
            TipoOrigen = "Vista",
            Disponibilidad = "Requiere conexión SQL (base con la vista ADisponta)",
            Descripcion = "Disponibilidad actual de recursos por almacén: existencia, reservada y disponible con precios e importes. Vista dbo.ADisponta (real); es una foto SIN columna de fecha (no admite rango temporal).",
            Columnas = new List<string> { "CodAlmacen", "Almacen", "CodRecurso", "Recurso", "UM", "Existencia", "Reservada", "CantidadDisponible", "PrecioCUP", "ImporteCUP" },
            CamposFiltrables = new List<string> { "Recurso", "Almacen" },
            SqlSelect = @"
SELECT [CodAlm] AS [CodAlmacen], [NombAlm] AS [Almacen], [codigo] AS [CodRecurso],
       [descripcion] AS [Recurso], [UM], [Existencia], [Reservada],
       [Disponible] AS [CantidadDisponible], [Precio CUP] AS [PrecioCUP], [ImpteCUP] AS [ImporteCUP]
FROM [dbo].[ADisponta]
WHERE (@Recurso IS NULL OR [descripcion] LIKE '%' + @Recurso + '%')
  AND (@Almacen IS NULL OR [NombAlm] = @Almacen)
ORDER BY [CodAlmacen], [Almacen], [CodRecurso], [Recurso], [UM], [Existencia],
         [Reservada], [CantidadDisponible], [PrecioCUP], [ImporteCUP]
OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;",
            SqlCount = @"
SELECT COUNT_BIG(*) FROM [dbo].[ADisponta]
WHERE (@Recurso IS NULL OR [descripcion] LIKE '%' + @Recurso + '%')
  AND (@Almacen IS NULL OR [NombAlm] = @Almacen);",
            ColumnasOrden = new List<string> { "CodAlmacen", "CodRecurso", "Existencia", "CantidadDisponible" },
            PaginaPorDefecto = 200,
        });

        // ════════════════════════════════════════════════════════════════════════════
        // 7. Compras — dbo.Acompras (VISTA, 24 columnas)
        // ════════════════════════════════════════════════════════════════════════════
        Registrar(new ConsultaDefinicion
        {
            Id = "compras",
            Nombre = "Compras",
            IconoKey = "Icon.Origen.Compras",
            ObjetoSql = "dbo.Acompras",
            TipoOrigen = "Vista",
            Disponibilidad = "Requiere conexión SQL (base con la vista Acompras)",
            Descripcion = "Líneas de compras con proveedor, producto, cantidades e importes CUP/CUC por almacén y estado del documento. Vista dbo.Acompras (real).",
            Columnas = new List<string> { "Fecha", "NumeroCompra", "Factura", "Proveedor", "CodProducto", "Producto", "UM", "Cantidad", "ImporteCUP", "ImporteCUC", "CodAlmacen", "Almacen", "Estado" },
            CamposFiltrables = new List<string> { "Fecha", "NumeroCompra", "Proveedor", "Producto", "Almacen" },
            SqlSelect = @"
SELECT [fecha] AS [Fecha], [NroDoc] AS [NumeroCompra], [factura] AS [Factura],
       [NombEntidad] AS [Proveedor], [CodProducto], [NombreProducto] AS [Producto],
       [UM], [Cantidad], [ImporteCUP], [ImporteCUC], [codAlmacen] AS [CodAlmacen],
       [NombAlmacen] AS [Almacen], [EstadoDoc] AS [Estado]
FROM [dbo].[Acompras]
WHERE (@FechaIni IS NULL OR [Fecha] >= @FechaIni)
  AND (@FechaFin IS NULL OR [Fecha] < DATEADD(day, 1, @FechaFin))
  AND (@NumeroCompra IS NULL OR TRY_CONVERT(int, @NumeroCompra) = [NroDoc])
  AND (@Proveedor IS NULL OR [NombEntidad] LIKE '%' + @Proveedor + '%')
  AND (@Producto IS NULL OR [NombreProducto] LIKE '%' + @Producto + '%')
  AND (@Almacen IS NULL OR [NombAlmacen] = @Almacen)
ORDER BY [Fecha], [NumeroCompra], [Factura], [Proveedor], [CodProducto], [Producto],
         [UM], [Cantidad], [ImporteCUP], [ImporteCUC], [CodAlmacen], [Almacen], [Estado]
OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;",
            SqlCount = @"
SELECT COUNT_BIG(*) FROM [dbo].[Acompras]
WHERE (@FechaIni IS NULL OR [Fecha] >= @FechaIni)
  AND (@FechaFin IS NULL OR [Fecha] < DATEADD(day, 1, @FechaFin))
  AND (@NumeroCompra IS NULL OR TRY_CONVERT(int, @NumeroCompra) = [NroDoc])
  AND (@Proveedor IS NULL OR [NombEntidad] LIKE '%' + @Proveedor + '%')
  AND (@Producto IS NULL OR [NombreProducto] LIKE '%' + @Producto + '%')
  AND (@Almacen IS NULL OR [NombAlmacen] = @Almacen);",
            ColumnasOrden = new List<string> { "Fecha", "NumeroCompra", "Proveedor", "Cantidad", "ImporteCUP", "CodAlmacen" },
            PaginaPorDefecto = 200,
        });

        // ════════════════════════════════════════════════════════════════════════════
        // 8. No todo adeudo con cuenta — dbo.AnonTodoADconCuenta (VISTA, 19 columnas)
        // ════════════════════════════════════════════════════════════════════════════
        Registrar(new ConsultaDefinicion
        {
            Id = "nontodoadeudocuenta",
            Nombre = "No todo adeudo con cuenta",
            IconoKey = "Icon.Origen.Adeudo",
            ObjetoSql = "dbo.AnonTodoADconCuenta",
            TipoOrigen = "Vista",
            Disponibilidad = "Requiere conexión SQL (base con la vista AnonTodoADconCuenta)",
            Descripcion = "Adeudos nominales por trabajador y nómina con su cuenta contable y centro de costo. Vista dbo.AnonTodoADconCuenta (real); los periodos son Mes/Año (sin columna de fecha).",
            Columnas = new List<string> { "CodTrabajador", "Trabajador", "Nomina", "ACobrar", "TipoPago", "TiempoAcumulado", "ImporteAcumulado", "Mes", "Ano", "Cuenta", "Op", "Subelemento", "CentroCosto" },
            CamposFiltrables = new List<string> { "Cuenta", "CentroCosto", "Nomina", "Ano" },
            SqlSelect = @"
SELECT [codigo] AS [CodTrabajador], [nombre] AS [Trabajador], [Nomina],
       [A Cobrar] AS [ACobrar], [DescTipoPago] AS [TipoPago],
       [tiempoacumulado] AS [TiempoAcumulado], [importeAcumulado] AS [ImporteAcumulado],
       [Mes], [Año] AS [Ano], [Cuenta], [OP] AS [Op], [Subelemento],
       [DescCentro] AS [CentroCosto]
FROM [dbo].[AnonTodoADconCuenta]
WHERE (@Cuenta IS NULL OR [Cuenta] = @Cuenta)
  AND (@CentroCosto IS NULL OR [DescCentro] LIKE '%' + @CentroCosto + '%')
  AND (@Nomina IS NULL OR [Nomina] = @Nomina)
  AND (@Ano IS NULL OR TRY_CONVERT(int, @Ano) = [Año])
ORDER BY [CodTrabajador], [Trabajador], [Nomina], [ACobrar], [TipoPago],
         [TiempoAcumulado], [ImporteAcumulado], [Mes], [Ano], [Cuenta], [Op],
         [Subelemento], [CentroCosto]
OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;",
            SqlCount = @"
SELECT COUNT_BIG(*) FROM [dbo].[AnonTodoADconCuenta]
WHERE (@Cuenta IS NULL OR [Cuenta] = @Cuenta)
  AND (@CentroCosto IS NULL OR [DescCentro] LIKE '%' + @CentroCosto + '%')
  AND (@Nomina IS NULL OR [Nomina] = @Nomina)
  AND (@Ano IS NULL OR TRY_CONVERT(int, @Ano) = [Año]);",
            ColumnasOrden = new List<string> { "CodTrabajador", "Nomina", "ACobrar", "Ano", "Mes", "Cuenta" },
            PaginaPorDefecto = 200,
        });
    }
}
