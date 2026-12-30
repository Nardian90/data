# Fichas de Costo — 03 · Lenguaje de fórmulas

- **Estado:** Especificación (MISIÓN 002)
- **Decisión:** [ADR-FC-003 Lenguaje seguro de fórmulas](../decisions/ADR-FC-003-LENGUAJE-FORMULAS.md)

Nombre de trabajo: **FCL** (Fichas de Costo Language). Es un lenguaje de expresiones propio, restringido y sin efectos secundarios. No se incorpora mathjs ni ningún intérprete de propósito general.

## 1. Principios

1. Solo hay operaciones expresamente registradas. Cualquier otro identificador es un error de sintaxis.
2. No hay bucles, asignaciones, acceso a miembros, indexación, llamadas a .NET, archivos, red ni variables de entorno.
3. Todos los números son `decimal`.
4. Las referencias usan identificadores estables (`Guid`), nunca posiciones.
5. Una fórmula que no se puede evaluar produce una incidencia; nunca produce cero.

## 2. Operaciones y funciones registradas

| Grupo | Elementos | Semántica |
|---|---|---|
| Aritmética | `+ - * /`, unario `-`, paréntesis | `decimal`; `DivideByZeroException` → `DivisionPorCero` |
| Potencia | `^` | Solo exponente entero entre −12 y 12, por multiplicaciones o divisiones sucesivas |
| Comparación | `= <> < <= > >=` | Solo como primera condición de `SI`; resultado lógico |
| Condicional | `SI(cond, a, b)` (`IF`) | `a` si la condición es verdadera, si no `b` |
| Agregación | `SUMA(...)`, `PROMEDIO(...)`, `MAX(...)`, `MIN(...)` (`SUM`, `AVERAGE`) | Aceptan valores y listas |
| Porcentaje | `PCT(v, p)` | `v * p / 100` |
| Redondeo | `REDONDEO(v, d)` (`ROUND`), `ROUND2(v)` | Con el `ModoRedondeo` de la política de la ficha |
| Filas | `ref("id")`, `vh("id")`, `GET_FILA_DATO("id", "total"\|"vh"\|"coeficiente")` | Total calculado, valor histórico calculado u otro dato de la fila |
| Anexos | `ANEXO("I")`, `TOTAL_ANEXO("I")`, `SUM_ANEXO("I", "1.1")`, `GET_ANEXO_DATO("I", "1.1", "precio")`, `GET_ANEXO_FILA_DATO("I", 3, "precio")` | Importe del anexo para la clasificación de la fila, total del anexo, suma por clasificación exacta, dato de una fila por clasificación o por posición (1-based) |
| Contexto | `VH`, `BASE_TOTAL`, `COEF`, `CANTIDAD`, `HIJOS` | Valor histórico de la fila, suma de totales de la base, coeficiente, cantidad de la cabecera, suma de totales de las hijas |
| Cabecera | `CABECERA("campo")` | Solo campos numéricos: `cantidad`, `tasaCambio`, `nivelProduccion`, `precioVentaSugerido` |
| Perfil | `PARAM("clave")` | Valor de un parámetro del perfil usado por la ficha |

`ANEXO("I")` devuelve la suma de los importes del anexo `I` cuya clasificación es igual a la de la fila o empieza por ella seguida de punto (la regla «por prefijo» de ADNegocio). `SUM_ANEXO` exige coincidencia exacta.

## 3. Gramática (EBNF)

```ebnf
(* FCL · Fichas de Costo Language · versión 1 *)
formula        = expresion , EOF ;

expresion      = suma ;
suma           = producto , { ( "+" | "-" ) , producto } ;
producto       = unario , { ( "*" | "/" ) , unario } ;
unario         = ( "-" | "+" ) , unario | potencia ;
potencia       = atomo , [ "^" , unario ] ;              (* asociativa a la derecha *)
atomo          = numero | cadena | variable | referencia | funcion , "(" , [ listaArgumentos ] , ")" | "(" , expresion , ")" ;

condicion      = expresion , [ ( "=" | "<>" | "<" | "<=" | ">" | ">=" ) , expresion ] ;
listaArgumentos= argumento , { "," , argumento } ;
argumento      = condicion | expresion | cadena ;

referencia     = ( "ref" | "vh" ) , "(" , cadena , ")" ;
variable       = "VH" | "BASE_TOTAL" | "COEF" | "CANTIDAD" | "HIJOS" ;
funcion        = identificadorFuncion ;                  (* lista cerrada, sección 2 *)
numero         = digitos , [ "." , digitos ] ;           (* hasta 28 dígitos, sin signo *)
cadena         = '"' , { caracterSinComillasDobles } , '"'
               | "'" , { caracterSinComillasSimples } , "'" ;
digitos        = "0" | "1" | "2" | "3" | "4" | "5" | "6" | "7" | "8" | "9" ;
```

