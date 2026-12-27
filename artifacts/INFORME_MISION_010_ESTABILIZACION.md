# INFORME MISIÓN 010 — ESTABILIZACIÓN UX/UI Y CORRECCIÓN DE DEFECTOS DE ACEPTACIÓN

**DataExtractor — módulo Consultas**

- **Fecha:** 2026-12-27 · **Rama:** `feat/wpf-fluent-net10` (PR #7, **sin merge**) · **Base:** `6672409` → **HEAD final:** `7860a7f` (+ este informe)
- **Prioridad P0 (D-009-1): CORREGIDO Y PROBADO** — veredicto al final.

---

## 1. Estado inicial del repositorio y HEAD

| Comprobación | Resultado |
|---|---|
| Rama correcta | ✅ `feat/wpf-fluent-net10` |
| HEAD local = remoto | ✅ `6672409` sincronizado (último SHA de la misión 009); árbol de trabajo limpio, sin cambios pendientes ni trabajo ajeno |
| CI de `6672409` | ✅ 4 corridas SUCCESS (ci-windows y smoke, push+PR) |
| Lectura del informe 009 y sus evidencias | ✅ `artifacts/INFORME_ACEPTACION_VISUAL_009.md` + 11 capturas `009_*`; hallazgos D-009-1 (grave), D-009-2 (medio) y menores, y el fix de `adff393` (regeneración de `ItemsSource`) que resultó **ineficaz** y fue revertido en `34a642c` |

## 2. Defectos encontrados y clasificación

| Defecto | Origen | Clasificación final |
|---|---|---|
| **D-009-1** — tras volver del espacio de trabajo, las tarjetas quedan expuestas a UIA como `DataItem` sin hijos y con `Nombre = ToString()` del VM; la biblioteca es innavegable por lectores de pantalla/automatización | Auditoría 009 (3/3) | **CORREGIDO** (commits `5466a6f`+`7860a7f`; probado por el selftest obligatorio y por el smoke — §7) |
| **D-009-2** — las notificaciones flotaban sobre la cabecera de las vistas (contador de fuentes y chip de entorno de la biblioteca) | Auditoría 009 | **CORREGIDO** (commit `987b700`; verificado por UIA y visualmente — §5, §8) |
| Menor 009-1: aire muerto bajo el pie en tarjetas de contenido corto | Auditoría 009 | **CORREGIDO** (fila del pie flexible anclada abajo — §6) |
| Menor 009-2: acción principal («Abrir consulta», «Consultar») sin primacía visual | Auditoría 009 | **CORREGIDO** (estilo de acento `BtnPrimario` — §6) |
| Menor 009-3: la marca de tarjeta abierta quedaba enmascarada por el hover (orden de triggers) | Auditoría 009 (análisis de píxeles de la 009) | **CORREGIDO** (trigger hover < marca < foco — §6) |
| Menor 009-4: corte del pliegue a 1366×768 (fila insinuada) | Auditoría 009 | **PENDIENTE (aceptado por diseño):** con tarjeta de 316 px y contenido legible, la fila 3 es cortada por el scroll; no se fuerza cero scroll a costa de legibilidad (§6.C de la propia misión 010 lo prioriza así). Sin solapamientos verificados |
| Menor 009-5: truncados a mitad de palabra («…con…», «Fe…») | Auditoría 009 | **PENDIENTE (cosmético):** recorte con elipsis de WPF, deliberado, con tooltip completo |

## 3. Causa raíz de D-009-1

El `ItemsControl` de la biblioteca genera contenedores **`ContentPresenter`**, que **no crean `AutomationPeer`**. Por tanto, la exposición UIA de cada tarjeta dependía al 100 % del puente `ItemAutomationPeer`→contenedor del `ItemsControlAutomationPeer`. Ese puente es la pieza que **WPF no reconecta** cuando el módulo (`UserControl` hospedado en el `ContentControl` del MainWindow) se desacopla/reacopla con la biblioteca colapsada: los elementos con par propio y vecindad directa (cabeceras `TextBlock`) se reconectan, pero los ítems quedan como `DataItem` sin hijos y con nombre = `ToString()` del ViewModel.

**Contraevidencia que confirmó el diagnóstico:** la corrección intentada en la 009 (reasignar `ItemsSource` para regenerar contenedores) fue ineficaz — porque el problema nunca fueron los contenedores, sino el puente. La solución tenía que eliminar la dependencia del puente, no repararlo.

## 4. Solución implementada y justificación técnica

**`ItemsControl` → `ListBox` nativo** (commit `5466a6f`), sin bibliotecas externas ni plantillas de control a medida:

1. **`ListBoxItem` es un `Control` con `AutomationPeer` propio** (`ListBoxItemAutomationPeer`). La identidad accesible de cada tarjeta ya no depende del puente de ítems: el propio contenedor crea su par cuando el árbol visual se recorre, exactamente igual que cualquier control nativo — y por eso sobrevive a desacoples/reacoples (mismo mecanismo que la barra lateral, siempre accesible).
2. **Identidad accesible estable**: el `ItemContainerStyle` fija `AutomationProperties.Name="{Binding Nombre}"` y `HelpText="{Binding Descripcion}"` sobre el contenedor; el tipo de control pasa a ser `ListItem` (coherente con su función) y el botón interior «Abrir consulta: …» conserva su `InvokePattern` (la acción real disponible).
3. **Salvaguarda anti-nombres-técnicos**: `ConsultaTarjetaVm.ToString() => Nombre` — incluso la ruta de respaldo de WPF expone el nombre de la consulta, nunca el nombre de la clase del VM.
4. **Sin estados visuales del contenedor** (plantilla del `ListBoxItem` = `ContentPresenter` sin adorno): la tarjeta sigue gestionando hover/foco/abierta con sus propios estilos; no hay doble realce de selección.
5. **Teclado**: el foco vive en el `ListBoxItem` (un punto de tabulado por tarjeta); la activación por Enter/Espacio se recibe en el contenedor con `EventSetter PreviewKeyDown → Tarjeta_Teclado` (commit `7860a7f`; el túnel de `PreviewKeyDown` pasa por el elemento enfocado, no por el `Border` hijo — detectado en la primera corrida: el Espacio dejó de abrir la tarjeta). Las **flechas** navegan entre tarjetas (mejora de accesibilidad nativa del `ListBox`). El borde de foco de la tarjeta se conserva con un `DataTrigger` al `IsKeyboardFocusWithin` del ancestro `ListBoxItem`.
6. **Justificación de no usar un `AutomationPeer` personalizado:** no es necesario. El par nativo del contenedor resuelve nombre + tipo + hijos + patrones sin código de accesibilidad a medida; un par personalizado añadiría superficie de mantenimiento sin beneficio, contraviniendo el principio de complejidad mínima de la misión.

## 5. Cambios en notificaciones (D-009-2)

La notificación (`NotifBorder`) pasaba de overlay superior-derecho del área de trabajo a **fila propia** entre el contenido y la barra de estado (commit `987b700`):

- **Estructuralmente no puede cubrir** título, navegación lateral ni botones de acción: ocupa su propia `RowDefinition` (oculta mide 0, sin desplazamientos espurios). No es un desplazamiento por márgenes.
- **Sin apilamiento descontrolado**: sigue siendo un único banner; cada aviso reemplaza el texto y reinicia el temporizador (5 s informativo / 10 s error, coherente y cerrable).
- **Accesible por UIA**: `AutomationProperties.Name="Notificación"` en el banner y **«Cerrar notificación»** en el botón de cierre (antes el botón era solo un icono sin nombre accesible).
- Verificación: `010-AV 1` (UIA localiza el botón de cierre por nombre) y `010-AV 2` (captura con el aviso vivo: cabecera completamente despejada — análisis visual §8).

## 6. Ajustes visuales (P2)

| Ajuste | Implementación | Verificación |
|---|---|---|
| **A. Tarjetas** — sin grandes zonas vacías | La fila del pie (estado + acción) pasa a `Height="*"` con `VerticalAlignment="Bottom"`: el estiramiento del `WrapPanel` se absorbe **entre el contenido y el pie** (zona de aire natural), el pie queda anclado abajo y alineado por fila | VLM a 1920: «el hueco queda sobre la línea divisoria, pies alineados en ambas filas» — `010_03` |
| **B. Acción principal** | «Abrir consulta» y «Consultar» usan el estilo de aplicación `BtnPrimario` (relleno `AccentFillColorDefault`, texto `TextOnAccentFillColorPrimary`, semibold), que sigue el tema Dark/Light automáticamente | VLM: «relleno azul de acento, primacía inequívoca» en Dark y Light — `010_03`, `010_04`, `010_06` |
| **C. 1366×768** | Comportamiento verificado específicamente: 3 tarjetas por fila, 2 filas completas + scroll (elección deliberada: legibilidad > cero scroll), **sin solapamientos**; 1920×1080 sigue en 5+3 sin scroll | `010_05`, `010_06` (Dark y Light a 1366), `010_01`–`010_04` (1920) |
| **D. Temas** | Sin texto oscuro sobre oscuro ni claro sobre claro (contraste objetivo 652/652 AA); estados de foco medibles por píxel (borde 2 px); la marca de abierta ya no se enmascara por hover (orden de triggers: hover < abierta < foco) | Píxeles: borde de foco = corrida de 290 px; marca = 19 997 px de acento — `010_07`, `010_08` |

## 7. Pruebas ejecutadas y resultados (matriz de validación)

Corrida de referencia final: **`7860a7f`** — ci-windows y windows-wpf-ui-smoke SUCCESS (push y PR, 4/4).

| Validación | Resultado |
|---|---|
| Build .NET 10 (Debug + Release) | ✅ 0 errores (SDK reproducible 10.0.405) |
| Suite de pruebas Windows (ci-windows) | ✅ **216 OK · 0 FALLOS · 7 SKIP** (los [W]/[I] requieren fuentes privadas, SKIP explícito) |
| Suites locales (Linux): plataforma + estructural S1–S5 | ✅ 213 OK · 0 FALLOS · 8 SKIP · 10 OK · 0 FALLOS (S4: 8 consultas registradas; S5: mapeo de filtros intacto) |
| Smoke test WPF | ✅ **105 OK · 0 FAIL · 0 WARN · EXIT 0** (las 3 WARN de la 009 desaparecieron) |
| **UI Automation inicial** | ✅ selftest obligatorio `--selftest-uia-consultas`: **8/8 tarjetas** por nombre, tipo `ListItem`, botón con `InvokePattern`, sin nombres técnicos del VM (U25-2/3) |
| **UI Automation tras volver** | ✅ **8/8** idéntico tras la vuelta (U25-7, ciclo 1; smoke 009-AV 2b) |
| **Ciclos de navegación** | ✅ **3 ciclos** abrir → desacople/reacople (navegación real del MainWindow) → volver: 8/8 en todos, sin degradación |
| Navegación por teclado | ✅ tarjeta enfocable (UIA `SetFocus` → `HasKeyboardFocus`, U25-8) y **Espacio abre la consulta** (smoke 009-AV 5); flechas nativas entre tarjetas |
| Contraste WCAG AA | ✅ **652/652** pares OK en Dark+Light (0 incumplimientos; +8 mediciones vs las 644 de la 009 por los textos nuevos: botones de acento y notificación) |
| Recursos | ✅ selftest-resources 57/57 |
| Dark Mode | ✅ aprobado (capturas + contraste + píxeles) |
| Light Mode | ✅ aprobado (`010_02`, `010_04`, `010_06`) |
| Resolución 1920×1080 | ✅ aprobada (ventana real 1906×1073; 5+3 tarjetas) |
| Resolución 1366×768 | ✅ aprobada (ventana real 1352×761, Dark y Light) |
| Notificaciones | ✅ sin solapamientos (fila propia, UIA + análisis visual) |

**Iteraciones necesarias** (transparencia del proceso; todas en la rama con su evidencia):
1. `d200b48` — primera corrida: el selftest crasheó (`InvalidCastException`): la vista asume su host (`BtnVolver` consulta `Application.Current.MainWindow`) y el selftest usaba una `Window` simple → corregido hospedando el **MainWindow real** (`cb7c9fc`).
2. `cb7c9fc` — el fix de D-009-1 ya pasaba el selftest completo (8/8 antes/después, 3 ciclos) y el smoke fallaba solo en 2 detalles: el volcado de `inspect` trunca nombres largos (7/8 — mismo aprendizaje que 3d073d0) y el Espacio no abría (el túnel no pasa por el `Border` con el foco en el contenedor) → `7860a7f` resuelve ambos.

## 8. Evidencias visuales (todas reales, de `7860a7f`)

En `artifacts/evidencias/` (prefijo `010_`), de la aplicación ejecutándose en el runner Windows (resoluciones reales: el escritorio se redimensiona con `ChangeDisplaySettingsEx` para 1920×1080/1366×768):

| Archivo | Contenido |
|---|---|
| `010_01_ventana_dark_1920x1080.png` (1906×1073) | Ventana completa Dark a 1920×1080 |
| `010_02_ventana_light_1920x1080.png` (1906×1073) | Ventana completa Light a 1920×1080 |
| `010_03_biblioteca_dark_1920x1080.png` / `010_04_…light…` | Biblioteca a 1920×1080 (5+3 tarjetas, botón de acento, pie anclado) |
| `010_05_ventana_dark_1366x768.png` (1352×761) | Ventana completa Dark a 1366×768 |
| `010_06_ventana_light_1366x768.png` (1352×761) | Ventana completa Light a 1366×768 (3 tarjetas/fila) |
| `010_07_tarjeta_foco_teclado.png` | Tarjeta con foco de teclado (borde 2 px verificado por píxeles: corrida de 290 px) |
| `010_08_biblioteca_tras_volver_tarjeta_abierta.png` | Biblioteca tras regresar del espacio de trabajo: tarjeta abierta marcada (19 997 px de acento medidos) |
| `010_09_espacio_trabajo_dark.png` | Espacio de trabajo (estado honesto «Sin conexión SQL») |
| `010_10_notificacion_fila_propia.png` | Notificación visible en su fila propia, cabecera despejada (análisis visual: «no solapa ninguna zona») |
| `010_11_uia_arbol_tras_volver.txt` | **Volcado del árbol UIA tras volver**: 8 `ListItem` con nombre propio de consulta |
| `010_12_uia_selftest_antes_despues.json` | Resultado del selftest obligatorio (estados inicial y tras navegar) |

## 9. Comparación antes / después

| Aspecto | Antes (009, `c79b1a8`) | Después (010, `7860a7f`) |
|---|---|---|
| Tarjetas tras volver | `DataItem` sin hijos, nombre = `DataExtractor.App.Views.ConsultaTarjetaVm`, 0/8 localizables | `ListItem` con nombre de consulta, botón invocable, **8/8 localizables** en 3 ciclos |
| Tipos/patrones | tipo genérico sin acción identificable | `ListItem` + `InvokePattern` en «Abrir consulta: …» |
| Teclado | Tab llegaba a la tarjeta (border sin par) pero el Espacio dejó de abrir en la 009 | Foco en el contenedor + **Espacio abre** + flechas nativas entre tarjetas |
| Notificaciones | flotaban sobre el contador/chip de la cabecera | fila propia; nada cubierto; cierre con nombre accesible |
| Acción principal | botones secundarios uniformes | «Abrir consulta»/«Consultar» con acento, coherentes en ambos temas |
| Interior de tarjeta | 60–80 px de aire muerto bajo el pie en tarjetas cortas | pie anclado abajo, aire entre contenido y pie |
| Marca de abierta | enmascarada por el hover (el cursor del runner la tapó en las capturas 009) | hover < marca: la tarjeta abierta conserva su realce bajo el puntero |
| Smoke | 98 OK · 0 FAIL · **3 WARN** (defecto tolerado) | **105 OK · 0 FAIL · 0 WARN** |

## 10. Defectos pendientes

1. **Corte del pliegue a 1366×768** (fila 3 insinuada ~10 px): aceptado por diseño (legibilidad > cero scroll). Alternativa futura si se desea: paginación visual de la rejilla o `ItemWidth` adaptativo.
2. **Truncados a mitad de palabra** en orígenes/columnas largos («…con…»): cosmético; tooltip completo disponible.
3. **Percepción de contraste del texto de estado sobre la tarjeta marcada** (relleno de acento terciario): el contraste objetivo AA pasa (652/652); se puede endurecer el gris secundario sobre acento en una iteración de pulido.

## 11. Limitaciones del entorno

1. El entorno de desarrollo es **Linux** (cross-build `EnableWindowsTargeting`): toda la verificación con ventanas reales se realizó en el **CI de Windows** (Windows Server 2025), nunca simulada localmente.
2. **Sin SQL Server real** (restricción de la misión): la ejecución de consultas no se probó contra datos reales; el espacio muestra su estado honesto «Sin conexión SQL» y no se declara ninguna validación SQL. La tabla de resultados Demo sigue siendo N/A por diseño del producto.
3. Resoluciones 1920×1080/1366×768: el escritorio del runner (1024×768) se redimensiona realmente con `ChangeDisplaySettingsEx` y se restaura después; las ventanas son reales a resolución real (no escalados).
4. El análisis visual se apoyó en un modelo de visión y se contrastó con **medición de píxeles** y aserciones objetivas del CI; cuando difieren, prima la medición.

## 12. Estado final del repositorio

- Rama `feat/wpf-fluent-net10`, **HEAD `7860a7f`** (+ commit de este informe), empujada con push normal (sin force). **PR #7 abierto, sin merge; `main` intacta.**
- CI del HEAD final: **4/4 SUCCESS** (ci-windows y windows-wpf-ui-smoke, push y PR).
- Aplicación sin cambios de lógica de negocio: ni consultas, ni filtros, ni paginación, ni exportación fueron modificados; los cambios afectan a presentación/accesibilidad (ListBox, contenedor accesible, notificación, estilo) y a pruebas.

## 13. Relación de commits publicados

| SHA | Contenido |
|---|---|
| `cc6acca` | test(uia): prueba de regresión UIA obligatoria (`--selftest-uia-consultas`) |
| `5466a6f` | fix(consultas): D-009-1 — ListBox nativo + contenedor accesible + refinamientos de tarjeta |
| `987b700` | fix(notificaciones): D-009-2 — fila propia, accesible, sin apilamiento |
| `6143487` | style(espacio): «Consultar» con estilo de acción primaria |
| `d200b48` | ci(smoke): [2d] selftest UIA + aserciones endurecidas + capturas 010 (notificación, 1366 Light) |
| `cb7c9fc` | test(uia): hospedar en el MainWindow real (la vista asume su host) |
| `7860a7f` | fix(consultas): activación por teclado en el contenedor (EventSetter) + harness tolerante al truncado del dump |
| (este) | docs(010): informe de estabilización + evidencias |

---

## Veredicto: **MISIÓN 010 — COMPLETADA**

- **D-009-1 corregido y probado** (prueba de regresión obligatoria en CI: 8/8 antes y después de navegar, 3 ciclos, tipos/patrones, teclado; y smoke 0 FAIL).
- **D-009-2 corregido y comprobado visualmente** (fila propia, cabecera despejada, accesible).
- **Sin regresiones funcionales** (suites 216/213 OK, contraste 652/652, recursos 57/57, Demo/Real sin cambios).
- Navegación repetida estable; UIA reconoce las ocho tarjetas antes y después de navegar; pruebas automatizadas en verde; evidencias de ejecuciones reales; informe publicado; rama remota con los cambios validados.
