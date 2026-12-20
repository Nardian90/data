-- Afzas80000 — consulta autocontenida DataExtractor (Electron)
-- Origen: vista dbo.Afzas80000 del respaldo VERSAT 2026-12-07 (laboratorio aislado).
-- Vistas intermedias expandidas como CTE (orden hoja→raíz): AfzasTrabadeDieta80000, AFzasEdicion80000, AFzasEnt80000, AfzasNoEdicion80000
-- Generado por scripts/el001_expand.py a partir de sys.sql_modules; no editar a mano.
WITH
  cte_AfzasTrabadeDieta80000 AS (
    SELECT     dbo.fin_documento.nrodoc AS NrodctoLiquidacion, fin_documento_1.nrodoc AS NrodctoDieta, dbo.gen_trabajador.codigo, dbo.gen_trabajador.nombre, dbo.fin_documento.iddocumento
FROM         dbo.fin_documento INNER JOIN
                      dbo.Fin_docliquidAnticipo ON dbo.fin_documento.iddocumento = dbo.Fin_docliquidAnticipo.iddocumento INNER JOIN
                      dbo.fin_documento AS fin_documento_1 ON dbo.Fin_docliquidAnticipo.iddocanticipo = fin_documento_1.iddocumento INNER JOIN
                      dbo.Fin_DocAnticipo ON fin_documento_1.iddocumento = dbo.Fin_DocAnticipo.iddocumento INNER JOIN
                      dbo.gen_trabajador ON dbo.Fin_DocAnticipo.idreceptor = dbo.gen_trabajador.idtrabajador
  ),
  cte_AFzasEdicion80000 AS (
    SELECT DISTINCT 
                      TOP (100) PERCENT dbo.con_cuenta.clave AS Cuenta, cos_centro_1.clave AS [Cod CC], cos_centro_1.descripcion AS [Desc CC], dbo.cos_centro.clavenivel AS OP, 
                      dbo.cos_centro.descripcion AS [Desc OP], dbo.fin_documento.nrodoc, dbo.fin_documento.descripcion, dbo.fin_documento.fechaemision, dbo.fin_documento.fechaprocesam, 
                      dbo.gen_entidad.codigo AS [Cod Entidad], dbo.gen_entidad.nombre AS [Nombre Entidad], CASE WHEN dbo.gen_trabajador.codigo IS NOT NULL 
                      THEN dbo.gen_trabajador.codigo ELSE cte_AfzasTrabadeDieta80000.codigo END AS [Cod Trabajador], CASE WHEN dbo.gen_trabajador.nombre IS NOT NULL 
                      THEN dbo.gen_trabajador.nombre ELSE cte_AfzasTrabadeDieta80000.nombre END AS [Nombre trabajador], dbo.cos_partida.codigo AS Partida, dbo.cos_subelementogasto.codigo AS [Cod Subelem],
                       dbo.cos_subelementogasto.descripcion AS [Desc Subelem], dbo.fin_dcctagasto.Importe, CASE WHEN monnac = 1 THEN 'CUP' ELSE 'CUC' END AS MONEDA, 
                      dbo.fin_estadooperacion.Descripcion AS [Estado Dcto], dbo.fin_regdocum.nombrelargo AS [T Dcto], dbo.fin_operacion.idoperacion, dbo.fin_operacion.fecha AS [Fecha Operación]
FROM         dbo.fin_asientogasto INNER JOIN
                      dbo.cos_centro AS cos_centro_1 INNER JOIN
                      dbo.cos_aperturasub ON cos_centro_1.idcentro = dbo.cos_aperturasub.idcentro INNER JOIN
                      dbo.fin_documento INNER JOIN
                      dbo.fin_contrapartida ON dbo.fin_documento.iddocumento = dbo.fin_contrapartida.iddocumento INNER JOIN
                      dbo.cos_centro INNER JOIN
                      dbo.cos_subelementogasto INNER JOIN
                      dbo.cos_partida ON dbo.cos_subelementogasto.idpartida = dbo.cos_partida.idpartida INNER JOIN
                      dbo.fin_dcctacont INNER JOIN
                      dbo.con_cuenta ON dbo.fin_dcctacont.IdCtaCont = dbo.con_cuenta.idcuenta INNER JOIN
                      dbo.fin_dcctagasto ON dbo.fin_dcctacont.IdDetalleCta = dbo.fin_dcctagasto.IdDetalleCta ON dbo.cos_subelementogasto.idsubelemento = dbo.fin_dcctagasto.idsubelemento ON 
                      dbo.cos_centro.idcentro = dbo.fin_dcctagasto.IdCentro ON dbo.fin_contrapartida.iddcdoc = dbo.fin_dcctacont.IdDCDoc ON dbo.cos_aperturasub.idapertura = dbo.cos_centro.idapertura ON 
                      dbo.fin_asientogasto.idcentro = dbo.cos_centro.idcentro AND dbo.fin_asientogasto.idsubelemento = dbo.cos_subelementogasto.idsubelemento INNER JOIN
                      dbo.fin_estadooperacion ON dbo.fin_documento.estado = dbo.fin_estadooperacion.idTipoOperacion INNER JOIN
                      dbo.fin_regdocum ON dbo.fin_documento.idregdoc = dbo.fin_regdocum.idregdocum LEFT OUTER JOIN
                      cte_AfzasTrabadeDieta80000 ON dbo.fin_documento.iddocumento = cte_AfzasTrabadeDieta80000.iddocumento LEFT OUTER JOIN
                      dbo.fin_operacion INNER JOIN
                      dbo.fin_operaciondoc ON dbo.fin_operacion.idoperacion = dbo.fin_operaciondoc.idoperacion ON dbo.fin_documento.iddocumento = dbo.fin_operaciondoc.iddocumento LEFT OUTER JOIN
                      dbo.fin_asiento ON dbo.fin_asientogasto.idasiento = dbo.fin_asiento.idasiento AND dbo.fin_operacion.idoperacion = dbo.fin_asiento.idoperacion LEFT OUTER JOIN
                      dbo.Fin_DocAnticipo ON dbo.fin_documento.iddocumento = dbo.Fin_DocAnticipo.iddocumento LEFT OUTER JOIN
                      dbo.gen_trabajador ON dbo.Fin_DocAnticipo.idreceptor = dbo.gen_trabajador.idtrabajador LEFT OUTER JOIN
                      dbo.gen_entidad INNER JOIN
                      dbo.fin_docentidad ON dbo.gen_entidad.identidad = dbo.fin_docentidad.identidad ON dbo.fin_documento.iddocumento = dbo.fin_docentidad.iddocumento
WHERE     (dbo.fin_documento.estado = 1)
ORDER BY dbo.fin_documento.nrodoc
  ),
  cte_AFzasEnt80000 AS (
    SELECT     dbo.fin_asiento.idoperacion, dbo.gen_entidad.codigo, dbo.gen_entidad.nombre
FROM         dbo.fin_asiento INNER JOIN
                      dbo.fin_asientoentidad ON dbo.fin_asiento.idasiento = dbo.fin_asientoentidad.idasiento INNER JOIN
                      dbo.gen_entidad ON dbo.fin_asientoentidad.identidad = dbo.gen_entidad.identidad
  ),
  cte_AfzasNoEdicion80000 AS (
    SELECT DISTINCT 
                      TOP (100) PERCENT dbo.con_cuenta.clave AS Cuenta, cos_centro_1.clave AS [Cod CC], cos_centro_1.descripcion AS [Desc CC], dbo.cos_centro.clavenivel AS OP, 
                      dbo.cos_centro.descripcion AS [Desc OP], dbo.fin_documento.nrodoc, dbo.fin_documento.descripcion, dbo.fin_documento.fechaemision, dbo.fin_documento.fechaprocesam, 
                      dbo.cos_partida.codigo AS Partida, dbo.cos_subelementogasto.codigo AS [Cod Subelem], dbo.cos_subelementogasto.descripcion AS [Desc Subelem], 
                      CASE WHEN monnac = 1 THEN 'CUP' ELSE 'CUC' END AS MONEDA, dbo.fin_operacion.fecha AS [Fecha Operación], dbo.fin_asientogasto.importe, cte_AFzasEnt80000.codigo AS [Cod Entidad], 
                      cte_AFzasEnt80000.nombre AS [Nombre Entidad], CASE WHEN dbo.gen_trabajador.codigo IS NOT NULL 
                      THEN dbo.gen_trabajador.codigo ELSE cte_AfzasTrabadeDieta80000.codigo END AS [Cod Trabajador], CASE WHEN dbo.gen_trabajador.nombre IS NOT NULL 
                      THEN dbo.gen_trabajador.nombre ELSE cte_AfzasTrabadeDieta80000.nombre END AS [Nombre trabajador], dbo.fin_estadooperacion.Descripcion AS [Estado Dcto], dbo.fin_operacion.idoperacion, 
                      dbo.fin_regdocum.nombrelargo AS [T Dcto]
FROM         dbo.fin_estadooperacion INNER JOIN
                      dbo.con_cuenta INNER JOIN
                      dbo.fin_operacion INNER JOIN
                      dbo.fin_documento INNER JOIN
                      dbo.fin_operaciondoc ON dbo.fin_documento.iddocumento = dbo.fin_operaciondoc.iddocumento ON dbo.fin_operacion.idoperacion = dbo.fin_operaciondoc.idoperacion INNER JOIN
                      dbo.fin_asiento ON dbo.fin_operacion.idoperacion = dbo.fin_asiento.idoperacion ON dbo.con_cuenta.idcuenta = dbo.fin_asiento.idcuenta INNER JOIN
                      dbo.cos_subelementogasto INNER JOIN
                      dbo.cos_partida ON dbo.cos_subelementogasto.idpartida = dbo.cos_partida.idpartida INNER JOIN
                      dbo.fin_asientogasto INNER JOIN
                      dbo.cos_centro INNER JOIN
                      dbo.cos_centro AS cos_centro_1 INNER JOIN
                      dbo.cos_aperturasub ON cos_centro_1.idcentro = dbo.cos_aperturasub.idcentro ON dbo.cos_centro.idapertura = dbo.cos_aperturasub.idapertura ON 
                      dbo.fin_asientogasto.idcentro = dbo.cos_centro.idcentro ON dbo.cos_subelementogasto.idsubelemento = dbo.fin_asientogasto.idsubelemento ON 
                      dbo.fin_asiento.idasiento = dbo.fin_asientogasto.idasiento ON dbo.fin_estadooperacion.idTipoOperacion = dbo.fin_documento.estado INNER JOIN
                      dbo.fin_regdocum ON dbo.fin_documento.idregdoc = dbo.fin_regdocum.idregdocum LEFT OUTER JOIN
                      cte_AfzasTrabadeDieta80000 ON dbo.fin_documento.iddocumento = cte_AfzasTrabadeDieta80000.iddocumento LEFT OUTER JOIN
                      cte_AFzasEnt80000 ON dbo.fin_asiento.idoperacion = cte_AFzasEnt80000.idoperacion LEFT OUTER JOIN
                      dbo.Fin_DocAnticipo ON dbo.fin_documento.iddocumento = dbo.Fin_DocAnticipo.iddocumento LEFT OUTER JOIN
                      dbo.gen_trabajador ON dbo.Fin_DocAnticipo.idreceptor = dbo.gen_trabajador.idtrabajador
ORDER BY dbo.fin_documento.nrodoc
  ),
  cte_resultado AS (
SELECT [Cuenta]
      ,[Cod CC]
      ,[Desc CC]
      ,[OP]
      ,[Desc OP]
      ,[nrodoc]
      ,[descripcion]
      ,[fechaemision]
      ,[fechaprocesam]
      ,[Cod Entidad]
      ,[Nombre Entidad]
      ,[Cod Trabajador]
      ,[Nombre trabajador]
      ,[Partida]
      ,[Cod Subelem]
      ,[Desc Subelem]
      ,[Importe]
      ,[MONEDA]
      ,[Fecha Operación]
      ,[Estado Dcto]
      ,[T Dcto]
      ,[idoperacion]
  FROM cte_AFzasEdicion80000

union all
SELECT [Cuenta]
      ,[Cod CC]
      ,[Desc CC]
      ,[OP]
      ,[Desc OP]
      ,[nrodoc]
      ,[descripcion]
      ,[fechaemision]
      ,[fechaprocesam]
      ,[Cod Entidad]
      ,[Nombre Entidad]
      ,[Cod Trabajador]
      ,[Nombre trabajador]
      ,[Partida]
      ,[Cod Subelem]
      ,[Desc Subelem]
      ,[Importe]
      ,[MONEDA]
      ,[Fecha Operación]
      ,[Estado Dcto]
      ,[T Dcto]
      ,[idoperacion]

FROM   cte_AfzasNoEdicion80000
  )
SELECT * FROM cte_resultado
