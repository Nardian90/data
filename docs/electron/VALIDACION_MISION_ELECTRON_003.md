# Validación — Misión ELECTRON-003

**Auditoría correctiva final, fiabilidad contable y preparación para pruebas físicas.**

- **Repositorio:** `Nardian90/data`
- **PR:** #6 (abierta, sin fusionar)
- **Rama:** `rebuild/electron-typescript-v1`
- **SHA de partida:** `d60ac8682abcafb2a78c280244c3fe5a6dd82a24`
- **Base main:** `1f1c634` (intacta — la PR no se fusiona)

---

## Correcciones aplicadas (FASE A → H)

### FASE A — Cancelación durante la materialización (P1)

**Hallazgo verificado en `d60ac86`:** `beginSession()` registraba la sesión en
`SESSIONS` SOLO DESPUÉS de `await request.batch(...)`. Mientras materializaba,
`cancelSession()` no encontraba la sesión → cancelar una consulta en curso era
imposible.

**Corrección (`electron/main/query-engine/engine.ts`):**

1. La sesión se registra como **pendiente (`status: 'materializing'`)** ANTES
   del primer `request.batch()`.
2. El `Request` activo queda registrado en la sesión desde su creación.
3. `cancelSession()` encuentra la sesión en cualquier fase e invoca
   **`request.cancel()` real** (Tedious aborta con `Canceled.`).
4. Bandera `cancelRequested`: una cancelación que llega justo tras terminar
   el batch descarta la sesión igualmente (no revive consultas canceladas).
5. La sesión incompleta se **elimina del mapa y su pool dedicado se cierra**
   en cualquier cancelación o fallo (sin fugas, sin sesiones parciales).
6. Una cancelación de id inexistente devuelve `false` y NO toca a otras
   consultas en curso (prueba de aislamiento incluida).

**Prueba determinista (`tests/fase-a-cancelacion.spec.ts`, 6/6 PASS)** con
driver mssql simulado que reproduce el ciclo real: exige que la sesión
pendiente exista ANTES del batch, que `cancelSession()` devuelva `true`,
que `request.cancel()` se invoque de verdad (contador), que `beginSession()`
rechace con error `Canceled.` y que la sesión y el pool se limpien. Un
arranque normal sin cancelación NO puede superar la prueba de cancelación
(el contador de `cancel()` debe ser exactamente 1).

**Prueba de integración real:** `tests/integracion-lab.spec.ts` sigue
ejecutándose contra el laboratorio SQL Server cuando existe
`DX_LAB_SERVER` (en CI sin laboratorio se omite con SKIP explícito).

### FASE B — IPC sin excepciones (P1)

**Hallazgo verificado:** `dx:connections:test` era el único handler sin
`validateSender(ev)`.

**Corrección (`electron/main/main.ts`):**

- Wrapper centralizado **`handleSecured()`**: la ÚNICA vía de registro de
  handlers. El único `ipcMain.handle()` del fichero vive DENTRO del wrapper
  → es materialmente imposible registrar un handler sin validación.
- Validación en todos: `senderFrame` no nulo, frame principal
  (`senderFrame === mainFrame`, los iframes quedan fuera), remitente =
  nuestra ventana (`sender === win.webContents`), origen exacto.
- **Guard endurecido (`electron/main/security/ipc-guard.ts`):** en
  empaquetado ya NO vale cualquier ruta que *acabe* en `index.html`
  (defecto real: `file:///C:/evil/index.html` pasaba); se exige la ruta
  EXACTA `<app.asar>/dist/index.html` (verificada contra la ruta real que
  carga `createWindow()` en producción).
- Navegación externa y webviews siguen bloqueadas (`will-navigate`,
  `will-attach-webview`, `setWindowOpenHandler → deny`).
- Canal fantasma `dx:catalog:columns` eliminado de la whitelist (no existía
  ni en preload ni como handler): 14 canales reales.

**Pruebas (`tests/ipc-fase-b.spec.ts` 7/7 + `tests/ipc.spec.ts` 4/4, 11/11
PASS):** cero registros directos `ipcMain.handle` fuera del wrapper, 14/14
canales por `handleSecured`, `dx:connections:test` ya no es excepción, el
wrapper valida ANTES del body, orígenes permitidos/rechazados (incluye
`file:///C:/evil/index.html` — ahora rechazado —, iframe, nulo, externo).

### FASE C — XLSX: tipos reales y precisión (P1 contable)

**Hallazgo verificado:** todas las celdas iban como `String(v)` con un
`numFmt` decorativo. Un formato sobre texto NO crea un número: Excel no
sumaba columnas de importes.

**Política explícita (`electron/main/exporters/exporters.ts`):**

1. **Números convencionales** (≤15 dígitos significativos, límite
   IEEE-754 double de Excel): celda **NUMÉRICA real** (`Number(text)`),
   con `numFmt '0.###############'` — sumas, filtros y cálculos nativos.
   La idoneidad se decide con **Decimal.js** (`d.sd()`), jamás pasando el
   valor por float64 antes de decidir.
