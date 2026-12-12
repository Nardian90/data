namespace DataExtractor.Core.Data;

/// <summary>
/// Consultas SQL FIJAS de DataExtractor. Solo SELECT de lectura.
/// Reglas: sin NOLOCK generalizado; fechas con límite superior EXCLUSIVO;
/// orden por whitelist; paginación OFFSET/FETCH; conceptos dinámicos por id
/// (nunca ids fijos de una instalación concreta).
/// </summary>
public static class SqlQueries
{
    // ───────────────────────── MODO A: vales de salida ─────────────────────────

    public const string ValesSelect = @"
SELECT
    d.iddocumento, m.idmovimiento,
    d.numero        AS NumeroVale,
    d.numctrl       AS ControlManual,
    d.fecha         AS Fecha,
    es.nombre       AS Estado,
    c.codigo        AS CodConcepto,
    c.descripcion   AS Concepto,
    rd.descripcion  AS TipoDocumento,
    al.codigo       AS CodAlmacen,
    al.nombre       AS Almacen,
    p.codigo        AS CodRecurso,
    p.descripcion   AS Recurso,
    me.clave        AS UM,
    m.cantidad  * rd.tipo * -1 AS Cantidad,      -- regla de signo original Versat
    m.precio                        AS Precio,
    m.importe  * rd.tipo * -1 AS ImporteCUP,
    mlc.importe* rd.tipo * -1 AS ImporteMLC,
    cc.clave        AS CodAreaDestino,
    cc.descripcion  AS AreaDestino,
    u.nombre        AS Responsable,
    uc.nombre       AS ConfirmadoPor
FROM dbo.inv_documento d
JOIN dbo.inv_concepto        c   ON c.idconcepto   = d.idconcepto
JOIN dbo.inv_regdocum        rd  ON rd.idregdocum  = c.idregdocum
JOIN dbo.inv_documentoestado es  ON es.idestado    = d.idestado
LEFT JOIN dbo.gen_usuario    u   ON u.idusuario     = d.idusuario
LEFT JOIN dbo.gen_usuario    uc  ON uc.idusuario    = d.idusrconfirmar
LEFT JOIN dbo.inv_documentoalm da ON da.iddocumento = d.iddocumento
LEFT JOIN dbo.gen_almacen    al  ON al.idalmacen    = da.idalmacen
LEFT JOIN dbo.inv_documentogasto dg ON dg.iddocumento = d.iddocumento
LEFT JOIN dbo.cos_centro     cc  ON cc.idcentro     = dg.idcentro
JOIN dbo.inv_movimiento      m   ON m.iddocumento   = d.iddocumento
JOIN dbo.gen_producto        p   ON p.idproducto    = m.idproducto
JOIN dbo.gen_medida          me  ON me.idmedida     = m.idmedida
LEFT JOIN dbo.inv_movimientomlc mlc ON mlc.idmovimiento = m.idmovimiento
WHERE rd.tipo = -1
  AND d.fecha >= @FechaIni
  AND d.fecha <  DATEADD(day, 1, @FechaFin)     -- límite superior exclusivo
";

    /// <summary>Filtros dinámicos (idénticos para SELECT y COUNT/indicadores).</summary>
    public const string ValesFiltros = @"
  AND (@RecursoCod  IS NULL OR p.codigo      LIKE '%' + @RecursoCod + '%')
  AND (@RecursoDesc IS NULL OR p.descripcion LIKE '%' + @RecursoDesc + '%')
  AND (@AlmacenCod  IS NULL OR al.codigo = @AlmacenCod)
  AND (@IdEstado    IS NULL OR es.idestado = @IdEstado)
  AND (@IdCentro    IS NULL OR cc.idcentro = @IdCentro)
  AND (@IdUsuario   IS NULL OR d.idusuario = @IdUsuario)
  AND (@ConSep      IS NULL OR c.idconcepto IN (SELECT TRY_CONVERT(int, value) FROM STRING_SPLIT(@ConSep, ',') WHERE value <> '' AND TRY_CONVERT(int, value) IS NOT NULL))
";

