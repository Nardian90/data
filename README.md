# DataExtractor

**Aplicación de escritorio de consultas empresariales VERSAT** (SQL Server, solo lectura) para dirección, contabilidad, economía y control.

> Reconstrucción Electron + React + TypeScript (rama `rebuild/electron-typescript-v1`).
> La implementación WPF previa está en el historial de Git (hasta el commit `1f1c634`).

## Qué hace

Ocho informes históricos del libro de trabajo contable (BDCont, BDVales, BDNom, BDFact, BDActa, BDFinan, BDEntrada, BDExist) se ejecutan **contra las tablas físicas de cualquier base VERSAT**: el SQL vive dentro de la aplicación (catálogo versionado), no en vistas personalizadas de su base de datos.

| Consulta | Origen histórico | Filas validadas* |
|---|---|---|
| Saldos por cuenta y centro (AsaldoCtacentro) | `srvst PacoCabrera AsaldoCtacentro` | 87.142 |
| Consumos por centro de costo (AInvGastoCCosto) | BDVales | 106.354 |
| Nómina completa (AnonTodoAD) | BDNom | 240.175 |
| Ventas (Aventas) | BDFact | 21.593 |
| Actas de conciliación de producción (AactaConcProducc1) | BDActa | 19.677 |
| Fuerzas de trabajo 80000 (Afzas80000) | BDFinan | 11.116 |
| Compras (Acompras) | BDEntrada | 8.284 |
| Existencias por almacén (ADisponta) | BDExist | 6.845 |

\* Equivalencia validada contra el respaldo de referencia en laboratorio aislado: mismo número de filas y mismos agregados por columna (sumas decimales exactas + checksums). Ver `docs/electron/VALIDACION_EQUIVALENCIA.md`.

## Requisitos

- Windows 10/11 x64.
- **Cuenta de SQL Server de SOLO LECTURA** (requisito de seguridad; la app es de consulta).
- Para **autenticación de Windows integrada**: **Microsoft ODBC Driver 18 for SQL Server**
  (descarga: `https://learn.microsoft.com/sql/connect/odbc/download-odbc-driver-for-sql-server`).
  La app lo detecta y muestra instrucciones si falta. La autenticación SQL (usuario/contraseña)
  funciona sin este controlador.

## Desarrollo

```bash
npm ci          # instala exactamente las versiones del lockfile
npm run dev     # vite + electron . en paralelo (concurrently + wait-on)
npm test        # vitest (catálogo, metadatos vs esquemas, filtros, sqlGuard, decimal, IPC)
npm run lint    # eslint 9 (flat config)
npm run typecheck  # tsc strict: electron + renderer
npm run build   # tsc electron + vite build
npx electron-builder --win nsis portable   # instaladores
```

Pruebas de integración con laboratorio SQL (opcionales; SKIP sin servidor):
`DX_LAB_SERVER=host DX_LAB_PASS=… npx vitest run tests/integracion-lab.spec.ts`

> Nota de dependencias: para compilar/construir en Windows con autenticación
> integrada hace falta **ODBC Driver 18 for SQL Server** (msnodesqlv8 usa sus
> prebuilds N-API; no requiere recompilación nativa). El CI lo instala con el
> MSI oficial de Microsoft antes de `npm ci` (solo en el modo `windows_installer`).

## Firmas

## CI bajo demanda

**El proyecto no compila ni genera instaladores automáticamente al modificar
código.** El workflow `windows-ci` se dispara exclusivamente de forma manual
(`workflow_dispatch`) con dos modos: `validation` (por defecto: ESLint, tsc
strict, Vitest, build de verificación SIN empaquetado) y `windows_installer`
(compila NSIS+Portable y ejecuta el smoke REAL, solo bajo solicitud expresa).
Hasta que la PR #6 se fusione, el workflow no está en `main` y el disparo
manual desde la pestaña Actions no está disponible (limitación documentada de
GitHub). Procedimiento completo: `docs/electron/CI_MANUAL.md`.

Los instaladores generados por CI **NO están firmados digitalmente** (este
proyecto no dispone de certificado Authenticode). Windows puede mostrar una
advertencia de SmartScreen al instalar. El CI verifica y reporta el estado
real de la firma; nunca afirmamos firmas que no existen.

## Seguridad

- Solo lectura: consulta por id de catálogo (no hay SQL arbitrario), sqlGuard re-verifica cada
  definición antes de ejecutar y se recomienda (y documenta) una cuenta de solo lectura.
- Electron: `contextIsolation`, `sandbox`, `nodeIntegration:false`, CSP sin red externa,
  whitelist de canales IPC y validación estricta de remitente en TODOS los handlers
  (wrapper `handleSecured`: sin excepciones; origen exacto `app.asar/dist/index.html`
  en producción, rechaza iframes y remitentes nulos o externos).
- Credenciales: cifradas con `safeStorage` (DPAPI en Windows); fail-closed (si no hay
  DPAPI, guardar la contraseña FALLA con error claro y NUNCA se persiste en claro).
  Nunca salen del proceso principal ni van a logs.
- Cadena ODBC (Windows integrada): `Encrypt` y `TrustServerCertificate` siempre
  explícitos (yes/no) y con escape de llaves — sin inyección de parámetros.
- Exportación contable: XLSX con números reales de Excel (≤15 dígitos) y texto
  exacto para precisión superior (documentado en la misión 003); CSV con escape
  según el delimitador real y protección de formula injection.
- Los importes usan Decimal.js de extremo a extremo (nunca `number` para dinero).

## Documentación

- `docs/electron/QUERY_CATALOG.md` — las 8 consultas: SQL, columnas, filtros, origen.
- `docs/electron/VALIDACION_EQUIVALENCIA.md` — evidencia de paridad con las vistas originales.
- `docs/electron/ARQUITECTURA.md` — diseño del monolito modular (main/preload/renderer).
- `docs/electron/VALIDACION_MISION_ELECTRON_002.md` — evidencia de la misión 002 (estado @d60ac86).
- `docs/electron/VALIDACION_MISION_ELECTRON_003.md` — auditoría correctiva 003: cancelación,
  IPC, tipos XLSX, CSV, ODBC, ventana, sweeper, smoke real y limitaciones.
- `docs/electron/CI_MANUAL.md` — CI bajo demanda: modos validation/windows_installer,
  limitación de workflow_dispatch hasta el merge, procedimiento futuro.
- `docs/electron/CHECKLIST_WINDOWS10.md` — 14 comprobaciones físicas en Windows 10
  Enterprise (lo que Linux no puede demostrar).
- `docs/arquitectura/` — expediente histórico de negocio (PERAT, fórmulas, linaje) conservado.
