# Fichas de Costo — 02 · Motor de cálculo decimal

- **Estado:** Especificación (MISIÓN 002)
- **Decisiones:** [ADR-FC-002 Motor decimal](../decisions/ADR-FC-002-MOTOR-DECIMAL.md), [ADR-FC-005 Contratos de cálculo](../decisions/ADR-FC-005-CONTRATOS-CALCULO.md)
- **Relacionados:** [03 · Lenguaje de fórmulas](03_LENGUAJE_FORMULAS.md), [05 · Contratos C#](05_CONTRATOS_CSHARP.md)

El motor reconstruye en C# el comportamiento de `src/lib/cost-engine/index.ts` de ADNegocio corrigiendo los defectos de la auditoría: valores que pasan por `double`, errores que se convierten en 0, referencias por posición y ciclos resueltos por amortiguación.

## 1. Requisitos del motor

- Independiente de WPF, de SQL Server y de la persistencia: recibe un `FichaCosto` y devuelve un `ResultadoCalculo`.
- Determinista: la misma ficha, el mismo perfil y la misma política producen el mismo resultado.
- Comprobable: sin efectos secundarios; comprobable con fixtures.
- Trazable: cada valor explica cómo se obtuvo.
- Extensible: un método de cálculo nuevo se añade registrando una estrategia, sin tocar el resto.
- Seguro: las fórmulas importadas se evalúan con el lenguaje restringido de [03](03_LENGUAJE_FORMULAS.md).

## 2. Canal de cálculo

```mermaid
flowchart TD
  A[FichaCosto] --> B[1 · ValidadorEstructural<br/>ids, jerarquía, métodos, columnas]
  B -->|críticas| X[ResultadoCalculo no válido<br/>sin totales]
  B --> C[2 · ParserFormulas<br/>una por fórmula de fila y de columna]
  C -->|sintaxis| X
  C --> D[3 · ConstructorGrafo<br/>referencias resueltas a Guid]
  D -->|referencia inexistente| X
  D --> E[4 · OrdenadorTopologico<br/>orden de evaluación]
  E -->|ciclo| X
  E --> F[5 · EvaluadorAnexos<br/>columnas de anexo en decimal]
  F --> G[6 · EvaluadorFilas<br/>método por método, en orden]
  G --> H[7 · ValidadorResultados<br/>cuadres del perfil, padre = suma de hijos]
  H --> I[8 · Trazabilidad<br/>traza por fila, política aplicada]
  I --> J[ResultadoCalculo]
```

Cada etapa es un tipo independiente con contrato propio ([05 · Contratos](05_CONTRATOS_CSHARP.md)). El motor se invoca desde el caso de uso de aplicación, nunca desde un `ViewModel` ni desde un control: la interfaz solo edita el modelo y muestra `ResultadoCalculo`.

## 3. Aritmética decimal

### 3.1 Tipo y límites reales de `System.Decimal`

`decimal` en .NET (sin cambios de comportamiento en .NET 10 para estas operaciones) es un entero de 96 bits dividido por una potencia de 10 entre 1 y 10²⁸.

| Aspecto | Valor | Consecuencia para el motor |
|---|---|---|
| Dígitos significativos | 28–29 | Suficiente para importes con 2 decimales hasta 10²⁶ |
| Valor máximo absoluto | 79 228 162 514 264 337 593 543 950 335 | Por encima: `OverflowException` |
| Escala mínima | 10⁻²⁸ | No puede representar 10⁻²⁹ |
| Suma, resta, multiplicación | Exactas si el resultado es representable | Si no, desbordamiento (no hay redondeo silencioso) |
| División | Resultado redondeado por el runtime al representable más cercano | El redondeo intermedio del punto medio no está documentado: el motor no depende de él |
| Cero, negativos | Representables | Válidos; los negativos generan advertencia configurable |
| No existen `NaN` ni infinito | — | Una división por cero lanza `DivideByZeroException` |

`decimal` **no** tiene precisión infinita: 1 ÷ 3 no es exacto y 10²⁷ × 10²⁷ desborda. Por eso la política de redondeo es explícita.

### 3.2 Reglas obligatorias

1. `System.Decimal` desde la entrada hasta la salida, también para cantidades, coeficientes, tasas de cambio y columnas numéricas de anexos.
2. Prohibido `double` y `float` para importes; prohibido `Math.Sqrt`, `Math.Pow`, `Math.Log` y cualquier API que convierta a binario. La potencia (`^`) solo se admite con exponente entero y se resuelve por multiplicaciones sucesivas.
3. Prohibido convertir importes a texto y de vuelta dentro del motor. `decimal.Parse` y `ToString` solo en los bordes: lectura de JSON y de entrada del usuario (cultura de la interfaz o invariante), escritura de JSON (invariante).
4. Prohibido el redondeo implícito: cada redondeo se declara en la política y queda registrado en la traza.

### 3.3 Política de redondeo

Cada ficha guarda su `PoliticaRedondeo`. Se fija al crear la ficha y solo puede cambiarse creando una versión nueva.

| Campo | Significado | Valor inicial propuesto |
|---|---|---|
| `Version` | Identifica la política | `1` |
| `EscalaInternaDivision` | Decimales a los que se redondea toda división | `10` |
| `DecimalesDocumento` | Decimales del valor histórico y del total de cada fila | `2` |
| `ModoRedondeo` | Tratamiento del punto medio | `AwayFromZero` |
| `RedondearPorFila` | Aplicar `DecimalesDocumento` al cerrar cada fila, antes de que otras filas la consuman | `true` |

- **Precisión interna:** la de `decimal`, con división limitada a `EscalaInternaDivision`.
- **Precisión documental:** `DecimalesDocumento`, aplicada al terminar cada fila.
- **Precisión de presentación:** decide la interfaz; nunca altera el valor guardado.
- **Momento del redondeo:** al cerrar el valor de una fila, no en cada suma parcial (ADNegocio redondea cada suma parcial de anexo, `index.ts:377`, y acumula error).

Sobre `MidpointRounding`:

| Modo | Comportamiento | Cuándo tiene sentido |
|---|---|---|
| `AwayFromZero` | 2,345 → 2,35; −2,345 → −2,35 | Es el valor por defecto de decimal.js, que usa ADNegocio; es el más habitual en facturación |
| `ToEven` (bancario) | 2,345 → 2,34; 2,355 → 2,36 | Reduce sesgo al sumar muchos valores; es el valor por defecto de .NET |

**No hay evidencia normativa** que fije el modo para Cuba. El valor inicial `AwayFromZero` se elige por compatibilidad con ADNegocio y queda **pendiente de validación contable**. La ficha registra el modo aplicado, de modo que un cambio posterior de la política nunca altera fichas anteriores.

### 3.4 Operaciones

| Caso | Regla |
|---|---|
| Nulos | Un dato ausente (`null`) no es cero. Si un método lo necesita, se genera `DatosIncompletos` |
| Cero | Valor válido. Como divisor o como base histórica de un prorrateo genera incidencia |
| Negativos | Permitidos. Incidencia `ValorNegativo` de advertencia salvo que la fila tenga `PermiteNegativos` |
| Cantidades y coeficientes | `decimal`; `Cantidad` mayor que cero para los costos unitarios |
| Monedas | El motor no convierte. `TasaCambio` y `MonedaDestino` son datos de la cabecera; la conversión, si se exporta, es una operación de presentación declarada |
| Formato regional | Invariante en el documento; la cultura del usuario solo en pantalla |
| Desbordamiento | `OverflowException` capturada y convertida en `DesbordamientoDecimal` |

## 4. Métodos de cálculo

Regla común: una fila con hijas cuyo método no sea `Fijo` se calcula como la suma de los totales de sus hijas (`sum(children)` en ADNegocio, `index.ts:611-617`).

| Método | Semántica | Fórmula | Entradas | Errores propios |
|---|---|---|---|---|
| `Fijo` | El total es el valor histórico de la fila | `Total = VH` | `ValorHistorico` (o `FormulaVH`) | `DatosIncompletos` (advertencia) si no hay valor ni fórmula |
| `Formula` | El total y, si existe, el valor histórico se obtienen de una expresión | `Total = eval(FormulaTotal)` | `FormulaTotal`, `FormulaVH`, contexto | Los del lenguaje (sección 6) |
| `Prorrateo` | Reparte el valor histórico de la fila en proporción a su peso dentro de la base histórica | `Total = (VH_fila ÷ Σ VH_base) × Σ Total_base` | `ValorHistorico`, `Base` | `BaseProrrateoCero` si `Σ VH_base` es cero |
| `Coeficiente` | Aplica un coeficiente a la base | `Total = Coeficiente × Σ Total_base` | `Coeficiente`, `Base` | `DatosIncompletos` (crítico) sin coeficiente o sin base |
| `ImportarAnexo` | Toma del anexo la suma de las filas cuya clasificación coincide con la de la fila o empieza por ella seguida de punto | `Total = Σ importe(anexo, clasificación de la fila, prefijo)` | `Base.IdAnexo`, `Clasificacion` de la fila | `ClasificacionAnexoSinCoincidencia` si no hay filas; `AnexoInexistente` |
| `Anexo` | Suma de un anexo con alcance explícito | `Total = Σ importe(anexo, alcance)` | `Base.IdAnexo`, `Base.Alcance` (`Total`, `ClasificacionExacta`, `Prefijo`) | `AnexoInexistente`, `ClasificacionAnexoSinCoincidencia` |

La base de `Prorrateo` y `Coeficiente` puede ser una fila (Σ de sus totales y de sus valores históricos) o un anexo (Σ de importes según alcance; en ADNegocio, si no hay coincidencia por prefijo, usa el total del anexo, `index.ts:669-672`). En el nuevo motor esa caída al total **no** es automática: si la fila quiere el total del anexo, debe declarar `Alcance = Total`.

### ANEXO e IMPORTAR_ANEXO en el código original

- En el motor ejecutan **la misma rama** (`case 'ANEXO': case 'IMPORTAR_ANEXO':`, `index.ts:636-656`): suma por prefijo de la clasificación de la fila.
- En el mapeo desde la interfaz, `IMPORTAR_ANEXO` es el camino real (base de anexo y sin fórmula, `shared-mapping.ts:552-558`); `ANEXO` solo sobrevive como método del motor y no es alcanzable desde la interfaz salvo por casos raros.

Decisión: se conservan los dos valores en `MetodoCalculo` porque describen intenciones distintas. `ImportarAnexo` expresa «este importe corresponde a mi clasificación»; `Anexo` expresa «quiero una parte o el total de ese anexo». La implementación comparte un único evaluador de anexos.

## 5. Dependencias y ciclos

El grafo tiene un nodo por fila, uno por anexo y uno por columna de anexo con fórmula. Las aristas salen de:

- `ref`, `vh`, `GET_FILA_DATO` → fila referida.
- `HIJOS` → cada hija.
- `Base.IdFila` → fila base; `Base.IdAnexo` → anexo.
- Funciones de anexo → anexo.
- Columna de anexo con fórmula → columnas de la misma fila que usa.

```mermaid
flowchart LR
  A1[1.1 Insumos MP<br/>ImportarAnexo] --> AI[Anexo I]
  A2[10.1 Aporte seguridad social<br/>Formula] --> A3[2.1 Salarios]
  A2 --> A4[4.1 Salarios indirectos]
  A3 --> AI2[Anexo II]
  A5[13.1 Utilidad<br/>Formula PARAM] --> A6[12.1 Total costos]
  A6 --> A5
  A6 -.->|ciclo| A5
```

El ciclo de la figura (12.1 depende de 13.1 y 13.1 de 12.1) bloquea ambas filas: no se calcula un valor amortiguado.

Reglas:

1. Las referencias se resuelven en la etapa 3; una referencia a un `Guid` inexistente es `ReferenciaInexistente` y se detecta antes de calcular.
2. El orden topológico usa el orden visual como desempate, para que la traza sea reproducible.
3. Un ciclo genera una incidencia crítica `DependenciaCircular` por cada fila afectada, con la lista de filas del ciclo. Esas filas y todas las que dependen de ellas quedan `Bloqueado`.
4. Las filas que no dependen del ciclo se calculan con normalidad, pero la ficha no es válida.
5. Recalcular: la interfaz no decide qué recalcular; siempre se ejecuta el motor completo. Con el límite previsto (≤ 2 000 filas) el costo es despreciable.

El solver iterativo de ADNegocio (`maxIter`, `damping`, `index.ts:812-907`) **no** forma parte de la primera versión. Si en el futuro se incorpora para dependencias circulares intencionales, lo hará como una etapa opcional posterior al contrato principal, con sus propias incidencias, sin cambiar `IMotorCalculoFichas`.

## 6. Catálogo de incidencias

| Tipo | Severidad por defecto | Ámbito | Cuándo |
|---|---|---|---|
| `DocumentoInvalido` | Crítica | Ficha | El documento no cumple el esquema (importación o carga) |
| `VersionEsquemaNoSoportada` | Crítica | Ficha | `Esquema` mayor que el soportado |
| `IdDuplicado` | Crítica | Ficha | Dos entidades con el mismo `Guid` |
| `JerarquiaInconsistente` | Crítica | Fila | `IdPadre` inexistente, de otra sección, o con ciclo |
| `MetodoNoSoportado` | Crítica | Fila | Método desconocido para esta versión del motor |
| `FormulaInvalida` | Crítica | Fila o columna | Error de sintaxis, límite excedido o función no registrada |
| `ReferenciaInexistente` | Crítica | Fila o anexo | `Guid` o anexo referido no existe |
| `ReferenciaAmbigua` | Crítica | Fila | Solo en conversión: varias filas candidatas |
| `DependenciaCircular` | Crítica | Ficha | Ciclo en el grafo |
| `DivisionPorCero` | Crítica | Fila o columna | Divisor cero |
| `BaseProrrateoCero` | Crítica | Fila | Σ VH de la base es cero |
| `AnexoInexistente` | Crítica | Fila | `Base.IdAnexo` no existe |
| `ColumnaInexistente` | Crítica | Anexo | Clave de columna no declarada |
| `ClasificacionAnexoSinCoincidencia` | Crítica | Fila | `ImportarAnexo` o `Anexo` sin filas que sumar |
| `DesbordamientoDecimal` | Crítica | Fila o columna | Resultado fuera del rango de `decimal` |
| `ParametroInexistente` | Crítica | Fila | `PARAM` con clave ausente del perfil usado |
| `DatosIncompletos` | Advertencia o crítica | Fila | Dato ausente: advertencia en `Fijo`, crítica en `Coeficiente` y en bases ausentes |
| `ValorNegativo` | Advertencia | Fila | Total negativo en fila sin `PermiteNegativos` |
| `CantidadCero` | Advertencia | Ficha | `Cantidad` cero: los costos unitarios no se calculan |
| `CuadreNoCumplido` | Según la regla | Fila | Regla de cuadre del perfil no satisfecha |
| `ValorNoRepresentable` | Crítica | Columna | Texto no numérico en una columna numérica |

La severidad por defecto puede elevarse desde el perfil metodológico (`Reglas`), nunca bajarse por debajo de crítica para los tipos críticos.

### Cuándo se bloquea

- **Crítica en una fila:** la fila queda `Bloqueado`, sin total. Las filas que dependen de ella quedan `Bloqueado` por propagación.
- **Crítica estructural o de grafo:** el cálculo se detiene en la etapa correspondiente y el resultado no contiene totales.
- **Advertencia:** la fila se calcula (`Advertido`) y se marca en la interfaz.
- **Totales:** una ficha con alguna crítica no es válida (`EsValida = false`) y sus totales declarados se muestran como no disponibles, nunca como resultados válidos.
- **Resultado anterior:** la interfaz puede seguir mostrando el último resultado válido, marcado como **obsoleto** y acompañado de las incidencias. Ese resultado no se guarda como válido ni se exporta.

## 7. Trazabilidad

Por cada fila calculada, `TrazaCalculo` registra: método aplicado, fórmula original, fórmula normalizada, identificadores y valores de las entradas, parámetros del perfil usados (clave y versión), redondeos aplicados (escala y modo) y resultado antes y después de redondear. A nivel de ficha: versión del motor, política de redondeo, perfil usado, fecha y actor.

## 8. Perfil metodológico (resumen)

El motor solo ejecuta operaciones. Las reglas metodológicas viven en `PerfilMetodologico` ([07 · Perfil metodológico](07_PERFIL_METODOLOGICO.md)): parámetros como tasas y coeficientes, identificados por clave, con vigencia, fuente documental, estado de validación y responsable de aprobación. Las tasas de ADNegocio (14 %, 5 %, 9,09 %, 30 %, 10 %) se importan como parámetros **pendientes de validación normativa** y nunca como reglas del motor.

## 9. Extensibilidad

- Un método nuevo es una clase `IEstrategiaMetodoCalculo` registrada en `RegistroMetodosCalculo`; el evaluador la despacha por `MetodoCalculo`. Añadir uno no modifica el evaluador ni el grafo.
- Una función nueva del lenguaje se añade al registro de funciones del parser y del evaluador; el resto de la gramática no cambia.
- Una regla de cuadre nueva es un tipo de `ReglaCuadre`; no se programa en el motor.
- La versión del motor (`MotorFichasCosto.Version`) se guarda en cada resultado y en la traza.