    public const string ValesCount = @"
SELECT CAST(COUNT_BIG(*) AS bigint),
       CAST(COUNT_BIG(DISTINCT d.iddocumento) AS bigint),
       CAST(COUNT_BIG(DISTINCT m.idproducto) AS bigint),
       ISNULL(SUM(m.cantidad * rd.tipo * -1), 0),
       ISNULL(SUM(m.importe * rd.tipo * -1), 0),
       ISNULL(SUM(ISNULL(mlc.importe, 0) * rd.tipo * -1), 0)
FROM dbo.inv_documento d
JOIN dbo.inv_concepto        c   ON c.idconcepto   = d.idconcepto
JOIN dbo.inv_regdocum        rd  ON rd.idregdocum  = c.idregdocum
JOIN dbo.inv_documentoestado es  ON es.idestado    = d.idestado
LEFT JOIN dbo.inv_documentoalm da ON da.iddocumento = d.iddocumento
LEFT JOIN dbo.gen_almacen    al  ON al.idalmacen    = da.idalmacen
LEFT JOIN dbo.inv_documentogasto dg ON dg.iddocumento = d.iddocumento
LEFT JOIN dbo.cos_centro     cc  ON cc.idcentro     = dg.idcentro
LEFT JOIN dbo.gen_usuario    u   ON u.idusuario     = d.idusuario
JOIN dbo.inv_movimiento      m   ON m.iddocumento   = d.iddocumento
JOIN dbo.gen_producto        p   ON p.idproducto    = m.idproducto
LEFT JOIN dbo.inv_movimientomlc mlc ON mlc.idmovimiento = m.idmovimiento
WHERE rd.tipo = -1
  AND d.fecha >= @FechaIni
  AND d.fecha <  DATEADD(day, 1, @FechaFin)
";

    /// <summary>ORDER BY construido solo desde esta whitelist.</summary>
    public static readonly IReadOnlyDictionary<string, string> OrdenMap = new Dictionary<string, string>
    {
        ["fecha"]      = "d.fecha, d.iddocumento, p.codigo, m.idmovimiento",
        ["numero"]     = "d.numero, d.fecha, p.codigo, m.idmovimiento",
        ["recurso"]    = "p.codigo, d.fecha, d.iddocumento, m.idmovimiento",
        ["cantidad"]   = "m.cantidad * rd.tipo * -1, d.fecha, d.iddocumento",
        ["importecup"] = "m.importe * rd.tipo * -1, d.fecha, d.iddocumento",
        ["almacen"]    = "al.codigo, d.fecha, d.iddocumento, m.idmovimiento",
        ["concepto"]   = "c.codigo, d.fecha, d.iddocumento, m.idmovimiento",
        ["area"]       = "cc.clave, d.fecha, d.iddocumento, m.idmovimiento",
    };

    // ───────────────────────── Catálogos ─────────────────────────

    public const string ConceptosSalida = @"
SELECT c.idconcepto, c.codigo, c.descripcion, rd.descripcion AS Extra
FROM dbo.inv_concepto c
JOIN dbo.inv_regdocum rd ON rd.idregdocum = c.idregdocum
WHERE rd.tipo = -1 AND c.Activo = 1
ORDER BY c.codigo;";

    public const string ConceptosTodos = @"
SELECT c.idconcepto, c.codigo, c.descripcion, rd.descripcion AS Extra
FROM dbo.inv_concepto c
JOIN dbo.inv_regdocum rd ON rd.idregdocum = c.idregdocum
WHERE c.Activo = 1
ORDER BY rd.tipo, c.codigo;";

    public const string Almacenes = @"
SELECT idalmacen, codigo, nombre, NULL AS Extra
FROM dbo.gen_almacen ORDER BY codigo;";

    public const string Estados = @"
SELECT idestado, LTRIM(RTRIM(nombre)) AS codigo, LTRIM(RTRIM(nombre)) AS descripcion, NULL AS Extra
FROM dbo.inv_documentoestado ORDER BY idestado;";

    public const string Centros = @"
SELECT idcentro, clave AS codigo, descripcion, NULL AS Extra
FROM dbo.cos_centro WHERE activo = 1 ORDER BY clave;";

    public const string Usuarios = @"
SELECT idusuario, loginusuario AS codigo, nombre, NULL AS Extra
FROM dbo.gen_usuario ORDER BY nombre;";

    public const string RangoFechas = @"
SELECT MIN(fecha), MAX(fecha) FROM dbo.inv_documento;";

    // ───────────────────────── Motor / diagnóstico ─────────────────────────

    public const string VersionMotor = "SELECT @@VERSION;";
    public const string InfoConexion = @"
SELECT DB_NAME() AS base, SUSER_SNAME() AS usuario, @@SERVERNAME AS servidor;
SELECT compatibility_level, collation_name FROM sys.databases WHERE name = DB_NAME();";