Reglas léxicas: palabras clave e identificadores de función no distinguen mayúsculas de minúsculas; se ignoran espacios, tabulaciones y saltos de línea; el separador decimal es siempre `.`; no hay separador de miles.

Precedencia (de menor a mayor): `SI` → `+ -` → `* /` → unario → `^` → átomo. Suma, resta, multiplicación y división son asociativas a la izquierda; `^`, a la derecha.

### Errores sintácticos

Cada error lleva posición (línea y columna), token encontrado y motivo: `CaracterInesperado`, `NumeroMalFormado`, `CadenaSinCerrar`, `ParentesisSinCerrar`, `FuncionNoRegistrada`, `IdentificadorDesconocido`, `ArgumentosIncorrectos`, `LimiteExcedido`.

### Límites

| Límite | Valor | Motivo |
|---|---|---|
| Longitud de la fórmula | 1 024 caracteres | Evitar documentos anómalos |
| Profundidad del árbol | 32 | Proteger el evaluador recursivo |
| Nodos del árbol | 256 | Igual |
| Argumentos por función | 32 | Igual |
| Fórmulas por ficha | 4 096 | Memoria |

Al no existir bucles ni recursión en el lenguaje, la evaluación siempre termina; los límites acotan además el tiempo de forma determinista. No hace falta un temporizador, pero el evaluador comprueba el `CancellationToken` entre filas.

## 4. Evaluación

- El resultado de una fórmula es un `decimal`. Una condición es un valor lógico. No hay valores de texto salvo en los argumentos que identifican filas, columnas o parámetros.
- `ref("id")` y `vh("id")` leen el resultado ya calculado de la fila referida (por eso el orden topológico va antes). Si la fila referida está `Bloqueado`, la fila actual también.
- `HIJOS` es la suma de los totales de las hijas; se resuelve en el grafo como una arista hacia cada hija.
- `PARAM("clave")` se resuelve al validar, contra el perfil usado por la ficha; una clave ausente es `ParametroInexistente` antes de calcular.
- Toda división se redondea a `EscalaInternaDivision` con el modo de la política; el resultado de la fila se redondea después a `DecimalesDocumento`.

## 5. Seguridad

| Riesgo | Medida |
|---|---|
| Ejecutar código arbitrario | No hay `eval`, `Assembly.Load`, `dynamic`, reflexión ni compilación; el evaluador es un intérprete explícito sobre `ArbolExpresion` |
| Acceder a archivos, red, entorno | El lenguaje no tiene ninguna operación para ello; el ensamblado del motor no referencia tipos de E/S salvo para la persistencia, que está en otra carpeta |
| Funciones no registradas | Error de sintaxis `FuncionNoRegistrada` |
| Expresiones que agotan recursos | Límites de la sección 3 y ausencia de bucles |
| Referencias a filas inexistentes | Detectadas al construir el grafo |
| Entrada que llega a SQL | Imposible: el motor no tiene acceso a datos |

Esto corrige el riesgo de ADNegocio, donde las fórmulas se evalúan con mathjs completo y solo una lista negra de tres términos (`src/lib/cost-engine/safe-parser.ts:45-48`).

## 6. Entrada del usuario en el editor

El editor de celdas acepta tres clases de texto, siguiendo la clasificación real de ADNegocio (`formula-classifier.ts:55-96`):

| Entrada | Interpretación |
|---|---|
| `500`, `-3.14` | Valor fijo (`Fijo`) |
| `=…`, `10+20`, `(10+20)*2` | Fórmula de total; sin `=` se añade |
| Texto con una función o referencia del lenguaje | Fórmula |

