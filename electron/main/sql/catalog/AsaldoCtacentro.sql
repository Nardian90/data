-- AsaldoCtacentro — consulta autocontenida DataExtractor (Electron)
-- Origen: vista dbo.AsaldoCtacentro del respaldo VERSAT 2026-12-07 (laboratorio aislado).
-- Vistas intermedias expandidas como CTE (orden hoja→raíz): AsaldoCtacentro2, AsaldoCtacentro3
-- Generado por scripts/el001_expand.py a partir de sys.sql_modules; no editar a mano.
WITH
  cte_AsaldoCtacentro2 AS (
    SELECT     dbo.con_cuenta.clave AS Cuenta, cos_centro_1.clave AS [C Costo], cos_centro_1.descripcion AS [Desc C Costo], dbo.cos_centro.clavenivel AS OP, dbo.cos_centro.descripcion, 
                      dbo.cos_partida.codigo AS Partida, dbo.cos_subelementogasto.codigo AS [Cod Subelemento], dbo.cos_subelementogasto.descripcion AS [Desc Subelemento], 
                      dbo.con_comprobanteoperacion.fecha, dbo.con_comprobanteoperacion.numero AS Comprobante, 
                      CASE WHEN dbo.cos_subelementogasto.monnac = 1 THEN 'CUP' WHEN dbo.cos_subelementogasto.monnac = 0 THEN 'CUC' WHEN dbo.cos_subelementogasto.monnac IS NULL 
                      THEN dbo.gen_moneda.sigla END AS Moneda, CASE WHEN dbo.cos_pasecentro.importe IS NULL THEN dbo.con_pase.importe ELSE dbo.cos_pasecentro.importe END AS Importe, 
                      gen_periodo_1.nombre AS Mes, dbo.gen_ejercicio.nombre AS Año, LEFT(dbo.con_cuenta.clave, 3) AS [3cta]
FROM         dbo.con_cuentamoneda INNER JOIN
                      dbo.con_pase INNER JOIN
                      dbo.con_cuenta ON dbo.con_pase.idcuenta = dbo.con_cuenta.idcuenta INNER JOIN
                      dbo.con_comprobanteoperacion ON dbo.con_pase.idcomprobante = dbo.con_comprobanteoperacion.idcomprobante ON dbo.con_cuentamoneda.idcuenta = dbo.con_cuenta.idcuenta INNER JOIN
                      dbo.gen_moneda ON dbo.con_cuentamoneda.idmoneda = dbo.gen_moneda.idmoneda LEFT OUTER JOIN
                      dbo.gen_ejercicio INNER JOIN
                      dbo.gen_periodo AS gen_periodo_1 ON dbo.gen_ejercicio.idejercicio = gen_periodo_1.idejercicio ON dbo.con_comprobanteoperacion.idperiodo = gen_periodo_1.idperiodo LEFT OUTER JOIN
                      dbo.cos_registrogasto INNER JOIN
                      dbo.con_registroanexo ON dbo.cos_registrogasto.idregistro = dbo.con_registroanexo.idregistro ON dbo.con_pase.idpase = dbo.con_registroanexo.idpase LEFT OUTER JOIN
                      dbo.cos_centro AS cos_centro_1 INNER JOIN
                      dbo.cos_aperturasub ON cos_centro_1.idcentro = dbo.cos_aperturasub.idcentro INNER JOIN
                      dbo.cos_pasecentro INNER JOIN
                      dbo.cos_centro ON dbo.cos_pasecentro.idcentro = dbo.cos_centro.idcentro ON dbo.cos_aperturasub.idapertura = dbo.cos_centro.idapertura ON 
                      dbo.cos_registrogasto.idregistro = dbo.cos_pasecentro.idregistro LEFT OUTER JOIN
                      dbo.cos_subelementogasto INNER JOIN
                      dbo.cos_pasesubelemento ON dbo.cos_subelementogasto.idsubelemento = dbo.cos_pasesubelemento.idsubelemento LEFT OUTER JOIN
                      dbo.cos_partida ON dbo.cos_subelementogasto.idpartida = dbo.cos_partida.idpartida ON dbo.cos_pasecentro.idpase = dbo.cos_pasesubelemento.idpase
  ),
  cte_AsaldoCtacentro3 AS (
    SELECT     TOP (100) PERCENT dbo.con_cuenta.clave, dbo.con_cuentanat.descripcion, dbo.con_cuentanat.naturaleza
FROM         dbo.con_cuenta INNER JOIN
                      dbo.con_cuentanat ON dbo.con_cuenta.idcuenta = dbo.con_cuentanat.idcuenta
WHERE     (dbo.con_cuenta.idapertura = 1)
ORDER BY dbo.con_cuenta.clave
  ),
  cte_resultado AS (
SELECT     cte_AsaldoCtacentro2.Cuenta, cte_AsaldoCtacentro2.[C Costo], cte_AsaldoCtacentro2.[Desc C Costo], cte_AsaldoCtacentro2.OP, cte_AsaldoCtacentro2.descripcion, cte_AsaldoCtacentro2.Partida, 
                      cte_AsaldoCtacentro2.[Cod Subelemento], cte_AsaldoCtacentro2.[Desc Subelemento], cte_AsaldoCtacentro2.Moneda, SUM(cte_AsaldoCtacentro2.Importe) AS Importe, cte_AsaldoCtacentro2.Mes, 
                      cte_AsaldoCtacentro2.Año, MONTH(cte_AsaldoCtacentro2.fecha) AS [Mes.], cte_AsaldoCtacentro3.descripcion AS Expr1, cte_AsaldoCtacentro3.naturaleza
FROM         cte_AsaldoCtacentro2 INNER JOIN
                      cte_AsaldoCtacentro3 ON cte_AsaldoCtacentro2.[3cta] = cte_AsaldoCtacentro3.clave
GROUP BY cte_AsaldoCtacentro2.Cuenta, cte_AsaldoCtacentro2.[C Costo], cte_AsaldoCtacentro2.[Desc C Costo], cte_AsaldoCtacentro2.OP, cte_AsaldoCtacentro2.descripcion, cte_AsaldoCtacentro2.Partida, 
                      cte_AsaldoCtacentro2.[Cod Subelemento], cte_AsaldoCtacentro2.[Desc Subelemento], cte_AsaldoCtacentro2.Moneda, cte_AsaldoCtacentro2.Mes, cte_AsaldoCtacentro2.Año, 
                      MONTH(cte_AsaldoCtacentro2.fecha), cte_AsaldoCtacentro3.descripcion, cte_AsaldoCtacentro3.naturaleza
  )
SELECT * FROM cte_resultado