    public const string EsquemaCheck = @"
SELECT t.name AS tabla,
       CAST(p.rows AS bigint) AS filas
FROM sys.tables t
JOIN sys.schemas s ON s.schema_id = t.schema_id
JOIN sys.partitions p ON p.object_id = t.object_id AND p.index_id IN (0,1)
WHERE s.name = 'dbo' AND t.name IN ('inv_documento','inv_movimiento','inv_concepto','inv_regdocum',
    'inv_documentoestado','inv_documentoalm','gen_almacen','gen_producto','gen_medida','gen_usuario',
    'inv_documentogasto','cos_centro','inv_movimientomlc','inv_documentocta','inv_movimientogasto',
    'cos_subelementogasto','cos_partida','inv_existencia','inv_existenciaalm')
ORDER BY t.name;";

    // ───────────────────────── MODO B: vistas originales ─────────────────────────

    public const string VistaBAlmacen = @"
SELECT [Fecha], [Numero], [Cod CC], [Desc CC], [COD OP], [OP], [codigo], [Desc Producto],
       [Cantidad], [Importe CUP], [Importe CUC], [Almacen], [Partida], [Subelemento],
       [descripcion], [Cuenta CUP], [Cuenta CUC], [Cta Inv CUP], [UM], [numctrl], [Estado], [ordenv]
FROM dbo.AInvGastoCCostoAlmacen;";

    /// <summary>Comparación clave-a-clave: externa (misma semántica INNER de la vista, ambos signos) vs vista.</summary>
    public const string ComparacionAB = @"
WITH externa AS (
    SELECT CONVERT(varchar(10), d.fecha, 120) AS fecha, d.numero, p.codigo,
           CAST(m.cantidad * rd.tipo * -1 AS numeric(19,6)) AS cant,
           CAST(m.importe * rd.tipo * -1 AS numeric(19,6))  AS imp
    FROM dbo.inv_documento d
    JOIN dbo.inv_concepto c  ON c.idconcepto = d.idconcepto
    JOIN dbo.inv_regdocum rd ON rd.idregdocum = c.idregdocum
    JOIN dbo.inv_documentoestado es ON es.idestado = d.idestado
    JOIN dbo.inv_documentoalm da ON da.iddocumento = d.iddocumento
    JOIN dbo.gen_almacen al ON al.idalmacen = da.idalmacen
    INNER JOIN dbo.inv_documentogasto dg ON dg.iddocumento = d.iddocumento
    INNER JOIN dbo.cos_centro cc ON cc.idcentro = dg.idcentro
    JOIN dbo.inv_movimiento m ON m.iddocumento = d.iddocumento
    JOIN dbo.gen_producto p  ON p.idproducto = m.idproducto
    INNER JOIN dbo.inv_movimientogasto mg ON mg.idmovimiento = m.idmovimiento
    INNER JOIN dbo.cos_subelementogasto sg ON sg.idsubelemento = mg.idsubelemento
    INNER JOIN dbo.inv_documentocta dct ON dct.iddocumento = d.iddocumento
    INNER JOIN dbo.inv_existencia ex ON ex.idproducto = m.idproducto
    INNER JOIN dbo.inv_existenciaalm ea ON ea.idexistencia = ex.idexistencia AND ea.idalmacen = al.idalmacen
    WHERE d.fecha >= @FechaIni AND d.fecha < DATEADD(day, 1, @FechaFin)
),
vista AS (
    SELECT CONVERT(varchar(10), [Fecha], 120) AS fecha, [Numero] AS numero, [codigo] AS codigo,
           CAST([Cantidad] AS numeric(19,6)) AS cant,
           CAST([Importe CUP] AS numeric(19,6)) AS imp
    FROM dbo.AInvGastoCCostoAlmacen
    WHERE [Fecha] >= @FechaIni AND [Fecha] < DATEADD(day, 1, @FechaFin)
),
e AS (SELECT fecha, numero, codigo, cant, imp, COUNT(*) n FROM externa GROUP BY fecha, numero, codigo, cant, imp),
v AS (SELECT fecha, numero, codigo, cant, imp, COUNT(*) n FROM vista  GROUP BY fecha, numero, codigo, cant, imp)
SELECT
    (SELECT ISNULL(SUM(n),0) FROM e)                     AS LineasExterna,
    (SELECT ISNULL(SUM(n),0) FROM v)                     AS LineasVista,
    (SELECT COUNT(*) FROM e JOIN v ON e.fecha=v.fecha AND e.numero=v.numero AND e.codigo=v.codigo AND e.cant=v.cant) AS Coincidentes,
    (SELECT COUNT(*) FROM e LEFT JOIN v ON e.fecha=v.fecha AND e.numero=v.numero AND e.codigo=v.codigo AND e.cant=v.cant WHERE v.fecha IS NULL) AS SoloExterna,
    (SELECT COUNT(*) FROM v LEFT JOIN e ON e.fecha=v.fecha AND e.numero=v.numero AND e.codigo=v.codigo AND e.cant=v.cant WHERE e.fecha IS NULL) AS SoloVista,
    (SELECT ISNULL(SUM(cant*n),0) FROM e)                AS SumCantExt,
    (SELECT ISNULL(SUM(cant*n),0) FROM v)                AS SumCantVis,
    (SELECT ISNULL(SUM(imp*n),0) FROM e)                 AS SumImpExt,
    (SELECT ISNULL(SUM(imp*n),0) FROM v)                 AS SumImpVis;";

