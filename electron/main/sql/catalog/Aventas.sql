-- Aventas — consulta autocontenida DataExtractor (Electron)
-- Origen: vista dbo.Aventas del respaldo VERSAT 2026-12-07 (laboratorio aislado).
-- Vistas intermedias expandidas como CTE (orden hoja→raíz): ADispon3, ADispon4, ADispon6, AactaConcProducc, Aop-productos2, Aop-productos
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
  cte_AactaConcProducc AS (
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
  ),
  cte_Aop_productos2 AS (
    SELECT     codigo, MAX(iddocumento) AS iddocumento
FROM         cte_AactaConcProducc
GROUP BY codigo
  ),
  cte_Aop_productos AS (
    SELECT     cte_AactaConcProducc.codigo, cte_AactaConcProducc.clavenivel
FROM         cte_AactaConcProducc INNER JOIN
                      cte_Aop_productos2 ON cte_AactaConcProducc.iddocumento = cte_Aop_productos2.iddocumento AND cte_AactaConcProducc.codigo = cte_Aop_productos2.codigo
  ),
  cte_resultado AS (
SELECT        TOP (100) PERCENT dbo.fac_factura.NumCons, CASE WHEN dbo.gen_producto.codigo IS NULL THEN dbo.Fac_CodServicios.codigo ELSE dbo.gen_producto.codigo END AS Codigo, 
                         CASE WHEN dbo.gen_producto.descripcion IS NULL THEN dbo.Fac_CodServicios.descripcion ELSE dbo.gen_producto.descripcion END AS Descripcion, dbo.gen_medida.clave AS UM, dbo.Fac_DetalleBS.Cantidad, 
                         dbo.Fac_DetalleBS.preciomn AS PrecioCUC, dbo.Fac_DetalleBS.preciomlc AS PrecioCUP, dbo.Fac_DetalleBS.Importemn AS ImporteCUC, dbo.Fac_DetalleBS.ImporteMlc AS ImporteCUP, dbo.fac_factura.Resumen, 
                         dbo.Fac_Estadodoc.descripcion AS Estado, dbo.gen_entidad.codigo AS codEmpr, dbo.gen_entidad.nombre, dbo.gen_almacen.codigo AS ALMAC, dbo.fac_factura.fecha, dbo.con_cuenta.clave AS CtaCUP, 
                         dbo.inv_movimiento.precio AS PCostoCUP, dbo.inv_movimiento.importe AS ImpteCtoCUP, dbo.inv_movimientomlc.precio AS PCostoCUC, dbo.inv_movimientomlc.importe AS ImpteCtoCUC, cte_Aop_productos.clavenivel, 
                         dbo.fac_factura.observacion, dbo.Fac_DetallePropiedad.detalle AS Contrato, dbo.fac_piefactura.nombretrans, dbo.fac_piefactura.chapa, dbo.fac_piefactura.licenciatrans, dbo.fac_piefactura.citrans
FROM            dbo.fac_piefactura RIGHT OUTER JOIN
                         dbo.Fac_MonedaCtaIngreso INNER JOIN
                         dbo.Fac_Estadodoc INNER JOIN
                         dbo.fac_factura INNER JOIN
                         dbo.Fac_DetalleBS ON dbo.fac_factura.idfactura = dbo.Fac_DetalleBS.idfactura INNER JOIN
                         dbo.gen_medida ON dbo.Fac_DetalleBS.idmedida = dbo.gen_medida.idmedida ON dbo.Fac_Estadodoc.idestado = dbo.fac_factura.idestado INNER JOIN
                         dbo.gen_entidad ON dbo.fac_factura.identidad = dbo.gen_entidad.identidad INNER JOIN
                         dbo.Fac_CtoIngresos ON dbo.Fac_DetalleBS.idctocontrap = dbo.Fac_CtoIngresos.idCtoIngreso ON dbo.Fac_MonedaCtaIngreso.idctoingreso = dbo.Fac_CtoIngresos.idCtoIngreso INNER JOIN
                         dbo.con_cuenta ON dbo.Fac_MonedaCtaIngreso.idCuenta = dbo.con_cuenta.idcuenta ON dbo.fac_piefactura.idfactura = dbo.fac_factura.idfactura LEFT OUTER JOIN
                         dbo.Fac_DetallePropiedad ON dbo.fac_factura.idfactura = dbo.Fac_DetallePropiedad.idfactura LEFT OUTER JOIN
                         cte_Aop_productos RIGHT OUTER JOIN
                         dbo.inv_documento INNER JOIN
                         dbo.fac_documentoinv ON dbo.inv_documento.iddocumento = dbo.fac_documentoinv.iddocumento INNER JOIN
                         dbo.inv_movimiento ON dbo.inv_documento.iddocumento = dbo.inv_movimiento.iddocumento INNER JOIN
                         dbo.gen_producto INNER JOIN
                         dbo.Fac_DetalleBSI ON dbo.gen_producto.idproducto = dbo.Fac_DetalleBSI.idproducto ON dbo.inv_movimiento.idproducto = dbo.gen_producto.idproducto ON 
                         cte_Aop_productos.codigo = dbo.gen_producto.codigo LEFT OUTER JOIN
                         dbo.inv_movimientomlc ON dbo.inv_movimiento.idmovimiento = dbo.inv_movimientomlc.idmovimiento ON dbo.gen_medida.idmedida = dbo.inv_movimiento.idmedida AND 
                         dbo.fac_factura.idfactura = dbo.fac_documentoinv.idfactura AND dbo.gen_medida.idmedida = dbo.gen_producto.idmedida AND dbo.Fac_DetalleBS.iddetalle = dbo.Fac_DetalleBSI.iddetalle LEFT OUTER JOIN
                         dbo.Fac_detalleBSS RIGHT OUTER JOIN
                         dbo.Fac_CodServicios ON dbo.Fac_detalleBSS.idservicio = dbo.Fac_CodServicios.idservicio ON dbo.Fac_DetalleBS.iddetalle = dbo.Fac_detalleBSS.iddetalle LEFT OUTER JOIN
                         dbo.gen_almacen ON dbo.Fac_DetalleBSI.idalmacen = dbo.gen_almacen.idalmacen
WHERE        (dbo.fac_factura.Resumen = 0) AND (dbo.Fac_Estadodoc.idestado = '1' OR
                         dbo.Fac_Estadodoc.idestado = '2' OR
                         dbo.Fac_Estadodoc.idestado = '3') AND (dbo.Fac_MonedaCtaIngreso.idmoneda = 1) AND (dbo.Fac_DetallePropiedad.idpropiedad = 1 OR
                         dbo.Fac_DetallePropiedad.idpropiedad IS NULL)
ORDER BY dbo.fac_factura.NumCons
  )
SELECT * FROM cte_resultado
