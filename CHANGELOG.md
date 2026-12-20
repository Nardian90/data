# Changelog

## 1.0.0 (2026-12-20) — Reconstrucción Electron/React/TypeScript

### Rama `rebuild/electron-typescript-v1`

- **Motor de consultas propio**: las 8 consultas históricas del libro contable
  viven en la aplicación como SQL autocontenido (CTEs contra tablas físicas
  VERSAT). La base del cliente ya no necesita vistas personalizadas.
  Equivalencia validada contra el respaldo de referencia: mismo número de filas
  y mismos agregados por columna (sumas decimales exactas) en las 8 consultas.
- **Arquitectura**: Electron 33 (main/preload/renderer aislados), React 18 +
  Vite 6 + TypeScript 5.7, monolito modular (connections, query-engine,
  sql/catalog, exporters, security).
- **Conexiones**: perfiles SQL Server con autenticación SQL (Tedious) y
  Windows integrada (msnodesqlv8 + ODBC Driver 18, requisito documentado);
  contraseñas cifradas con safeStorage/DPAPI, fail-closed.
- **Solo lectura**: consulta por id de catálogo (sin SQL arbitrario), sqlGuard
  re-verifica cada definición, cuenta de solo lectura recomendada, cancelación
  y timeouts por consulta.
- **UI**: español, tema oscuro/claro, sidebar con las 8 consultas, KPIs, tabla
  densa con ordenación y paginación de servidor, exportación XLSX/CSV en
  streaming con metadatos.
- **Pruebas**: Vitest (catálogo/seguridad/decimal/paginación) + integración
  real contra laboratorio SQL Server.

### Retirado del árbol activo (historia en Git hasta `1f1c634`)
- Implementación WPF/C# (src/DataExtractor.*), workflows de CI de WPF, tests
  WPF, solution .slnx. El expediente de negocio (docs/arquitectura) se conserva.
