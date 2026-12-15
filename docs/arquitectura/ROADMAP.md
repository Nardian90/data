# ROADMAP — Fases de implementación de la plataforma (incrementos pequeños)

> Regla de oro: **ningún incremento rompe el arranque validado en Windows** (`78d9931`). Cada fase pasa las puertas de `ACCEPTANCE_CRITERIA.md` antes de fusionarse. El primer MVP reproduce un flujo real del Excel principal de principio a fin.

## MVP propuesto (R0–R3): "Desviaciones Plan vs Real por área y mes"

Reproduce de punta a punta el flujo más valioso del libro (`Desviaciones`): conectar → ejecutar `dbo.AsaldoCtacentro` + plan → agregar por área/subgrupo/partida/mes → comparar contra el plan → exportar informe.

| Fase | Problema que resuelve | Alcance | Módulos afectados | Dependencias | Archivos/proyectos | Riesgos | Pruebas | Entregable | Prioridad |
|---|---|---|---|---|---|---|---|---|---|
| **R0** | Defectos conocidos sin corregir | Corregir D1 (`InicioVm` INPC), D2 (indicador rojo local), organizar deuda D3 (medición del timeout MODO B en Windows); limpiar caches residuales de pivote en docs | App (UI) | Ninguna | `InicioView.xaml.cs`, `MainWindow.xaml` | Bajo (cambios localizados) | Arranque WPF, navegación 6 vistas, visual del indicador en 4 estados | PR con fixes | **Alta** |
| **R1** | Código difícil de extender | Introducir `Application/Domain/Infrastructure` con DI; mover `ConnectionProfileStore`, `ValesRepository`, `Exporters` tras interfaces (sin cambiar comportamiento); campo **puerto** en perfil y **perfil predeterminado** | Estructura de solución | R0 | `src/*` nuevos + movimiento | Medio (refactor mecánico) | Suite T1-T13 completa + build Release + publish win-x64 | Solución 4 proyectos, compatibilidad total | **Alta** |
| **R2** | Consultas fijas en código | `QueryCatalog`: definiciones versionadas (id, SQL/objeto, parámetros tipados, columnas, timeout, caché, activo) para las 9 entradas de `TARGET_ARCHITECTURE.md` §5; ejecución cancelable con metadatos | QueryCatalog, DataEngine | R1 | `Application/`, `Infrastructure/`, `Domain/` | Definiciones de objetos sin SQL fuente (pendiente servidor) | Unitarias (catálogo válido, parámetros) + integración con base de análisis | Catálogo activo con 9 consultas | **Alta** |
| **R3** (fin MVP) | El Excel hace lo que la app no | Motor de cálculo puro (agregaciones por Área/Subgrupo/Partida/Mes; desviación plan-real; política decimal), carga del plan, **informe de desviaciones exportable (XLSX/PDF)** | Calculations, Reporting | R2 | `Domain/`, `Reporting/` | Paridad con Excel (redondeo) | Casos dorados contra un mes del Excel real (§4 de ACCEPTANCE) | MVP completo: flujo de desviaciones de punta a punta | **Alta** |

## Incrementos posteriores

| Fase | Alcance | Módulos | Prioridad |
|---|---|---|---|
| **R4** | Dashboard configurable (widgets KPI/gráfico/tabla con `SlicerBar` Área/Año/Mes; configuración serializada; sin tarjetas inventadas) | Dashboard | Media |
| **R5** | Presupuestos: escenarios, versiones, supuestos editables, comparación de escenarios, trazabilidad a la consulta origen | Budgets | Media |
| **R6** | Conectividad dual completa (Modalidad B remota con clasificación de errores, aviso de certificado, perfiles múltiples activos) + perfil de solo lectura recomendado | Connections | Media |
| **R7** | Distribución: plantillas parametrizadas de informe por área (equivalente de la matriz `Correos`), paquetes de exportación, cola de envíos con revisión previa (sin Outlook hardcodeado) | Reporting | Media |
| **R8** | Resto de consultas del Excel como módulos (nómina, ventas, compras, existencias, finanzas, actas) con sus tableros; análisis de conciliación/Cuadres reutilizando los módulos | Todos | Baja |
| **R9** | Deuda D3: optimización de la comparación MODO B (agregación previa en SQL) y cierre del timeout de 240 s | DataEngine | Transversal (se mide desde R0, se resuelve aquí o antes si bloquea) |

## Gestión de riesgos transversales

1. **Sin definiciones SQL de `dbo.A*`** (pendiente del servidor): R2 usa los esquemas de salida documentados y ajusta cuando el propietario aporte las definiciones.
2. **Mapeo `Columna1→Cuenta` y `BDPlan.Key`** no recuperables del libro: R3 empieza con los campos del modelo Power Pivot (autoridad documentada) y valida con el propietario.
3. **Base Versat indisponible en integración**: toda prueba de integración se marca como pendiente-explícita (nunca simulada).
4. **Datos reales**: ninguna captura/fixture con datos de negocio entra al repo (regla de la misión).

## Criterios de avance de fase

Una fase solo se declara completa cuando: build Release en Windows OK, suite aplicable OK, pruebas de arranque WPF OK, publish win-x64 probado al alcanzar hitos funcionales, documentación actualizada (`CHANGELOG.md`) y sin regresiones de las 6 vistas.
