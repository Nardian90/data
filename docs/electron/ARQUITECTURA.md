# Arquitectura DataExtractor (Electron)

```
DataExtractor/
├── electron/main/          ← proceso principal (Node)
│   ├── connections/        ← perfiles, safeStorage/DPAPI, mssql + msnodesqlv8
│   ├── query-engine/       ← sesiones de resultados: materialización única
│   │                          en #temp, paginación, cancelación real, sweeper
│   ├── sql/catalog/        ← LAS 8 CONSULTAS (SQL autocontenido versionado)
│   │   └── catalog-registry.ts  ← registro: id, columnas, filtros, timeouts
│   ├── exporters/          ← XLSX (WorkbookWriter streaming) y CSV (RFC 4180)
│   └── security/           ← sqlGuard (solo SELECT), saneo de orden/página,
│                              ipc-guard (origen exacto de la app)
├── electron/preload/       ← contextBridge: API tipada, whitelist de canales
├── src/renderer/           ← React 18 (español, dark/light, tablas, KPIs)
└── tests/                  ← Vitest (cancelación, IPC, tipos export, ventana,
                               catálogo, metadatos, sqlGuard) + lab opcional
```

## Reglas del motor
1. El renderer nunca ve contraseñas, filesystem, red ni SQL directo: solo
   ids de catálogo y parámetros tipados.
2. Cada ejecución re-verifica el SQL del catálogo con sqlGuard (SELECT puro).
3. **Sesiones de resultados (002/003):** `beginSession()` materializa UNA
   vez el resultado filtrado en una tabla `#temp` sobre una conexión
   dedicada (pool max=1). La sesión se registra como **pendiente**
   (`materializing`) ANTES del primer `request.batch()`, de modo que
   `cancelSession()` la encuentra y aborta también DURANTE la
   materialización (`request.cancel()` real de Tedious; bandera
   `cancelRequested` para cancelaciones tardías). Sesión incompleta =
   eliminada y su pool cerrado (sin fugas). Paginación y exportación leen
   del temp materializado: ninguna página ni bloque re-ejecuta el CTE.
4. **Sweeper periódico (003):** barrido cada 60 s de sesiones inactivas
   (>10 min) o expiradas (vida >1 h); NUNCA cierra sesiones con petición
   activa; `closeAllSessions()` + parada del temporizador al cerrar la app.
5. Importes: Decimal.js de extremo a extremo. El SQL convierte las
   columnas exactas a varchar (estilo 2) ANTES de que Tedious aplaste la
   precisión; el exportador XLSX escribe **números reales de Excel** cuando
   el valor cabe en 15 dígitos significativos y **texto exacto** cuando no
   (limitación documentada de Excel, no un defecto oculto). CSV conserva el
   texto íntegro siempre.
6. Windows integrada: msnodesqlv8 vía ODBC Driver 18 (Tedious no la
   soporta); cadena construida con `Encrypt`/`TrustServerCertificate`
   SIEMPRE explícitos y valores escapados entre llaves (sin inyección de
   parámetros ODBC). Dependencia opcional con diagnóstico accionable.
7. **IPC (003):** TODOS los handlers se registran con el wrapper
   `handleSecured()`, que valida `senderFrame` (no nulo, frame principal),
   remitente = ventana propia y origen EXACTO (`app.asar/dist/index.html`
   en producción — no basta cualquier `index.html`; `localhost:5173` en
   desarrollo). Cero excepciones; whitelist declarativa de 14 canales.
8. Credenciales: cifradas con `safeStorage` (DPAPI en Windows);
   **fail-closed con error claro** si no hay backend de cifrado (la
   contraseña nunca se persiste en claro ni se informa de éxito falso).
