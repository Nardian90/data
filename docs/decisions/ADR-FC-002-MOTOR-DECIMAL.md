# ADR-FC-002 — Motor decimal

- **Estado:** Aceptada para el tipo `decimal` y la política explícita; **pendiente de validación contable** para el modo de redondeo por defecto
- **Fecha:** 2026-12-30

## Contexto

El motor de ADNegocio usa decimal.js de forma parcial: todos los valores pasan por `double` (`parseFloat` antes de construir el `Decimal`) y la aritmética de fórmulas la ejecuta mathjs en doble precisión (`src/lib/cost-engine/index.ts:43-46`). Además redondea cada suma parcial de anexo y convierte errores en cero.

## Problema

Definir la aritmética del motor nativo para que los resultados sean exactos, reproducibles y auditables, con límites conocidos y sin redondeos ocultos.

## Alternativas

1. `double` con redondeo final (como ADNegocio).
2. `System.Decimal` de extremo a extremo con política de redondeo explícita y registrada por ficha.
3. Una biblioteca de aritmética arbitraria (NuGet externo).

## Decisión

Alternativa 2. Se prohíbe `double` y `float` para importes, las conversiones a binario y los redondeos no declarados. Política por ficha: división a `EscalaInternaDivision` (10), valores de fila a `DecimalesDocumento` (2) al cerrar cada fila, `MidpointRounding` configurable con valor inicial `AwayFromZero`.

## Justificación

- `decimal` tiene 28–29 dígitos significativos, suma y multiplicación exactas y es el tipo habitual para importes en .NET.
- `AwayFromZero` coincide con el comportamiento de decimal.js en ADNegocio, lo que facilita la paridad.
- No hace falta ninguna dependencia nueva.

## Consecuencias

- Los límites son conocidos: valor máximo 79 228 162 514 264 337 593 543 950 335, escala mínima 10⁻²⁸, desbordamiento como incidencia.
- La división no es exacta; se documenta (1 ÷ 3 × 3 ≠ 1 con escala 10).
- Cada ficha registra su política; un cambio de política no altera fichas anteriores.

## Riesgos

- El modo de redondeo no tiene fundamento normativo acreditado; puede no coincidir con la práctica contable del propietario.
- `decimal` es más lento que `double`; con el tamaño previsto de las fichas no es relevante.

## Condiciones de revisión

- Validación contable del modo de redondeo y del número de decimales documentales.
- Necesidad de más de 28 dígitos o de escala mayor a 10⁻²⁸ (no prevista).
