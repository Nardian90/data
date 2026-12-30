# Pruebas automatizadas (`tests/`)

Suite de integración de la capa Core de DataExtractor (`tests/DataExtractor.Tests`): **52 comprobaciones en 13 bloques (T1–T13)** contra la base de análisis restaurada, usando el mismo `ValesRepository`, `SqlQueries` y `Exporters` que la aplicación WPF. Metodología y alcance: [../docs/VALIDACION_SQL.md](../docs/VALIDACION_SQL.md).

## 1. Configurar la cadena de conexión (obligatorio)

La cadena de conexión **nunca se versiona**. Defina la variable de entorno `DATAEXTRACTOR_TEST_CS`:

```bash
# Windows (PowerShell)
$env:DATAEXTRACTOR_TEST_CS = "Server=.\SQLEXPRESS;Database=PacoCabrera_ANALISIS;Integrated Security=true;Encrypt=true;TrustServerCertificate=true"

# Linux/macOS (bash)
export DATAEXTRACTOR_TEST_CS="Server=127.0.0.1,1433;Database=PacoCabrera_ANALISIS;User Id=<usuario>;Password=<contraseña>;Encrypt=true;TrustServerCertificate=true"
```

Sin la variable, la suite aborta inmediatamente con instrucciones (código de salida 2) y no toca la base.

## 2. Oráculo local (opcional, comprobaciones exactas)

Las comprobaciones exactas (T3, T5, T6, T10) comparan contra valores de referencia de **su** base:

```bash
cp tests/DataExtractor.Tests/oracle.example.json tests/DataExtractor.Tests/oracle.local.json
# edite oracle.local.json con los valores de referencia de su base
```

- Los campos rellenos activan la comparación exacta; los `null`, la estructural.
- `oracle.local.json` está **excluido por `.gitignore`**: contiene cifras reales del negocio (precaución nº 3 de [../docs/SEGURIDAD.md](../docs/SEGURIDAD.md)).

## 3. Ejecutar

```bash
dotnet run --project tests/DataExtractor.Tests -c Release
```

Resultado: `RESULTADO: N OK · M FALLOS` y código de salida 0 (todo OK) o 1 (algún fallo).

## 4. Qué cubre cada bloque

T1 conexión/motor · T2 esquema (19 tablas) · T3 rango histórico · T4 catálogos · T5 MODO A completo · T6 último día incluido · T7 paginación · T8 filtros (dinámicos) · T9 regla de signos · T10 MODO B y comparación · T11 exportaciones CSV/XLSX en flujo · T12 cancelación · T13 la base no se modifica.

## 5. Limitaciones conocidas

- Requiere la base `PacoCabrera_ANALISIS` restaurada y accesible ([../docs/RESTAURACION_BASE.md](../docs/RESTAURACION_BASE.md)); sin base de datos, la suite no puede ejecutarse (no se simulan resultados).
- La suite prueba la **capa de datos y la lógica**; la interfaz gráfica se valida aparte, abriendo la aplicación en Windows.
- Los archivos temporales de exportación (`test_export.*`) se generan en la carpeta `bin/` (ignorada por Git) y se eliminan al terminar.

## 5. Suite de validación SQL de las 8 consultas (`tests/DataExtractor.SqlValidation`)

MISIÓN 011: valida las 8 consultas integradas del módulo **Consultas** contra la base real (SQL Server 2019→2022, restaurada como `PacoCabrera`), usando el MISMO código de acceso a datos que la aplicación (`ConsultaRegistro` + `ConsultaEjecutor` de Core). El «SQL directo» de referencia se ejecuta con `SqlCommand` en bruto — no existe un segundo motor de consultas.

```bash
export DATAEXTRACTOR_TEST_CS="Server=127.0.0.1,1433;Database=PacoCabrera;User Id=<ro>;Password=…;Encrypt=true;TrustServerCertificate=true"
# opcional: login SIN permisos para la fase de errores
export DATAEXTRACTOR_NOPERM_CS="Server=127.0.0.1,1433;Database=PacoCabrera;User Id=<noperm>;Password=…;Encrypt=true;TrustServerCertificate=true"

dotnet run --project tests/DataExtractor.SqlValidation -c Release -- [fase]
# fases: estructura | ejecucion | comparacion | filtros | paginacion [id] |
#        exportacion | errores | rendimiento | kpi | catalogos | plantillas
#        (sin fase = todo)
```

