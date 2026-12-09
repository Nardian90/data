-- =============================================================
-- Archivo:            NN-descripcion-corta.sql
-- Propósito:          Describir qué valida o extrae esta consulta
-- Tablas implicadas:  dbo.Tabla1, dbo.Tabla2
-- Autor:              Nardian90
-- Fecha:              2026-12-09
-- Resultado esperado: Número de filas o valor de control esperado
--
-- NOTA: no incluir en este archivo datos reales, resultados de
-- ejecución ni credenciales. Solo la consulta.
-- =============================================================

SELECT TOP (100)
        Columna1,
        Columna2,
        Columna3
FROM    dbo.TablaEjemplo
WHERE   Activo = 1
ORDER BY Columna1;
