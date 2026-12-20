# VALIDACIÓN — MISIÓN ELECTRON-002

**Fecha:** 2026-12-20 · **Rama:** `rebuild/electron-typescript-v1` · **PR #6** (abierta, sin fusión) · **main intacto** (`1f1c634`)

---

## 1. Estado inicial (FASE A)

| Área | Estado encontrado | Problema | Prioridad |
|---|---|---|---|
| Catálogo SQL | 8 SQL autocontenidos OK (ELECTRON-001) | — | — |
| Metadatos de consultas | **Afzas80000 declaraba 15 columnas inexistentes** (Mes, Año, Banco, NoCheque…) y omitía las 22 reales; AnonTodoAD declaraba `Cod CC`/`Fecha` inexistentes; AactaConcProducc con cola equivocada | Codex P1 | **P1** |
| Precisión decimal | `new Decimal(number)` DESPUÉS de que Tedious ya hubiera convertido a float64: 12345678901234567.89 llegaba como …568 | Codex P2 | **P1** |
| Filtros | Asaldo: filtro mes numérico contra `[Mes]` TEXTUAL (SQL rechazaba la conversión) | Codex P2 | **P2** |
| Cancelación | `cancelRef` se asignaba AL TERMINAR la consulta: nunca cancelable | Codex P2 | **P2** |
| Exportaciones | Workbook en memoria (row.commit no libera), CSV sin protección formula-injection, importes → `Number` | Codex P2 ×2 | **P1/P2** |
| Seguridad IPC | validateSender solo rechazaba chrome-extension: y **aceptaba remitentes null**; 3 handlers sin validar | — | **P2** |
| Conexiones SQL | Faltaban instancia, Encrypt, TrustCert, timeouts de conexión/consulta; prueba básica | Fase D | **P0 (misión)** |
| Compatibilidad Windows | CI verde pero msnodesqlv8 4.4.4 INEXISTENTE en npm (el instalador no llevaba el driver de Windows integrada) | — | **P1** |
| Rendimiento | Cada página re-materializaba el CTE completo en #temp | B8 | **P2** |
| Dependencias | Electron 33.3.1 (sin soporte activo), Node 20 EOL en CI, msnodesqlv8 inexistente | Fase G | **P1** |

Además: `npm run dev` solo arrancaba vite (README mentía) y la ventana era de tamaño fijo 1400×900 (Fase H).

## 2. Cambios implementados

### B1 Metadatos coherentes
`electron/main/sql/catalog-registry.ts` regenerado **programáticamente** desde `sys.columns` del laboratorio (fixture `tests/fixtures/esquemas_reales.json` volcado del motor, no transcrito a mano). Afzas80000: 22 columnas reales (`nrodoc, fechaemision, fechaprocesam, Cod/Nombre Entidad, Cod/Nombre trabajador, Cod/Desc Subelem, Importe, MONEDA, Fecha Operación, Estado Dcto, T Dcto, idoperacion`…). Test `metadatos.spec.ts` compara **nombres, orden, tipos y política decimal** contra el fixture: cualquier divergencia futura rompe el build.

### B2 Filtro de mes Asaldo
`filters.ts`: `mes → [Mes.]` (MONTH(fecha) numérico), nunca `[Mes]` textual. Tests: los 12 meses, combinación con año, entero inválido rechazado en bindParams.

### B3 Precisión decimal REAL
Evidencia experimental (`tests/manual/tedious-decimal-evidencia.ts`): Tedious entrega `12345678901234567.89` como number **12345678901234568**, y una SUM de 50.000 filas deriva **4 unidades** (…830 vs …826.71 exacto). Solución: el envoltorio convierte en SQL Server las columnas exactas con `CONVERT(varchar(60), [col], 2)` → **texto decimal exacto** que viaja intacto por Tedious → Decimal.js (UI/totales) → exportadores (numFmt `0.###############`, sin `Number()` intermedio). El ORDER BY sigue sobre la columna numérica del temp.

