# ADR-FC-003 — Lenguaje seguro de fórmulas

- **Estado:** Aceptada
- **Fecha:** 2026-12-30

## Contexto

ADNegocio evalúa las fórmulas con mathjs completo y una lista negra de tres términos (`safe-parser.ts:45-48`). La documentación de mathjs desaconseja evaluar entradas no confiables sin desactivar funciones como `import`, `evaluate` o `parse`.

## Problema

Disponer de un lenguaje de expresiones suficiente para las fórmulas de costo, seguro frente a documentos importados y con referencias estables.

## Alternativas

1. Reutilizar mathjs o una biblioteca de expresiones C# (DynamicExpresso, Flee, NCalc).
2. Lenguaje propio con gramática EBNF, lista cerrada de funciones y evaluador sobre árbol.
3. Un subconjunto de Excel.

## Decisión

Alternativa 2: FCL (Fichas de Costo Language), especificado en `docs/fichas-costo/03_LENGUAJE_FORMULAS.md`. Parser descendente recursivo propio, evaluador propio, funciones registradas, límites de longitud, profundidad, nodos y argumentos, sin bucles.

## Justificación

- Ninguna función evalúa código; no hay acceso a archivos, red, entorno ni reflexión.
- La terminación está garantizada por construcción (sin bucles), con límites que acotan el tiempo.
- La sintaxis conserva las palabras clave y funciones de ADNegocio para que la conversión sea mecánica.

## Consecuencias

- Las fórmulas de ADNegocio se convierten con un conversor que informa ambigüedades y rechaza lo no soportado.
- Añadir funciones exige ampliar el registro y las pruebas; es deliberado.

## Riesgos

- Menor expresividad que mathjs (sin trigonometría ni logaritmos); no se necesita para fichas de costo.
- Mantenimiento de un parser propio, compensado por su tamaño pequeño y su especificación formal.

## Condiciones de revisión

- Necesidad de funciones adicionales en plantillas reales.
- Vulnerabilidades o cambios en el evaluador que obliguen a revisar los límites.
