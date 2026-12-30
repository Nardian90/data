# ADR-FC-005 — Contratos de cálculo

- **Estado:** Aceptada
- **Fecha:** 2026-12-30

## Contexto

En ADNegocio los errores de fórmula se convierten en 0, los ciclos se amortiguan con un solver iterativo, `ANEXO` e `IMPORTAR_ANEXO` ejecutan el mismo código y la generación masiva usa un mapeo distinto del editor.

## Problema

Definir el contrato del motor: métodos de cálculo, dependencias, ciclos, errores y resultados, de modo que la interfaz nunca implemente reglas matemáticas y que ningún error se disimule.

## Alternativas

1. Reproducir el comportamiento de ADNegocio (0 por error, ciclos amortiguados).
2. Motor por etapas con incidencias tipificadas, filas bloqueadas por error y ciclos críticos.
3. Bloquear toda la ficha ante cualquier incidencia, incluidas las advertencias.

## Decisión

Alternativa 2. Seis métodos (`Fijo`, `Formula`, `Prorrateo`, `Coeficiente`, `ImportarAnexo`, `Anexo`); canal de ocho etapas; catálogo de incidencias con severidad; las filas con error crítico quedan sin valor y propagan el bloqueo; una ficha con críticas no es válida y no muestra totales como válidos. `ImportarAnexo` y `Anexo` se conservan como métodos distintos con un evaluador de anexos compartido. El solver iterativo queda fuera de la primera versión.

## Justificación

- Una ficha de costo con un importe en cero por error de fórmula es incorrecta sin que el usuario lo advierta.
- Conservar ambos nombres de anexo mantiene la intención del documento original y facilita la importación.
- Las advertencias no impiden trabajar con la ficha; los errores críticos sí.

## Consecuencias

- La paridad con ADNegocio es exacta salvo en los casos en que ADNegocio oculta errores (P-16 y P-17 de la matriz de paridad).
- La interfaz debe mostrar resultados obsoletos marcados como tales mientras corrige errores.
- Un futuro solver se añadiría como etapa opcional sin cambiar `IMotorCalculoFichas`.

## Riesgos

- Usuarios acostumbrados a ver ceros donde había errores; se mitiga con mensajes claros y sugerencias.
- Complejidad del bloqueo propagado en jerarquías profundas; cubierta por pruebas.

## Condiciones de revisión

- Decisión del propietario sobre el solver (investigar y aislar).
- Aparición de un método de cálculo nuevo.
