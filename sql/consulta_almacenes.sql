-- ============================================================
-- DataExtractor — Misión 002 · Consulta: CATÁLOGO DE ALMACENES
-- Solo lectura. Parametrizada. Sin dependencias de vistas/UDF.
-- Regla de signo original Versat: cantidad * inv_regdocum.tipo * -1
-- Límite superior de fecha EXCLUSIVO (incluye el último día completo).
-- ============================================================

SELECT idalmacen, codigo, nombre, NULL AS Extra
FROM dbo.gen_almacen ORDER BY codigo;

-- Estados de documento:
SELECT idestado, LTRIM(RTRIM(nombre)) AS codigo, LTRIM(RTRIM(nombre)) AS descripcion, NULL AS Extra
FROM dbo.inv_documentoestado ORDER BY idestado;

-- Centros de costo / áreas:
SELECT idcentro, clave AS codigo, descripcion, NULL AS Extra
FROM dbo.cos_centro WHERE activo = 1 ORDER BY clave;

-- Responsables (usuarios):
SELECT idusuario, loginusuario AS codigo, nombre, NULL AS Extra
FROM dbo.gen_usuario ORDER BY nombre;
