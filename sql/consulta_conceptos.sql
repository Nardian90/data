-- ============================================================
-- DataExtractor — Misión 002 · Consulta: CATÁLOGO DE CONCEPTOS DE SALIDA
-- Solo lectura. Parametrizada. Sin dependencias de vistas/UDF.
-- Regla de signo original Versat: cantidad * inv_regdocum.tipo * -1
-- Límite superior de fecha EXCLUSIVO (incluye el último día completo).
-- ============================================================

SELECT c.idconcepto, c.codigo, c.descripcion, rd.descripcion AS Extra
FROM dbo.inv_concepto c
JOIN dbo.inv_regdocum rd ON rd.idregdocum = c.idregdocum
WHERE rd.tipo = -1 AND c.Activo = 1
ORDER BY c.codigo;

-- Todos los conceptos (entrada y salida):
SELECT c.idconcepto, c.codigo, c.descripcion, rd.descripcion AS Extra
FROM dbo.inv_concepto c
JOIN dbo.inv_regdocum rd ON rd.idregdocum = c.idregdocum
WHERE c.Activo = 1
ORDER BY rd.tipo, c.codigo;
