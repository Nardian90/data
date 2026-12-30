# Fichas de Costo — 09 · Roadmap de implementación

- **Estado:** Plan (MISIÓN 002)
- **Regla común a todas las misiones:** ninguna modifica `Plan vs Real`, `Dashboards`, `Consultas`, el motor contable ni las bases SQL. Cada misión termina con su rama propia, PR, pruebas en verde y evidencias en `artifacts/`.

## Secuencia

| Misión | Objetivo | Proyectos y archivos afectados | Depende de | Alcance | Exclusiones | Pruebas | Criterios de aceptación | Evidencias | Condición de cierre |
|---|---|---|---|---|---|---|---|---|---|
| **003 · Motor decimal y fórmulas** | Implementar motor y lenguaje | Nuevo `src/DataExtractor.Modules.FichasCosto` (`Modelo`, `Motor`, `Motor.Formulas`, `Validacion`, `Perfil`), `DataExtractor.slnx`, nuevo `tests/DataExtractor.FichasCosto.Tests` | Este diseño | Canal de ocho etapas, seis métodos, parser y evaluador FCL, incidencias, perfil y parámetros, fixtures P-01…P-14 | Interfaz, persistencia, anexos con fórmulas de columna complejas | Matrices de métodos, fórmulas y precisión; paridad P-01…P-14 | Suite en verde; ninguna referencia a WPF ni SqlClient; paridad exacta en P-01…P-14 | Salida de la suite; informe de misión | PR fusionado o aprobado por el propietario |
| **004 · Gestión documental y persistencia** | Guardar, leer, versionar y migrar fichas | `Persistencia` en el módulo (`AlmacenDocumentosFichas`, `EscritorAtomico`, `MigradorDocumentos`, `SerializadorFichas`), `IGestorFichasCosto`, pruebas | 003 | Envoltorio canónico, historial, respaldos, conflictos, documentos corruptos, perfil y plantillas del sistema, ciclo de vida | Interfaz; importación desde ADNegocio; exportación XLSX | Matriz documental completa | Una escritura interrumpida nunca deja un documento válido reemplazado por uno inválido; round-trip idéntico | Pruebas; inspección de la carpeta de datos | Igual que 003 |
| **005 · Editor Experto** | Vista WPF con el editor de estructura | `App/Views/FichasCosto`, `App/ViewModels/FichasCosto`, `MainWindow.xaml.cs`, `Icons.xaml`, `SelftestRecursos`, `SelftestContraste`, `ci/wpf-ui-smoke.ps1`, `DataExtractor.App.csproj` | 004 | Explorador, creación, datos generales, estructura de costos, auditoría y validaciones, acciones de guardado, integración en el menú (octava posición, `Ctrl+7`) | Anexos, modo asistido, exportación | Smoke UIA con la vista nueva; selftests de recursos y contraste; CI Windows | Edición, teclado y pegado TSV funcionan según la especificación; CI en verde con 8 elementos de navegación | Capturas del smoke; salida de CI | Igual que 003 |
| **006 · Anexos y métodos de cálculo integrales** | Anexos editables y reglas de cuadre | Módulo (`EvaluadorAnexos`, `ValidadorResultados`) y vista de anexos | 005 | Pestaña de anexos, columnas tipadas y con fórmula, `ImportarAnexo` y `Anexo` con alcances, reglas de cuadre declaradas en plantillas | Coeficiente de simulación de anexo (escenarios, segunda etapa) | Matriz de anexos y de métodos completa | Las seis filas de la matriz de métodos pasan; un anexo sin coincidencia bloquea la fila | Pruebas; capturas | Igual que 003 |
| **007 · Modo Asistido** | Construcción guiada de una ficha | Vista y `ViewModel` (asistente por pasos) | 006 | Asistente sobre la misma ficha: elegir plantilla, completar datos generales, llenar anexos, revisar incidencias, guardar | Mapa de costos decorativo; IA | Smoke del flujo completo | Una ficha creada en modo asistido queda guardada y `ValidadaTecnicamente` o con incidencias visibles | Grabación o capturas del flujo | Igual que 003 |
| **008 · Plantillas, importación y exportación documental** | Compartir y reutilizar | `Compatibilidad` (`ConversorDocumentosADNegocio`), exportadores XLSX/CSV en `App` o `Platform.Infrastructure`, gestión de plantillas y perfiles de usuario | 006 | Formato de intercambio, importación con informe, conversión desde ADNegocio, plantillas de usuario, perfiles de usuario, XLSX/CSV; PDF solo si el ADR-FC-008 se acepta | Generación masiva | Matriz documental (importar, exportar, migrar); tabla de traducción de fórmulas | Un documento de ADNegocio Reinicio se importa con todas sus fórmulas convertidas o rechazadas con motivo | Pruebas; documento de ejemplo convertido | Igual que 003 |
| **009 · Validación integral y paridad** | Cierre de calidad | Todo el módulo; fixtures de paridad | 008 | Pruebas funcionales, contables, visuales y de regresión; matriz de paridad completa; revisión de accesibilidad y DPI | Funciones nuevas | Todo [08 · Fronteras y pruebas](08_FRONTERAS_Y_PRUEBAS.md) | Matriz de paridad cerrada salvo casos sin referencia; regresión de los módulos existentes en verde | Informe de validación | Informe aceptado por el propietario |
| **010 · Funciones avanzadas seleccionadas** | Capacidades diferidas | Módulo y vista | 009 y decisión del propietario | Solo lo que el propietario seleccione: escenarios y coeficiente de anexo, generación masiva sobre el motor único, comparación de fichas, solver investigado y aislado | IA | Según selección | Definidos en el ADR específico de cada función | Informe | ADR y alcance aprobados |

## Por qué este orden

1. **El motor va primero (003)** porque todo lo demás depende de sus contratos y porque es donde está el riesgo de precisión; se valida con fixtures antes de construir interfaz.
2. **La persistencia (004) antes que la interfaz (005)** para que el editor trabaje desde el principio con documentos reales, historial y protección frente a pérdida de datos.
3. **Anexos y reglas de cuadre (006) después del editor (005)** porque reutilizan el mismo componente de cuadrícula y el mismo patrón de edición.
4. **El modo Asistido (007) necesita el editor completo (005 y 006)**: guía al usuario por pasos que ya existen.
5. **La conversión desde ADNegocio (008) se deja para después del motor y la persistencia** porque exige que el lenguaje, los identificadores estables y el formato canónico estén probados; además depende de los resultados de referencia que aporte el propietario para la paridad.
6. **La generación masiva y los escenarios (010)** se difieren según lo aprobado; la generación masiva de ADNegocio usa un mapeo distinto del editor y debe rehacerse sobre el motor único.

## Dependencias externas que condicionan misiones

| Dependencia | Afecta a | Tratamiento |
|---|---|---|
| Validación contable del modo de redondeo | 003 (valor por defecto) | El valor inicial es configurable y queda registrado; no bloquea |
| Resultados de referencia de ADNegocio (P-15, P-18) | 003 y 009 | La paridad se limita a P-01…P-14 hasta que se aporten |
| Decisión sobre PDF (ADR-FC-008) | 008 | Sin decisión, 008 entrega XLSX, CSV e intercambio, y la impresión desde la vista previa |
| PR #10 y motor contable en `main` | ninguna, por diseño (ADR-FC-007) | Se revisa al fusionar; no se depende de él |
| Política de aprobación contable | 004 (ciclo de vida) | Por defecto `Aprobacion = NoRequerida`; la transición a `Aprobada` exige una política explícita del propietario |
