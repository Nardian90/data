-- ============================================================
-- DataExtractor — Misión 002 · Consulta: VALES DE SALIDA POR RECURSOS (MODO A)
-- Solo lectura. Parametrizada. Sin dependencias de vistas/UDF.
-- Regla de signo original Versat: cantidad * inv_regdocum.tipo * -1
-- Límite superior de fecha EXCLUSIVO (incluye el último día completo).
-- ============================================================

-- Parámetros: @FechaIni, @FechaFin, @RecursoCod, @RecursoDesc, @AlmacenCod,
--             @IdEstado, @IdCentro, @IdUsuario, @ConSep (ids de concepto separados por coma; NULL = todos),
--             @Orden (whitelist), @Pagina, @PorPagina

DECLARE @FechaIni date = '2019-06-01', @FechaFin date = '2026-11-30';
DECLARE @RecursoCod varchar(60) = NULL, @RecursoDesc varchar(120) = NULL, @AlmacenCod varchar(40) = NULL;
DECLARE @IdEstado int = NULL, @IdCentro int = NULL, @IdUsuario int = NULL, @ConSep varchar(4000) = NULL;
DECLARE @Pagina int = 1, @PorPagina int = 200;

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
AND (@RecursoCod  IS NULL OR p.codigo      LIKE '%' + @RecursoCod + '%')
  AND (@RecursoDesc IS NULL OR p.descripcion LIKE '%' + @RecursoDesc + '%')
  AND (@AlmacenCod  IS NULL OR al.codigo = @AlmacenCod)
  AND (@IdEstado    IS NULL OR es.idestado = @IdEstado)
  AND (@IdCentro    IS NULL OR cc.idcentro = @IdCentro)
  AND (@IdUsuario   IS NULL OR d.idusuario = @IdUsuario)
  AND (@ConSep      IS NULL OR c.idconcepto IN (SELECT TRY_CONVERT(int, value) FROM STRING_SPLIT(@ConSep, ',') WHERE value <> '' AND TRY_CONVERT(int, value) IS NOT NULL))
ORDER BY d.fecha, d.iddocumento, p.codigo, m.idmovimiento
OFFSET (@Pagina - 1) * @PorPagina ROWS FETCH NEXT @PorPagina ROWS ONLY;
