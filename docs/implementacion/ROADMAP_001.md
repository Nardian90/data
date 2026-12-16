# Roadmap evolutivo de la plataforma

**Misión:** DATAEXTRACTOR-IMPLEMENTATION-001 · **Base:** núcleo modular v1.0.0 + módulo Plan vs Real (ambos probados)

## Estado actual (diciembre 2026)

- **Núcleo modular implementado** (Domain/Application/Infrastructure) con contratos reutilizables y registro de módulos (`docs/implementacion/MODULAR_CORE_DESIGN_001.md`).
- **Módulo Plan vs Real funcional** contra fuentes validadas (SQL + libro), con GD-1/GD-2 como regresión (55/55) y la suite original intacta (52/52).
- Módulo Vales (Core) intacto.
- Pendiente global (heredado): rotación de credenciales del libro/ERP y del PAT (recomendación de la misión 005); verificación en Windows de la UI.

## Etapas (el orden puede ajustarse por valor; la arquitectura no las bloquea)

### Etapa 1 — Núcleo + Plan vs Real ✔ (esta misión)
Contratos, motor de desviaciones, clasificadores visibles, exportación, trazabilidad, suites. **Restante de la etapa:** verificación visual en Windows; mover la raíz de composición a `CompositionRoot` cuando exista un segundo módulo; paginación de servidor para tablas muy grandes (hoy: páginas de hasta 500 con carga completa del cruce).

### Etapa 2 — KPI e indicadores de gestión
Reutiliza `IRealDataSource` + `Measures` + `Periodo`. Tableros de indicadores por área/partida, umbrales con `ValidationRule`. Caso de aceptación: reconstruir los tableros TableroII/III/IV del libro desde SQL.

### Etapa 3 — Auditoría contable y financiera
Reutiliza agregado por clave, `Classifier`, `ValidationState` y `Evidence`. Reglas de integridad de cierre, detección de anomalías por período, informes de hallazgos. Caso de aceptación: reconciliación por clave estilo misiones 004/005 (1.414/433) automatizada.

### Etapa 4 — Cuadres, conciliaciones y validaciones de cierre
Generaliza el patrón de `DesviacionEngine.Cruzar` a pares de conjuntos con tolerancias y diferencias explicables; estados de conciliación; exportación de diferencias.

### Etapa 5 — Costos y presupuestos
Fichas de costo (absorción), presupuesto por área/centro (extiende `IPlanDataSource`), comparación contra Real existente.

### Etapa 6 — Automatización controlada
Flujos autorizados con trazabilidad completa (`Evidence` + `IQueryTrace` ya existen). Exige un ADR nuevo para el puerto de escritura (autorización, doble control, auditoría) — **nunca** sobre la base contable sin ese ADR.

## Riesgos abiertos (gestión continua)

1. **Instancia de producción sin auditar** (TLS/puerto/permisos): pendiente del propietario (expediente v4).
2. **Plan solo 2026:** el módulo quedará en «sin plan» para otros años — correcto y visible, pero limita alcance hasta que el propietario cargue más planes.
3. **La vista no contiene período 13:** si el ERP genera cierres en el futuro, el contrato del núcleo ya lo protege (excluido por defecto).
4. **UI no verificada en runtime en este entorno** (Linux compila; Windows pendiente).
5. **Credenciales del libro sin rotar** (recomendación activa de la misión 005).
