# Fichas de Costo — 06 · Arquitectura WPF y experiencia de usuario

- **Estado:** Especificación (MISIÓN 002)
- **Decisión:** [ADR-FC-006 Arquitectura WPF y MVVM](../decisions/ADR-FC-006-ARQUITECTURA-WPF.md)
- **Referencia estable:** `main` @ `893afef7dba7`

No se rediseña la aplicación ni se introducen otras tecnologías de interfaz. El módulo se integra en el shell actual (`MainWindow` + `ListBox NavModulos`) y en su lenguaje visual (tema Fluent de WPF).

## 1. Navegación

### Propuesta

Añadir un `NavItem` **al final** de la lista, en octava posición:

```csharp
_navItems.Add(new NavItem { Nombre = "Fichas de Costo", IconoKey = "Icon.Nav.FichasCosto",
    Icono = Icono("Icon.Nav.FichasCosto"), Vista = _fichasCosto });
```

Al insertarlo al final no cambian los índices que hoy usan `NavegarConexiones` (1), `NavegarVales` (2), `NavegarPlanReal` (4), `NavegarDiagnostico` (5) ni `SelftestUiaBiblioteca` (0 y 2). «Configuración» pasa de índice 6 a 7; no hay navegación programática hacia ella por índice.

### Modificaciones futuras necesarias (no ejecutadas en esta misión)

| Archivo | Cambio | Motivo |
|---|---|---|
| `src/DataExtractor.slnx` | Añadir `DataExtractor.Modules.FichasCosto` | Proyecto nuevo |
| `src/DataExtractor.App/DataExtractor.App.csproj` | `ProjectReference` al módulo | La vista consume sus contratos |
| `src/DataExtractor.App/MainWindow.xaml.cs` | Campo `_fichasCosto`, `NavItem` al final, atajo `Ctrl+7` (ampliar `D1..D6` a `D1..D7` en `NavegacionTeclado`) | Entrada y acceso por teclado |
| `src/DataExtractor.App/Assets/Icons.xaml` | Geometría `Icon.Nav.FichasCosto` | Icono del menú |
| `src/DataExtractor.App/Services/SelftestRecursos.cs:93` | `Items.Count: 7` → `8` y añadir el icono a la lista de claves | El selftest exige el número exacto |
| `ci/wpf-ui-smoke.ps1:453` | Añadir «FichasCosto» a `$navs` | El smoke valida los nombres |
| `src/DataExtractor.App/Services/SelftestContraste.cs:66-93` | Añadir `FichasCostoView` a la lista de vistas medidas | Hoy no cubre Dashboards; no repetir el hueco |
| `README.md`, `docs/FUNCIONAMIENTO.md`, `CHANGELOG.md` | Documentar el módulo | Convención del repositorio |

### Independencia respecto de Dashboards

La vista de Fichas de Costo no referencia `DashboardsView`, `SistemaPlantillas`, `ProveedorAnaliticoSql` ni `Core/Analytics`. Solo comparte el shell, los estilos globales de `App.xaml` (`BtnPrimario`, `BtnSecundario`, `Check`), el control `Icon` y `MainWindow.Notificar`.

## 2. Pantallas, modos y acciones

**Una sola vista** (`FichasCostoView`) con dos regiones: explorador (izquierda, colapsable) y área de trabajo.

| Elemento | Tipo | Contenido |
|---|---|---|
| Explorador de fichas | Vista | Lista con búsqueda incremental (`BusquedaIncrementalBox`), filtros por plantilla y estado, acciones Nueva, Duplicar, Archivar, Importar |
| Creación de ficha | Diálogo | Elegir plantilla (sistema/usuario), código y nombre; crea en `Borrador` |
| Datos generales | Pestaña del editor | Grupos de la sección 2.1 |
| Estructura de costos | Pestaña del editor | Editor tipo hoja de cálculo (sección 3) |
| Anexos | Pestaña del editor | Una pestaña interna por anexo con su propia cuadrícula |
| Auditoría y validaciones | Pestaña del editor | Incidencias agrupadas por severidad, detalle con la fórmula, bitácora del documento |
| Vista previa | Pestaña del editor | Documento de solo lectura paginado; botón Imprimir |
| Exportación | Acción | XLSX, CSV, documento de intercambio; abre `SaveFileDialog` |
| Modo Experto | Modo | Editor completo (todas las pestañas) |
| Modo Asistido | Modo | Asistente por pasos sobre la misma ficha (misión 007) |
| Modo Informe | Modo | Solo lectura con la narrativa del cálculo |