    /// <summary>Detalle de diferencias (primeras 200) para el diagnóstico.</summary>
    public const string ComparacionDiferencias = @"
WITH externa AS (
    SELECT CONVERT(varchar(10), d.fecha, 120) AS fecha, d.numero, p.codigo,
           CAST(m.cantidad * rd.tipo * -1 AS numeric(19,6)) AS cant
    FROM dbo.inv_documento d
    JOIN dbo.inv_concepto c  ON c.idconcepto = d.idconcepto
    JOIN dbo.inv_regdocum rd ON rd.idregdocum = c.idregdocum
    JOIN dbo.inv_documentoestado es ON es.idestado = d.idestado
    JOIN dbo.inv_documentoalm da ON da.iddocumento = d.iddocumento
    JOIN dbo.gen_almacen al ON al.idalmacen = da.idalmacen
    INNER JOIN dbo.inv_documentogasto dg ON dg.iddocumento = d.iddocumento
    INNER JOIN dbo.cos_centro cc ON cc.idcentro = dg.idcentro
    JOIN dbo.inv_movimiento m ON m.iddocumento = d.iddocumento
    JOIN dbo.gen_producto p  ON p.idproducto = m.idproducto
    INNER JOIN dbo.inv_movimientogasto mg ON mg.idmovimiento = m.idmovimiento
    INNER JOIN dbo.cos_subelementogasto sg ON sg.idsubelemento = mg.idsubelemento
    INNER JOIN dbo.inv_documentocta dct ON dct.iddocumento = d.iddocumento
    INNER JOIN dbo.inv_existencia ex ON ex.idproducto = m.idproducto
    INNER JOIN dbo.inv_existenciaalm ea ON ea.idexistencia = ex.idexistencia AND ea.idalmacen = al.idalmacen
    WHERE d.fecha >= @FechaIni AND d.fecha < DATEADD(day, 1, @FechaFin)
),
vista AS (
    SELECT CONVERT(varchar(10), [Fecha], 120) AS fecha, [Numero] AS numero, [codigo] AS codigo,
           CAST([Cantidad] AS numeric(19,6)) AS cant
    FROM dbo.AInvGastoCCostoAlmacen
    WHERE [Fecha] >= @FechaIni AND [Fecha] < DATEADD(day, 1, @FechaFin)
),
e AS (SELECT fecha, numero, codigo, cant, COUNT(*) n FROM externa GROUP BY fecha, numero, codigo, cant),
v AS (SELECT fecha, numero, codigo, cant, COUNT(*) n FROM vista  GROUP BY fecha, numero, codigo, cant)
SELECT TOP (200) COALESCE(e.fecha, v.fecha) AS fecha, COALESCE(e.numero, v.numero) AS numero,
       COALESCE(e.codigo, v.codigo) AS codigo,
       CASE WHEN e.fecha IS NULL THEN 'SOLO_VISTA'
            WHEN v.fecha IS NULL THEN 'SOLO_EXTERNA'
            ELSE 'REPETICIONES' END AS tipo,
       ISNULL(e.n, 0) AS n_externa, ISNULL(v.n, 0) AS n_vista
FROM e FULL OUTER JOIN v ON e.fecha=v.fecha AND e.numero=v.numero AND e.codigo=v.codigo AND e.cant=v.cant
WHERE e.fecha IS NULL OR v.fecha IS NULL OR e.n <> v.n
ORDER BY 1, 2, 3;";

    public const string VistaBCount = "SELECT COUNT(*) FROM dbo.AInvGastoCCostoAlmacen;";
}