2. **Precisión superior** (>15 dígitos significativos): **TEXTO EXACTO**
   sin `numFmt` — se conserva hasta 38+ dígitos del `decimal(38,10)` SQL.
   Limitación documentada: Excel NO lo trata como celda numérica, pero el
   importe no se redondea ni se disfraza. Nunca se declara número a un texto.
3. **Otras columnas:** respetan su tipo SQL (enteros → número, texto →
   texto, fechas ISO → texto, nulos → celda vacía).

**Pruebas (`tests/fase-cd-export-tipos.spec.ts`, 24/24 PASS):** el XLSX se
**reabre con ExcelJS** y se verifica cada celda: 128.45 es
`ValueType.Number`; `12345678901234567.89` es `String` con TODOS los
dígitos; negativos −1540.75/−0.01 como números; frontera 15/16 dígitos;
nulos vacíos; sumas de celdas numéricas correctas; el texto exacto JAMÁS
lleva `numFmt` numérico.

**Streaming:** `WorkbookWriter` (`useStyles:false`,
`useSharedStrings:false`) con `row.commit()` por fila: memoria O(1).
La prueba de 240.175 filas del laboratorio sigue siendo el PASS de
exportación (`tests/export-lab.spec.ts`, SKIP solo sin laboratorio).

### FASE D — CSV: delimitadores y seguridad

**Hallazgo verificado:** el escape contemplaba `;` pero NO el delimitador
`,` seleccionable: un campo `Empresa, Sucursal` desplazaba columnas.

**Corrección:** el escape RFC 4180 usa el **delimitador realmente
seleccionado**: si el campo contiene el delimitador, comillas dobles, CR o
LF → se envuelve entre comillas dobles con `""` internas. Se conserva la
neutralización de formula injection (prefijo `'` a `=`, `+`, `-` textual,
`@` y controles), el BOM UTF-8 y los importes negativos legítimos INTACTOS
(los decimales no pasan por el neutralizador).

**Pruebas (en la misma suite, 24/24 PASS):** los mismos datos se exportan
con `;` Y con `,`, se relean con un parser RFC 4180 campo a campo:
`Empresa, Sucursal`, `Empresa; Sucursal`, `Texto "entre comillas"`,
multilínea `l1\nl2`, `'=SUM(A1:A9)`, `'+CMD`, `'@injection`,
`-1540.75` sin apóstrofo, alta precisión sin redondeo.

### FASE E — ODBC explícito y safeStorage fail-safe

**Hallazgo verificado:** la cadena ODBC de Windows integrada OMITÍA
`Encrypt` cuando el valor era falso. ODBC Driver 18 cifra por defecto →
la opción visual y el comportamiento real diferían.

**Corrección (`electron/main/connections/connection-manager.ts`):**

- `Encrypt=yes|no` y `TrustServerCertificate=yes|no` **SIEMPRE explícitos**.
- **`odbcEscape()`**: cada valor configurable se envuelve en `{…}` con las
  llaves internas duplicadas (`{` → `{{`) — ningún carácter de servidor,
  instancia o base puede romper la cadena ni inyectar parámetros ODBC.