Qué valida cada fase: **estructura** (objeto, tipo Vista/Tabla, SELECT/WHERE/ORDER BY resuelven, parámetros declarados, orden determinista) · **ejecucion** (las 8 consultan de verdad) · **comparacion** (celda a celda vs SQL directo, TotalFilas vs COUNT) · **filtros** (vacío, uno, combinados, límites de fecha con referencia `CAST(col AS date)`, inexistentes, caracteres especiales, tipos incorrectos) · **paginacion** (recorrido completo multiset contra el directo, última página parcial, fuera de rango, tamaños 50/200/1000, navegación 3→1→3) · **exportacion** (`LeerEnFlujoAsync` + CSV reledo con parser de campos multilínea) · **errores** (servidor/base/usuario/contraseña/permisos/cancelación, sin fuga de credenciales) · **rendimiento** (SQL vs app, GC, tamaño de página).

Evidencia de la misión 011: `artifacts/evidencias/011/` (incluye la corrida «as-implemented» con los defectos D-011-1/D-011-2 reproducidos).

## 6. Fases de la MISIÓN 012 (`kpi`, `catalogos`, `plantillas`)

- `kpi` — los agregados del proveedor analítico (ventas 900, salarios 50*,
  matriz 700–731, saldo 731, nominales 800–900, drill-down) contrastados
  **celda a celda** con SQL directo en varios ejercicios, incluida la
  distinción cero real / sin registros / sin información disponible.
- `catalogos` — catálogos poblados desde SQL Server (ejercicios, cuentas por
  prefijo desde `con_cuenta`, subelementos, valores distintos), whitelist de
  seguridad y cancelación.
- `plantillas` — sistema de plantillas: carga, protección del sistema,
  duplicar, renombrar, añadir/ocultar widgets, JSON dañado, validación de
  referencias y cuadrícula, exportación/importación sin SQL ni credenciales,
  eliminación. Usa un directorio temporal aislado (no toca el perfil real).

## 7. Fases de la MISIÓN 013 (`filtrosdash`, `busqueda`, `configuracion`, `exportacionwidget`)

- `filtrosdash` — filtros dimensionales globales (centro de costo, moneda)
  contrastados con SQL directo en todas las consultas del proveedor;
  filtro vacío ≡ sin filtro; multi-selección IN parametrizada; drill-down
  conserva el contexto; cancelación.
- `busqueda` — búsqueda incremental SQL: prefijo, límite con total real,
  sin duplicados, sin resultados, por código y por descripción,
  subelementos, cancelación. (El debounce es UI: se valida por compilación y
  el contrato SQL por esta fase.)
- `configuracion` — esquema v2 de plantillas: persistencia de umbrales,
  herencia y contexto; migración v1→v2 con una plantilla legada literal;
  validaciones; clonado; sistema intacto.
- `exportacionwidget` — contrato CSV RFC 4180 de widgets: BOM, CRLF,
  contexto, cabeceras, decimales invariantes (aislados de la cultura es-ES),
  celdas exactas vs SQL, escape de comillas/separador/saltos, re-lectura
  sin pérdida.

## 8. Fases de la MISIÓN 014 (`motor`, `sintetico`)

- `motor` — Pruebas A–F de la misión §10 contra SQL directo: carga del modelo
  (una consulta), cobertura exacta del agregado, cuenta 900·2022 con signo,
  reales a 2022/09 (cierres+ordinarios), jerarquía 700/725/731 virtual sin
  doble contabilización, memorándum (2022 cumple · 2026/11 incumple), cuadre
  individual 710–799, inicio histórico variable, clasificación por
  nomenclador, KPI componente.
- `sintetico` — motor con datos fabricados (sin SQL): conservación de signos,
  exclusión del cierre, jerarquía y niveles configurables, inicio 2027,
  tolerancias y estados, cuadre individual, capas empresarial/oficial,
  persistencia del catálogo.

## 9. Fase de la MISIÓN 015 (`auditoria015`) y bloque sintético `015-*`

