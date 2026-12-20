# Arquitectura DataExtractor (Electron)

```
DataExtractor/
├── electron/main/          ← proceso principal (Node)
│   ├── connections/        ← perfiles, safeStorage/DPAPI, mssql + msnodesqlv8
│   ├── query-engine/       ← envoltorio paginado, filtros, cancelación
│   ├── sql/catalog/        ← LAS 8 CONSULTAS (SQL autocontenido versionado)
│   │   └── catalog-registry.ts  ← registro: id, columnas, filtros, timeouts
│   ├── exporters/          ← XLSX (ExcelJS) y CSV en streaming
│   └── security/          ← sqlGuard (solo SELECT), saneo de orden/página
├── electron/preload/      ← contextBridge: API tipada, whitelist de canales
├── src/renderer/           ← React 18 (español, dark/light, tablas, KPIs)
└── tests/                  ← Vitest (catálogo, seguridad, decimal) + lab
```

## Reglas del motor
1. El renderer nunca ve contraseñas, filesystem, red ni SQL directo: solo
   ids de catálogo y parámetros tipados.
2. Cada ejecución re-verifica el SQL del catálogo con sqlGuard (SELECT puro).
3. La paginación es del lado del servidor (OFFSET/FETCH sobre cte_resultado
   materializado en #temp), con ORDER BY restringido a columnas declaradas.
4. Importes: Decimal.js; el driver los lee y el export los escribe como
   número exacto (sin float intermedio de doble precisión en sumas).
5. Windows integrada: msnodesqlv8 vía ODBC Driver 18 (Tedious no la soporta);
   dependencia opcional con diagnóstico accionable si falta el controlador.