### B4 Cancelación
`sessionId = crypto.randomUUID()` **en el renderer ANTES de ejecutar**; `dx:query:begin` lo registra al iniciar; `cancelSession()` aborta el `Request` Tedious activo (materialización, página o bloque de exportación). Prueba REAL contra laboratorio: se lanza `beginSession` de AnonTodoAD (240k) y se cancela a mitad → PASS.

### B5 Exportaciones
- **XLSX**: `ExcelJS.stream.xlsx.WorkbookWriter` (streaming real). Prueba REAL: 240.175 filas exportadas en 84 s con **heap 34→73 MB** (memoria O(1); el Workbook en memoria agotaba el proceso).
- **CSV**: writer con backpressure; **formula-injection** neutralizada (`=`,`+`,`-`,`@`, tab, CR/LF, controles → prefijo `'`), test con los 7 casos; 240.175 filas en 81 s (46 MB).
- Importes como texto exacto en ambos formatos.

### B6 Totales
UI: `Σ página` (Decimal.js sobre las filas visibles) etiquetado explícitamente; `Filas del conjunto (SQL)` = COUNT del temp materializado. Nunca `Number` para dinero (0.1+0.2=0.30000000000000004 demostrado en test).

### B7 Filtros inválidos
`filterClause` lanza error explícito si el parámetro no está declarado o no mapea a una columna devuelta — nunca se ignora en silencio (evita ejecutar sin el filtro pedido). Tests de ambos casos.