- **safeStorage fail-closed y honesto:** sin backend de cifrado,
  `upsertProfile` con contraseña **lanza un error claro** ("Almacenamiento
  seguro no disponible… la contraseña NO se ha guardado") en lugar del
  éxito silencioso anterior. El perfil SIN secreto sí se guarda (modo
  temporal sin persistencia de credencial). La contraseña jamás llega al
  renderer ni a logs.
- **No se afirma** que Windows integrada funciona en equipo físico: solo
  se compiló/packaging de msnodesqlv8; la validación real con dominio
  sigue PENDIENTE (limitación mantenida).

**Pruebas (`tests/fase-e-odbc-safestorage.spec.ts`, 8/8 PASS):** cadena con
ambos parámetros en los cuatro estados, escape con llaves, persistencia
cifrada (base64 del blob `safeStorage`, nunca claro), error claro sin
backend, conservación al editar, destrucción al borrar, y `listProfiles`
sin secreto.

### FASE F — Ventana y PC del propietario

**Hallazgo verificado:** `Math.max(1024, area.width-40)` +
`minWidth:1024` forzaban ventanas mayores que el área lógica con escalado
de pantalla alto (1366×768 @150% ⇒ área lógica 853×480 < 1024).

**Corrección (`electron/main/main.ts`):** tamaño inicial
`Math.min(1400, Math.max(720, área-40))` y mínimos
`min(1024, max(720, área-40))` / `min(600, max(420, área-60))`: **ningún
mínimo supera nunca el área de trabajo disponible**; ventana maximizable y
restaurable. Formulario de conexiones (`src/renderer/pages/Conexiones.tsx`
y `theme.css`): grids `minmax(min(420px,100%),1fr)` / `minmax(min(180px,100%),1fr)`
— caen a UNA columna en paneles estrechos, sin controles cortados.

**Pruebas (`tests/fase-f-ventana.spec.ts`, 7/7 PASS):** escenarios
simulados 1366×768, 1093×614 (@125%), 853×480 (@150%) y 640×360 — la
ventana y sus mínimos NUNCA exceden el área lógica; contratos del fuente
(sin `minWidth: 1024` literales, `resizable` intacto).

**No se declara validación física** de la pantalla del propietario hasta
probarlo en su Windows 10 (pendiente).

### FASE G — Limpieza periódica de sesiones

**Hallazgo:** el barrido solo ocurría al crear sesiones nuevas → una
sesión inactiva podía vivir para siempre.

**Corrección (`engine.ts`):** `startSessionSweeper()` con `setInterval`
(60 s, `unref`) arranca con la primera sesión; el sweeper **NUNCA cierra
sesiones con `activeRequest`** ni en fase `materializing`; respeta el
inactividad (10 min) y vida máxima (1 h); `closeAllSessions()` en
`window-all-closed` y `stopSessionSweeper()` en `will-quit` (sin timers
huérfanos ni sesiones zombis al cerrar la app o la ventana).

**Pruebas** (suite FASE A/G, 6/6): sweeper con petición activa no cierra;
`closeAllSessions` cierra todo; cancelación/fallo limpian sesión+pool.

### FASE H — Script PacoCabrera

`scripts/probar-pacocabrera.ps1` reescrito: **SqlConnectionStringBuilder**
(construcción inmutable por campos), entrada segura de contraseña
(SecureString/env, BSTR liberado), parámetros configurables (puerto,
`-Encrypt`, `-TrustServerCertificate`, timeout), `ApplicationIntent=ReadOnly`
(ADO rechaza DML/DDL), `Dispose()` garantizado incluso en error (try/
finally), informe de identidad (SUSER_SNAME, DB_NAME, @@SERVERNAME,
@@VERSION, tablas visibles) y **secuencia de 7 pasos** para validar desde
DataExtractor (crear perfil → credenciales → guardar → probar → ADisponta
→ consulta contable → exportar). El script acredita `System.Data.SqlClient`;
NO sustituye la prueba con Tedious dentro de la app (dicho explícitamente).
**Este sandbox no intenta acceder a 192.168.26.x** (red privada).

### FASE I — CI y smoke real

- Pipeline: ESLint → tsc strict → Vitest → build → electron-builder
  (NSIS+Portable) → presencia de instaladores → firma verificada con
  honestidad (**NotSigned** — no existe certificado: nunca se afirma firma)
  → **smoke REAL** → artefactos.
- **Smoke mejorado:** el portable arranca con `--smoke-test=<log>`; el main
  verifica (con evidencia escrita a fichero) que la ventana se muestra,
  que el renderer ejecuta sin excepciones y que el preload expone
  `window.dx` completo (`catalog/connections/query`). Antes solo
  comprobaba "vivo 12 s": un renderer muerto pasaba. El CI exige
  `SMOKE:ALL_OK` o falla.
- **No se afirma** que se probó la conexión PacoCabrera desde CI (no hay
  ruta a la red privada).

---

## Pruebas: resumen

| Suite | Tests | Estado |
|---|---|---|
| `tests/fase-a-cancelacion.spec.ts` (A+G) | 6 | PASS |
| `tests/ipc-fase-b.spec.ts` + `tests/ipc.spec.ts` (B) | 7+4 | PASS |
| `tests/fase-cd-export-tipos.spec.ts` (C+D) | 24 | PASS |
| `tests/fase-e-odbc-safestorage.spec.ts` (E) | 8 | PASS |
| `tests/fase-f-ventana.spec.ts` (F) | 7 | PASS |
| Suite previa (catálogo, metadatos, filtros, sqlGuard, export…) | 19 | PASS |
| Lab (integración + export 240k) | 4 | SKIP en CI sin laboratorio |
| **Total** | **75 PASS / 5 SKIP** | ✓ |

ESLint: 0 errores, 0 warnings. `tsc --noEmit` strict (electron+renderer): 0
errores.

---

## Qué se probó, qué no, y qué falta

**Probado en laboratorio (SQL Server local del sandbox, mssql/Tedious):**
motor de sesiones, paginación, decimal exacto desde CONVERT estilo 2,
export 240.175 filas streaming, cancelación (ahora también determinista).

**Probado en CI Windows (runner windows-latest):** compile+build completos,
14 handlers IPC registrados y protegidos, todas las suites de unit tests,
NSIS + Portable generados, smoke REAL (ventana+renderer+preload).

**NO probado físicamente (requiere el PC del propietario / red empresa):**
- Pantalla del propietario (Windows 10 físico, escalado real).
- Windows integrada con dominio (solo empaquetado del driver).
- Conexión real a PacoCabrera 192.168.26.200 (script FASE H listo).
- Rendimiento de las consultas VERSAT sobre datos reales.

**Limitación Excel (documentada):** importes con >15 dígitos
significativos viajan como TEXTO EXACTO en XLSX (Excel no puede
representarlos como número sin perder dígitos); los convencionales sí son
celdas numéricas reales. CSV siempre conserva el texto íntegro.

**Secretos:** ninguno en el repo (el laboratorio usa `DX_LAB_*` por env;
PacoCabrera pide contraseña de forma segura en ejecución).

**PR #6:** abierta, actualizada, SIN fusionar. `main` intacta en `1f1c634`.
