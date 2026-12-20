-- Acompras — consulta autocontenida DataExtractor (Electron)
-- Origen: vista dbo.Acompras del respaldo VERSAT 2026-12-07 (laboratorio aislado).
-- Vistas intermedias expandidas como CTE (orden hoja→raíz): ninguna (directa a tablas)
-- Generado por scripts/el001_expand.py a partir de sys.sql_modules; no editar a mano.
WITH
  cte_resultado AS (
SELECT     TOP (100) PERCENT dbo.gen_almacen.codigo AS codAlmacen, dbo.gen_almacen.nombre AS NombAlmacen, dbo.inv_documento.numero AS NroDoc, dbo.inv_documentocomp.factura, 
                      dbo.inv_documentocomp.sumaimporte AS ImptefactCUP, dbo.inv_documentocompmlc.sumaimporte AS ImptefactCUC, dbo.gen_producto.codigo AS CodProducto, 
                      dbo.gen_producto.descripcion AS NombreProducto, dbo.gen_medida.clave AS UM, dbo.inv_movimiento.cantidad * dbo.inv_regdocum.tipo AS Cantidad, 
                      dbo.inv_movimiento.importe * dbo.inv_regdocum.tipo AS ImporteCUP, dbo.inv_movimientomlc.importe * dbo.inv_regdocum.tipo AS ImporteCUC, dbo.inv_concepto.codigo AS CodTipoDoc, 
                      dbo.inv_concepto.descripcion AS TipoDoc, dbo.inv_documentoestado.nombre AS EstadoDoc, dbo.gen_entidad.codigo AS CodEntidad, dbo.gen_entidad.nombre AS NombEntidad, 
                      con_cuenta_1.clave AS CtaCUP, con_cuenta_2.clave AS CtaCUC, dbo.con_cuenta.clave AS CtaObligCUP, con_cuenta_3.clave AS CtaObligCUC, dbo.inv_documento.fecha, 
                      MONTH(dbo.inv_documento.fecha) AS Mes, YEAR(dbo.inv_documento.fecha) AS Año
FROM         dbo.inv_movimientomlc RIGHT OUTER JOIN
                      dbo.con_cuenta AS con_cuenta_1 RIGHT OUTER JOIN
                      dbo.inv_existencia INNER JOIN
                      dbo.inv_documento INNER JOIN
                      dbo.inv_documentoalm ON dbo.inv_documento.iddocumento = dbo.inv_documentoalm.iddocumento INNER JOIN
                      dbo.gen_almacen ON dbo.inv_documentoalm.idalmacen = dbo.gen_almacen.idalmacen INNER JOIN
                      dbo.inv_movimiento ON dbo.inv_documento.iddocumento = dbo.inv_movimiento.iddocumento INNER JOIN
                      dbo.gen_medida ON dbo.inv_movimiento.idmedida = dbo.gen_medida.idmedida INNER JOIN
                      dbo.gen_producto ON dbo.inv_movimiento.idproducto = dbo.gen_producto.idproducto INNER JOIN
                      dbo.inv_concepto ON dbo.inv_documento.idconcepto = dbo.inv_concepto.idconcepto INNER JOIN
                      dbo.inv_regdocum ON dbo.inv_concepto.idregdocum = dbo.inv_regdocum.idregdocum INNER JOIN
                      dbo.inv_documentoestado ON dbo.inv_documento.idestado = dbo.inv_documentoestado.idestado ON dbo.inv_existencia.idproducto = dbo.gen_producto.idproducto INNER JOIN
                      dbo.inv_existenciaalm ON dbo.inv_existencia.idexistencia = dbo.inv_existenciaalm.idexistencia AND dbo.gen_almacen.idalmacen = dbo.inv_existenciaalm.idalmacen LEFT OUTER JOIN
                      dbo.con_cuenta AS con_cuenta_2 ON dbo.inv_existencia.idcuentamlc = con_cuenta_2.idcuenta ON con_cuenta_1.idcuenta = dbo.inv_existencia.idcuentamn LEFT OUTER JOIN
                      dbo.gen_entidad INNER JOIN
                      dbo.inv_documentoentidad ON dbo.gen_entidad.identidad = dbo.inv_documentoentidad.identidad ON dbo.inv_documento.iddocumento = dbo.inv_documentoentidad.iddocumento LEFT OUTER JOIN
                      dbo.inv_documentocomp ON dbo.inv_documento.iddocumento = dbo.inv_documentocomp.iddocumento ON 
                      dbo.inv_movimientomlc.idmovimiento = dbo.inv_movimiento.idmovimiento LEFT OUTER JOIN
                      dbo.inv_documentocompmlc ON dbo.inv_documentocomp.iddocumento = dbo.inv_documentocompmlc.iddocumento FULL OUTER JOIN
                      dbo.con_cuenta AS con_cuenta_3 INNER JOIN
                      dbo.fin_obligmlc ON con_cuenta_3.idcuenta = dbo.fin_obligmlc.idcuenta RIGHT OUTER JOIN
                      dbo.inv_obligacion ON dbo.fin_obligmlc.iddocumento = dbo.inv_obligacion.idobligacion FULL OUTER JOIN
                      dbo.con_cuenta RIGHT OUTER JOIN
                      dbo.fin_obligmn ON dbo.con_cuenta.idcuenta = dbo.fin_obligmn.idcuenta ON dbo.inv_obligacion.idobligacion = dbo.fin_obligmn.iddocumento ON 
                      dbo.inv_documento.iddocumento = dbo.inv_obligacion.iddocumento
WHERE     (dbo.inv_concepto.codigo = '202') OR
                      (dbo.inv_concepto.codigo = '402') OR
                      (dbo.inv_concepto.codigo = '2132') OR
                      (dbo.inv_concepto.codigo = '2133') OR
                      (dbo.inv_concepto.codigo = '2107') OR
                      (dbo.inv_concepto.codigo = '2138') OR
                      (dbo.inv_concepto.codigo = '2139')
ORDER BY NroDoc
  )
SELECT * FROM cte_resultado
