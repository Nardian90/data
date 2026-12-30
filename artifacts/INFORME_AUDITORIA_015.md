# INFORME DE AUDITORÍA — MISIÓN 015
## Auditoría adversarial, validación contable y hardening de DataExtractor

| Dato | Valor |
|---|---|
| Rama de auditoría | `audit/015-adversarial-hardening` |
| Punto de partida | `6f612bd` (extremo de `feat/dashboard-functional-maturity-013`, que ya contiene la MISIÓN 014 mediante el PR #9) |
| PR | nuevo PR **apilado** sobre `feat/dashboard-functional-maturity-013` (ver §1.2); sin merge |
| Base de datos | `PacoCabrera` (SQL Server 2022), usuario de **solo lectura** `dataextractor_ro`; 87 142 registros en `dbo.AsaldoCtacentro`, ejercicios 2019–2026 |
| Entorno de ejecución | Linux (compilación y pruebas sin Windows para la app WPF mediante `EnableWindowsTargeting`); la UX real se comprueba en el runner Windows de CI |
| Fecha | 2026-12-29 |

---

## 0. Resumen ejecutivo

**Objetivo:** descubrir problemas reales, no confirmar que la aplicación funciona. Se encontraron y corrigieron **26 defectos** (3 de severidad P1 que afectaban a cifras mostradas), se documentó **1 cuestión sin cambiar** (H-26) y se descartó **1 hipótesis** al verificarla (H-19); además, **1 hallazgo de proceso** en el repositorio y **3 cuestiones pendientes de validación contable**.

| Severidad | Nº | Qué afecta |
|---|---|---|
| **P0** | 0 | — |
| **P1** | 3 | Cifras contables mostradas: widgets mensuales de la 012 que mezclaban el cierre de ejercicio con diciembre (H-02), selector exacto que ignoraba el corte (H-03), series que sumaban subcuentas en un selector exacto (H-04) |
| **P2** | 15 | Jerarquía que no contaba los registros propios de una cuenta general con subcuentas (H-01), estados engañosos (0,00 fabricado, operando sin datos tratado como cero, frecuencia anual evaluada en cualquier mes), catálogo sin versionado real, escrituras no atómicas, archivos no cargados en silencio, eliminación sin confirmación ni recuperación, editor que mutaba el objeto vivo, filas sin centro de costo no seleccionables, neto de memorándum con cierre del ejercicio, widgets de componente que ignoraban sus propios filtros |
| **P3** | 8 | Nomenclador oficial incompleto (47 rangos y 2 subcuentas omitidos, 21 descripciones truncadas, regímenes inaccesibles), comodines de LIKE, rutas por Id sin validar, tolerancia con cultura ambigua, clasificación de código vacío con excepción, listas oficiales mutables, etiquetas de tipo/versión ilegibles en tema claro (H-27), subtítulo del catálogo que corre por debajo de los botones en ventanas estrechas (H-28) |
| **Documentado, sin cambio** | 1 | H-26: dos códigos que son hoja en el árbol y prefijo para el motor (§8) |
| **Hipótesis descartada** | 1 | H-19: el patrón de doble clic en la tabla de componentes no se pudo reproducir como defecto; se endureció igualmente (`EncontrarPadre`) |

**Resultado de las pruebas (salidas reales, ver §6):** bloque sintético `015-*` 59/59 OK dentro de `RESULTADO: 272 OK · 0 FALLOS · 8 SKIP`; fase SQL independiente `RESULTADO MISIÓN 015 [auditoria015]: 15 OK · 0 FALLOS`; regresión completa previa en verde (§6.4).

**Lo más importante para el propietario:**

1. **`main` no contiene la MISIÓN 014.** El PR #9 se integró en la rama de la 013, no en `main`. Cualquier persona que clone `main` obtiene una aplicación sin el motor contable (§1.2).
2. **Las cifras de la 012 para diciembre estaban mal desde la 012:** cualquier widget mensual sumaba el cierre de ejercicio como si fuera movimiento de diciembre. Ejemplo real: ventas-900 · diciembre 2022 mostraba **+160 211 024,85** en lugar de **−15 720 073,22** (§5, H-02).
3. **Tres cuestiones requieren su validación contable** y se dejaron sin cambiar como regla (§8).
4. El token personal de GitHub que circula en el chat debe considerarse **expuesto**: rotarlo (§7).

---

## 1. Estado inicial del repositorio (§2 de la misión)

### 1.1 Entorno
El entorno no fue reciclado en esta sesión: SDK .NET 10.0.405, SQL Server 2022 (16.0.4335.5) en ejecución, base `PacoCabrera` íntegra (87 142 filas, comprobado al inicio y al final de cada fase SQL).

### 1.2 Estado real de GitHub (hallazgo de proceso, severidad alta)

| Referencia | Estado | SHA / base |
|---|---|---|
| `main` | contiene la MISIÓN 013 (PR #8) | `893afef` |
| PR #8 (`feat/dashboard-functional-maturity-013` → `main`) | fusionado | — |
| PR #9 (`feat/motor-contable-014` → **`feat/dashboard-functional-maturity-013`**) | fusionado **en la rama de la 013**, no en `main` | `6f612bd` (árbol idéntico a `088239b`) |
| `feat/motor-contable-014` | extremo `088239b` | — |

**Consecuencia:** `main` no tiene `Core/Contabilidad`. No es un defecto del código, pero sí del proceso de publicación: quien descargue `main` no obtiene el motor contable y el README de `main` anuncia funciones que no están.

**Decisión tomada (sin fusionar nada):** la auditoría parte de `6f612bd` (el árbol más completo y verificable) y su PR se abre con base `feat/dashboard-functional-maturity-013`, de modo que el PR contiene **exclusivamente** contenido de la 015. Cuando esa rama llegue a `main`, GitHub reasigna automáticamente la base del PR a `main`. No se modificó ninguna rama de los PR #8/#9 ni `main`.

---

## 2. Auditoría de arquitectura (§3 de la misión)

Método: inspección de las referencias entre proyectos y del código fuente (grep sobre `src/`), no de la documentación.

| # | Pregunta | Resultado | Evidencia |
|---|---|---|---|
| 1 | ¿Separación Domain / Application / Infrastructure / WPF? | **Cumple.** `Platform.Domain` no tiene referencias; `Platform.Application` depende de Domain; `Platform.Infrastructure` de Application; `Core` no referencia `Platform.*`; `Runtime` es el único `Platform.*` que referencia `Core`; `App` (WPF) referencia todo. | `*.csproj` |
| 2 | ¿Dependencias circulares? | **No.** Grafo acíclico (comprobado por orden topológico de las referencias). | `*.csproj` |
| 3 | ¿El dominio depende de WPF o SQL? | **No.** `Core/Contabilidad` y `Core/Analytics` solo usan `System.*` y `Microsoft.Data.SqlClient` (Infrastructure). Ningún `using System.Windows` en `Core`. | grep `System.Windows` en `src/DataExtractor.Core` → 0 resultados |
| 4 | ¿Servicios duplicados? | **Riesgo controlado.** Existen dos motores de lectura: `MotorContableSql` (modelo en memoria) y `ProveedorAnaliticoSql` (widgets de la 012). La auditoría encontró que **habían divergido** en la regla del cierre de ejercicio (H-02) — exactamente el riesgo de la duplicación. Se unificó la regla, no el código. | H-02 |
| 5 | ¿Lógica contable en controles visuales? | **No.** Las vistas solo formatean y enlazan; el cálculo vive en `MotorSaldos` / `EvaluadorComponentes`. | `App/Views/*.cs` |
| 6 | ¿Reglas contables dentro del SQL? | **Parcial — corregido.** Las consultas de la 012 codificaban el corte temporal en SQL (H-02); ahora usan la constante `HastaCorteRegla51` que reproduce la regla 5.1. El SQL sigue conteniendo el predicado (es su función), pero ya no una regla distinta de la del motor. | `ProveedorAnaliticoSql.cs` |
| 7 | ¿Aislamiento de persistencia? | **Cumple.** JSON versionado por `Esquema`; escritura ahora atómica (H-12); archivos de esquema futuro se conservan y se informan (H-13). | `Componentes.cs`, `PersistenciaJsonAtomica.cs` |
| 8 | ¿Compatibilidad de configuración? | **Cumple.** `Esquema` con rechazo explícito de versiones no soportadas; antes el rechazo era **silencioso** (H-13). | pruebas `015-H13` |
| 9 | ¿Manejo de errores? | **Mejorado.** `CrearNueva` del dashboard y el guardado al añadir componentes no estaban protegidos (H-24); `EvaluarKpi` fabricaba 0,00 sin datos (H-07). | pruebas `015-H07` |
| 10 | ¿Async/cancellation seguros? | **Cumple.** `CancellationToken` en todas las consultas; `DetalleComponenteView` ahora cancela su consulta al cerrarse (CTS + `IDisposable`). | `DetalleComponenteView.cs` |

**Conclusión:** no hay evidencia de que sea necesaria una reescritura. La arquitectura es correcta; los defectos están en la implementación de reglas y en el endurecimiento de la persistencia.

---

## 3. Auditoría del nomenclador oficial (§4 de la misión)

**Método:** lectura visual, página a página, de las páginas 3–16 del PDF original de la Gaceta (Anexo 1 de la Resolución 494/2016, Gaceta 494–507), comparando cada fila con `NomencladorOficial.cs`. No se comparó el archivo generado con el OCR que lo originó. Registro por páginas: `artifacts/evidencias/015/hallazgos_nomenclador.md`.

**Clasificación de los hallazgos:**

| Tipo | Nº | Ejemplo | Acción |
|---|---|---|---|
| **Error confirmado** (el OCR omitió una fila que está en la página) | 47 rangos + 2 subcuentas (precisión 015.1: 8 códigos nuevos + 39 entradas del segundo régimen) | códigos nuevos 154, 421–424, 470–479, 500, 616–619, 813–817, 819–820, 821–825; régimen añadido 613–699 (Capital Contable) y 835–953 (Empresas de Seguro); subcuentas `264/0999`, `312/0030` | Incorporados con el texto de la página; conciliación reproducible en `artifacts/evidencias/015/conciliacion_nomenclador.md` |
| **Error confirmado** (descripción truncada o corrompida por el OCR) | 21 descripciones | «Participación de Reaseguradores por Siniestros» (sin «Pendientes»), «Saldo al Inicio del Ailo/Afilo/Afio/Anio» (×7), «Disminucioén», «Patrimonio y Fondo Comtn» | Restauradas con el texto de la página |
| **Diferencia de interpretación** (la página define dos regímenes con códigos compartidos; el archivo solo tenía uno) | 2 clases | 30. PATRIMONIO NETO (estatal) / 30. CAPITAL CONTABLE (no estatal); 50.1–50.2 «Excepto Empresas de Seguro» / 50.3–50.4 «Empresas de Seguro» | Se conservan **ambos**; la capa empresarial elige el régimen (`RegimenNomenclador`). El régimen **no** altera la naturaleza ni el tipo de cálculo (prueba `015-H20`) |
| **Diferencia de interpretación** (texto literal de la página que parece truncado pero no lo es) | 1 | 291 «Compra de Activos Fijos Tangibles de Uso» — verificado en la imagen de la página 7: el original dice exactamente eso | Sin cambio |
| **Dato ilegible** | 0 | — | — |
| **Información no verificable** | acentos del resto de entradas | el OCR simplifica acentos («Revalorizacion», «Provision»); solo se corrigieron los textos tocados | Sin cambio (no afecta al cálculo); pendiente de validación si se desea presentación fiel |
| **Información no verificable** | «Aclaraciones generales» del Anexo (págs. 16–17) | p. ej. «los ceros a la izquierda pueden omitirse» (0010 ↔ 10) | Documentadas, **no incorporadas** al clasificador (requieren decisión del propietario) |
| **Diferencia de interpretación** (fuera del Anexo) | cuentas de memorándum (prefijo 0) | no figuran en el Anexo 1; su tratamiento viene de la regla confirmada por el responsable (014 §3.1) | Sin cambio; documentado en la cabecera |

**Conteos:** antes 195 rangos / 264 subcuentas (la documentación afirmaba 234); ahora **242 / 266**, sin duplicados y sin tokens corruptos del OCR (pruebas `015-H20`). La conciliación de la MISIÓN 015.1 §7 confirmó los 242/266 contra el Anexo 1 y corrigió además la descripción de 280–289, la cuenta matriz de las seis subcuentas de 421–424 (figuraban bajo 418), 125 descripciones sin acentos y 4 corruptelas OCR adicionales. Las listas oficiales son de solo lectura real (`IReadOnlyList` sobre `Array.AsReadOnly`: escribir lanza, prueba `015-H22`).

**El clasificador empresarial permanece independiente** (`ClasificadorEmpresarial` en JSON, con precedencia sobre el oficial y sin mezclarse con él).

---

## 4. Auditoría contable adversarial (§5 de la misión)

Reglas confirmadas, **no reinterpretadas**. Cada fila contrasta la regla con el resultado del sistema y con SQL directo escrito aparte (fase `auditoria015`).

| Regla | Cómo se comprobó | Resultado |
|---|---|---|
| 5.1 Clasificación (1–7 real, 8 nominal deudora, 9 nominal acreedora, 0 memorándum; naturaleza ≠ signo) | códigos reales de la base + sintéticos | Sin cambios. `Clasificar("")` ya no lanza excepción (H-21); un prefijo vacío nunca significa «todas las cuentas» |
| 5.1 Saldos reales = cierres históricos anteriores + ordinarios ene–mes | 9 combinaciones cuenta/fecha (101, 034, 700, 731, 600, 208, 725) con desglose | 9/9 exactas en valor, cierres anteriores y ordinarios. «No existe un año inicial universal»: inicio detectado de los datos (2019 = `MIN(Año)`); configurable 2019/2022/2027 con tres resultados distintos para la cuenta 470 a 2023/09 (cierres −84 503 246,04 · −52 124 400,00 · 0,00) |
| 5.2 Nominales = ordinarios ene–dic sin «Cierre de Ejercicio», signos conservados | 900, 810, 950, 822 | 6/6 ≡ SQL. 900 · 2022 = **−175 931 098,07** (con el cierre daría 0,00). El cierre es −Σ ordinarios: colarlo anula el año |
| 5.3 Memorándum neto integral = 0 | al corte 2026/11 y año cerrado 2022 | 2022/12 = 0,00 (cumple). 2026/11 = **−1 357,08** (año abierto: incidencia real, no error de cálculo; desglose 037 +222 921 873,58 · 099 −222 952 449,68 · 034 +29 219,02 · 089/098 ±552 240,61) |
| 5.4 Jerarquía: padres virtuales, no duplicar importes | total del árbol ≡ Σ de la vista; `646` padre y hoja | Total 0,00 ≡ Σ vista; 15 722 movimientos ≡ modelo. **H-01 corregido:** `646` no contaba sus 6 registros propios (importe 0,00) |
| 5.5 Control 710–799 individual por cuenta general | 2026/11, cada cuenta contra SQL | 6/6 ≡ SQL; **incumplen 725 = +267 319,51 y 731 = +2 006 131,25** (confirmado por SQL independiente) |

**Defectos contables encontrados y corregidos:** H-01 (conteo), H-02, H-03, H-04, H-17 (detalle en §5). **No se cambió ninguna regla.**

---

## 5. Hallazgos

Formato: severidad · causa raíz · reproducción · solución · prueba de regresión.

### P1 — cifras contables

| Id | Hallazgo | Causa raíz | Reproducción | Solución | Prueba |
|---|---|---|---|---|---|
| **H-02** | Los widgets mensuales de la 012 mezclaban el cierre de ejercicio con diciembre | Las consultas filtraban por `[Mes.] <= @mes` sin excluir `[Mes] = 'Cierre de Ejercicio'` (que tiene `[Mes.] = 12`); `saldo-731` sumaba todas las filas hasta el corte sin la regla 5.1 | ventas-900 · dic 2022 = +160 211 024,85 (mal) vs −15 720 073,22 (SQL de ordinarios) | Constante `NoCierre` en series/matriz/detalles; `HastaCorteRegla51` (cierres de años anteriores + ordinarios hasta el corte) en `SaldoAcumulado731Async` | fase SQL: ventas-900 12/12 meses ≡ SQL; control-700-731 84 celdas ≡ SQL; saldo-731 ≡ motor |
| **H-03** | El selector exacto de un cuadre sumaba todo el ejercicio (cierre y meses posteriores incluidos) | `ValorSelector` no pasaba `exacto` ni el mes al selector | Sintético: cuenta 9000010 con cierre a diciembre evaluada a enero daba 0 → «Cumple» | `Saldo(..., exacto: true)` | `015-H03` |
| **H-04** | La serie de un KPI con selector exacto sumaba también las subcuentas | `SerieMensual` no propagaba `exacto` | Sintético: valor 70 y serie [70 + subcuentas] | `SerieMensual(…, exacto)` | `015-H04` |

### P2 — integridad y confianza

| Id | Hallazgo | Solución | Prueba |
|---|---|---|---|
| H-01 | La jerarquía no contaba los registros propios de un nodo que es padre y hoja a la vez (`NavegacionJerarquia.Importe` solo sumaba hijos). **Impacto real acotado:** en la base actual la única cuenta general en esa situación es `646`, con 6 agregados propios que suman **0,00**; las cifras actuales no cambian, pero el conteo de registros del árbol era menor que el modelo (15 716 frente a 15 722) y cualquier importe propio futuro se habría perdido | `Importe = ImportePropio + Σ hijos`; `RegistrosTotales` análogo; `EsPadreYHoja` | `015-H01` (7 comprobaciones), fase SQL D |
| H-05 | `Frecuencia = AlCierreDelAnio` nunca se aplicaba: un cuadre anual se evaluaba en cualquier mes | mes ≠ 12 → `NoAplicable` («Cuadre de cierre anual: se evalúa en diciembre») | `015-H05` |
| H-06 | Un operando sin registros se trataba como 0 → «Incumple» con cifra inventada | `DatosInsuficientes` con el operando marcado | `015-H06` |
| H-07 | KPI sin registros mostraba «0,00» | `Valor = null`, «Sin datos» con explicación en el widget | `015-H07` |
| H-08 | «Desactivar» sobre una plantilla del sistema la desactivaba en memoria durante toda la sesión | Aviso y retorno; las plantillas del sistema nunca se desactivan | smoke [18]; `015-H08` |
| H-09 | El editor trabajaba sobre el objeto vivo: «Cancelar» dejaba cambios | `Copiar()` profundo conservando identidad | `015-H09` |
| H-10 | Eliminar un componente o una plantilla no pedía confirmación ni permitía recuperar | MessageBox Sí/No + renombrado `.eliminado-<marca de tiempo>` | `015-H10`; smoke [18] |
| H-11 | `Version` nunca se incrementaba (siempre 1) | `anterior.Version + 1`; una entrada nueva empieza en 1 | `015-H11`; fase SQL G |
| H-12 | Escrituras JSON no atómicas (componentes, plantillas, clasificador empresarial): un corte dejaba un JSON truncado que el cargador descartaba | `PersistenciaJsonAtomica.WriteAllTextAtomic` (temporal + `File.Move`) | `015-H12` (3) |
| H-13 | Archivos inválidos o de otro esquema desaparecían sin rastro | `ArchivosIgnorados` con motivo; inválidos apartados como `.invalido-*`; esquema futuro se conserva | `015-H13` (2) |
| H-16 | Las filas sin centro de costo (`[C Costo] IS NULL`, 12 956 en la base) no se podían seleccionar | Marcador «(sin centro de costo)» en el filtro y el buscador; predicado `IS NULL` / mixto | `015-H16`; fase SQL (cuenta 183 · 2021: 114 registros, antes ninguno) |
| H-17 | El neto de memorándum a un corte incluía el cierre del ejercicio consultado y los movimientos de ejercicios posteriores | Corte `(ejercicio, mes)` completo | `015-H17` (2); fase SQL F |
| H-18 | La vista de detalle no permitía ver la composición (cierres anteriores / ordinarios) ni incluir cierres históricos | Columnas y texto de composición; casilla «incluir cierres históricos» | revisión de código (UX real pendiente de Windows) |
| H-24 | `CrearNueva` del dashboard y el guardado al añadir un componente sin protección ante excepciones | try/catch con notificación | revisión de código |
| H-25 | Los widgets de componente ignoraban los filtros globales del dashboard | Un modelo por combinación de filtros, cacheado por clave | revisión de código (sin prueba automatizada: requiere SQL + UI) |

### P3 — robustez

| Id | Hallazgo | Solución | Prueba |
|---|---|---|---|
| H-14 | El Id de un componente/plantilla se concatenaba a una ruta sin validar (`..\..\x`) | `IdSeguro` (≤ 64 chars, letras/dígitos/`-`/`_`) | `015-H14` (3) |
| H-15 | Comodines de LIKE (`%`, `_`, `[`) en un prefijo ampliaban la selección; el detalle no recortaba espacios como el modelo | `PrefijoSeguro` (letras/dígitos/espacios) y `EscaparLike` con `ESCAPE '\'` | `015-H15`; fase SQL («10%», «10_», «10[» → 0 filas) |
| H-20 | Nomenclador incompleto (ver §3) | 47 rangos (8 códigos + 39 de otro régimen), 2 subcuentas, 21 descripciones, regímenes; conciliado en 015.1 §7 | `015-H20` (11), `015.1-§7` (4) |
| H-21 | `Clasificar("")` lanzaba excepción | `Desconocida`; `De("")` lanza `ArgumentException` explícita | `015-H21` (2) |
| H-22 | Las listas oficiales eran arrays mutables | Solo lectura real | `015-H22` |
| H-23 | La tolerancia se analizaba con una sola cultura | CurrentCulture y luego Invariant; inválida → aviso, no se guarda | revisión de código |
| H-27 | En tema claro, las etiquetas «KPI · Plantilla del sistema · v1» del catálogo y los chips de la galería de dashboards eran casi invisibles (pincel de «texto sobre acento» aplicado sobre el fondo normal; además no seguían el cambio de tema en caliente) | Las etiquetas heredan el primer plano de la ventana (sigue al tema) y solo reducen opacidad; las líneas de referencia del gráfico usan el color de acento de fondo | captura real del runner: `ci_catalogo_claro_015.png` |
| H-28 | En ventanas estrechas (1024 px) el subtítulo de la cabecera del catálogo se dibujaba por debajo de los botones «+ KPI» / «+ Cuadre» | Orden de acoplamiento del `DockPanel`: las acciones se acoplan a la derecha antes del bloque de título, que pasa a rellenar el resto y ajustar la línea | captura real del runner (antes/después) |
| H-19 | (hipótesis) El doble clic en la tabla de desglose podría no encontrar el `ListViewItem` | Sin defecto demostrado; se endureció con un recorrido del árbol visual/lógico (`EncontrarPadre`) | revisión de código |
| H-26 | Dos códigos de la base son hojas del árbol pero prefijo de otros para el motor (`6991   1`, `6992   1`): el árbol muestra 0,46 y el motor −15 745,22 para `6992   1` | **Sin cambio** — documentado y sometido a validación (§8) | fase SQL D (observación) |

**Defectos que las pruebas de regresión encontraron en las propias correcciones** (corregidos antes de publicar): el escape de `[` borraba el corchete en vez de anularlo; el corte de memorándum seguía incluyendo ejercicios posteriores; el versionado daba v3 a una copia. Se documentan porque ilustran por qué cada corrección lleva prueba.

---

## 6. Pruebas independientes (§6 de la misión) — salidas reales

Evidencias en `artifacts/evidencias/015/`.

### 6.1 Pruebas contables A–H contra la base real (fase `auditoria015`)

```
RESULTADO MISIÓN 015 [auditoria015]: 15 OK · 0 FALLOS
```

| Prueba | Resultado | Evidencia |
|---|---|---|
| A · Reales a varias fechas, con desglose | 9/9 exactas | `sql_auditoria015.txt` |
| B · Nominales, signo y cierre excluido | 6/6 | ídem |
| C · Inicio histórico 2019 / 2022 / 2027 | tres cierres distintos; restaurado a 2019 | ídem |
| D · Jerarquía ≡ Σ de la vista; padre+hoja | 15 722 movimientos ≡ modelo; `646` OK | ídem |
| E · 710–799 individual a 2026/11 | 6/6 ≡ SQL; incumplen 725 y 731 | ídem |
| F · Memorándum | −1 357,08 (2026/11); 0,00 (2022/12) | ídem |
| G · Catálogo CRUD, versionado, migración | crear v1 → v2 → duplicar v1 → eliminar recuperable; esquema futuro conservado | ídem |
| H · Expresiones inválidas / inyección | prefijos con comodín → 0 filas; `'; DROP TABLE …` y `' OR 1=1 --` sin efecto, la vista conserva 87 142 filas | ídem |
| Widgets 012 ≡ motor ≡ SQL | ventas-900 12/12 meses; control-700-731 84 celdas; saldo-731 2 006 131,25 | ídem |
| Filtro «sin centro de costo» | cuenta 183 · 2021: 114 registros ≡ SQL `IS NULL` | ídem |

### 6.2 Pruebas sintéticas (Platform.Tests, bloque `015-*`)

```
RESULTADO: 272 OK · 0 FALLOS · 8 SKIP      (59 comprobaciones 015-*, todas OK; 8 SKIP requieren Windows/DPAPI y los cubre el CI)
```

### 6.3 Regresión SQL completa

```
RESULTADO MISIÓN 014+015 [todo]: 410 OK · 0 FALLOS
```

Todas las fases anteriores (estructura, ejecución, comparación, filtros, paginación, exportación, errores, rendimiento, kpi, catálogos, plantillas, filtros del dashboard, búsqueda, configuración, exportación de widgets, motor, sintético) más `auditoria015`: `sql_todo.txt`.

**Tres referencias de fases anteriores codificaban los defectos corregidos y se actualizaron** (documentado por trazabilidad; ninguna regla cambió):
- fase `motor`, PRUEBA D (014): sumaba **todos** los ejercicios para un corte de 2022 (H-17);
- fase `kpi` (012): las series de referencia agrupaban por `[Mes.]` sin excluir el cierre de ejercicio (H-02) — en un año cerrado la referencia daba diciembre = 0,00;
- fase `busqueda` (013): tomaba el primer centro del catálogo, que ahora es el marcador «(sin centro de costo)» (H-16).

La primera pasada de la regresión completa tras las correcciones dio **405 OK · 4 FALLOS**: tres fueron esas referencias y la cuarta un defecto real en la propia corrección (el total de coincidencias del buscador de centros no contaba el marcador). Se corrigió y se volvió a ejecutar por completo.

### 6.4 Rendimiento (§9)

| Medición | 014 (referencia) | 015 | Cambio |
|---|---|---|---|
| Carga del modelo (87 142 registros → 15 722 agregados) | ~1,5 s | 1 056 – 1 208 ms | sin regresión |
| Construcción de la jerarquía | ~19 ms | 3 ms (24 ms en frío) | sin regresión |
| Evaluación de los 5 componentes del sistema | 2 – 16 ms | 17 ms | sin regresión |

No se optimizó nada: no había evidencia de necesidad.

---

## 7. Seguridad (§8)

| Comprobación | Resultado |
|---|---|
| Conexión a la base de origen | Solo lectura (`dataextractor_ro`); ninguna operación de modificación; la vista conserva sus 87 142 filas tras las pruebas de inyección |
| Secretos en Git | `git grep` de patrones de token y contraseñas sobre el árbol: 0 resultados; `.gitignore` excluye `secrets*.json` y `*.bak`; ninguna copia de seguridad versionada |
| Contraseñas de conexión | Protegidas con DPAPI (no en claro en los perfiles; pruebas U9/U11 en Platform.Tests) |
| Cadenas de conexión en registros | No se registran; las evidencias de esta auditoría se publican con la contraseña enmascarada |
| Ejecución de SQL o expresiones del usuario | No existe: las expresiones son tipadas; los prefijos se validan y se escapan (H-15); los buscadores parametrizan |
| **Token personal de GitHub** | **El token pegado en el chat debe considerarse expuesto. Debe rotarlo (revocar y emitir otro).** En esta misión se usó solo desde un archivo fuera del repositorio con permisos restringidos; no se escribió en ningún archivo del repositorio ni en este informe |

---

## 8. Cuestiones sometidas a validación del responsable contable

No se cambió ninguna regla. Estas tres decisiones le corresponden:

1. **Lectura del widget `saldo-731`.** Antes sumaba todas las filas hasta el corte (incluidos los cierres de todos los años como si fueran saldo); ahora aplica la regla 5.1 (cierres de años anteriores + ordinarios). Para la 731 no hay filas de cierre en la base, así que la cifra no cambia en los datos actuales (2 006 131,25 a 2026/11), pero la semántica sí queda definida. ¿Es correcto aplicar la regla de las cuentas reales a este widget?
2. **Códigos que son prefijo de otros (`6991   1`, `6992   1`).** El árbol de cuentas los trata como hojas (solo sus registros propios) y el motor, como prefijo (incluye `6992   11`: 0,46 frente a −15 745,22). ¿Cuál es la lectura correcta para la entidad?
3. **Régimen del nomenclador aplicable.** El Anexo 1 define dos regímenes; la aplicación usa por defecto el general. ¿La entidad es estatal (PATRIMONIO NETO), no estatal (CAPITAL CONTABLE) o empresa de seguro? Afecta a las descripciones del clasificador, no a los cálculos.

Además, pendientes por requerir Windows con la base restaurada (el runner de CI no tiene SQL Server y la copia de seguridad no debe subirse a GitHub): la revisión visual de los dashboards **con datos reales** en 1920×1080 y 1366×768, y la medición de contraste en los textos nuevos.

---

## 9. Auditoría de la experiencia de usuario (§7)

**Dónde se ejecutó cada cosa.** La revisión de flujos se hizo sobre el código en Linux; los estados sin conexión se comprobaron con la aplicación real en el runner Windows de GitHub (`windows-latest`, escritorio de 1024×768) mediante la sección **[18]** nueva de `ci/wpf-ui-smoke.ps1`. Evidencia: `artifacts/evidencias/015/ci_windows_smoke_015.txt` y las capturas `ci_catalogo_claro_015.png` / `ci_catalogo_ventana_reducida_015.png`.

### 9.1 Flujos comprobados en la aplicación real (smoke [18], ejecución del commit final)

| Flujo | Resultado |
|---|---|
| Abrir el catálogo de componentes | ✅ visible («Catálogo de componentes analíticos» localizado por UIA) |
| Perfil limpio: aviso de archivos no cargados | ✅ no aparece (solo aparece cuando hay archivos apartados) |
| «Desactivar» sobre una plantilla del sistema | ✅ aviso «Las plantillas del sistema permanecen activas…» y la plantilla sigue activa (antes quedaba desactivada en memoria) |
| «Duplicar» una plantilla del sistema | ✅ aparece «… (copia)» como componente propio y se persiste en `%LOCALAPPDATA%\DataExtractor\Componentes` |
| «Eliminar» la copia → cuadro de confirmación → **No** | ✅ el diálogo se localiza por UIA; la copia sigue en el catálogo |
| «Eliminar» la copia → **Sí** | ✅ la copia desaparece del catálogo y el archivo queda como `.eliminado-*` (1 en disco: recuperación posible) |
| Tema claro con el catálogo visible | ✅ captura validada (el catálogo se comprueba por UIA **antes** de capturar) |
| Ventana al máximo del escritorio del runner | ✅ 1040×736: el catálogo sigue visible. **1366×768 no se pudo reproducir** (el escritorio del runner es 1024×768) |

### 9.2 Hallazgo a partir de las capturas reales (H-27)

La primera captura válida del catálogo en tema claro mostró las etiquetas «KPI · Plantilla del sistema · v1» prácticamente invisibles (mismo problema en los chips de la galería de dashboards, visible en capturas de la 013). Causa: se usaba el pincel de «texto sobre acento» sobre el fondo normal, resuelto de forma estática (no acompañaba el cambio de tema en caliente). Corregido en dos pasadas: el primer intento (cambiar a un pincel secundario) **siguía siendo ilegible** en la captura del runner; la solución definitiva hace que la etiqueta herede el primer plano de la ventana, que sí sigue al tema.

### 9.3 Error propio detectado y corregido en el smoke

Las dos primeras ejecuciones de la sección [18] dieron por válidas dos capturas que en realidad mostraban la vista **Configuración**: la aserción solo comprobaba que el PNG existiera. Se corrigió para que la captura solo se acepte si el catálogo está visible por UIA, y se registran el tamaño real de ventana obtenido y los nombres tal como los expone UIA (truncados). Se deja constancia porque es exactamente el tipo de falso positivo que esta auditoría debía evitar.

### 9.4 Límites

- **La UX con datos contables reales no se ejecutó**: el runner no tiene SQL Server y la copia de seguridad no debe subirse a GitHub. Queda pendiente en un Windows con la base restaurada: dashboards con datos, detalle de componente con composición del saldo (H-18), filtros por centro de costo con datos, y 1920×1080 / 1366×768 reales.
- No se afirma nada sobre la apariencia con datos que no se haya comprobado.

## 10. Matriz requisito ↔ prueba ↔ resultado ↔ evidencia (§11)

| Requisito | Implementación | Prueba independiente | Resultado | Evidencia |
|---|---|---|---|---|
| 5.1 reales | `MotorSaldos.SaldoReal` | SQL directo, 9 casos | ✅ | `sql_auditoria015.txt` |
| 5.1 nominales | `AcumuladoNominal` | SQL directo, 6 casos | ✅ | ídem |
| Inicio histórico dinámico | `InicioHistorico` / `InicioHistoricoConfigurado` | 2019/2022/2027 | ✅ | ídem |
| 5.4 jerarquía sin duplicar | `ConstructorJerarquia`, `NavegacionJerarquia` | total ≡ vista | ✅ (tras H-01) | ídem |
| 5.5 710–799 individual | `EvaluarCuadreIndividual` | SQL por cuenta | ✅ | ídem |
| 5.3 memorándum | `NetoMemorandum` | al corte y año cerrado | ✅ (tras H-17) | ídem |
| Widgets 012 coherentes con el motor | `ProveedorAnaliticoSql` | SQL por mes/celda | ✅ (tras H-02) | ídem |
| Filtro sin centro de costo | `FiltrosAnaliticos` | SQL `IS NULL` | ✅ (tras H-16) | ídem |
| Sin ejecución arbitraria | validación de prefijos/Id, LIKE escapado | comodines e inyección | ✅ (tras H-14/H-15) | ídem |
| Catálogo: CRUD, versionado, migración | `CatalogoComponentes` | sintético + archivos reales | ✅ (tras H-09…H-13) | `platform_tests.txt`, ídem |
| Nomenclador fiel al original | `NomencladorOficial` | lectura visual páginas 3–16 | ✅ parcial (acentos del resto sin verificar) | `hallazgos_nomenclador.md` |
| Arquitectura sin ciclos ni fugas de capa | `*.csproj`, grep | inspección | ✅ | §2 |
| Sin secretos en Git | `.gitignore` | `git grep` | ✅ | §7 |
| UX con datos reales en Windows | — | — | ⚠️ no ejecutada (requiere Windows + base) | §9 |
| UX sin conexión en Windows | smoke [18] | CI Windows | ✅ 9/9 en la ejecución del commit final | `ci_windows_smoke_015.txt` |

---

## 11. Reglas de ejecución (§12)

| Regla | Cumplimiento |
|---|---|
| Una misión, un PR; rama independiente | `audit/015-adversarial-hardening` |
| No trabajar sobre `main`; no fusionar; no force push; no modificar PR anteriores | Cumplido; PR apilado y documentado (§1.2) |
| Solo correcciones de defectos demostrados | 26 correcciones con causa, reproducción, solución y prueba; 1 cuestión documentada sin cambio |
| No cambiar reglas contables confirmadas | Ninguna cambiada; 3 cuestiones sometidas a validación |
| No secretos ni copias de seguridad en GitHub | Verificado (§7) |
| Base de origen solo lectura | Usuario `dataextractor_ro`; integridad verificada |
| Mantener WPF / .NET 10 | Sin cambio de plataforma |
| No informar pruebas sin salida real | Todas las cifras de §6 provienen de los archivos de evidencia |
| No inventar capturas ni resultados | Las capturas de Windows son las del runner de CI; la UX con datos se declara no ejecutada |

---

## 12. Archivos inspeccionados y modificados

**Inspeccionados:** todos los proyectos de `src/` (Core/Contabilidad, Core/Analytics, Core/Dashboards, Core/Services, Platform.*, App/Views), los dos proyectos de pruebas, `ci/wpf-ui-smoke.ps1`, los flujos de CI, la documentación de la 013/014, las páginas 3–16 del PDF de la Gaceta, la vista `dbo.AsaldoCtacentro` (estructura y datos).

**Modificados (15 archivos + 1 nuevo):** `NomencladorOficial.cs`, `Clasificador.cs`, `MotorSaldos.cs`, `Jerarquia.cs`, `Componentes.cs`, `MotorContableSql.cs`, `PersistenciaJsonAtomica.cs` (nuevo), `SistemaPlantillas.cs`, `TiposAnaliticos.cs`, `ProveedorAnaliticoSql.cs`, `CatalogoComponentesView.cs`, `DashboardsView.xaml.cs`, `DetalleComponenteView.cs`, `tests/DataExtractor.Platform.Tests/Program.cs`, `tests/DataExtractor.SqlValidation/Program.cs`, `ci/wpf-ui-smoke.ps1`; documentación: este informe, `docs/MOTOR_CONTABLE.md`, `docs/decisions/ADR-006…`, `docs/ROADMAP…`, `docs/HISTORIAL…`, `README.md`, `tests/README.md`.

**No modificados:** el informe de la 014 (`artifacts/INFORME_MISION_014_MOTOR_CONTABLE.md`), que sigue afirmando «234 rangos»; se deja como registro histórico y la corrección consta aquí y en la documentación viva.
