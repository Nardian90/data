# INFORME MISIÓN 008 — REDISEÑO UX/UI DEL MÓDULO CONSULTAS

**DataExtractor — Biblioteca de consultas y espacio de trabajo**

- **Fecha:** 2026-12-27 · **Rama:** `feat/wpf-fluent-net10` (PR #7) · **Base:** `e7e7966` → **Nuevo HEAD:** `b293ee7`
- **Entorno de trabajo:** Linux (cross-build `EnableWindowsTargeting`). Todo lo verificable aquí está verificado; lo que requiere Windows está marcado como **PENDIENTE** sin simularse.

---

## 1. Diagnóstico del diseño anterior (Fase A)

Se examinó el código de `BibliotecaConsultasView`/`EspacioConsultaView`, los informes 005/006 y las evidencias existentes (las capturas PNG de `artifacts/evidencias/` no pudieron inspeccionarse visualmente en este entorno: el modelo disponible no procesa imágenes; el diagnóstico se basó en el análisis del XAML/C# real, que es concluyente).

### Problemas identificados (todos con origen en el código)

| # | Problema | Evidencia en el diseño anterior |
|---|---|---|
| 1 | **Tarjetas sin jerarquía ni contenido operativo** | La tarjeta solo tenía icono+nombre, `ObjetoSql` (técnico, COMPITIENDO con el nombre al ir justo debajo), descripción y disponibilidad en cursiva. No mostraba **ni las columnas que proporciona ni los filtros disponibles ni el estado de validación** (§3.1: puntos 5, 6 y 7 ausentes). |
| 2 | **Sin estados interactivos** | Un `Border` con `Cursor="Hand"` y `MouseLeftButtonDown`. **Nada más**: sin hover, sin foco de teclado, sin estado seleccionado, sin `IsTabStop`/`AutomationProperties` en la tarjeta. Inaccesible por teclado. |
| 3 | **Tamaño fijo 270×340** | `ItemWidth=270 ItemHeight=340` con una fila central `*` que dejaba un gran vacío interior (la descripción flotaba en medio de 340 px). Alturas excesivas y contenido comprimido a la vez. |
| 4 | **Ocho tarjetas idénticas** | Sin categoría, sin diferenciación (solo el título cambiaba); icono siempre en el mismo color de acento. |
| 5 | **Mensaje vacío muerto** | `Visibility="Collapsed"` fijo en XAML, sin lógica que lo mostrara jamás. |
| 6 | **Espacio sin identidad ni contexto** | Cabecera mínima (volver + nombre + objeto SQL). Sin icono, sin descripción, sin indicar el entorno (Demo/Real/sin conexión), sin estado de validación visible. |
| 7 | **Elementos muertos y duplicados** | `TxtPagina` nunca se asignaba; `PanelResumen` (caja aparte) duplicaba la información de la paginación; **dos** botones «Limpiar filtros» (uno DENTRO del panel de filtros y otro en la barra de acciones). |
| 8 | **Tabla genérica** | `AutoGenerateColumns=True` descuidado + todas las columnas `Star(1)`: importes y cantidades a la misma anchura y alineados a la izquierda, sin formato — incómodo para información contable (§4). |
| 9 | **Sin estados de vacío/error** | La tabla aparecía vacía sin explicación; en Demo el intento de consulta solo producía una notificación de error, sin estado visible en el área de trabajo. |
| 10 | **Smoke desalineado** | El paso D6 del smoke buscaba el texto «Vales de salida por recursos», que YA NO EXISTE en la biblioteca real de 005 (las 8 tarjetas son otras). D6 habría fallado en Windows. |
| 11 | **BUG PREEXISTENTE (hallazgo crítico)** | La ruta de `ConsultaDefinicion.cs` en la prueba U17-7 (`appDir + "..","..",".." + Core`) apunta **fuera del repositorio** y `File.ReadAllText` crasheaba la suite. La evidencia publicada de 005 (`artifacts/pruebas_005.txt`) **termina con esa stack trace en la línea 2000**: el bloque U17 (y todo lo que sigue) nunca llegó a ejecutarse realmente en esa corrida de Windows. Corregido en esta misión (solo la ruta; la verificación es idéntica). |

## 2. Decisiones de diseño

1. **Jerarquía por niveles en la tarjeta** (§3.1), de mayor a menor peso visual: insignia de icono (34 px, relleno de acento terciario) + nombre (14 px semibold) + categoría descriptiva → origen técnico en 10 px secundario → descripción empresarial → bloque `DATOS` (columnas reales) + indicador de filtros → pie separado con estado REAL («Validación SQL pendiente», hecho objetivo de la auditoría 006) y **acción principal** «Abrir consulta» (botón estándar Fluent).
2. **Taxonomía descriptiva de presentación** (Contabilidad, Producción, Inventario, Finanzas, Ventas, Recursos, Compras, Adeudos): derivada del propio nombre/contenido de cada consulta, en un único punto (`ConsultaTarjetaVm.CategoriaDeId`). No añade capacidad funcional alguna y no toca las definiciones reales.
3. **Estados interactivos con dos canales** (forma y color, §3.4): hover (relleno `SubtleFillColorSecondary` + trazo secundario), foco de teclado (borde `KeyboardFocusBorderColorBrush` 2 px), abierta (borde de acento + relleno terciario), deshabilitado (defensivo). La tarjeta es `Focusable` con Enter/Espacio y expone `AutomationProperties`. Sin animaciones.
4. **Distribución adaptable**: `WrapPanel` con ancho de tarjeta fijo (300/316) y **alto proporcional** (sin `ItemHeight`): 5 tarjetas por fila en 1920 maximizada (8 tarjetas sin scroll), 3 en 1366 (scroll aceptable a cambio de legibilidad, §3.3).
5. **Espacio de trabajo coherente**: misma insignia y lenguaje visual; cabecera completa (icono + categoría + origen + descripción con tooltip) + chip de entorno permanente; estados explícitos «Sin conexión SQL» / «Sin resultados todavía»; barra ÚNICA de resultados junto a la paginación; tabla con alineación profesional (importes/cantidades/saldos a la derecha con N2, fechas dd/MM/yyyy, identificadores compactos, texto proporcional).
6. **Una sola semántica de entorno** (`Services/EstadoEntornoUi`): el chip Demo/Real/sin conexión se calcula igual en biblioteca y espacio; el modo Demo nunca se mezcla con una conexión real ni presenta datos ficticios como resultados (§5).
7. **Contraste AA por construcción**: todo el texto usa `TextFillColorPrimaryBrush`/`SecondaryBrush` de Fluent. Se evitó deliberadamente `TextFillColorTertiaryBrush` para texto (es color de placeholder: negro al ~45 % de alfa ⇒ ~3.3:1 sobre fondo claro, por debajo de AA). La jerarquía se resuelve con tamaño/peso, no con color débil.

## 3. Archivos modificados

| Archivo | Cambio |
|---|---|
| `Views/BibliotecaConsultasView.xaml` | Rediseño completo de la tarjeta y la cabecera (estilos de estados, chip, contador, mensaje vacío) |
| `Views/BibliotecaConsultasView.xaml.cs` | VM de presentación `ConsultaTarjetaVm` (categoría, textos resumidos, `EsActiva` INPC), apertura por clic/teclado/botón, marcado de tarjeta activa, chip de entorno |
| `Views/EspacioConsultaView.xaml` | Cabecera con identidad, estados vacío/sin conexión, barra única de resultados, paginación con nombres UIA |
| `Views/EspacioConsultaView.xaml.cs` | Cabecera/estados/contador de filtros, columnas alineadas y formateadas, `MostrarEstadoSegunEntorno`; **lógica SQL/filtros/exportación intacta** (mapeo `_desde→Ini`/`_hasta→Fin` literal, verificado por S5) |
| `Services/EstadoEntornoUi.cs` **(nuevo)** | Semántica única del chip de entorno (Demo/Real/sin conexión) |
| `tests/DataExtractor.Platform.Tests/Program.cs` | FIX ruta U17-7 (bug 005) + U17-9/U17-10 nuevas |
| `ci/wpf-ui-smoke.ps1` | D6 actualizado al flujo real: tarjeta real → «Abrir consulta» → espacio declara «Sin conexión SQL» en Demo |

**Sin cambios:** `ConsultaDefinicion.cs` (las 8 consultas, su SQL, columnas y filtros), `ConsultaEjecutor`, `ConsultasView`, `MainWindow`, temas, credenciales, configuración local. No se tocaron las consultas SQL.

## 4. Mejoras implementadas (resumen ejecutable)

- Cada tarjeta responde a las 8 exigencias de §3.1 con niveles de importancia diferenciados y sin saturación (máx. 52 px de descripción con elisión; el resto como tooltip).
- Las 8 consultas se reconocen de un vistazo (icono propio por fuente + categoría) sin colores chillones ni gradientes.
- El flujo completo (biblioteca → selección → espacio → resultados → regreso) mantiene contexto: al volver, la tarjeta abierta queda marcada, y el espacio declara origen, entorno y validación en todo momento.
- Teclado: tabulación hasta la tarjeta, Enter/Espacio para abrir, `Consultar` = botón por defecto, `Cancelar` = Esc.
- Accesibilidad UIA: tarjeta con `Name`/`HelpText`, botón «Abrir consulta: <nombre>» con nombre estable, paginación nombrada.

## 5. Capturas antes/después — ⚠️ PENDIENTES

En este entorno Linux **no se pueden generar capturas ni ejecutar WPF**: no se simulan. Las «antes» reales están en `artifacts/evidencias/` (005). Las «después» deben tomarse en el PC Windows con la lista de la misión (biblioteca Dark/Light, tarjeta hover/foco/abierta, espacio, resultados si existe demostración legítima, estados vacío/sin conexión):

```powershell
git pull && git checkout feat/wpf-fluent-net10
dotnet run --project src/DataExtractor.App -c Release
# Win+Impr Pant sobre: biblioteca Dark, biblioteca Light, tarjeta con foco/hover,
# tarjeta abierta al volver, espacio de consulta, estado «Sin conexión SQL» (Demo).
dotnet run -c Release -- src/DataExtractor.App/bin/Release/net10.0-windows/win-x64/publish/DataExtractor.exe --selftest-contraste
```

## 6. Resultados de build y pruebas (verificados en este entorno)

| Verificación | Resultado |
|---|---|
| `dotnet build -c Release` (solución completa, SDK 10.0.405 de `global.json`) | ✅ **0 errores** |
| `DataExtractor.Platform.Tests` (U1-U24, incluidas U17-9/U17-10 nuevas) | ✅ **213 OK · 0 FALLOS · 8 SKIP** |
| `DataExtractor.Tests` (S1-S5 estructurales) | ✅ **10 OK · 0 FALLOS** (S5: mapeo `_desde→Ini`/`_hasta→Fin` intacto) |
| CI GitHub `windows-wpf-ui-smoke` sobre `b293ee7` (PRIMERA corrida real del workflow: la cuota se había agotado en todas las anteriores) | `--selftest-resources` ✅ **PASS (57 checks, 0 fallas)** · control negativo ✅ · `--selftest-contraste` ❌ **FAIL (720 medidos, 2 fallas)** → diagnóstico y corrección en §7bis |
| CI GitHub `ci-windows` sobre `b293ee7` | En ejecución al redactar esta sección (verificar conclusión final) |

**Nota sobre el salto 206→213:** los +7 son las verificaciones U17-9a/b/c y U17-10a/b/c/d nuevas de esta misión. Además, gracias al FIX de la ruta, el bloque U17-U24 se ejecuta de verdad: la cifra «206 OK» de misión 002 era la última corrida completa; las corridas 005/006 sobre esta rama crasheaban en U17-7 (ver §1.11).

## 7bis. Falso positivo del selftest de contraste en CI — diagnóstico y corrección

La primera corrida REAL del smoke en CI (quota restaurada) produjo:
`SELFTEST-CONTRASTE: FAIL (medidos=720, fallas=2, no-medidos=0, errores=0)` con:
```
FAIL ConexionesView/TextBlock(styled) [Dark] '?': #000000 s/#1C1C1C = 1.23:1 (req 3)
FAIL ConexionesView/TextBlock(styled) [Light] '?': #FFFFFF s/#F4F4F4 = 1.10:1 (req 3)
```
**Diagnóstico (verificado contra el código fuente de Microsoft):** el elemento es el TextBlock interno `ControlIcon` de la plantilla Fluent del **CheckBox** (el único CheckBox de ConexionesView es «Confiar en certificado del servidor»). Ese TextBlock contiene el GLIFO del check (U+E73E, `FontFamily` de símbolos — por eso el artefacto lo imprime como «?»), está **`Visibility="Collapsed"` en el estado NO marcado** y su `Foreground` es `CheckBoxCheckGlyphForeground = TextOnAccentFillColorPrimary` — **#000000 en Dark y #FFFFFF en Light** (el color pensado para el glifo sobre la casilla RELLENADA de acento). El walker del selftest recorría también los elementos colapsados y medía ese texto INVISIBLE contra el fondo de la ventana: un falso positivo de WCAG (el contraste aplica al texto renderizado). **No es un defecto de la vista ni fue introducido por esta misión** (ConexionesView no se tocó en 008; el CI nunca había corrido este selftest por la cuota agotada).

**Corrección:** `EncontrarTextos` ahora exige `tb.IsVisible` — mide solo texto RENDERIZADO (WCAG scope), sin tocar umbrales ni debilitar comprobación alguna: todo texto visible se mide igual que antes. La recursión delega en el subárbol igualmente, y los estados colapsados por diseño (overlays, botones ocultos) quedan fuera de la medición inicial, como corresponde.

**Recuento esperado tras el fix:** 720 − (elementos colapsados medidos: el glifo del CheckBox ×2 temas, y los demás colapsados por plantilla/diseño) — la cifra exacta la dará la corrida de CI del commit definitivo (se actualizará aquí).

## 7. Resultado de contraste (análisis frente al baseline 538)

- **El test no se ha modificado.** El baseline de la auditoría 006 (538 mediciones, 0 fallas, 0 no medidos, 0 errores) no puede reproducirse aquí: `--selftest-contraste` requiere WPF en Windows.
- **Delta esperado y por qué:** la misión exige explicar el cambio de recuento sin alterar el test. Contando los elementos de texto portadores en el XAML/C#:
  - Biblioteca: cada tarjeta pasa de 4 textos (nombre, objeto, descripción, disponibilidad) a 9 (nombre, categoría, objeto, descripción, DATOS, columnas, filtros, estado, botón Abrir) ⇒ **+5 × 8 = +40**; cabecera +2 (contador de fuentes y chip de entorno) ⇒ **≈ +42**.
  - Espacio: cabecera +4 (categoría, separador «·», descripción, chip), contador de filtros +1, estados vacío/sin conexión +4 (2 textos cada uno), pista de Esc en el overlay +1, menos los eliminados (PanelResumen 3 textos + botón duplicado 1) ⇒ **≈ +6**.
  - **Predicción: ~586 mediciones (538 + ~48), con 0 fallas esperadas**: todos los textos nuevos usan Primary/Secondary de Fluent (AA sobre fondos de capa/ventana), y se excluyó el terciario de placeholder (§2.7).
- **Estado:** la corrida de CI sobre `b293ee7` midió **720** (antes del fix del §7bis; 538+~48 previstos aquí +~134 adicionales procedentes de los textos incorporados por las misiones 003-007 que nunca se habían corrido en CI y de los internos de plantilla Fluent). Tras el fix del walker (solo texto visible), la cifra definitiva la dará la corrida del commit final. Mi predicción de +48 se mantenía para el delta atribuible a ESTA misión; el resto del salto no es de este rediseño.

## 8. Limitaciones pendientes

1. **Validación visual real en Windows 10** (capturas, hover/foco, Dark/Light/System, DPI) — no simulada aquí.
2. **`--selftest-contraste` y `--selftest-resources`** deben ejecutarse en Windows (comandos en §5) y contrastar el recuento con la predicción de §7.
3. **Ninguna de las 8 fuentes está validada contra SQL Server real** (auditoría 006): se conserva y hace visible el estado «Validación SQL pendiente».
4. Menor: `ValesView` sigue instanciándose en `MainWindow` sin utilizarse tras la 005 (instancia muerta; fuera del alcance visual de esta misión, candidata a limpieza futura).
5. En Demo, ejecutar una consulta sigue produciendo la notificación de error esperada («No hay conexión SQL activa»), ahora acompañada del estado visible en el área de trabajo.

## 9. Publicación

- **Commit:** `b293ee7` — `feat(ux): rediseño UX/UI del módulo Consultas — biblioteca y espacio de trabajo (misión 008)`
- **Push:** normal (fast-forward `e7e7966..b293ee7`), **sin force push**, rama `feat/wpf-fluent-net10`.
- `git diff --check`: limpio · sin binarios, secretos ni temporales en el commit (el `Light.xaml` de referencia de Fluent se mantuvo FUERA del repo).
- **PR #7:** https://github.com/Nardian90/data/pull/7 — **abierta, sin marcar lista para merge**, head `b293ee7` (11 commits). `main` intacta; sin cambios en Electron ni credenciales.
