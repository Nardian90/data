-- ============================================================
-- DataExtractor — Misión 002 · Consulta: DIAGNÓSTICO: ESQUEMA, MOTOR, RANGO Y COMPARACIÓN MODO A↔B
-- Solo lectura. Parametrizada. Sin dependencias de vistas/UDF.
-- ============================================================

-- 1) Verificación de esquema (19 tablas requeridas)
SELECT t.name AS tabla,
       CAST(p.rows AS bigint) AS filas
FROM sys.tables t
JOIN sys.schemas s ON s.schema_id = t.schema_id
JOIN sys.partitions p ON p.object_id = t.object_id AND p.index_id IN (0,1)
WHERE s.name = 'dbo' AND t.name IN ('inv_documento','inv_movimiento','inv_concepto','inv_regdocum',
    'inv_documentoestado','inv_documentoalm','gen_almacen','gen_producto','gen_medida','gen_usuario',
    'inv_documentogasto','cos_centro','inv_movimientomlc','inv_documentocta','inv_movimientogasto',
    'cos_subelementogasto','cos_partida','inv_existencia','inv_existenciaalm')
ORDER BY t.name;

-- 2) Información del motor
SELECT @@VERSION;
SELECT DB_NAME() AS base, SUSER_SNAME() AS usuario, @@SERVERNAME AS servidor;
SELECT compatibility_level, collation_name FROM sys.databases WHERE name = DB_NAME();

-- 3) Rango histórico de documentos
SELECT MIN(fecha), MAX(fecha) FROM dbo.inv_documento;

-- 4) Vista original MODO B (paginada: añadir WHERE/OFFSET según necesidad)
SELECT [Fecha], [Numero], [Cod CC], [Desc CC], [COD OP], [OP], [codigo], [Desc Producto],
       [Cantidad], [Importe CUP], [Importe CUC], [Almacen], [Partida], [Subelemento],
       [descripcion], [Cuenta CUP], [Cuenta CUC], [Cta Inv CUP], [UM], [numctrl], [Estado], [ordenv]
FROM dbo.AInvGastoCCostoAlmacen;

-- 5) Comparación clave-a-clave externa vs vista (requiere @FechaIni/@FechaFin)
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
    (SELECT ISNULL(SUM(imp*n),0) FROM v)                 AS SumImpVis;

-- 6) Detalle de diferencias (primeras 200)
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
ORDER BY 1, 2, 3;
