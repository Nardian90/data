-- AactaConcProducc1 — consulta autocontenida DataExtractor (Electron)
-- Origen: vista dbo.AactaConcProducc del respaldo VERSAT 2026-12-07 (laboratorio aislado).
-- Vistas intermedias expandidas como CTE (orden hoja→raíz): ADispon3, ADispon4, ADispon6
-- Generado por scripts/el001_expand.py a partir de sys.sql_modules; no editar a mano.
WITH
  cte_ADispon3 AS (
    SELECT     TOP (100) PERCENT dbo.Fac_CodProduccion.idproducto, dbo.Fac_PrecioProduccion.idmoneda, MAX(dbo.Fac_PrecioProduccion.idprecio) AS idprecio
FROM         dbo.Fac_CodProduccion INNER JOIN
                      dbo.Fac_PrecioProduccion ON dbo.Fac_CodProduccion.idproduccion = dbo.Fac_PrecioProduccion.idproduccion
GROUP BY dbo.Fac_CodProduccion.idproducto, dbo.Fac_PrecioProduccion.idmoneda
ORDER BY dbo.Fac_CodProduccion.idproducto, dbo.Fac_PrecioProduccion.idmoneda
  ),
  cte_ADispon4 AS (
    SELECT     TOP (100) PERCENT dbo.Fac_CodProduccion.idproducto, dbo.Fac_PrecioProduccion.idmoneda, dbo.Fac_PrecioProduccion.precio
FROM         dbo.Fac_CodProduccion INNER JOIN
                      dbo.Fac_PrecioProduccion ON dbo.Fac_CodProduccion.idproduccion = dbo.Fac_PrecioProduccion.idproduccion INNER JOIN
                      cte_ADispon3 ON dbo.Fac_CodProduccion.idproducto = cte_ADispon3.idproducto AND dbo.Fac_PrecioProduccion.idmoneda = cte_ADispon3.idmoneda AND 
                      dbo.Fac_PrecioProduccion.idprecio = cte_ADispon3.idprecio
WHERE     (dbo.Fac_PrecioProduccion.idmoneda = 1)
ORDER BY dbo.Fac_CodProduccion.idproducto, dbo.Fac_PrecioProduccion.idmoneda
  ),
  cte_ADispon6 AS (
    SELECT     TOP (100) PERCENT dbo.Fac_CodProduccion.idproducto, dbo.Fac_PrecioProduccion.fecha AS [fecha.], dbo.Fac_PrecioProduccion.idmoneda, dbo.Fac_PrecioProduccion.precio
FROM         dbo.Fac_CodProduccion INNER JOIN
                      dbo.Fac_PrecioProduccion ON dbo.Fac_CodProduccion.idproduccion = dbo.Fac_PrecioProduccion.idproduccion INNER JOIN
                      cte_ADispon3 ON dbo.Fac_CodProduccion.idproducto = cte_ADispon3.idproducto AND dbo.Fac_PrecioProduccion.idmoneda = cte_ADispon3.idmoneda AND 
                      dbo.Fac_PrecioProduccion.idprecio = cte_ADispon3.idprecio
WHERE     (dbo.Fac_PrecioProduccion.idmoneda = 2)
ORDER BY dbo.Fac_CodProduccion.idproducto, dbo.Fac_PrecioProduccion.idmoneda
  ),
  cte_resultado AS (
SELECT     TOP (100) PERCENT dbo.gen_almacen.codigo AS CodAlm, dbo.gen_almacen.nombre AS NomAlm, dbo.inv_documento.fecha, dbo.inv_documento.numero, dbo.inv_documentoorden.orden AS Pedido, 
                      dbo.inv_documento.numctrl AS Acta, dbo.gen_producto.codigo, dbo.gen_producto.descripcion, dbo.gen_medida.clave, dbo.inv_movimiento.cantidad * dbo.inv_regdocum.tipo AS cant, 
                      dbo.inv_movimiento.precio AS PcCUP, dbo.inv_movimiento.importe * dbo.inv_regdocum.tipo AS impCUP, dbo.inv_movimientomlc.precio AS PcCUC, 
                      dbo.inv_movimientomlc.importe * dbo.inv_regdocum.tipo AS impCUC, cte_ADispon4.precio AS PvCUP, dbo.inv_movimiento.cantidad * dbo.inv_regdocum.tipo * cte_ADispon4.precio AS ImpVcup, 
                      cte_ADispon6.precio AS PvCUC, dbo.inv_movimiento.cantidad * dbo.inv_regdocum.tipo * cte_ADispon6.precio AS ImpVcuc, dbo.inv_concepto.codigo AS [Cod concepto], 
                      dbo.inv_concepto.descripcion AS Concepto, cos_centro_1.clave AS CodCentroC, cos_centro_1.descripcion AS DesCCosto, dbo.cos_centro.clavenivel, dbo.cos_centro.descripcion AS DesClaveNivel, 
                      dbo.inv_documento.iddocumento
FROM         dbo.cos_centro INNER JOIN
                      dbo.inv_documentogasto ON dbo.cos_centro.idcentro = dbo.inv_documentogasto.idcentro INNER JOIN
                      dbo.cos_aperturasub ON dbo.cos_centro.idapertura = dbo.cos_aperturasub.idapertura INNER JOIN
                      dbo.cos_centro AS cos_centro_1 ON dbo.cos_aperturasub.idcentro = cos_centro_1.idcentro RIGHT OUTER JOIN
                      dbo.inv_documento INNER JOIN
                      dbo.inv_movimiento ON dbo.inv_documento.iddocumento = dbo.inv_movimiento.iddocumento INNER JOIN
                      dbo.gen_producto ON dbo.inv_movimiento.idproducto = dbo.gen_producto.idproducto INNER JOIN
                      dbo.gen_medida ON dbo.inv_movimiento.idmedida = dbo.gen_medida.idmedida INNER JOIN
                      dbo.inv_documentoalm ON dbo.inv_documento.iddocumento = dbo.inv_documentoalm.iddocumento INNER JOIN
                      dbo.inv_concepto ON dbo.inv_documento.idconcepto = dbo.inv_concepto.idconcepto INNER JOIN
                      dbo.inv_regdocum ON dbo.inv_concepto.idregdocum = dbo.inv_regdocum.idregdocum INNER JOIN
                      dbo.gen_almacen ON dbo.inv_documentoalm.idalmacen = dbo.gen_almacen.idalmacen LEFT OUTER JOIN
                      cte_ADispon4 ON dbo.gen_producto.idproducto = cte_ADispon4.idproducto LEFT OUTER JOIN
                      cte_ADispon6 ON dbo.gen_producto.idproducto = cte_ADispon6.idproducto ON dbo.inv_documentogasto.iddocumento = dbo.inv_documento.iddocumento LEFT OUTER JOIN
                      dbo.inv_documentoorden ON dbo.inv_documento.iddocumento = dbo.inv_documentoorden.iddocumento LEFT OUTER JOIN
                      dbo.inv_movimientomlc ON dbo.inv_movimiento.idmovimiento = dbo.inv_movimientomlc.idmovimiento
WHERE     (dbo.inv_documento.idconcepto = 51) OR
                      (dbo.inv_documento.idconcepto = 52) OR
                      (dbo.inv_documento.idconcepto = 38) OR
                      (dbo.inv_documento.idconcepto = 39) OR
                      (dbo.inv_documento.idconcepto = 15) OR
                      (dbo.inv_documento.idconcepto = 22) OR
                      (dbo.inv_documento.idconcepto = 40) OR
                      (dbo.inv_documento.idconcepto = 41) OR
                      (dbo.inv_documento.idconcepto = 56) OR
                      (dbo.inv_documento.idconcepto = 57)
ORDER BY CodAlm
  )
SELECT * FROM cte_resultado
