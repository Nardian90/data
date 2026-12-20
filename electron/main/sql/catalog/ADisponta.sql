-- ADisponta — consulta autocontenida DataExtractor (Electron)
-- Origen: vista dbo.ADisponta del respaldo VERSAT 2026-12-07 (laboratorio aislado).
-- Vistas intermedias expandidas como CTE (orden hoja→raíz): ADispon2ta, ADispon5Fta, ADispon7PFta
-- Generado por scripts/el001_expand.py a partir de sys.sql_modules; no editar a mano.
WITH
  cte_ADispon2ta AS (
    SELECT     TOP (100) PERCENT dbo.gen_producto.codigo, dbo.gen_producto.descripcion, dbo.gen_medida.clave, dbo.inv_documento.idestado, dbo.inv_movimiento.idproducto, 
                      dbo.inv_documentoalm.idalmacen, SUM(dbo.inv_movimiento.cantidad * dbo.inv_regdocum.tipo) AS cant, SUM(dbo.inv_movimiento.importe * dbo.inv_regdocum.tipo) AS impCUP, 
                      SUM(dbo.inv_movimientomlc.importe * dbo.inv_regdocum.tipo) AS impCUC
FROM         dbo.inv_documento INNER JOIN
                      dbo.inv_movimiento ON dbo.inv_documento.iddocumento = dbo.inv_movimiento.iddocumento INNER JOIN
                      dbo.gen_producto ON dbo.inv_movimiento.idproducto = dbo.gen_producto.idproducto INNER JOIN
                      dbo.gen_medida ON dbo.inv_movimiento.idmedida = dbo.gen_medida.idmedida INNER JOIN
                      dbo.inv_documentoalm ON dbo.inv_documento.iddocumento = dbo.inv_documentoalm.iddocumento INNER JOIN
                      dbo.inv_concepto ON dbo.inv_documento.idconcepto = dbo.inv_concepto.idconcepto INNER JOIN
                      dbo.inv_regdocum ON dbo.inv_concepto.idregdocum = dbo.inv_regdocum.idregdocum LEFT OUTER JOIN
                      dbo.inv_movimientomlc ON dbo.inv_movimiento.idmovimiento = dbo.inv_movimientomlc.idmovimiento
GROUP BY dbo.gen_producto.codigo, dbo.gen_producto.descripcion, dbo.gen_medida.clave, dbo.inv_documento.idestado, dbo.inv_movimiento.idproducto, dbo.inv_documentoalm.idalmacen
HAVING      (dbo.inv_documento.idestado = 2)
  ),
  cte_ADispon5Fta AS (
    SELECT     dbo.gen_almacen.codigo, dbo.fac_factura.idestado, dbo.Fac_DetalleBSI.idproducto, SUM(dbo.Fac_DetalleBS.Cantidad) AS Cantidad, SUM(dbo.Fac_DetalleBS.Importemn) AS Importemn, 
                      SUM(dbo.Fac_DetalleBS.ImporteMlc) AS ImporteMlc, dbo.Fac_DetalleBSI.idalmacen
FROM         dbo.Fac_DetalleBSI INNER JOIN
                      dbo.Fac_DetalleBS ON dbo.Fac_DetalleBSI.iddetalle = dbo.Fac_DetalleBS.iddetalle INNER JOIN
                      dbo.fac_factura ON dbo.Fac_DetalleBS.idfactura = dbo.fac_factura.idfactura INNER JOIN
                      dbo.gen_almacen ON dbo.Fac_DetalleBSI.idalmacen = dbo.gen_almacen.idalmacen
GROUP BY dbo.gen_almacen.codigo, dbo.fac_factura.idestado, dbo.Fac_DetalleBSI.idproducto, dbo.Fac_DetalleBSI.idalmacen
HAVING      (dbo.fac_factura.idestado = 1)
  ),
  cte_ADispon7PFta AS (
    SELECT     dbo.gen_almacen.codigo, dbo.Fac_PreFactura.idestado, dbo.Fac_PFDetalleBSI.idproducto, SUM(dbo.Fac_PFDetalleBS.Cantidad) AS Cantidad, SUM(dbo.Fac_PFDetalleBS.importemn) AS importemn, 
                      SUM(dbo.Fac_PFDetalleBS.importemlc) AS importemlc, dbo.Fac_PreFactura.reserva, dbo.Fac_PreFactura.fecha, dbo.Fac_PreFactura.diareserva, 
                      dbo.Fac_PreFactura.fecha + dbo.Fac_PreFactura.diareserva AS Expr1, dbo.Fac_PFDetalleBSI.idalmacen
FROM         dbo.Fac_PFDetalleBS INNER JOIN
                      dbo.Fac_PreFactura ON dbo.Fac_PFDetalleBS.idprefactura = dbo.Fac_PreFactura.idprefactura INNER JOIN
                      dbo.Fac_PFDetalleBSI ON dbo.Fac_PFDetalleBS.iddetalle = dbo.Fac_PFDetalleBSI.iddetalle INNER JOIN
                      dbo.gen_almacen ON dbo.Fac_PFDetalleBSI.idalmacen = dbo.gen_almacen.idalmacen
GROUP BY dbo.gen_almacen.codigo, dbo.Fac_PreFactura.idestado, dbo.Fac_PFDetalleBSI.idproducto, dbo.Fac_PreFactura.fecha, dbo.Fac_PreFactura.diareserva, 
                      dbo.Fac_PreFactura.fecha + dbo.Fac_PreFactura.diareserva, dbo.Fac_PFDetalleBSI.idalmacen, dbo.Fac_PreFactura.reserva
HAVING      (dbo.Fac_PreFactura.idestado = 1) AND (dbo.Fac_PreFactura.reserva = 1)
  ),
  cte_resultado AS (
SELECT        TOP (100) PERCENT dbo.gen_almacen.codigo AS CodAlm, dbo.gen_almacen.nombre AS NombAlm, dbo.gen_producto.codigo, dbo.gen_producto.descripcion, dbo.gen_medida.clave AS UM, dbo.con_cuenta.clave AS CtaCUP, 
                         con_cuenta_1.clave AS CtaCUC, ISNULL(dbo.inv_existencia.cantidad, 0) + ISNULL(cte_ADispon2ta.cant, 0) - ISNULL(cte_ADispon5Fta.Cantidad, 0) AS Existencia, ISNULL(cte_ADispon7PFta.Cantidad, 0) AS Reservada, 
                         ISNULL(dbo.inv_existencia.cantidad, 0) + ISNULL(cte_ADispon2ta.cant, 0) - ISNULL(cte_ADispon5Fta.Cantidad, 0) - ISNULL(cte_ADispon7PFta.Cantidad, 0) AS Disponible, CASE WHEN ((ISNULL(dbo.inv_existencia.cantidad, 0) 
                         + ISNULL(cte_ADispon2ta.cant, 0)) <> 0) THEN ROUND((ISNULL(dbo.inv_existencia.importemn, 0) + ISNULL(cte_ADispon2ta.impCUP, 0)) / (ISNULL(dbo.inv_existencia.cantidad, 0) + ISNULL(cte_ADispon2ta.cant, 0)), 5) 
                         ELSE 0 END AS [Precio CUP], (ISNULL(dbo.inv_existencia.cantidad, 0) + ISNULL(cte_ADispon2ta.cant, 0) - ISNULL(cte_ADispon5Fta.Cantidad, 0)) * (CASE WHEN ((ISNULL(dbo.inv_existencia.cantidad, 0) 
                         + ISNULL(cte_ADispon2ta.cant, 0)) <> 0) THEN ROUND((ISNULL(dbo.inv_existencia.importemn, 0) + ISNULL(cte_ADispon2ta.impCUP, 0)) / (ISNULL(dbo.inv_existencia.cantidad, 0) + ISNULL(cte_ADispon2ta.cant, 0)), 5) 
                         ELSE 0 END) AS ImpteCUP, CASE WHEN ((ISNULL(dbo.inv_existencia.cantidad, 0) + ISNULL(cte_ADispon2ta.cant, 0)) <> 0) THEN ROUND((ISNULL(dbo.inv_existencia.importemlc, 0) + ISNULL(cte_ADispon2ta.impCUC, 0)) 
                         / (ISNULL(dbo.inv_existencia.cantidad, 0) + ISNULL(cte_ADispon2ta.cant, 0)), 5) ELSE 0 END AS [Precio CUC], (ISNULL(dbo.inv_existencia.cantidad, 0) + ISNULL(cte_ADispon2ta.cant, 0) - ISNULL(cte_ADispon5Fta.Cantidad, 0)) 
                         * (CASE WHEN ((ISNULL(dbo.inv_existencia.cantidad, 0) + ISNULL(cte_ADispon2ta.cant, 0)) <> 0) THEN ROUND((ISNULL(dbo.inv_existencia.importemlc, 0) + ISNULL(cte_ADispon2ta.impCUC, 0)) 
                         / (ISNULL(dbo.inv_existencia.cantidad, 0) + ISNULL(cte_ADispon2ta.cant, 0)), 5) ELSE 0 END) AS ImpteCUC
FROM            dbo.con_cuenta INNER JOIN
                         dbo.inv_existencia INNER JOIN
                         dbo.inv_existenciaalm ON dbo.inv_existencia.idexistencia = dbo.inv_existenciaalm.idexistencia INNER JOIN
                         dbo.gen_almacen ON dbo.inv_existenciaalm.idalmacen = dbo.gen_almacen.idalmacen INNER JOIN
                         dbo.gen_medida ON dbo.inv_existencia.idmedida = dbo.gen_medida.idmedida ON dbo.con_cuenta.idcuenta = dbo.inv_existencia.idcuentamn LEFT OUTER JOIN
                         dbo.con_cuenta AS con_cuenta_1 ON dbo.inv_existencia.idcuentamlc = con_cuenta_1.idcuenta LEFT OUTER JOIN
                         cte_ADispon2ta ON dbo.gen_almacen.idalmacen = cte_ADispon2ta.idalmacen AND dbo.inv_existencia.idproducto = cte_ADispon2ta.idproducto LEFT OUTER JOIN
                         cte_ADispon5Fta ON dbo.gen_almacen.idalmacen = cte_ADispon5Fta.idalmacen AND dbo.inv_existencia.idproducto = cte_ADispon5Fta.idproducto LEFT OUTER JOIN
                         cte_ADispon7PFta ON dbo.inv_existencia.idproducto = cte_ADispon7PFta.idproducto LEFT OUTER JOIN
                         dbo.gen_producto ON dbo.inv_existencia.idproducto = dbo.gen_producto.idproducto
GROUP BY dbo.gen_producto.codigo, dbo.gen_producto.descripcion, dbo.gen_medida.clave, ISNULL(dbo.inv_existencia.cantidad, 0) + ISNULL(cte_ADispon2ta.cant, 0) - ISNULL(cte_ADispon5Fta.Cantidad, 0), 
                         ISNULL(cte_ADispon7PFta.Cantidad, 0), ISNULL(dbo.inv_existencia.cantidad, 0) + ISNULL(cte_ADispon2ta.cant, 0) - ISNULL(cte_ADispon5Fta.Cantidad, 0) - ISNULL(cte_ADispon7PFta.Cantidad, 0), 
                         CASE WHEN ((ISNULL(dbo.inv_existencia.cantidad, 0) + ISNULL(cte_ADispon2ta.cant, 0)) <> 0) THEN ROUND((ISNULL(dbo.inv_existencia.importemn, 0) + ISNULL(cte_ADispon2ta.impCUP, 0)) 
                         / (ISNULL(dbo.inv_existencia.cantidad, 0) + ISNULL(cte_ADispon2ta.cant, 0)), 5) ELSE 0 END, CASE WHEN ((ISNULL(dbo.inv_existencia.cantidad, 0) + ISNULL(cte_ADispon2ta.cant, 0)) <> 0) 
                         THEN ROUND((ISNULL(dbo.inv_existencia.importemlc, 0) + ISNULL(cte_ADispon2ta.impCUC, 0)) / (ISNULL(dbo.inv_existencia.cantidad, 0) + ISNULL(cte_ADispon2ta.cant, 0)), 5) ELSE 0 END, dbo.gen_almacen.codigo, 
                         dbo.gen_almacen.nombre, (ISNULL(dbo.inv_existencia.cantidad, 0) + ISNULL(cte_ADispon2ta.cant, 0) - ISNULL(cte_ADispon5Fta.Cantidad, 0)) * (CASE WHEN ((ISNULL(dbo.inv_existencia.cantidad, 0) 
                         + ISNULL(cte_ADispon2ta.cant, 0)) <> 0) THEN ROUND((ISNULL(dbo.inv_existencia.importemn, 0) + ISNULL(cte_ADispon2ta.impCUP, 0)) / (ISNULL(dbo.inv_existencia.cantidad, 0) + ISNULL(cte_ADispon2ta.cant, 0)), 5) 
                         ELSE 0 END), (ISNULL(dbo.inv_existencia.cantidad, 0) + ISNULL(cte_ADispon2ta.cant, 0) - ISNULL(cte_ADispon5Fta.Cantidad, 0)) * (CASE WHEN ((ISNULL(dbo.inv_existencia.cantidad, 0) + ISNULL(cte_ADispon2ta.cant, 0)) <> 0) 
                         THEN ROUND((ISNULL(dbo.inv_existencia.importemlc, 0) + ISNULL(cte_ADispon2ta.impCUC, 0)) / (ISNULL(dbo.inv_existencia.cantidad, 0) + ISNULL(cte_ADispon2ta.cant, 0)), 5) ELSE 0 END), dbo.con_cuenta.clave, 
                         con_cuenta_1.clave
HAVING        (ISNULL(dbo.inv_existencia.cantidad, 0) + ISNULL(cte_ADispon2ta.cant, 0) - ISNULL(cte_ADispon5Fta.Cantidad, 0) <> 0)
  )
SELECT * FROM cte_resultado