El texto se analiza con la misma gramática. Si el usuario escribe `AnexoI`, `pror(vh('1.1'))` o una referencia por clasificación, el editor lo marca como «sintaxis de ADNegocio» y ofrece convertirlo (sección 7) en lugar de guardar algo ambiguo.

## 7. Conversión de fórmulas de ADNegocio

La compatibilidad consiste en **convertir y validar**, no en ejecutar las fórmulas originales.

### Procedimiento

1. **Reconocer la sintaxis original:** palabras clave en español, `ref`/`vh` con comillas simples o dobles, identificadores sin comillas, macros (`pror(vh('X'))`), alias de anexos (`AnexoI`, `TotalAnexoIV`, `AnexoII`), `header('x')`, `cantidad`, `quantity`, `QUANTITY`.
2. **Identificar las referencias:** cada argumento de `ref`/`vh`/`GET_*` y cada identificador con dos o más puntos que exista como fila.
3. **Resolver la correspondencia:** el argumento se interpreta primero como clasificación posicional (reconstruida con la regla `sección.fila[.hijo]` desde 1) y, si no hay coincidencia, como `id` de fila de ADNegocio. Se obtiene el `Guid` de la fila nueva.
4. **Convertir a identificadores estables:** `ref("<guid>")`, `vh("<guid>")`.
5. **Detectar ambigüedades:** varias filas con la misma clasificación → `ReferenciaAmbigua`; ninguna → `ReferenciaInexistente`. Ambas se informan y la fórmula no se guarda.
6. **Informar:** `InformeConversion` lista cada fórmula convertida (original, convertida, filas afectadas) y cada aviso.
7. **Rechazar lo no soportado:** funciones de mathjs (`sin`, `sqrt`, `log`…), acceso a miembros (`header.decimals`), `import`, operadores no previstos. No se sustituye nada por un valor inventado.

### Tabla de traducción

| ADNegocio | FCL |
|---|---|
| `SUMA(…)`, `SUM(…)` | `SUMA(…)` |
| `PROMEDIO`, `MAX`, `MIN`, `PCT`, `ROUND2` | Igual |
| `HIJOS`, `children` | `HIJOS` |
| `VALOR(x)` | `x` |
| `pror(vh('X'))` | `(VH / vh("<guid>")) * ref("<guid>")` |
| `ref('X')`, `vh('X')` | `ref("<guid>")`, `vh("<guid>")` |
| `AnexoI` (solo) | `ANEXO("I")` |
| `TotalAnexoIV`, `TotalIV` | `TOTAL_ANEXO("IV")` |
| `SUM_ANEXO('I','1.1.1')`, `GET_ANEXO_DATO(…)`, `GET_ANEXO_FILA_DATO(…)`, `GET_FILA_DATO(…)` | Igual con identificadores convertidos |
| `cantidad`, `quantity`, `QUANTITY` | `CANTIDAD` |
| `header('cantidad')` | `CABECERA("cantidad")` |
| `REDONDEO(x)` | `REDONDEO(x, DecimalesDocumento)` |
| `1.1.1` sin comillas | `ref("<guid>")` si existe la fila |
| `1.1` sin comillas | Literal numérico (como en ADNegocio) |

### Reglas adicionales

- Un literal numérico de una fórmula importada que coincida con una tasa conocida del perfil (por ejemplo `0.14`) no se convierte automáticamente a `PARAM`; el informe lo señala como «posible tasa embebida» para que el usuario decida.
- El método de cálculo se traduce aparte: `ValorFijo`, `FIJO` y `MANUAL` → `Fijo`; `Prorrateo` → `Prorrateo`; `ANEXO` y `ANEXO_REF` con base de anexo → `ImportarAnexo`; `isPercent` → `Coeficiente` con aviso, porque en ADNegocio el coeficiente se toma del valor de la fila y su escala no está documentada.
- La clasificación histórica se conserva en `Clasificacion` de cada fila.

## 8. Pruebas mínimas del lenguaje

Aritmética básica y precedencia, asociatividad de `^`, comparaciones y `SI`, cada función con argumentos válidos e inválidos, cada error sintáctico, cada límite, cada fila de la tabla de traducción, referencias inexistentes y ambiguas, y fórmulas rechazadas. Los casos concretos están en [08 · Fronteras y pruebas](08_FRONTERAS_Y_PRUEBAS.md).
