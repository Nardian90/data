-- AnonTodoAD — consulta autocontenida DataExtractor (Electron)
-- Origen: vista dbo.AnonTodoADconCuenta del respaldo VERSAT 2026-12-07 (laboratorio aislado).
-- Vistas intermedias expandidas como CTE (orden hoja→raíz): AnomBonTodoAD, AnomCPagoTodoAD, AnomImpsalarialAD, AnomPAtodoAD, AnomRetencionesAD
-- Generado por scripts/el001_expand.py a partir de sys.sql_modules; no editar a mano.
WITH
  cte_AnomBonTodoAD AS (
    SELECT     dbo.gen_trabajador.codigo, dbo.gen_trabajador.nombre, 
                      CASE WHEN nom_base_valor.idbasevalor = 3 THEN ROUND(nom_documento_detalle_bonificacion.n_valor * nom_documento_detalle_bonificacion.n_valorAplicado / nom_documento_detalle_pago.n_basico,
                       2) WHEN nom_base_valor.idbasevalor = 4 AND (ABS(nom_documento_detalle_bonificacion.n_valorAplicado) >= ABS(nom_documento_detalle_pago.n_basico)) 
                      THEN SIGN(nom_documento_detalle_bonificacion.n_valorAplicado) * ROUND(nom_documento_detalle_bonificacion.n_valor, 2) 
                      WHEN nom_base_valor.idbasevalor = 4 THEN ROUND(nom_documento_detalle_bonificacion.n_valor * nom_documento_detalle_bonificacion.n_valorAplicado / nom_documento_detalle_pago.n_basico,
                       2) ELSE ROUND(nom_documento_detalle_bonificacion.n_valor * nom_documento_detalle_bonificacion.n_valorAplicado / 100, 2) END AS [A Cobrar], 0 AS tiempo, 
                      dbo.nom_bonificaciones.str_codigo AS CodTipopago, dbo.nom_bonificaciones.str_descripcion AS DescTipoPago, dbo.gen_moneda.sigla, 0 AS tiempoacumulado, 0 AS importeAcumulado, 
                      MONTH(dbo.nom_documento.fecha) AS Mes, YEAR(dbo.nom_documento.fecha) AS Año, dbo.nom_trabajador_tarjeta.idmoneda, dbo.nom_documento.str_codigo AS Nomina, 
                      dbo.con_cuenta.clave AS Cuenta, cos_centro_1.clave AS OP, dbo.cos_subelementogasto.codigo AS Subelemento, dbo.cos_centro.descripcion AS DescCentro, dbo.gen_area.clave AS CodArea, 
                      dbo.gen_area.descripcion AS DescArea
FROM         dbo.gen_area INNER JOIN
                      dbo.nom_documento_detalle_pago INNER JOIN
                      dbo.gen_trabajador ON dbo.nom_documento_detalle_pago.idtrabajador = dbo.gen_trabajador.idtrabajador INNER JOIN
                      dbo.nom_documento_detalle_bonificacion ON dbo.nom_documento_detalle_pago.idlinea = dbo.nom_documento_detalle_bonificacion.idlinea INNER JOIN
                      dbo.nom_bonificaciones ON dbo.nom_documento_detalle_bonificacion.idbonificacion = dbo.nom_bonificaciones.idbonificacion INNER JOIN
                      dbo.nom_documento ON dbo.nom_documento_detalle_pago.iddocumento = dbo.nom_documento.iddocumento INNER JOIN
                      dbo.gen_moneda ON dbo.nom_documento.idmoneda = dbo.gen_moneda.idmoneda INNER JOIN
                      dbo.cos_subelementogasto ON dbo.nom_bonificaciones.idsubelementogasto = dbo.cos_subelementogasto.idsubelemento ON 
                      dbo.gen_area.idarea = dbo.nom_documento_detalle_pago.idarea LEFT OUTER JOIN
                      dbo.cos_aperturasub INNER JOIN
                      dbo.cos_centro AS cos_centro_1 ON dbo.cos_aperturasub.idapertura = cos_centro_1.idapertura INNER JOIN
                      dbo.cos_centro ON dbo.cos_aperturasub.idcentro = dbo.cos_centro.idcentro ON dbo.nom_documento_detalle_pago.idcentrocosto = cos_centro_1.idcentro LEFT OUTER JOIN
                      dbo.con_cuenta ON dbo.nom_documento_detalle_pago.idcuenta = dbo.con_cuenta.idcuenta LEFT OUTER JOIN
                      dbo.nom_trabajador_tarjeta ON dbo.gen_trabajador.idtrabajador = dbo.nom_trabajador_tarjeta.idtrabajador LEFT OUTER JOIN
                      dbo.nom_base_valor ON dbo.nom_documento_detalle_bonificacion.idbasevalor = dbo.nom_base_valor.idbasevalor AND 
                      dbo.nom_bonificaciones.idbasevalor = dbo.nom_base_valor.idbasevalor
WHERE     (dbo.nom_documento.idtipodocumento = 1) AND (dbo.nom_documento.idestado = 1 OR
                      dbo.nom_documento.idestado = 2 OR
                      dbo.nom_documento.idestado = 4) AND (dbo.nom_trabajador_tarjeta.idmoneda = 1 OR
                      dbo.nom_trabajador_tarjeta.idmoneda IS NULL)
  ),
  cte_AnomCPagoTodoAD AS (
    SELECT     dbo.gen_trabajador.codigo, dbo.gen_trabajador.nombre, dbo.nom_documento_detalle_pago.n_Cobrar AS [A Cobrar], 
                      CASE WHEN dbo.nom_documento_detalle_pago.n_tiempoacumulado = 0 THEN '0' ELSE dbo.nom_documento_detalle_pago.n_tiempoentrado END AS tiempo, 
                      dbo.nom_conceptos_pago.str_codigo AS CodTipopago, dbo.nom_conceptos_pago.str_descripcion AS DescTipoPago, dbo.gen_moneda.sigla, 
                      dbo.nom_documento_detalle_pago.n_tiempoacumulado AS tiempoacumulado, dbo.nom_documento_detalle_pago.n_importeAcumulado AS importeAcumulado, MONTH(dbo.nom_documento.fecha) 
                      AS Mes, YEAR(dbo.nom_documento.fecha) AS Año, dbo.nom_trabajador_tarjeta.idmoneda, dbo.nom_documento.str_codigo AS Nomina, dbo.con_cuenta.clave AS Cuenta, dbo.cos_centro.clave AS OP,
                       dbo.cos_subelementogasto.codigo AS Subelemento, cos_centro_1.descripcion AS DescCentro, dbo.gen_area.clave AS CodArea, dbo.gen_area.descripcion AS DescArea
FROM         dbo.cos_aperturasub INNER JOIN
                      dbo.cos_centro AS cos_centro_1 ON dbo.cos_aperturasub.idcentro = cos_centro_1.idcentro INNER JOIN
                      dbo.cos_centro ON dbo.cos_aperturasub.idapertura = dbo.cos_centro.idapertura RIGHT OUTER JOIN
                      dbo.gen_area INNER JOIN
                      dbo.nom_documento_detalle_pago INNER JOIN
                      dbo.gen_trabajador ON dbo.nom_documento_detalle_pago.idtrabajador = dbo.gen_trabajador.idtrabajador INNER JOIN
                      dbo.nom_conceptos_pago ON dbo.nom_documento_detalle_pago.idconcepto = dbo.nom_conceptos_pago.idconcepto INNER JOIN
                      dbo.nom_documento ON dbo.nom_documento_detalle_pago.iddocumento = dbo.nom_documento.iddocumento INNER JOIN
                      dbo.gen_moneda ON dbo.nom_documento.idmoneda = dbo.gen_moneda.idmoneda ON dbo.gen_area.idarea = dbo.nom_documento_detalle_pago.idarea LEFT OUTER JOIN
                      dbo.nom_documento_detalle_pago AS nom_documento_detalle_pago_1 ON dbo.nom_documento_detalle_pago.idlinea = nom_documento_detalle_pago_1.idlineaajustada ON 
                      dbo.cos_centro.idcentro = dbo.nom_documento_detalle_pago.idcentrocosto LEFT OUTER JOIN
                      dbo.cos_subelementogasto INNER JOIN
                      dbo.nom_concepto_eledebito ON dbo.cos_subelementogasto.idsubelemento = dbo.nom_concepto_eledebito.idsubelementogasto ON 
                      dbo.nom_conceptos_pago.idconcepto = dbo.nom_concepto_eledebito.idconcepto LEFT OUTER JOIN
                      dbo.con_cuenta ON dbo.nom_documento_detalle_pago.idcuenta = dbo.con_cuenta.idcuenta LEFT OUTER JOIN
                      dbo.nom_trabajador_tarjeta ON dbo.gen_trabajador.idtrabajador = dbo.nom_trabajador_tarjeta.idtrabajador
WHERE     (dbo.nom_documento.idtipodocumento = 1) AND (dbo.nom_documento.idestado = 1 OR
                      dbo.nom_documento.idestado = 2 OR
                      dbo.nom_documento.idestado = 4) AND (nom_documento_detalle_pago_1.idlineaajustada IS NULL) AND (dbo.nom_trabajador_tarjeta.idmoneda = 1 OR
                      dbo.nom_trabajador_tarjeta.idmoneda IS NULL)
  ),
  cte_AnomImpsalarialAD AS (
    SELECT     dbo.gen_trabajador.codigo, dbo.gen_trabajador.nombre, SUM(dbo.nom_documento_detalle_impsalarial.descontado * - 1) AS [A Cobrar], '0' AS tiempo, 
                      dbo.nom_impuestos_salariales.str_codigo AS CodTipopago, dbo.nom_impuestos_salariales.str_descripcion AS DescTipoPago, dbo.gen_moneda.sigla, '0' AS tiempoacumulado, 
                      '0' AS importeAcumulado, MONTH(dbo.nom_documento.fecha) AS Mes, YEAR(dbo.nom_documento.fecha) AS Año, '1' AS idmoneda, dbo.nom_documento.str_codigo AS Nomina, 
                      dbo.con_cuenta.clave AS Cuenta, '""' AS OP, '""' AS Subelemento, '""' AS DescCentro, dbo.gen_area.clave AS CodArea, dbo.gen_area.descripcion AS DescArea
FROM         dbo.gen_area INNER JOIN
                      dbo.nom_documento_detalle_pago INNER JOIN
                      dbo.gen_trabajador ON dbo.nom_documento_detalle_pago.idtrabajador = dbo.gen_trabajador.idtrabajador INNER JOIN
                      dbo.nom_conceptos_pago ON dbo.nom_documento_detalle_pago.idconcepto = dbo.nom_conceptos_pago.idconcepto INNER JOIN
                      dbo.nom_documento ON dbo.nom_documento_detalle_pago.iddocumento = dbo.nom_documento.iddocumento INNER JOIN
                      dbo.nom_periodopago ON dbo.nom_documento.idperiodopago = dbo.nom_periodopago.idperiodopago INNER JOIN
                      dbo.gen_moneda ON dbo.nom_documento.idmoneda = dbo.gen_moneda.idmoneda ON dbo.gen_area.idarea = dbo.nom_documento_detalle_pago.idarea LEFT OUTER JOIN
                      dbo.nom_documento_detalle_impsalarial INNER JOIN
                      dbo.nom_impuestos_salariales ON dbo.nom_documento_detalle_impsalarial.idimpuesto = dbo.nom_impuestos_salariales.idimpuesto ON 
                      dbo.nom_documento_detalle_pago.idlinea = dbo.nom_documento_detalle_impsalarial.idlinea LEFT OUTER JOIN
                      dbo.con_cuenta ON dbo.nom_impuestos_salariales.idcuenta = dbo.con_cuenta.idcuenta
WHERE     (dbo.nom_documento.idtipodocumento = 1) AND (dbo.nom_documento.idestado = 1 OR
                      dbo.nom_documento.idestado = 2 OR
                      dbo.nom_documento.idestado = 4)
GROUP BY dbo.gen_trabajador.codigo, dbo.gen_trabajador.nombre, dbo.nom_impuestos_salariales.str_codigo, dbo.nom_impuestos_salariales.str_descripcion, dbo.gen_moneda.sigla, 
                      MONTH(dbo.nom_documento.fecha), YEAR(dbo.nom_documento.fecha), dbo.nom_documento.str_codigo, dbo.con_cuenta.clave, dbo.gen_area.clave, dbo.gen_area.descripcion
HAVING      (dbo.nom_impuestos_salariales.str_codigo IS NOT NULL)
  ),
  cte_AnomPAtodoAD AS (
    SELECT     dbo.gen_trabajador.codigo, dbo.gen_trabajador.nombre, dbo.nom_documento_detalle_canormales.n_cantidad * dbo.nom_documento_detalle_canormales.n_tarifacantidad AS [A Cobrar], 
                      0 AS tiempo, dbo.nom_canormales.str_codigo AS CodTipopago, dbo.nom_canormales.str_descripcion AS DescTipoPago, dbo.gen_moneda.sigla, 0 AS tiempoacumulado, 0 AS importeAcumulado, 
                      MONTH(dbo.nom_documento.fecha) AS Mes, YEAR(dbo.nom_documento.fecha) AS Año, dbo.nom_trabajador_tarjeta.idmoneda, dbo.nom_documento.str_codigo AS Nomina, 
                      dbo.con_cuenta.clave AS Cuenta, dbo.cos_centro.clave AS OP, dbo.cos_subelementogasto.codigo AS Subelemento, cos_centro_1.descripcion AS DescCentro, dbo.gen_area.clave AS CodArea, 
                      dbo.gen_area.descripcion AS DescArea
FROM         dbo.nom_documento_detalle_pago AS nom_documento_detalle_pago_1 RIGHT OUTER JOIN
                      dbo.cos_centro AS cos_centro_1 INNER JOIN
                      dbo.cos_aperturasub ON cos_centro_1.idcentro = dbo.cos_aperturasub.idcentro INNER JOIN
                      dbo.nom_documento_detalle_pago INNER JOIN
                      dbo.gen_trabajador ON dbo.nom_documento_detalle_pago.idtrabajador = dbo.gen_trabajador.idtrabajador INNER JOIN
                      dbo.nom_conceptos_pago ON dbo.nom_documento_detalle_pago.idconcepto = dbo.nom_conceptos_pago.idconcepto INNER JOIN
                      dbo.nom_documento ON dbo.nom_documento_detalle_pago.iddocumento = dbo.nom_documento.iddocumento INNER JOIN
                      dbo.gen_moneda ON dbo.nom_documento.idmoneda = dbo.gen_moneda.idmoneda INNER JOIN
                      dbo.cos_centro ON dbo.nom_documento_detalle_pago.idcentrocosto = dbo.cos_centro.idcentro ON dbo.cos_aperturasub.idapertura = dbo.cos_centro.idapertura INNER JOIN
                      dbo.gen_area ON dbo.nom_documento_detalle_pago.idarea = dbo.gen_area.idarea ON 
                      nom_documento_detalle_pago_1.idlineaajustada = dbo.nom_documento_detalle_pago.idlinea LEFT OUTER JOIN
                      dbo.con_cuenta ON dbo.nom_documento_detalle_pago.idcuenta = dbo.con_cuenta.idcuenta LEFT OUTER JOIN
                      dbo.nom_trabajador_tarjeta ON dbo.gen_trabajador.idtrabajador = dbo.nom_trabajador_tarjeta.idtrabajador LEFT OUTER JOIN
                      dbo.cos_subelementogasto INNER JOIN
                      dbo.nom_canormales INNER JOIN
                      dbo.nom_documento_detalle_canormales ON dbo.nom_canormales.idcanormal = dbo.nom_documento_detalle_canormales.idcanormal ON 
                      dbo.cos_subelementogasto.idsubelemento = dbo.nom_canormales.idsubelementogasto ON dbo.nom_documento_detalle_pago.idlinea = dbo.nom_documento_detalle_canormales.idlinea
WHERE     (dbo.nom_documento.idtipodocumento = 1) AND (dbo.nom_documento.idestado = 1 OR
                      dbo.nom_documento.idestado = 2 OR
                      dbo.nom_documento.idestado = 4) AND (dbo.nom_canormales.str_codigo IS NOT NULL) AND (nom_documento_detalle_pago_1.idlineaajustada IS NULL) AND 
                      (dbo.nom_trabajador_tarjeta.idmoneda = 1 OR
                      dbo.nom_trabajador_tarjeta.idmoneda IS NULL)
  ),
  cte_AnomRetencionesAD AS (
    SELECT     dbo.gen_trabajador.codigo, dbo.gen_trabajador.nombre, dbo.nom_documento_detalle_retencion.n_valor * - 1 AS [A Cobrar], '0' AS tiempo, dbo.nom_retenciones.str_codigo AS CodTipopago, 
                      'rete-' + dbo.nom_retenciones.str_descripcion AS DescTipopago, dbo.gen_moneda.sigla, '0' AS tiempoacumulado, '0' AS importeAcumulado, MONTH(dbo.nom_documento.fecha) AS Mes, 
                      YEAR(dbo.nom_documento.fecha) AS Año, '1' AS idmoneda, dbo.nom_documento.str_codigo AS Nomina, dbo.con_cuenta.clave AS Cuenta, '""' AS OP, '""' AS Subelemento, '""' AS DescCentro, 
                      dbo.gen_area.clave AS CodArea, dbo.gen_area.descripcion AS DescArea
FROM         dbo.gen_area INNER JOIN
                      dbo.nom_documento_detalle_pago INNER JOIN
                      dbo.gen_trabajador ON dbo.nom_documento_detalle_pago.idtrabajador = dbo.gen_trabajador.idtrabajador INNER JOIN
                      dbo.nom_documento ON dbo.nom_documento_detalle_pago.iddocumento = dbo.nom_documento.iddocumento INNER JOIN
                      dbo.gen_moneda ON dbo.nom_documento.idmoneda = dbo.gen_moneda.idmoneda ON dbo.gen_area.idarea = dbo.nom_documento_detalle_pago.idarea LEFT OUTER JOIN
                      dbo.nom_documento_detalle_retencion INNER JOIN
                      dbo.nom_retenciones ON dbo.nom_documento_detalle_retencion.idretencion = dbo.nom_retenciones.idretencion ON 
                      dbo.gen_moneda.idmoneda = dbo.nom_documento_detalle_retencion.idmoneda AND dbo.nom_documento_detalle_pago.idlinea = dbo.nom_documento_detalle_retencion.idlinea LEFT OUTER JOIN
                      dbo.con_cuenta ON dbo.nom_documento_detalle_retencion.idcuenta = dbo.con_cuenta.idcuenta
WHERE     (dbo.nom_documento.idtipodocumento = 1) AND (dbo.nom_documento.idestado = 1 OR
                      dbo.nom_documento.idestado = 2 OR
                      dbo.nom_documento.idestado = 4) AND (dbo.nom_retenciones.str_codigo IS NOT NULL)
  ),
  cte_resultado AS (
SELECT     *
FROM         cte_AnomBonTodoAD
UNION ALL
SELECT     *
FROM         cte_AnomCPagoTodoAD
UNION ALL
SELECT     *
FROM         cte_AnomPAtodoAD
UNION ALL
SELECT     *
FROM         cte_AnomRetencionesAD
UNION ALL
SELECT     *
FROM         cte_AnomImpsalarialAD
  )
SELECT * FROM cte_resultado
