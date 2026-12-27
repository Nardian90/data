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
}

/// <summary>
/// Registro central de consultas SQL integradas en DataExtractor.
/// Todas son SELECT de solo lectura con parámetros.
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
        // ═══════════════════════════════════════════════════════════════════════════
        // 1. Saldo de cuenta y centro — dbo.AsaldoCtacentro
        // ════════════════════════════════════════════════════════════════════════════
        Registrar(new ConsultaDefinicion
        {
            Id = "saldocuentacentro",
            Nombre = "Saldo de cuenta y centro",
            IconoKey = "Icon.Origen.Saldo",
            ObjetoSql = "dbo.AsaldoCtacentro",
            TipoOrigen = "Tabla",
            Disponibilidad = "Requiere conexión SQL (catálogo configurado)",
            Descripcion = "Saldo contable por cuenta y centro de costo. Objeto técnico dbo.AsaldoCtacentro del catálogo activo.",
            Columnas = new List<string> { "Cuenta", "CentroCosto", "Periodo", "Importe", "Moneda" },
            CamposFiltrables = new List<string> { "Cuenta", "CentroCosto", "Periodo", "Moneda" },
            SqlSelect = @"
SELECT [Cuenta], [CentroCosto], [Periodo], [Importe], [Moneda]
FROM [dbo].[AsaldoCtacentro]
WHERE (@Cuenta IS NULL OR [Cuenta] = @Cuenta)
  AND (@CentroCosto IS NULL OR [CentroCosto] = @CentroCosto)
  AND (@Periodo IS NULL OR [Periodo] = @Periodo)
ORDER BY [Cuenta], [CentroCosto], [Periodo]
OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;",
            SqlCount = @"
SELECT COUNT_BIG(*) FROM [dbo].[AsaldoCtacentro]
WHERE (@Cuenta IS NULL OR [Cuenta] = @Cuenta)
  AND (@CentroCosto IS NULL OR [CentroCosto] = @CentroCosto)
  AND (@Periodo IS NULL OR [Periodo] = @Periodo);",
            ColumnasOrden = new List<string> { "Cuenta", "CentroCosto", "Periodo", "Importe" },
            PaginaPorDefecto = 200,
        });

        // ════════════════════════════════════════════════════════════════════════════
        // 2. Actas de conciliación de producción — PacoCabrera.dbo.AactaConcProducc
        // ════════════════════════════════════════════════════════════════════════════
        Registrar(new ConsultaDefinicion
        {
            Id = "actaconcproducc",
            Nombre = "Actas de conciliación de producción",
            IconoKey = "Icon.Origen.Acta",
            ObjetoSql = "PacoCabrera.dbo.AactaConcProducc",
            TipoOrigen = "Tabla",
            Disponibilidad = "Requiere conexión SQL (base PacoCabrera)",
            Descripcion = "Actas de conciliación de producción. Objeto PacoCabrera.dbo.AactaConcProducc con calificación de base de datos explícita.",
            Columnas = new List<string> { "Acta", "Fecha", "Centro", "Importe", "Estado" },
            CamposFiltrables = new List<string> { "Acta", "Fecha", "Centro", "Estado" },
            SqlSelect = @"
SELECT [Acta], [Fecha], [Centro], [Importe], [Estado]
FROM [PacoCabrera].[dbo].[AactaConcProducc]
WHERE (@Acta IS NULL OR [Acta] = @Acta)
  AND (@FechaIni IS NULL OR [Fecha] >= @FechaIni)
  AND (@FechaFin IS NULL OR [Fecha] < DATEADD(day, 1, @FechaFin))
  AND (@Centro IS NULL OR [Centro] = @Centro)
  AND (@Estado IS NULL OR [Estado] = @Estado)
ORDER BY [Fecha], [Acta]
OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;",
            SqlCount = @"
SELECT COUNT_BIG(*) FROM [PacoCabrera].[dbo].[AactaConcProducc]
WHERE (@Acta IS NULL OR [Acta] = @Acta)
  AND (@FechaIni IS NULL OR [Fecha] >= @FechaIni)
  AND (@FechaFin IS NULL OR [Fecha] < DATEADD(day, 1, @FechaFin))
  AND (@Centro IS NULL OR [Centro] = @Centro)
  AND (@Estado IS NULL OR [Estado] = @Estado);",
            ColumnasOrden = new List<string> { "Fecha", "Acta", "Centro", "Importe", "Estado" },
            PaginaPorDefecto = 200,
        });

        // ════════════════════════════════════════════════════════════════════════════
        // 3. Inventario y gastos por centro de costo — PacoCabrera.dbo.AInvGastoCCosto
        // ═════════════════════════════════════════════════════════════════════════════
        Registrar(new ConsultaDefinicion
        {
            Id = "invgastoccosto",
            Nombre = "Inventario y gastos por centro de costo",
            IconoKey = "Icon.Origen.Inventario",
            ObjetoSql = "PacoCabrera.dbo.AInvGastoCCosto",
            TipoOrigen = "Tabla",
            Disponibilidad = "Requiere conexión SQL (base PacoCabrera)",
            Descripcion = "Inventario y gastos por centro de costo. Objeto PacoCabrera.dbo.AInvGastoCCosto con calificación de base de datos explícita.",
            Columnas = new List<string> { "Fecha", "Centro", "CC", "Producto", "Cantidad", "Importe", "Almacen" },
            CamposFiltrables = new List<string> { "Fecha", "Centro", "Producto", "Almacen" },
            SqlSelect = @"
SELECT [Fecha], [Centro], [CC], [Producto], [Cantidad], [Importe], [Almacen]
FROM [PacoCabrera].[dbo].[AInvGastoCCosto]
WHERE (@FechaIni IS NULL OR [Fecha] >= @FechaIni)
  AND (@FechaFin IS NULL OR [Fecha] < DATEADD(day, 1, @FechaFin))
  AND (@Centro IS NULL OR [Centro] = @Centro)
  AND (@Producto IS NULL OR [Producto] LIKE '%' + @Producto + '%')
  AND (@Almacen IS NULL OR [Almacen] = @Almacen)
ORDER BY [Fecha], [Producto]
OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;",
            SqlCount = @"
SELECT COUNT_BIG(*) FROM [PacoCabrera].[dbo].[AInvGastoCCosto]
WHERE (@FechaIni IS NULL OR [Fecha] >= @FechaIni)
  AND (@FechaFin IS NULL OR [Fecha] < DATEADD(day, 1, @FechaFin))
  AND (@Centro IS NULL OR [Centro] = @Centro)
  AND (@Producto IS NULL OR [Producto] LIKE '%' + @Producto + '%')
  AND (@Almacen IS NULL OR [Almacen] = @Almacen);",
            ColumnasOrden = new List<string> { "Fecha", "Centro", "Producto", "Cantidad", "Importe", "Almacen" },
            PaginaPorDefecto = 200,
        });

        // ════════════════════════════════════════════════════════════════════════════
        // 4. Finanzas 80000 — PacoCabrera.dbo.Afzas80000
        // ═════════════════════════════════════════════════════════════════════════════
        Registrar(new ConsultaDefinicion
        {
            Id = "afzas80000",
            Nombre = "Finanzas 80000",
            IconoKey = "Icon.Origen.Finanzas",
            ObjetoSql = "PacoCabrera.dbo.Afzas80000",
            TipoOrigen = "Tabla",
            Disponibilidad = "Requiere conexión SQL (base PacoCabrera)",
            Descripcion = "Registros financieros del grupo 80000. Objeto PacoCabrera.dbo.Afzas80000 con calificación de base de datos explícita.",
            Columnas = new List<string> { "Cuenta", "Fecha", "Importe", "Moneda", "Centro" },
            CamposFiltrables = new List<string> { "Cuenta", "Fecha", "Moneda", "Centro" },
            SqlSelect = @"
SELECT [Cuenta], [Fecha], [Importe], [Moneda], [Centro]
FROM [PacoCabrera].[dbo].[Afzas80000]
WHERE (@Cuenta IS NULL OR [Cuenta] = @Cuenta)
  AND (@FechaIni IS NULL OR [Fecha] >= @FechaIni)
  AND (@FechaFin IS NULL OR [Fecha] < DATEADD(day, 1, @FechaFin))
  AND (@Moneda IS NULL OR [Moneda] = @Moneda)
  AND (@Centro IS NULL OR [Centro] = @Centro)
ORDER BY [Fecha], [Cuenta]
OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;",
            SqlCount = @"
SELECT COUNT_BIG(*) FROM [PacoCabrera].[dbo].[Afzas80000]
WHERE (@Cuenta IS NULL OR [Cuenta] = @Cuenta)
  AND (@FechaIni IS NULL OR [Fecha] >= @FechaIni)
  AND (@FechaFin IS NULL OR [Fecha] < DATEADD(day, 1, @FechaFin))
  AND (@Moneda IS NULL OR [Moneda] = @Moneda)
  AND (@Centro IS NULL OR [Centro] = @Centro);",
            ColumnasOrden = new List<string> { "Fecha", "Cuenta", "Importe", "Moneda", "Centro" },
            PaginaPorDefecto = 200,
        });

        // ════════════════════════════════════════════════════════════════════════════
        // 5. Ventas — PacoCabrera.dbo.Aventas
        // ═════════════════════════════════════════════════════════════════════════════
        Registrar(new ConsultaDefinicion
        {
            Id = "ventas",
            Nombre = "Ventas",
            IconoKey = "Icon.Origen.Ventas",
            ObjetoSql = "PacoCabrera.dbo.Aventas",
            TipoOrigen = "Tabla",
            Disponibilidad = "Requiere conexión SQL (base PacoCabrera)",
            Descripcion = "Registros de ventas. Objeto PacoCabrera.dbo.Aventas con calificación de base de datos explícita.",
            Columnas = new List<string> { "Fecha", "NumeroVenta", "Cliente", "Producto", "Cantidad", "Importe", "Almacen" },
            CamposFiltrables = new List<string> { "Fecha", "NumeroVenta", "Cliente", "Producto", "Almacen" },
            SqlSelect = @"
SELECT [Fecha], [NumeroVenta], [Cliente], [Producto], [Cantidad], [Importe], [Almacen]
FROM [PacoCabrera].[dbo].[Aventas]
WHERE (@FechaIni IS NULL OR [Fecha] >= @FechaIni)
  AND (@FechaFin IS NULL OR [Fecha] < DATEADD(day, 1, @FechaFin))
  AND (@Cliente IS NULL OR [Cliente] LIKE '%' + @Cliente + '%')
  AND (@Producto IS NULL OR [Producto] LIKE '%' + @Producto + '%')
  AND (@Almacen IS NULL OR [Almacen] = @Almacen)
ORDER BY [Fecha], [NumeroVenta]
OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;",
            SqlCount = @"
SELECT COUNT_BIG(*) FROM [PacoCabrera].[dbo].[Aventas]
WHERE (@FechaIni IS NULL OR [Fecha] >= @FechaIni)
  AND (@FechaFin IS NULL OR [Fecha] < DATEADD(day, 1, @FechaFin))
  AND (@Cliente IS NULL OR [Cliente] LIKE '%' + @Cliente + '%')
  AND (@Producto IS NULL OR [Producto] LIKE '%' + @Producto + '%')
  AND (@Almacen IS NULL OR [Almacen] = @Almacen);",
            ColumnasOrden = new List<string> { "Fecha", "NumeroVenta", "Cliente", "Producto", "Importe" },
            PaginaPorDefecto = 200,
        });

        // ════════════════════════════════════════════════════════════════════════════
        // 6. Disponibilidad — PacoCabrera.dbo.ADisponta
        // ═════════════════════════════════════════════════════════════════════════════
        Registrar(new ConsultaDefinicion
        {
            Id = "disponibilidad",
            Nombre = "Disponibilidad",
            IconoKey = "Icon.Origen.Disponibilidad",
            ObjetoSql = "PacoCabrera.dbo.ADisponta",
            TipoOrigen = "Tabla",
            Disponibilidad = "Requiere conexión SQL (base PacoCabrera)",
            Descripcion = "Disponibilidad de recursos. Objeto PacoCabrera.dbo.ADisponta con calificación de base de datos explícita.",
            Columnas = new List<string> { "Recurso", "Almacen", "CantidadDisponible", "Fecha" },
            CamposFiltrables = new List<string> { "Recurso", "Almacen", "Fecha" },
            SqlSelect = @"
SELECT [Recurso], [Almacen], [CantidadDisponible], [Fecha]
FROM [PacoCabrera].[dbo].[ADisponta]
WHERE (@Recurso IS NULL OR [Recurso] LIKE '%' + @Recurso + '%')
  AND (@Almacen IS NULL OR [Almacen] = @Almacen)
  AND (@FechaIni IS NULL OR [Fecha] >= @FechaIni)
  AND (@FechaFin IS NULL OR [Fecha] < DATEADD(day, 1, @FechaFin))
ORDER BY [Recurso], [Fecha]
OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;",
            SqlCount = @"
SELECT COUNT_BIG(*) FROM [PacoCabrera].[dbo].[ADisponta]
WHERE (@Recurso IS NULL OR [Recurso] LIKE '%' + @Recurso + '%')
  AND (@Almacen IS NULL OR [Almacen] = @Almacen)
  AND (@FechaIni IS NULL OR [Fecha] >= @FechaIni)
  AND (@FechaFin IS NULL OR [Fecha] < DATEADD(day, 1, @FechaFin));",
            ColumnasOrden = new List<string> { "Recurso", "Almacen", "CantidadDisponible", "Fecha" },
            PaginaPorDefecto = 200,
        });

        // ════════════════════════════════════════════════════════════════════════════
        // 7. Compras — dbo.Acompras
        // ════════════════════════════════════════════════════════════════════════════
        Registrar(new ConsultaDefinicion
        {
            Id = "compras",
            Nombre = "Compras",
            IconoKey = "Icon.Origen.Compras",
            ObjetoSql = "dbo.Acompras",
            TipoOrigen = "Tabla",
            Disponibilidad = "Requiere conexión SQL (catálogo configurado)",
            Descripcion = "Registros de compras. Objeto dbo.Acompras del catálogo activo.",
            Columnas = new List<string> { "Fecha", "NumeroCompra", "Proveedor", "Producto", "Cantidad", "Importe", "Almacen" },
            CamposFiltrables = new List<string> { "Fecha", "NumeroCompra", "Proveedor", "Producto", "Almacen" },
            SqlSelect = @"
SELECT [Fecha], [NumeroCompra], [Proveedor], [Producto], [Cantidad], [Importe], [Almacen]
FROM [dbo].[Acompras]
WHERE (@FechaIni IS NULL OR [Fecha] >= @FechaIni)
  AND (@FechaFin IS NULL OR [Fecha] < DATEADD(day, 1, @FechaFin))
  AND (@Proveedor IS NULL OR [Proveedor] LIKE '%' + @Proveedor + '%')
  AND (@Producto IS NULL OR [Producto] LIKE '%' + @Producto + '%')
  AND (@Almacen IS NULL OR [Almacen] = @Almacen)
ORDER BY [Fecha], [NumeroCompra]
OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;",
            SqlCount = @"
SELECT COUNT_BIG(*) FROM [dbo].[Acompras]
WHERE (@FechaIni IS NULL OR [Fecha] >= @FechaIni)
  AND (@FechaFin IS NULL OR [Fecha] < DATEADD(day, 1, @FechaFin))
  AND (@Proveedor IS NULL OR [Proveedor] LIKE '%' + @Proveedor + '%')
  AND (@Producto IS NULL OR [Producto] LIKE '%' + @Producto + '%')
  AND (@Almacen IS NULL OR [Almacen] = @Almacen);",
            ColumnasOrden = new List<string> { "Fecha", "NumeroCompra", "Proveedor", "Producto", "Importe" },
            PaginaPorDefecto = 200,
        });

        // ════════════════════════════════════════════════════════════════════════════
        // 8. No todo adeudo con cuenta — dbo.AnonTodoADconCuenta
        // ═════════════════════════════════════════════════════════════════════════════
        Registrar(new ConsultaDefinicion
        {
            Id = "nontodoadeudocuenta",
            Nombre = "No todo adeudo con cuenta",
            IconoKey = "Icon.Origen.Adeudo",
            ObjetoSql = "dbo.AnonTodoADconCuenta",
            TipoOrigen = "Tabla",
            Disponibilidad = "Requiere conexión SQL (catálogo configurado)",
            Descripcion = "Registro de adeudos no totales con cuenta. Objeto dbo.AnonTodoADconCuenta del catálogo activo.",
            Columnas = new List<string> { "Cuenta", "Adeudo", "Fecha", "Centro", "Estado" },
            CamposFiltrables = new List<string> { "Cuenta", "Fecha", "Centro", "Estado" },
            SqlSelect = @"
SELECT [Cuenta], [Adeudo], [Fecha], [Centro], [Estado]
FROM [dbo].[AnonTodoADconCuenta]
WHERE (@Cuenta IS NULL OR [Cuenta] = @Cuenta)
  AND (@FechaIni IS NULL OR [Fecha] >= @FechaIni)
  AND (@FechaFin IS NULL OR [Fecha] < DATEADD(day, 1, @FechaFin))
  AND (@Centro IS NULL OR [Centro] = @Centro)
  AND (@Estado IS NULL OR [Estado] = @Estado)
ORDER BY [Fecha], [Cuenta]
OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;",
            SqlCount = @"
SELECT COUNT_BIG(*) FROM [dbo].[AnonTodoADconCuenta]
WHERE (@Cuenta IS NULL OR [Cuenta] = @Cuenta)
  AND (@FechaIni IS NULL OR [Fecha] >= @FechaIni)
  AND (@FechaFin IS NULL OR [Fecha] < DATEADD(day, 1, @FechaFin))
  AND (@Centro IS NULL OR [Centro] = @Centro)
  AND (@Estado IS NULL OR [Estado] = @Estado);",
            ColumnasOrden = new List<string> { "Fecha", "Cuenta", "Adeudo", "Centro", "Estado" },
            PaginaPorDefecto = 200,
        });
    }
}