Guardar, Guardar como plantilla, Solicitar validación, Enviar a revisión, Aprobar, Archivar, Duplicar, Importar y Exportar son **acciones contextuales** de la barra superior, no pantallas. La identificación de la ficha activa (código, nombre, versión, estado, «cambios sin guardar») es permanente en esa barra, como la `CostSheetFichaIdBar` de ADNegocio.

### Datos generales (grupos)

| Grupo | Campos |
|---|---|
| Identificación | Código*, nombre comercial*, fecha, resolución de referencia (texto libre, «Res. 148/2023» por defecto como dato, no como validación) |
| Operación | Unidad de medida*, cantidad* (> 0), nivel de producción (porcentaje de capacidad derivado, solo lectura) |
| Financiera | Moneda (CUP, USD, EUR, MLC u otra), tasa de cambio, moneda destino, tipo, fecha y fuente de la tasa (texto) |
| Organización | Empresa, organismo, unión, modalidad (producción, servicios, comercialización) |
| Comercial | Cliente, categoría, tipo de costo, precio de venta sugerido |

`*` obligatorio para pasar a `ValidacionPendiente`.

## 3. Editor tipo hoja de cálculo

### Alternativas consideradas

| Alternativa | Valoración |
|---|---|
| `DataGrid` de WPF con columnas de plantilla y comportamiento propio | **Elegida.** Aporta edición, teclado, selección, copia, orden visual y virtualización. El pegado de rangos, el bloqueo de filas padre y los indicadores se implementan encima |
| Cuadrícula dibujada a mano (como `MatrizControlGrid`) | Rechazada para la primera versión: reproduce desde cero edición, accesibilidad y virtualización |
| Componente de terceros (grids comerciales) | Rechazada: dependencia nueva que exige ADR y licencia; el proyecto no tiene ese patrón |
| ListView/ItemsControl de plantillas | Rechazada: sin edición de celdas ni navegación de teclado |

### Columnas

N.º (calculado), Concepto, UM, Valor histórico, Total, Método, Base, Estado. Editables: Concepto, UM, Valor histórico, Total (fórmula o valor), Método, Base. Las filas con hijas muestran sus celdas de valor bloqueadas con la nota «se calcula por suma de hijas» salvo método `Fijo`.

### Comportamiento obligatorio

| Aspecto | Especificación |
|---|---|
| Selección | Una celda activa; extensión con Shift + flechas o arrastre; Ctrl + clic para celdas sueltas solo en modo lectura |
| Edición | Doble clic, Enter o F2; Enter o Tab confirman; Escape cancela; perder el foco confirma si cambió el valor |
| Teclado | Flechas mueven la celda activa; Home/End primera y última columna; Tab/Shift+Tab siguiente y anterior; Ctrl+Inicio primera fila; Alt+↑/↓ reordenar la fila |
| Copiar | Ctrl+C: selección como texto tabulado en cultura invariante, con la fórmula (no el resultado) cuando la celda la tiene |
| Pegar | Ctrl+V: texto tabulado desde el portapapeles rellena el rango desde la celda activa; cada celda pasa por la misma clasificación que la entrada manual (valor o fórmula); el pegado es una única operación deshacible |
| Redimensionar columnas | Arrastre del encabezado; doble clic ajusta al contenido |
| Persistencia de anchos | En `FichasCosto\config.json`, por usuario y equipo |
| Valor histórico frente a calculado | Distinción visual: el valor calculado en cursiva gris con icono `fx`; el histórico alineado a la derecha |
| Indicadores | Borde izquierdo por fila: crítico (rojo del tema), advertencia (ámbar del tema), sin incidencia (nada); informacion en la celda Estado |
| Jerarquía | Filas aplanadas con sangría por nivel; icono para contraer/expandir hijas |
| Recálculo controlado | Al confirmar una edición se programa un cálculo con retardo de 150 ms; el resultado anterior se marca «obsoleto» hasta que llega el nuevo |
| Deshacer/rehacer | Pila de operaciones de edición (incluida el pegado); no incluye cálculos |
| Accesibilidad | `AutomationProperties.Name` por celda («Total · Fila 4.1 Salarios»), fila con `Name` igual al concepto; foco visible; objetivos de 44 px en los botones |

