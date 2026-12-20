# Validación de equivalencia (vista original vs SQL autocontenido)

**Método** (reproducible con scripts/el001_expand.py + el001_validate.py):
1. Las definiciones de las 8 vistas y sus 187 vistas hermanas se extrajeron del
   respaldo de referencia restaurado en laboratorio SQL Server 2022 aislado
   (127.0.0.1:1433, usuario de solo lectura).
2. El expansor inlinea recursivamente cada vista intermedia como CTE (orden
   hoja→raíz) y des-cualifica las referencias 3-partes ([PacoCabrera].[dbo].X,
   evidenciadas como puentes hacia copias idénticas).
3. El validador ejecuta AMBAS versiones contra las mismas tablas físicas y
   compara: número de filas, y por columna SUM exacta (DECIMAL(38,10)) o
   CHECKSUM_AGG de texto.

**Resultado** (work/electron001/equivalencia.json):

| Consulta | Vista origen | Filas | Agregados por columna |
|---|---|---|---|
| AactaConcProducc1 | dbo.AactaConcProducc | 19.677 = 19.677 | IGUAL |
| Acompras | dbo.Acompras | 8.284 = 8.284 | IGUAL |
| ADisponta | dbo.ADisponta | 6.845 = 6.845 | IGUAL |
| Afzas80000 | dbo.Afzas80000 | 11.116 = 11.116 | IGUAL |
| AInvGastoCCosto | dbo.AInvGastoCCosto | 106.354 = 106.354 | IGUAL |
| AnonTodoAD | dbo.AnonTodoADconCuenta | 240.175 = 240.175 | IGUAL |
| AsaldoCtacentro | dbo.AsaldoCtacentro | 87.142 = 87.142 | IGUAL |
| Aventas | dbo.Aventas | 21.593 = 21.593 | IGUAL |

Nota: las filas del laboratorio corresponden al respaldo 2026-12-07; en la base
del cliente variarán con sus datos — la equivalencia es de LÓGICA, no de volumen.

## Reproducción local por el propietario
`scripts/validar-equivalencia.ps1` (en el repo) ejecuta la misma comparación
contra su propio servidor y respaldo, si desea verificar de primera mano.