### B8 Paginación
Motor de **sesiones**: `beginSession` materializa UNA VEZ (CTE+filtros → `SELECT * INTO #dxr_<id>`) sobre una **conexión dedicada** (pool max=1, las #temp son por conexión). `sessionPage`/`sessionBatches` leen del temp: **0 re-ejecuciones del CTE** por página o bloque de export. ORDER BY determinista (columna pedida + resto de columnas como tie-breaker). Sesiones con sweeper de inactividad (10 min) y vida máxima (1 h).

### Fase C — Seguridad IPC
`validateSender` estricto en los **15 handlers**: senderFrame no-null, `senderFrame === sender.mainFrame` (frames secundarios rechazados), `sender === win.webContents`, origen exacto (`file://…index.html` empaquetado | `http://localhost:5173` desarrollo). Guard puro `ipc-guard.ts` testeado (tests/ipc.spec.ts 4/4: orígenes válidos/inválidos, malformados, cobertura preload↔handlers↔whitelist). `will-navigate` y `will-attach-webview` bloqueados. sandbox/contextIsolation/CSP intactos.

### Fase D — Perfiles configurables (prioridad de la misión)
- **D1**: formulario completo: nombre, servidor, **instancia**, puerto, catálogo, auth SQL/Windows, User ID, Password (enmascarado), **Encrypt**, **Trust Server Certificate**, **timeout de conexión (s)**, **timeout de consulta (s)**. Con Windows integrada, User/Password deshabilitados. Crear/editar/eliminar (con confirmación)/probar/activar sin reconstruir.
- **D2**: contraseñas solo en main, cifradas con `safeStorage` (DPAPI); **fail-closed** si no hay backend seguro; se **conservan** al editar sin tocar contraseña; se **destruyen** al eliminar el perfil; nunca viajan al renderer (`listProfiles` las quita), ni a logs ni errores.
- **D3**: cada perfil con su servidor/puerto/instancia/catálogo/auth/usuario/secreto/timeouts. Cero conexiones codificadas (`PacoCabrera` no está en el código de conexión).
- **D4**: prueba real con `SELECT DB_NAME(), SUSER_SNAME(), SYSTEM_USER, @@SERVERNAME, @@VERSION` — reporta servidor, base, usuario autenticado, versión y ms; errores traducidos (rutas TCP, login failed, base inexistente, certificados, ODBC…). Verificado contra laboratorio (35 ms, identidad correcta).

### Fase E — Conexión real a PacoCabrera (192.168.26.200)
**BLOCKED por conectividad**: este entorno NO tiene ruta a la red privada del propietario — TCP 1433/1434/1435/2433 a 192.168.26.200 inalcanzables (sí hay salida a Internet general). No se alteró ninguna red/VPN/firewall (regla de la misión). Entregado:
- `scripts/probar-pacocabrera.ps1`: prueba completa y reproducible **desde la red de la empresa** (rutas TCP, contraseña segura por `PACO_PASS` o `Read-Host -AsSecureString`, identidad D4, conteo de tablas visibles, mensajes accionables).
- El mecanismo completo (perfil + Tedious + identidad D4) verificado contra el **laboratorio** — claramente etiquetado como laboratorio (`PacoCabrera_TEST`, login `dx_test`), **no** como conexión al servidor del propietario.
- La contraseña del propietario NO se escribió en código, repositorio, logs ni documentación.

### Fase F — Re-verificación 8/8 (motor de sesiones)
Tabla de evidencia (test `fase-f-consultas.spec.ts` contra laboratorio):

| Consulta | Filas sesión | Filas vista original | Total | Dup. paginación | Decimal texto | Decimal.js | NULL |
|---|---|---|---|---|---|---|---|
| asaldo-ctacentro | 87.142 | 87.142 | ✓ | 0 | ✓ | ✓ | ✓ |
| a-inv-gasto-ccosto | 106.354 | 106.354 | ✓ | 0 | ✓ | ✓ | ✓ |
| anon-todo-ad | 240.175 | 240.175 | ✓ | 0 | ✓ | ✓ | ✓ |
| aventas | 21.593 | 21.593 | ✓ | 0 | ✓ | ✓ | ✓ |
| aacta-conc-producc | 19.677 | 19.677 | ✓ | 0 | ✓ | ✓ | ✓ |
| afzas-80000 | 11.116 | 11.116 | ✓ | 0 | ✓ | ✓ | ✓ |
| acompras | 8.284 | 8.284 | ✓ | 0 | ✓ | ✓ | ✓ |
| adisponta | 6.845 | 6.845 | ✓ | 0 | ✓ | ✓ | ✓ |

Nota metodológica: AnonTodoAD contiene **300 filas legítimamente idénticas** (UNION ALL de nómina; 240.175 vs 239.875 distintas, verificado por SQL). El test de duplicados descuenta esas repeticiones reales del conjunto y solo falla si las páginas solapan filas más veces de las que existen.

### Fase G — Dependencias
Electron **33.3.1 → 45.8.2** (estable); CI Node **20 → 22 LTS**; `msnodesqlv8` **4.4.4 (INEXISTENTE) → 6.3.1** (requiere Node ≥22 ✓); `mssql` 11.0.1 y `exceljs` 4.4.0 auditados sin breaking changes para el uso del proyecto; lockfile regenerado multiplataforma; `npm run dev` = `vite` + `electron .` (concurrently + wait-on), coherente con README.

### Fase H — Windows
Ventana inicial = `min(1400, workArea-40)` × `min(900, workArea-60)` con floor 1024×600: cabe en 1366×768 y con escalado 125/150 %. El smoke del CI arranca el portable 12 s en windows-latest.

### Fase I — CI
Workflow de 11 pasos: ODBC Driver 18 (MSI oficial; el intento choco falló: no existe en community) → npm ci → ESLint → tsc strict → Vitest → build → electron-builder NSIS+Portable → verificación de instaladores → **firma Authenticode verificada con honestidad** (sin certificado en el proyecto: se reporta 'no firmado' + advertencia, no se afirma firmado) → smoke del portable (arranca y sobrevive 12 s) → artefactos (retención 30 días).

## 3. Archivos modificados (resumen)
- `electron/main/query-engine/engine.ts` — reescrito: motor de sesiones (B3/B4/B8)
- `electron/main/query-engine/filters.ts` — mapeos reales + B7 + bindParams
- `electron/main/sql/catalog-registry.ts` — metadatos regenerados (B1)
- `electron/main/exporters/exporters.ts` — WorkbookWriter streaming + anti-inyección (B5)
- `electron/main/connections/connection-manager.ts` — D1/D2/D4 completo
- `electron/main/security/ipc-guard.ts` (+`sql-guard.ts`) — guard puro (C)
- `electron/main/main.ts` — 15 handlers con validador estricto, sesiones, will-navigate
- `electron/preload/preload.ts`, `src/renderer/app/types.ts` — API de sesiones + TestResult
- `src/renderer/pages/Consulta.tsx` — B4/B6 en UI
- `src/renderer/pages/Conexiones.tsx` — formulario completo D1
- `tests/` — metadatos (fixture real), ipc, export-lab, fase-f, integración-lab (cancelación), manual/tedious-devidencia
- `.github/workflows/windows-ci.yml` — 11 pasos (MSI ODBC 18, smoke, firma honesta)
- `scripts/probar-pacocabrera.ps1` — Fase E reproducible en la red del propietario
- `package.json`/lockfile — Fase G

## 4. Pruebas ejecutadas (REALES, no declarativas)
| Suite | Resultado |
|---|---|
| Vitest unitarios (catálogo, metadatos, filtros/12 meses, sqlGuard, decimal, IPC) | **23 PASS** en Linux local |
| Integración lab: sesiones ADisponta (6.845, sin duplicados, decimales texto) | **PASS** |
| Integración lab: **cancelación real** de materialización 240k | **PASS** |
| Export-lab: **240.175 filas** CSV 81 s / XLSX 84 s, heap 34→73 MB, formula-injection | **PASS** |
| Fase F: 8/8 consultas (tabla arriba) | **PASS** |
| Identidad D4 (laboratorio) | **PASS** (35 ms, dx_test) |
| ESLint / tsc strict (electron+renderer) | **0/0 / 0 errores** |
| CI Windows | **FAIL** ×5 → **SUCCESS** runs 21-22 @ `6f44e59`: iteraciones documentadas (aa847b2 choco→no existe; e3a7486 MSI LinkID=513871→obsoleto/redirecta a bing; 850b661 linkid=2378279 MSI real → ODBC OK pero runner sin Visual Studio; 6f44e59 `npmRebuild: false` — msnodesqlv8 usa prebuilds N-API estables). Artefacto 240 MB, SMOKE del portable OK, firma NotSigned reportada honestamente |
| Conexión 192.168.26.200 | **BLOCKED** (sin ruta; script reproducible entregado) |

## 5. Riesgos abiertos
1. ~~CI pendiente~~ **CI SUCCESS** (runs 21-22 @ 6f44e59): instaladores Setup+Portable generados; **SIN firma digital** (no existe certificado Authenticode en el proyecto: estado `NotSigned` verificado en el propio run — nunca afirmamos firmas que no existen).
2. **Autenticación Windows integrada** no probada en máquina física con dominio (Linux aquí); driver empaquetado y mensajes accionables listos. Requiere validación del propietario en Windows 10 Enterprise x64.
3. **192.168.26.200**: validar con `scripts/probar-pacocabrera.ps1` desde la red de la empresa y luego crear el perfil en la app (la contraseña solo se introduce en el formulario enmascarado o vía el perfil cifrado).
4. Los instaladores del artefacto **no están firmados** (sin certificado Authenticode en el proyecto): Windows puede mostrar SmartScreen. Documentado honestamente en el CI.
5. `msnodesqlv8` compila nativo en cada instalación del runner: si Microsoft cambia el SDK, el paso 0 del CI lo instala explícitamente para reproducibilidad.