- `auditoria015` (SqlValidation, requiere `DATAEXTRACTOR_TEST_CS`, solo
  lectura) — validación INDEPENDIENTE del motor: cada resultado del sistema se
  compara con SQL directo escrito aparte sobre `dbo.AsaldoCtacentro`:
  - **A** cuentas reales a 9 fechas (valor, cierres anteriores y ordinarios);
  - **B** nominales con signo conservado y cierre excluido (900 · 2022 =
    −175 931 098,07; con el cierre daría 0,00);
  - **C** inicio histórico configurable 2019 / 2022 / 2027 (cuenta 470 a
    2023/09: tres cierres distintos) y restauración al inicio de los datos;
  - **D** jerarquía: total del árbol ≡ Σ de la vista, movimientos ≡ modelo,
    `646` padre y hoja, semántica hoja/prefijo de `6991   1` y `6992   1`;
  - **E** cuadre individual 710–799 a 2026/11 ≡ SQL (incumplen 725 y 731);
  - **F** memorándum al corte 2026/11 (−1 357,08) y año cerrado 2022 (0,00);
  - widgets de la 012 ≡ motor y ≡ SQL (ventas-900, saldo-731, control-700-731);
  - filtro «sin centro de costo» ≡ SQL `IS NULL`; comodines de LIKE
    neutralizados; texto con SQL en los buscadores sin efecto;
  - **G** catálogo sobre archivos reales (crear, versionar, duplicar,
    eliminar recuperable, esquema futuro conservado);
  - medición de rendimiento (carga, jerarquía, componentes).
  La línea final de esta fase se etiqueta `RESULTADO MISIÓN 015 [auditoria015]`.
- Bloque `015-*` (Platform.Tests, sin SQL): jerarquía padre+hoja, prefijo
  vacío, selector exacto, series, frecuencia anual, operando sin datos, KPI
  sin datos, memorándum a un corte, catálogo (copias de sistema, versionado,
  prefijos e Id seguros, eliminación recuperable, archivos ignorados,
  escritura atómica), clasificador empresarial con régimen, estructura del
  nomenclador (242/266, sin duplicados, sin tokens del OCR), filtro por
  centros y escape de LIKE.

## 10. MISIÓN 015.1 (cierre de auditoría)

- Bloque `015.1-*` (Platform.Tests, sin SQL): matriz de dictámenes por estado del período, los 12
  escenarios sintéticos de la misión (abierto/cerrado/sin definir dentro y fuera de tolerancia,
  datos insuficientes, control anual fuera de su período, diciembre con ejercicio abierto,
  ejercicio cerrado, dos entidades con estados distintos, reinicio y recuperación, archivo dañado
  o de versión futura), invariancia de importes y registros ante el estado, almacén de
  configuración por entidad/ejercicio/mes con cierre anual e identificador estable del perfil,
  predicado SQL de la regla 5.1 y conciliación del nomenclador (subcuentas de 421–424, descripción
  280–289, tres regímenes alcanzables).
- Pruebas añadidas a la fase `auditoria015` (SqlValidation):
  - **I** regla 5.1 a tres bandas (SQL independiente con CTE + CASE ≡ `SaldoAcumulado731Async`
    ≡ `MotorSaldos.SaldoReal`): 6 fechas × sin filtro / moneda / centro / «sin centro», con
    cierres, ordinarios, saldo y nº de registros; el inicio histórico no cambia con los filtros;
  - **J** detalle reconciliado de cuentas reales (470, 520, 630, 690, 731 a tres fechas y con
    inicio configurado): Σ cierres anteriores + Σ ordinarios = saldo del motor, total de registros
    ≡ referencia independiente, paginación completa, tipo/año/período coherentes; nominal 900·2022
    y detalle del widget `saldo-731`;
  - **K** registros descartados contados por registro (origen sintético `VALUES`: 9 registros en
    8 grupos);
  - **L** estado del período sobre la base real (725, 731 y memorándum a 2026/11 con Abierto /
    Cerrado / Sin definir: mismas cifras, dictamen distinto; 2022/12 declarado abierto sigue
    provisional).
  Las referencias se clasifican en C# o con una formulación distinta de la del método verificado.

