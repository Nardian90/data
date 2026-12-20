-- AInvGastoCCosto — consulta autocontenida DataExtractor (Electron)
-- Origen: vista dbo.AInvGastoCCosto del respaldo VERSAT 2026-12-07 (laboratorio aislado).
-- Vistas intermedias expandidas como CTE (orden hoja→raíz): AInvGastoCCostoAlmacen, AInvGastoCCostoCustodioCUC, AInvGastoCCostoCustodioCUP, AParaCalCCCustodio, AInvGastoCCostoCustodio
-- Generado por scripts/el001_expand.py a partir de sys.sql_modules; no editar a mano.
WITH
  cte_AInvGastoCCostoAlmacen AS (
    SELECT DISTINCT 
                         TOP (100) PERCENT cos_centro_1.clave AS [Cod CC], cos_centro_1.descripcion AS [Desc CC], dbo.cos_centro.clavenivel AS [COD OP], dbo.cos_centro.descripcion AS OP, dbo.gen_producto.codigo, 
                         dbo.gen_producto.descripcion AS [Desc Producto], dbo.inv_documento.fecha, dbo.inv_movimiento.cantidad * dbo.inv_regdocum.tipo * - 1 AS Cantidad, dbo.inv_movimiento.importe * dbo.inv_regdocum.tipo * - 1 AS [Importe CUP],
                          dbo.inv_movimientomlc.importe * dbo.inv_regdocum.tipo * - 1 AS [Importe CUC], CASE WHEN dbo.gen_almacen.codigo IS NULL THEN 'Utiles' ELSE dbo.gen_almacen.codigo END AS Almacen, dbo.inv_documento.numero, 
                         dbo.cos_partida.codigo AS Partida, dbo.cos_subelementogasto.codigo AS Subelemento, dbo.cos_subelementogasto.descripcion, dbo.con_cuenta.clave AS [Cuenta CUP], con_cuenta_1.clave AS [Cuenta CUC], 
                         con_cuenta_2.clave AS [Cta Inv CUP], dbo.gen_medida.clave AS UM, dbo.inv_documento.numctrl, dbo.inv_documentoestado.nombre AS Estado, NULL AS CodCustodio, CAST(' ' AS VARCHAR) AS NomCustodio, 
                         dbo.inv_documentoorden.orden AS ordenv
FROM            dbo.gen_medida INNER JOIN
                         dbo.gen_producto INNER JOIN
                         dbo.inv_movimiento ON dbo.gen_producto.idproducto = dbo.inv_movimiento.idproducto INNER JOIN
                         dbo.inv_movimientogasto ON dbo.inv_movimiento.idmovimiento = dbo.inv_movimientogasto.idmovimiento ON dbo.gen_medida.idmedida = dbo.inv_movimiento.idmedida LEFT OUTER JOIN
                         dbo.inv_documentoorden RIGHT OUTER JOIN
                         dbo.con_cuenta AS con_cuenta_1 RIGHT OUTER JOIN
                         dbo.con_cuenta INNER JOIN
                         dbo.inv_concepto INNER JOIN
                         dbo.inv_documento INNER JOIN
                         dbo.inv_documentogasto ON dbo.inv_documento.iddocumento = dbo.inv_documentogasto.iddocumento INNER JOIN
                         dbo.cos_centro ON dbo.inv_documentogasto.idcentro = dbo.cos_centro.idcentro ON dbo.inv_concepto.idconcepto = dbo.inv_documento.idconcepto INNER JOIN
                         dbo.inv_regdocum ON dbo.inv_concepto.idregdocum = dbo.inv_regdocum.idregdocum INNER JOIN
                         dbo.cos_centro AS cos_centro_1 INNER JOIN
                         dbo.cos_aperturasub ON cos_centro_1.idcentro = dbo.cos_aperturasub.idcentro ON dbo.cos_centro.idapertura = dbo.cos_aperturasub.idapertura INNER JOIN
                         dbo.inv_documentocta ON dbo.inv_documento.iddocumento = dbo.inv_documentocta.iddocumento ON dbo.con_cuenta.idcuenta = dbo.inv_documentocta.idcuenta INNER JOIN
                         dbo.inv_documentoestado ON dbo.inv_documento.idestado = dbo.inv_documentoestado.idestado INNER JOIN
                         dbo.inv_documentoalm INNER JOIN
                         dbo.gen_almacen ON dbo.inv_documentoalm.idalmacen = dbo.gen_almacen.idalmacen INNER JOIN
                         dbo.inv_existenciaalm INNER JOIN
                         dbo.con_cuenta AS con_cuenta_2 INNER JOIN
                         dbo.inv_existencia ON con_cuenta_2.idcuenta = dbo.inv_existencia.idcuentamn ON dbo.inv_existenciaalm.idexistencia = dbo.inv_existencia.idexistencia ON dbo.gen_almacen.idalmacen = dbo.inv_existenciaalm.idalmacen ON 
                         dbo.inv_documento.iddocumento = dbo.inv_documentoalm.iddocumento ON con_cuenta_1.idcuenta = dbo.inv_documentocta.idcuentamlc ON dbo.inv_documentoorden.iddocumento = dbo.inv_documento.iddocumento ON 
                         dbo.inv_movimiento.idproducto = dbo.inv_existencia.idproducto AND dbo.inv_movimiento.iddocumento = dbo.inv_documento.iddocumento RIGHT OUTER JOIN
                         dbo.cos_subelementogasto INNER JOIN
                         dbo.cos_partida ON dbo.cos_subelementogasto.idpartida = dbo.cos_partida.idpartida ON dbo.inv_movimientogasto.idsubelemento = dbo.cos_subelementogasto.idsubelemento LEFT OUTER JOIN
                         dbo.inv_movimientogastomlc ON dbo.cos_subelementogasto.idsubelemento = dbo.inv_movimientogastomlc.idsubelemento AND 
                         dbo.inv_movimientogasto.idmovimiento = dbo.inv_movimientogastomlc.idmovimiento LEFT OUTER JOIN
                         dbo.inv_movimientomlc ON dbo.inv_movimiento.idmovimiento = dbo.inv_movimientomlc.idmovimiento
GROUP BY cos_centro_1.clave, cos_centro_1.descripcion, dbo.cos_centro.clavenivel, dbo.cos_centro.descripcion, dbo.gen_producto.codigo, dbo.gen_producto.descripcion, dbo.inv_documento.fecha, 
                         dbo.inv_movimiento.cantidad * dbo.inv_regdocum.tipo * - 1, dbo.inv_movimiento.importe * dbo.inv_regdocum.tipo * - 1, dbo.inv_movimientomlc.importe * dbo.inv_regdocum.tipo * - 1, 
                         CASE WHEN dbo.gen_almacen.codigo IS NULL THEN 'Utiles' ELSE dbo.gen_almacen.codigo END, dbo.inv_documento.numero, dbo.cos_partida.codigo, dbo.cos_subelementogasto.codigo, 
                         dbo.cos_subelementogasto.descripcion, dbo.con_cuenta.clave, con_cuenta_1.clave, con_cuenta_2.clave, dbo.inv_documentoalm.idalmacen, dbo.gen_medida.clave, dbo.inv_documento.numctrl, 
                         dbo.inv_documentoestado.nombre, dbo.inv_documentoorden.orden
HAVING        (dbo.inv_documentoalm.idalmacen IS NOT NULL)
  ),
  cte_AInvGastoCCostoCustodioCUC AS (
    SELECT     dbo.inv_asiento.idmovimiento, dbo.inv_asiento.idpase, dbo.inv_asiento.importe, dbo.con_registroanexo.idregistro
FROM         dbo.inv_asiento INNER JOIN
                      dbo.con_pase ON dbo.inv_asiento.idpase = dbo.con_pase.idpase INNER JOIN
                      dbo.con_registroanexo ON dbo.con_pase.idpase = dbo.con_registroanexo.idpase
WHERE     (dbo.inv_asiento.MLC = 0)
  ),
  cte_AInvGastoCCostoCustodioCUP AS (
    SELECT     dbo.inv_asiento.idmovimiento, dbo.inv_asiento.idpase, dbo.inv_asiento.importe, dbo.con_registroanexo.idregistro
FROM         dbo.inv_asiento INNER JOIN
                      dbo.con_pase ON dbo.inv_asiento.idpase = dbo.con_pase.idpase INNER JOIN
                      dbo.con_registroanexo ON dbo.con_pase.idpase = dbo.con_registroanexo.idpase
WHERE     (dbo.inv_asiento.MLC = 1)
  ),
  cte_AParaCalCCCustodio AS (
    SELECT DISTINCT 
                      SUM(dbo.inv_movimiento.cantidad * dbo.inv_regdocum.tipo * - 1) AS Cantidad, SUM(dbo.inv_movimiento.importe) AS [Importe CUP], SUM(dbo.inv_movimientomlc.importe) AS [Importe CUC], 
                      dbo.inv_documentoestado.nombre AS Estado, SUM(cte_AInvGastoCCostoCustodioCUP.importe) AS CUP, SUM(cte_AInvGastoCCostoCustodioCUC.importe) AS CUC, dbo.inv_concepto.idconcepto, 
                      MAX(ROUND(dbo.inv_movimiento.importe / cte_AInvGastoCCostoCustodioCUP.importe, 0)) AS [DIV* CUP], dbo.inv_concepto.descripcion
FROM         dbo.inv_documentoestado INNER JOIN
                      dbo.cos_centro AS cos_centro_1 INNER JOIN
                      dbo.cos_aperturasub ON cos_centro_1.idcentro = dbo.cos_aperturasub.idcentro INNER JOIN
                      dbo.inv_documento INNER JOIN
                      dbo.inv_documentogasto ON dbo.inv_documento.iddocumento = dbo.inv_documentogasto.iddocumento INNER JOIN
                      dbo.cos_centro ON dbo.inv_documentogasto.idcentro = dbo.cos_centro.idcentro INNER JOIN
                      dbo.inv_movimiento ON dbo.inv_documento.iddocumento = dbo.inv_movimiento.iddocumento INNER JOIN
                      dbo.gen_producto ON dbo.inv_movimiento.idproducto = dbo.gen_producto.idproducto INNER JOIN
                      dbo.inv_movimientogasto ON dbo.inv_movimiento.idmovimiento = dbo.inv_movimientogasto.idmovimiento INNER JOIN
                      dbo.cos_subelementogasto INNER JOIN
                      dbo.cos_partida ON dbo.cos_subelementogasto.idpartida = dbo.cos_partida.idpartida ON dbo.inv_movimientogasto.idsubelemento = dbo.cos_subelementogasto.idsubelemento INNER JOIN
                      dbo.inv_concepto ON dbo.inv_documento.idconcepto = dbo.inv_concepto.idconcepto INNER JOIN
                      dbo.inv_regdocum ON dbo.inv_concepto.idregdocum = dbo.inv_regdocum.idregdocum ON dbo.cos_aperturasub.idapertura = dbo.cos_centro.idapertura INNER JOIN
                      dbo.inv_documentocta ON dbo.inv_documento.iddocumento = dbo.inv_documentocta.iddocumento INNER JOIN
                      dbo.con_cuenta ON dbo.inv_documentocta.idcuenta = dbo.con_cuenta.idcuenta INNER JOIN
                      dbo.con_cuenta AS con_cuenta_1 ON dbo.inv_documentocta.idcuentamlc = con_cuenta_1.idcuenta INNER JOIN
                      dbo.inv_existencia ON dbo.gen_producto.idproducto = dbo.inv_existencia.idproducto INNER JOIN
                      dbo.con_cuenta AS con_cuenta_2 ON dbo.inv_existencia.idcuentamn = con_cuenta_2.idcuenta INNER JOIN
                      dbo.con_cuenta AS con_cuenta_3 ON dbo.inv_existencia.idcuentamlc = con_cuenta_3.idcuenta INNER JOIN
                      dbo.gen_medida ON dbo.inv_movimiento.idmedida = dbo.gen_medida.idmedida INNER JOIN
                      dbo.inv_existenciacust ON dbo.inv_existencia.idexistencia = dbo.inv_existenciacust.idexistencia ON dbo.inv_documentoestado.idestado = dbo.inv_documento.idestado LEFT OUTER JOIN
                      cte_AInvGastoCCostoCustodioCUC ON dbo.inv_movimiento.idmovimiento = cte_AInvGastoCCostoCustodioCUC.idmovimiento LEFT OUTER JOIN
                      cte_AInvGastoCCostoCustodioCUP ON dbo.inv_movimiento.idmovimiento = cte_AInvGastoCCostoCustodioCUP.idmovimiento LEFT OUTER JOIN
                      dbo.inv_documentocust INNER JOIN
                      dbo.gen_custodio ON dbo.inv_documentocust.idcustodio = dbo.gen_custodio.idcustodio ON dbo.inv_documento.iddocumento = dbo.inv_documentocust.iddocumento LEFT OUTER JOIN
                      dbo.inv_documentoalm INNER JOIN
                      dbo.gen_almacen ON dbo.inv_documentoalm.idalmacen = dbo.gen_almacen.idalmacen ON dbo.inv_documentoalm.iddocumento = dbo.inv_documento.iddocumento LEFT OUTER JOIN
                      dbo.inv_movimientogastomlc ON dbo.cos_subelementogasto.idsubelemento = dbo.inv_movimientogastomlc.idsubelemento AND 
                      dbo.inv_movimientogasto.idmovimiento = dbo.inv_movimientogastomlc.idmovimiento LEFT OUTER JOIN
                      dbo.inv_movimientomlc ON dbo.inv_movimiento.idmovimiento = dbo.inv_movimientomlc.idmovimiento
GROUP BY dbo.inv_documentoestado.nombre, dbo.inv_concepto.idconcepto, dbo.inv_concepto.descripcion
HAVING      (dbo.inv_documentoestado.nombre = 'CONFIRMADO') AND (MAX(ROUND(dbo.inv_movimiento.importe / cte_AInvGastoCCostoCustodioCUP.importe, 0)) IS NOT NULL)
  ),
  cte_AInvGastoCCostoCustodio AS (
    SELECT DISTINCT 
                         cos_centro_1.clave AS [Cod CC], cos_centro_1.descripcion AS [Desc CC], dbo.cos_centro.clavenivel AS [COD OP], dbo.cos_centro.descripcion AS OP, dbo.gen_producto.codigo, dbo.gen_producto.descripcion AS [Desc Producto], 
                         dbo.inv_documento.fecha, dbo.inv_movimiento.cantidad * dbo.inv_regdocum.tipo * - 1 AS Cantidad, ROUND(dbo.inv_movimiento.importe / cte_AParaCalCCCustodio.[DIV* CUP], 2) AS [Importe CUP], 
                         ROUND(dbo.inv_movimientomlc.importe / cte_AParaCalCCCustodio.[DIV* CUP], 2) AS [Importe CUC], CASE WHEN dbo.gen_almacen.codigo IS NULL THEN 'Utiles' ELSE dbo.gen_almacen.codigo END AS Almacen, 
                         dbo.inv_documento.numero, dbo.cos_partida.codigo AS Partida, dbo.cos_subelementogasto.codigo AS Subelemento, dbo.cos_subelementogasto.descripcion, dbo.con_cuenta.clave AS [Cuenta CUP], 
                         con_cuenta_1.clave AS [Cuenta CUC], con_cuenta_2.clave AS [Cta Inv CUP], con_cuenta_3.clave AS [Cta Inv CUC], dbo.gen_medida.clave AS UM, dbo.inv_documento.numctrl, dbo.gen_custodio.codigo AS CodCustodio, 
                         dbo.gen_custodio.nombre AS NomCustodio, dbo.inv_documentoestado.nombre AS Estado, dbo.inv_documentoorden.orden AS ordenv
FROM            dbo.inv_documentoestado INNER JOIN
                         dbo.cos_centro AS cos_centro_1 INNER JOIN
                         dbo.cos_aperturasub ON cos_centro_1.idcentro = dbo.cos_aperturasub.idcentro INNER JOIN
                         dbo.inv_documento INNER JOIN
                         dbo.inv_documentogasto ON dbo.inv_documento.iddocumento = dbo.inv_documentogasto.iddocumento INNER JOIN
                         dbo.cos_centro ON dbo.inv_documentogasto.idcentro = dbo.cos_centro.idcentro INNER JOIN
                         dbo.inv_movimiento ON dbo.inv_documento.iddocumento = dbo.inv_movimiento.iddocumento INNER JOIN
                         dbo.gen_producto ON dbo.inv_movimiento.idproducto = dbo.gen_producto.idproducto INNER JOIN
                         dbo.inv_movimientogasto ON dbo.inv_movimiento.idmovimiento = dbo.inv_movimientogasto.idmovimiento INNER JOIN
                         dbo.cos_subelementogasto INNER JOIN
                         dbo.cos_partida ON dbo.cos_subelementogasto.idpartida = dbo.cos_partida.idpartida ON dbo.inv_movimientogasto.idsubelemento = dbo.cos_subelementogasto.idsubelemento INNER JOIN
                         dbo.inv_concepto ON dbo.inv_documento.idconcepto = dbo.inv_concepto.idconcepto INNER JOIN
                         dbo.inv_regdocum ON dbo.inv_concepto.idregdocum = dbo.inv_regdocum.idregdocum ON dbo.cos_aperturasub.idapertura = dbo.cos_centro.idapertura INNER JOIN
                         dbo.inv_documentocta ON dbo.inv_documento.iddocumento = dbo.inv_documentocta.iddocumento INNER JOIN
                         dbo.con_cuenta ON dbo.inv_documentocta.idcuenta = dbo.con_cuenta.idcuenta INNER JOIN
                         dbo.con_cuenta AS con_cuenta_1 ON dbo.inv_documentocta.idcuentamlc = con_cuenta_1.idcuenta INNER JOIN
                         dbo.inv_existencia ON dbo.gen_producto.idproducto = dbo.inv_existencia.idproducto INNER JOIN
                         dbo.con_cuenta AS con_cuenta_2 ON dbo.inv_existencia.idcuentamn = con_cuenta_2.idcuenta INNER JOIN
                         dbo.con_cuenta AS con_cuenta_3 ON dbo.inv_existencia.idcuentamlc = con_cuenta_3.idcuenta INNER JOIN
                         dbo.gen_medida ON dbo.inv_movimiento.idmedida = dbo.gen_medida.idmedida INNER JOIN
                         dbo.inv_existenciacust ON dbo.inv_existencia.idexistencia = dbo.inv_existenciacust.idexistencia ON dbo.inv_documentoestado.idestado = dbo.inv_documento.idestado LEFT OUTER JOIN
                         dbo.inv_documentoorden ON dbo.inv_documento.iddocumento = dbo.inv_documentoorden.iddocumento LEFT OUTER JOIN
                         cte_AParaCalCCCustodio ON dbo.inv_concepto.idconcepto = cte_AParaCalCCCustodio.idconcepto LEFT OUTER JOIN
                         dbo.inv_documentocust INNER JOIN
                         dbo.gen_custodio ON dbo.inv_documentocust.idcustodio = dbo.gen_custodio.idcustodio ON dbo.inv_documento.iddocumento = dbo.inv_documentocust.iddocumento LEFT OUTER JOIN
                         dbo.inv_documentoalm INNER JOIN
                         dbo.gen_almacen ON dbo.inv_documentoalm.idalmacen = dbo.gen_almacen.idalmacen ON dbo.inv_documentoalm.iddocumento = dbo.inv_documento.iddocumento LEFT OUTER JOIN
                         dbo.inv_movimientogastomlc ON dbo.cos_subelementogasto.idsubelemento = dbo.inv_movimientogastomlc.idsubelemento AND 
                         dbo.inv_movimientogasto.idmovimiento = dbo.inv_movimientogastomlc.idmovimiento LEFT OUTER JOIN
                         dbo.inv_movimientomlc ON dbo.inv_movimiento.idmovimiento = dbo.inv_movimientomlc.idmovimiento
GROUP BY cos_centro_1.clave, cos_centro_1.descripcion, dbo.cos_centro.clavenivel, dbo.cos_centro.descripcion, dbo.gen_producto.codigo, dbo.gen_producto.descripcion, dbo.inv_documento.fecha, 
                         dbo.inv_movimiento.cantidad * dbo.inv_regdocum.tipo * - 1, ROUND(dbo.inv_movimiento.importe / cte_AParaCalCCCustodio.[DIV* CUP], 2), ROUND(dbo.inv_movimientomlc.importe / cte_AParaCalCCCustodio.[DIV* CUP], 2), 
                         CASE WHEN dbo.gen_almacen.codigo IS NULL THEN 'Utiles' ELSE dbo.gen_almacen.codigo END, dbo.inv_documento.numero, dbo.cos_partida.codigo, dbo.cos_subelementogasto.codigo, 
                         dbo.cos_subelementogasto.descripcion, dbo.con_cuenta.clave, con_cuenta_1.clave, con_cuenta_2.clave, con_cuenta_3.clave, dbo.inv_documentoalm.idalmacen, dbo.inv_documentocust.idcustodio, dbo.gen_medida.clave, 
                         dbo.inv_documento.numctrl, dbo.gen_custodio.codigo, dbo.gen_custodio.nombre, dbo.inv_documentoestado.nombre, dbo.inv_documentoorden.orden
HAVING        (dbo.inv_documentocust.idcustodio IS NOT NULL)
  ),
  cte_resultado AS (
SELECT        [Cod CC], [Desc CC], [COD OP], [OP], [codigo], [Desc Producto], [fecha], [Cantidad], [Importe CUP], [Importe CUC], [Almacen], [numero], [Partida], [Subelemento], [descripcion], [Cuenta CUP], [Cuenta CUC], [Cta Inv CUP], 
                          [UM], [numctrl], [Estado], CAST([CodCustodio] AS VARCHAR) AS CodCustodio, [NomCustodio], [ordenv]
FROM            cte_AInvGastoCCostoCustodio
UNION ALL
SELECT        [Cod CC], [Desc CC], [COD OP], [OP], [codigo], [Desc Producto], [fecha], [Cantidad], [Importe CUP], [Importe CUC], [Almacen], [numero], [Partida], [Subelemento], [descripcion], [Cuenta CUP], [Cuenta CUC], [Cta Inv CUP], 
                          [UM], [numctrl], [Estado], CAST([CodCustodio] AS VARCHAR) AS CodCustodio, [NomCustodio], [ordenv]
FROM            cte_AInvGastoCCostoAlmacen
  )
SELECT * FROM cte_resultado