## 4. MVVM y rendimiento

DataExtractor no usa ningún toolkit MVVM: `PlanRealViewModel.cs` define sus propios `RelayCommand` y `AsyncRelayCommand` (`:270, :280`). El módulo sigue ese patrón.

| Responsabilidad | View (`FichasCostoView.xaml` y code-behind) | ViewModel |
|---|---|---|
| Composición | Construye `GestorFichasCosto` en `Componer()` con instancias concretas | — |
| Presentación | Estilos, plantillas de celda, diálogo de archivo | — |
| Estado de la ficha activa | — | `FichaActiva`, `HashCargado`, `ResultadoActual`, `HayCambiosSinGuardar`, `EstadoDocumento` |
| Edición temporal | — | `FilaEditable` (copia editable de `FilaCosto` con `INotifyDataErrorInfo`); la ficha solo se actualiza al confirmar la celda |
| Comandos | — | `NuevaFichaCommand`, `GuardarCommand`, `CalcularCommand`, `DuplicarCommand`, `ArchivarCommand`, `ImportarCommand`, `ExportarCommand`, `CambiarEstadoCommand` |
| Cálculo | — | `CalcularAsync` ejecuta `Task.Run(() => motor.Calcular(...))` con `CancellationTokenSource` por operación; aplica el resultado en el `Dispatcher` |
| Guardado | — | Valida, llama `GuardarAsync` con el hash cargado; trata `ConflictoDeVersionException` mostrando aviso |
| Virtualización | `VirtualizingPanel.VirtualizationMode="Recycling"`, `EnableRowVirtualization` | La lista aplanada de filas es `ObservableCollection` |

Reglas de rendimiento para equipos modestos:

1. El motor nunca se ejecuta en el hilo de interfaz. Con el límite previsto (≤ 2 000 filas, ≤ 4 096 fórmulas) el cálculo dura milisegundos, pero se mantiene asíncrono para que la interfaz nunca se bloquee y sea cancelable.
2. Al cambiar de ficha o cerrar la vista se cancela el cálculo en curso.
3. Las operaciones de disco (guardar, importar, exportar) son asíncronas y muestran estado; nunca un cuadro de diálogo modal que bloquee el shell.
4. La lista aplanada se regenera solo cuando cambia la estructura o el orden, no en cada cálculo.

## 5. Diseño visual

Se conservan el tema Fluent nativo (`Application.Current.ThemeMode`, `Themes/ThemeManager.cs`) y las reglas que exigen los tests del repositorio: ningún color hexadecimal en `Views/*.xaml`, ningún emoji en XAML, la subcadena `Brush.` prohibida en vistas y `MainWindow`, y sin `WPF-UI`. Por tanto, la vista solo usa claves de recurso con `{DynamicResource}` o `SetResourceReference`.

| Elemento | Clave de recurso Fluent |
|---|---|
| Texto de celda | `TextFillColorPrimaryBrush` |
| Texto secundario (N.º, UM, valores calculados) | `TextFillColorSecondaryBrush` |
| Fondo de fila padre y de totales | `ControlFillColorSecondaryBrush` |
| Borde e indicador crítico | `SystemFillColorCriticalBrush` |
| Borde e indicador de advertencia | `SystemFillColorCautionBrush` |
| Fila seleccionada | `AccentFillColorSecondaryBrush`; texto `AccentTextFillColorPrimaryBrush` |
| Celda en edición | borde `AccentFillColorDefaultBrush` |
| Estado válido | `SystemFillColorSuccessBrush` |

Requisitos de legibilidad: importes alineados a la derecha con tabulación numérica (`TextAlignment="Right"` y una fuente monoespaciada para dígitos si está disponible), filas de totales en negrita con la jerarquía de secciones separada por un borde superior, errores siempre con texto además de color, y contraste AA medido por el selftest de contraste (que debe incluir la vista nueva).
