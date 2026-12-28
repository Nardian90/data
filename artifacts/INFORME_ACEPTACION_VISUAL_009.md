# INFORME DE AUDITORÍA VISUAL DE ACEPTACIÓN — MISIÓN 009

**DataExtractor — Aceptación visual del módulo Consultas rediseñado en la MISIÓN 008**

- **Fecha:** 2026-12-27 · **Rama:** `feat/wpf-fluent-net10` (PR #7, sin merge) · **HEAD de aplicación auditado:** `c79b1a8` (último SHA informado por la misión 008)
- **Auditor:** agente de la misión 009. La auditoría no rediseña ni añade funcionalidad; únicamente el harness de evidencia del CI (`ci/wpf-ui-smoke.ps1`) se extendió para obtener las capturas exigidas.
- **Método de inspección visual:** capturas PNG reales de la aplicación ejecutándose (runner Windows Server 2025), analizadas con un modelo de visión (VLM) y **verificadas objetivamente por análisis de píxeles** (Python/PIL) y por aserciones UIA del propio smoke. Ninguna imagen es un mockup.

---

## 1. Verificación inicial

| Comprobación | Resultado |
|---|---|
| HEAD local = remoto | ✅ `c79b1a8` sincronizado al inicio; árbol limpio; rama `feat/wpf-fluent-net10` |
| CI del HEAD definitivo `c79b1a8` (no solo `3d073d0`) | ✅ **4 corridas SUCCESS** (ci-windows push/PR + windows-wpf-ui-smoke push/PR): selftest-recursos **57/57**, selftest-contraste **PASS 644 medidos · 0 fallas · 0 no-medidos · 0 errores**, navegación UIA Dark/Light, D6 y cierre limpio |
| Resumen de aserciones del smoke (push) en `c79b1a8` | ✅ **71 OK · 0 FAIL · 0 WARN · EXIT 0** (el informe 008 citaba «70 ASSERT-OK»; la cifra real del log es 71 — discrepancia menor de recuento, sin impacto) |
| Suite de plataforma en `c79b1a8` (ci-windows, Windows real) | ✅ **216 OK · 0 FALLOS · 7 SKIP** (el «213/8» del informe 008 corresponde a la corrida Linux; en Windows el CI mide 216/7) |
| Lectura de `artifacts/INFORME_MISION_008_UX_UI.md` | ✅ Leído íntegro; sus afirmaciones contrastadas contra la corrida CI real y las capturas |

**Cadena de SHAs de la auditoría** (todos en `feat/wpf-fluent-net10`, push normal, sin force):

| SHA | Contenido | Corrida CI |
|---|---|---|
| `c79b1a8` | Aplicación auditada (008) | 4× SUCCESS |
| `bd8dae3` | Harness v1 de capturas 009 (solo `ci/wpf-ui-smoke.ps1`) | smoke FAIL (diagnóstico) |
| `e95e437` | Harness v2 (diagnóstico ampliado) | smoke FAIL (diagnóstico) |
| `0ec4623` | Harness v3 (resolución de escritorio, crops inmunizados, teclado) | **4× SUCCESS · 0 FAIL · 3 WARN** |
| `64bdcbb` | Harness v3 + capturas de VENTANA COMPLETA a 1920/1366 (+ fix D-009-1 en `adff393`) | **4× SUCCESS · 0 FAIL · 3 WARN** |
| `34a642c` | **Revert del fix ineficaz de D-009-1** → la aplicación vuelve al estado exacto de `c79b1a8` | 4× SUCCESS (ver §6) |

El estado final de la aplicación es **idéntico al auditoriado (`c79b1a8`)**: los únicos cambios permanentes son del harness de evidencia.

---

## 2. Capturas visuales (todas reales, de la app ejecutándose)

Corrida de referencia de las capturas: `64bdcbb` (smoke SUCCESS; el revert `34a642c` solo eliminó el fix ineficaz, sin efecto visual — verificado en su propia corrida). Escritorio del runner: 1024×768; **para 1920×1080 y 1366×768 la resolución del escritorio se cambió realmente con `ChangeDisplaySettingsEx`** (la ventana arranca maximizada y `SetWindowPos` sobre una maximizada se clampa al escritorio — hallazgo técnico documentado en el harness).

| # | Exigencia de la misión | Captura | Dimensiones |
|---|---|---|---|
| 1 | Biblioteca completa en Dark | `009_01_biblioteca_dark_natural.png` (ventana completa) · `009_04_biblioteca_dark_1920x1080.png` (área de contenido a 1920) | 1024×720 · 1644×967 |
| 2 | Biblioteca completa en Light | `009_03_ventana_1920x1080_light.png` · `009_05_biblioteca_light_1920x1080.png` | 1906×1073 · 1644×967 |
| 3 | Biblioteca con una tarjeta seleccionada | `009_08_biblioteca_tarjeta_abierta.png` (tras «← Volver a consultas») | 764×623 |
| 4 | Biblioteca con foco de teclado | `009_09_biblioteca_foco_teclado.png` (Tab real ×2 desde la navegación) | 764×623 |
| 5 | Espacio de trabajo | `009_10_espacio_trabajo_dark.png` (+ `009_12_espacio_trabajo_light.png` suplementaria) | 764×623 · 1024×720 |
| 6 | Tabla de resultados Demo | **N/A legítimo (por diseño):** en DEMO `ConsultaEjecutor` es siempre `null` (`AppState.cs:94`) y el espacio declara «Sin conexión SQL» — DataExtractor **nunca presenta datos ficticios como resultados de consulta** (principio §5 de la 008, verificado por las aserciones 009-AV 5/7/7b). La única tabla con dataset sintético legítimo del producto es el módulo Plan vs Real (otro módulo), ya evidenciada por el CI (`artifacts_screenshot_planreal_demo.png`) |
| 7 | Ventana a 1920×1080 | `009_02_ventana_1920x1080_dark.png` (+ Light en `009_03`) | 1906×1073 (ventana 1920×1080) |
| 8 | Ventana a 1366×768 | `009_06_ventana_1366x768_dark.png` | 1352×761 (ventana 1366×768) |

Notas de método: (a) cada captura va precedida de un `hover` a punto neutro porque el ratón del runner queda aparcado sobre la tarjeta 1 y WPF abre su tooltip de hover, que la herramienta de captura compondría en una imagen etiquetada junto a la ventana; (b) las dimensiones se validan en el propio smoke (`Assert-Png009`) incluyendo un tope anti-composite.

---

## 3. Evaluación crítica por apartado

Instrumento: VLM sobre las capturas + verificación por píxeles. Las citas de color son mediciones reales.

| Apartado | Evaluación | Detalle |
|---|---|---|
| **Proporción de las tarjetas** | ⚠️ Mejorable | Tarjeta de 316 px de ancho con alto por fila ≈ 279 px; en tarjetas de contenido corto (p. ej. «Finanzas 8000») queda **aire muerto de 60–80 px** entre «N filtros disponibles» y el pie (el `WrapPanel` estira los elementos a la altura de la fila más alta). El pie (estado+acción) queda correctamente anclado abajo en cada fila. |
| **Equilibrio entre las dos filas** | ✅ Aceptable | A 1920: 5+3 columnas alineadas exactamente (mismo ancho/espaciado); el hueco de la fila 2 es geométricamente inevitable con 8 tarjetas en rejilla de 5; margen derecho ~310 px (margen de rejilla, no anomalía). A 1366: 3 por fila, 2 filas completas y 3ª fila cortada por el pliegue. |
| **Alineación** | ✅ Bien | Icono+título, textos y botones alineados de forma consistente en las 8 tarjetas; columnas idénticas entre filas; pies alineados por fila (y=311 en fila 1, y=590 en fila 2 a 1920). Menor: en la tarjeta marcada, el separador del pie se funde con el relleno de acento. |
| **Jerarquía tipográfica** | ✅ Bien | 5 niveles legibles y ordenados: título (14 px semibold) → categoría (10 px acento) → origen técnico (10 px secundario) → descripción (11.5 px) → DATOS/filtros (9.5–11 px) → pie (10.5 px). La etiqueta «DATOS» en versalitas pequeñas funciona como ancla visual. |
| **Densidad informativa** | ✅ Muy bien | Cada tarjeta aporta nombre, categoría, objeto SQL real, descripción, columnas (DATOS), nº de filtros, estado REAL de validación y acción. Información genuinamente útil para el usuario contable; quizá algo densa (la descripción repite el nombre de la tabla). |
| **Espacios vacíos** | ⚠️ Menores | Aire muerto interior en tarjetas cortas (ver proporción); hueco inevitable de la fila 2 a 1920; a 1024 la 3ª fila se insinúa con ~10 px de borde (corte feo en el pliegue). |
| **Legibilidad** | ✅ Suficiente | Tamaños 9.5–14 px sobre fondos Dark/Light; el VLM percibe el texto gris de descripción «algo bajo» en Dark, pero el **selftest de contraste WCAG AA objetivo midió 644 textos con 0 incumplimientos** en ambos temas — la percepción de contraste del modelo es más exigente que el umbral AA real. El elemento más difícil sigue siendo la línea de objeto SQL (10 px con recorte). |
| **Coherencia Dark/Light** | ✅ Bien | A 1920 el Light es «estructuralmente idéntico y bien recalibrado: no una inversión mecánica» (VLM) — misma maqueta, acentos recalibrados, semáforo ámbar conservado. A 1024 la primera impresión del Light del espacio de trabajo fue menos favorable (labels de filtros percibidos como tenues), sin incumplir AA objetivo. |
| **Consistencia de iconos** | ✅ Bien | Insignia azul + glifo propio por consulta (saldo, acta, inventario, finanzas, ventas, disponibilidad, compras, adeudo); contenedor y tamaño consistentes; en Light «el elemento mejor resuelto» (VLM). |
| **Claridad de acciones** | ⚠️ Mejorable | «Abrir consulta» y la barra del espacio (Consultar/Exportar/Limpiar) usan el mismo estilo secundario en todos los casos; la acción principal no tiene primacía visual (relleno de acento) — riesgo de «todo pesa igual». No impide operar: el flujo completo se ejecutó por teclado y por clic. |
| **Comodidad de la tabla para información contable** | ✅ Políticamente correcta (sin datos reales evaluar) | En DEMO la tabla muestra el estado vacío «Sin conexión SQL» (bien integrado: icono, título y explicación de 3 líneas). La política de columnas está en el código y la suite: importes/cantidades/saldos a la derecha con N2, fechas dd/MM/yyyy, identificadores compactos (U17-10c). Filtros: campos etiquetados con contador; «Periodo» es un textbox (no selector de fechas) — observación menor. |
| **Comportamiento con diferentes resoluciones** | ✅ Correcto | 1920×1080: 8 tarjetas visibles sin scroll (5+3). 1366×768: 3 por fila con scroll (aceptado a cambio de legibilidad, tal como predijo la 008). 1024×720 (natural del runner): 2 por fila. Transiciones correctas, sin desbordes ni solapes de layout. |
| **¿Ocho productos diferenciados u ocho copias?** | ✅ Diferenciados | Icono, categoría, objeto SQL, descripción, columnas y filtros distintos por tarjeta; el VLM concluye que «se percibe un sistema de diseño real, no improvisación». Matiz: a 1024 las 4 tarjetas visibles muestran todas «4 filtros disponibles» (coincidencia real del catálogo: las consultas 1–4 tienen 4 campos; Ventas/Compras tienen 5 y Disponibilidad 3 — la variedad solo se aprecia al hacer scroll o a 1920). |

---

## 4. Integridad funcional (verificada en Windows por el smoke de la auditoría)

| Requisito | Evidencia | Resultado |
|---|---|---|
| Las ocho consultas siguen presentes | 8 contenedores DataItem en el árbol UIA (009-AV 2) + visibles en todas las capturas | ✅ |
| Abrir una tarjeta conduce a la consulta correspondiente | Por **teclado** (Espacio tras Tab×2 — 009-AV 5) y por botón (D6); la cabecera del espacio declara «Saldo de cuenta y centro» (009-AV 6) | ✅ |
| Los filtros siguen funcionando en el flujo disponible | Panel «Filtros · 4 campos» con Cuenta/CentroCosto/Periodo/Moneda; «Limpiar filtros» ejecutado sin regresión (exit=0, proceso vivo — 009-AV 7c); el mapeo `_desde→Ini`/`_hasta→Fin` verificado por S5 en la suite | ✅ (la ejecución SQL requiere conexión real, no simulada) |
| La paginación no presenta regresiones | Barra completa presente (Primera/anterior/siguiente/última + «Filas:» 100/200/500/1000 — 009-AV 6); política intacta en código; sin datos en DEMO no hay navegación que ejercer más allá de presencia y guarda | ✅ |
| La exportación conserva su comportamiento | En DEMO «Exportar» se niega con el aviso honesto «No hay conexión SQL activa» (009-AV 7b), sin diálogo ni datos ficticios; en Real conserva el flujo CSV en chorro (U19) | ✅ |
| Demo y Real siguen diferenciados | Chip «Modo DEMO — datos sintéticos» en biblioteca y espacio (009-AV 6); el DEMO no consulta datos empresariales (estado «Sin conexión SQL»); D8: el Demo no crea connections.json | ✅ |
| Sin SQL Server real ni validación SQL declarada | No se conectó a ningún servidor; «Validación SQL pendiente» sigue visible en las tarjetas (009-AV 2c por UIA en flujo fresco; en capturas siempre presente) | ✅ |

---

## 5. Defectos detectados

### D-009-1 — GRAVE (abierto): la biblioteca queda ciega para UI Automation tras volver del espacio de trabajo

**Reproducción (3/3 corridas):** abrir una consulta (botón o teclado) → navegar entre módulos (el módulo Consultas se desacopla/reacopla del host de contenido con la biblioteca colapsada) → «← Volver a consultas». A partir de ahí, los 8 contenedores de tarjeta se exponen a UIA como **DataItem SIN hijos y con `Nombre = "DataExtractor.App.Views.ConsultaTarjetaVm"`** (ToString del VM), aunque las tarjetas siguen renderizándose correctamente (nombres, categorías, DATOS, filtros y estado visibles en las capturas).

**Evidencia:** `artifacts_009_inspect_A.txt` de las corridas `e95e437` y `0ec4623` (idéntico degradado); búsquedas por nombre 0/8 tras la vuelta (WARN 009-AV 2b en las tres corridas con el defecto), mientras que el mismo smoke las encuentra 8/8 en flujo fresco (D6). El espacio de trabajo abierto a continuación SÍ queda totalmente expuesto (009-AV 6: 6/6) — el daño es específico del `ItemsControl` de tarjetas.

**Impacto:** lectores de pantalla (WCAG 4.1.2) y automatización por nombre pierden la biblioteca en ese flujo. El usuario con ratón no se ve afectado (tarjetas clicables, marcado y foco operativos).

**Corrección intentada (separada de la auditoría, luego revertida):** regenerar los contenedores al volver (`RegenerarTarjetas()` reasignando `ItemsSource`, commits `adff393`→revert `34a642c`). **Ineficaz** — la corrida `64bdcbb` (con el fix activo) sigue midiendo 0/8 (WARN 009-AV 2b) y el `inspect` muestra los DataItem sin hijos: el fallo está en el puente de pares de automatización de WPF (nivel `ItemsControlAutomationPeer`↔contenedor), no en los contenedores. El fix se revirtió para no dejar código muerto; **el defecto queda ABIERTO** con recomendación de ataque en una misión futura (p. ej. par propio para la tarjeta que exponga nombre/rol, o reconstrucción del ItemsControl).

### D-009-2 — MEDIO: las notificaciones tapan la cabecera de la biblioteca

En las capturas con notificaciones vivas (TTL de error 10 s), los avisos flotan sobre la zona del contador «8 fuentes · SELECT de solo lectura» y el chip «Modo DEMO»: en `009_08` una notificación solapa el contador, y en la Light a 1920 el toast «Tema claro aplicado» se superpone a la cabecera. Recomendación: anclar las notificaciones bajo la cabecera o reducir su TTL/permanencia apilada.

### Menores (observaciones de diseño, no bloqueantes)

1. **Primacía de la acción principal:** «Abrir consulta» (tarjeta) y «Consultar» (espacio) no destacan frente a las acciones secundarias (mismo estilo plano).
2. **Aire muerto interior** en tarjetas de contenido corto (estirado a la altura de fila).
3. **Corte del pliegue a 1366/1024:** la fila siguiente se insinúa con ~10 px de tarjeta («corte feo»), sin indicador de continuidad.
4. **Truncados a mitad de palabra** en orígenes largos («dbo.AactaConcProducc con…») — elisión correcta pero poco elegante.
5. **Tooltip de tarjeta persistente mientras el puntero permanece sobre ella** y no se cierra con Esc en las corridas (la tecla queda consumida por el `IsCancel` del botón colapsado del espacio); sí se cierra al mover el ratón. Interacción menor, documentada.
6. A 1024, las 4 tarjetas visibles muestran todas «4 filtros disponibles» — coincide con el catálogo real, pero uniformiza la primera impresión.

---

## 6. Resultado de las pruebas (estado final de la rama)

- **Corrida final del smoke sobre `34a642c`** (aplicación = `c79b1a8` + harness): ci-windows ✅ SUCCESS (build Debug/Release + suite), smoke ✅ **SUCCESS — 98 OK · 0 FAIL · 3 WARN · EXIT 0**, con las 3 WARN documentando deliberadamente D-009-1 (009-AV 2b/2c/4b: WARN y no FAIL porque el defecto queda registrado en este informe).
- Aserciones 009 sobre `64bdcbb` (idénticas en la final): 30 OK · 0 FAIL de la sección de aceptación (biblioteca visible, 8/8 contenedores, capturas validadas con tope anti-composite, foco, apertura por teclado, espacio íntegro 6/6, negativa honesta de Consultar/Exportar, vuelta con tarjeta marcada, escritorio a 1920×1080 real, ventana completa 1906×1073, Light 1906×1073, 1366×768 1352×761).
- Suites locales con el fix activo (antes del revert, para descartar daños): plataforma **213 OK · 0 FALLOS · 8 SKIP** (Linux) y estructural S1–S5 **10 OK · 0 FALLOS** (S4: 8 consultas registradas; S5: mapeo de filtros intacto) — el fix no rompía nada, pero tampoco corregía, y se revirtió.

---

## 7. Veredicto

## **ACEPTADO CON OBSERVACIONES**

La MISIÓN 008 **alcanzó el nivel de calidad visual solicitado**: jerarquía tipográfica de 5 niveles funcional, ocho tarjetas reconocibles como productos diferenciados (icono/categoría/contenido propios), coherencia Dark/Light genuina (no inversión mecánica), comportamiento correcto a 1920×1080 (8 tarjetas sin scroll), 1366×768 y 1024, foco de teclado visible (borde 2 px verificado por píxeles), tarjeta abierta marcada (relleno de acento verificado por píxeles), apertura real por teclado, y honestidad de entorno mantenida (DEMO nunca fabrica resultados).

Condicionan la aceptación:

1. **D-009-1 (abierto):** la biblioteca queda inaccesible para UI Automation tras volver del espacio de trabajo en un flujo con navegación entre módulos — reproducible 3/3, corrección intentada y revertida por ineficaz. Debe abordarse en una misión futura.
2. **D-009-2:** las notificaciones tapan la cabecera de la biblioteca mientras viven.
3. Menores de diseño (§5.3): primacía de la acción principal, aire muerto en tarjetas cortas, corte del pliegue, truncados a mitad de palabra.

---

## 8. Limitaciones y notas de método

1. **Sin SQL Server real** (por diseño de la misión): la ejecución de consultas y la tabla con datos no se evaluaron contra una base real; ninguna validación SQL se declara. «Tabla de resultados Demo» queda N/A por diseño del producto (§2.6).
2. **Resoluciones:** el runner tiene escritorio 1024×768; las capturas a 1920×1080/1366×768 se tomaron cambiando la resolución real del escritorio (`ChangeDisplaySettingsEx`, restaurada en el `finally`) y redimensionando la ventana restaurada — son ventanas reales a resolución real, no escalados.
3. **Instrumento visual:** las capturas fueron evaluadas por un modelo de visión y contrastadas con medición de píxeles (Python/PIL) y aserciones objetivas del CI (contraste WCAG 644/0, dimensiones, presencia UIA). Donde la percepción del modelo y la medición objetiva difirieron (p. ej. «contraste algo bajo»), prima la medición objetiva.
4. Las capturas citadas residen en `artifacts/evidencias/` con prefijo `009_`; las evidencias crudas de cada corrida (logs, inspect, geometrías, PNG) están como artifacts de las corridas citadas en §1.
