# Fichas de Costo — 08 · Fronteras con otros dominios y estrategia de pruebas

- **Estado:** Especificación (MISIÓN 002)
- **Decisión:** [ADR-FC-007 Independencia entre dominios](../decisions/ADR-FC-007-INDEPENDENCIA-DOMINIOS.md)

## 1. Fronteras

| Dominio | Relación con Fichas de Costo | Regla |
|---|---|---|
| Extracción de datos (Consultas, Vales) | Ninguna | El módulo no modifica consultas ni usa `ConsultaEjecutor`. Una futura importación desde el ERP sería una función de lectura diseñada aparte, con su propio contrato y su ADR |
| Plan vs Real | Ninguna | No comparte `DesviacionEngine`, `PlanVsRealUseCase`, `IRealDataSource` ni sus modelos |
| Motor contable (`Core/Contabilidad/*`, ramas 014/015, no en `main`) | Ninguna | Una ficha **no** es un asiento; sus resultados no se convierten en movimientos. Una integración futura requiere contrato y decisión separados |
| Dashboards / Inteligencia de Negocio | Unidirecional, futura | BI puede leer un `SnapshotFichaCosto` mediante `IProveedorSnapshotFichasCosto`; Fichas de Costo no conoce BI y funciona sin él |
| Shell (`MainWindow`, `AppState`) | Hospedaje y notificación | La vista se construye en el arranque sin SQL y sin tocar perfiles; en modo Demo muestra «sin datos» y no cifras ficticias |
| Sistema de plantillas de Dashboards | Ninguna | Las plantillas de ficha son un modelo propio; no se reutiliza `PlantillaDashboard` |

Contrato de lectura para BI: ver [05 · Contratos, sección 8](05_CONTRATOS_CSHARP.md). Datos normalizados: costo unitario, costo total, componentes, porcentajes, moneda, unidad de medida, fecha, versión, perfil y estado documental.

## 2. Sistema de pruebas

DataExtractor no usa ningún framework de pruebas: son tres consolas con `Program.cs`, funciones `Check*` y código de salida (`tests/README.md`). Fichas de Costo añade una cuarta consola con el mismo patrón: `tests/DataExtractor.FichasCosto.Tests/` (`net10.0`, referencia solo al módulo), ejecutable con `dotnet run --project tests/DataExtractor.FichasCosto.Tests -c Release`, sin base de datos y determinista. Las pruebas de interfaz se añaden al smoke UIA existente (`ci/wpf-ui-smoke.ps1`) cuando exista la vista.

Fixtures en `tests/DataExtractor.FichasCosto.Tests/Fixtures/`: la plantilla Reinicio, el fixture `FC-DEMO-243` de ADNegocio y los documentos de paridad, todos como archivos JSON.

## 3. Matriz por método de cálculo

| Caso | FIJO | FORMULA | PRORRATEO | COEFICIENTE | IMPORTAR_ANEXO | ANEXO |
|---|---|---|---|---|---|---|
| Entrada válida | Total = VH | Resultado de la expresión | (VH/ΣVHbase) × ΣTotalbase | coef × ΣTotalbase | Σ por prefijo | Σ según alcance |
| Valor ausente | Advertencia `DatosIncompletos`, total 0 marcado | — | Crítica | Crítica (coeficiente) | — | — |
| Base ausente | — | — | Crítica | Crítica | Crítica `AnexoInexistente` | Crítica |
| Base cero | — | — | Crítica `BaseProrrateoCero` | Total 0 válido | — | — |
| Sin coincidencia en anexo | — | — | — | — | Crítica `ClasificacionAnexoSinCoincidencia` | Crítica |
| Fila con hijas | VH propio | Se sustituye por suma de hijas | Se sustituye | Se sustituye | Se sustituye | Se sustituye |
| Negativo | Advertencia | Advertencia | Advertencia | Advertencia | Advertencia | Advertencia |
| Redondeo | 2 decimales | 2 decimales tras evaluar | División a 10, resultado a 2 | Producto exacto, 2 decimales | 2 decimales | 2 decimales |
| Trazabilidad | Método y valor | Método, fórmula, entradas | Base, coeficiente implícito | Base y coeficiente | Anexo y clasificación | Anexo y alcance |

## 4. Matriz de fórmulas

| Grupo | Casos |
|---|---|
| Operaciones básicas | `=10+20` → 30; `=10*20` → 200; `=(10+20)*2` → 60; `=1.1+2` → 3.1; `=2*3.5` → 7; unario `-`; precedencia `2+3*4` |
| Compuestas | `=REDONDEO((ref(a)+ref(b))*0.14; 2)`; `=SI(x>0; x/y; 0)`; `^` con exponente negativo |
| Referencias | `ref`/`vh` a fila existente; a fila bloqueada (propaga); `HIJOS`; `GET_FILA_DATO` |
| Dependencias | Cadena de tres filas; referencia hacia una fila de otra sección; cambio de origen actualiza dependientes |
| Ciclos | Ciclo directo; ciclo de longitud tres; el resto de la ficha se calcula y la ficha no es válida |
| Errores | Función no registrada; paréntesis sin cerrar; `PARAM` inexistente; longitud y profundidad excedidas |
| División por cero | En fórmula y en `Prorrateo` |
| Anexos | `ANEXO`, `TOTAL_ANEXO`, `SUM_ANEXO` exacta frente a prefijo, `GET_ANEXO_DATO`, `GET_ANEXO_FILA_DATO` con índice fuera de rango |
| Límites numéricos | Valor máximo de `decimal` más uno → `DesbordamientoDecimal`; 28 dígitos; escala 10⁻²⁸ |

## 5. Matriz de precisión

Cada caso se comprueba con `decimal` y se documenta el resultado que daría `double` como contraste.

| Caso | `double` (referencia) | `decimal` (esperado) |
|---|---|---|
| `0.1 + 0.2` | 0.30000000000000004 | 0.3 |
| Sumar 0,01 diez mil veces | Acumula error en el último dígito | 100,00 exacto |
| `1.005` redondeado a 2 | 1,00 (el valor binario es 1,004999…) | 1,01 con `AwayFromZero` |
| `2.345` y `−2.345` a 2 | Depende del valor binario | 2,35 y −2,35 con `AwayFromZero`; 2,34 y −2,34 con `ToEven` |
| `(1 ÷ 3) × 3` | 1,0000000000000002 | 0,9999999999 con escala interna 10 (diferencia documentada) |
| 1 418 319,20 × 0,14 | Posible error en el último céntimo | 198 564,688 → 198 564,69 |

## 6. Matriz documental

| Operación | Comprobaciones |
|---|---|
| Guardar y recuperar | El documento leído es idéntico al guardado (hash y valores); archivo temporal eliminado; respaldo creado |
| Duplicar | Nuevo `IdFicha`, mismos valores, referencias internas reescritas a los nuevos `Guid` |
| Versionar | `VersionDocumento` aumenta; la versión cerrada queda en el historial y es inmutable |
| Importar | Válido crea ficha nueva; esquema futuro se rechaza; corrupto se aparta; claves prohibidas se rechazan; ADNegocio se convierte con informe |
| Exportar | El archivo de intercambio vuelve a importar sin pérdidas |
| Migrar | Esquema 1 → 2 conserva campos desconocidos en `Extensiones` |
| Recuperar corrupción | Archivo renombrado `.invalido`; restauración desde respaldo o historial |
| Conflicto | Dos guardados sobre la misma versión: el segundo recibe `ConflictoDeVersionException` |

## 7. Matriz de paridad con ADNegocio

Valores de referencia tomados del archivo de pruebas de ADNegocio `src/__tests__/lib/cost-engine-formulas.test.ts`, con la plantilla Reinicio y el Anexo I `{harina: 2 × 25, diésel: 3 × 10}`. No se ejecutaron en la MISIÓN 001; se identifican como «test existente» para que la MISIÓN 003 los verifique antes de usarlos como referencia.

| N.º | Entrada | Fórmula o método | Resultado esperado | Referencia | Tolerancia | Estado |
|---|---|---|---|---|---|---|
| P-01 | Fila `8.2` | `=10+20` | 30 | Test existente | Exacta | Pendiente de verificación |
| P-02 | Fila `8.2` | `=10*20` | 200 | Test existente | Exacta | Pendiente |
| P-03 | Fila `8.2` | `=(10+20)*2` | 60 | Test existente | Exacta | Pendiente |
| P-04 | Fila `8.2` | `=1.1+2` | 3.1 | Test existente | Exacta | Pendiente |
| P-05 | `8.1`=100, `9`=50, fila `8.2` | `=ref(8.1)+ref(9)` | 150 | Test existente | Exacta | Pendiente |
| P-06 | `8.1`=40, fila `8.2` | `=vh(8.1)*2` | 80 | Test existente | Exacta | Pendiente |
| P-07 | Fila `8.2` | `=TOTAL_ANEXO(I)` | 80 | Test existente | Exacta | Pendiente |
| P-08 | Fila `8.2` | `=SUM_ANEXO(I; "1.1.1")` | 50 | Test existente | Exacta | Pendiente |
| P-09 | Fila `8.2` | `=GET_ANEXO_DATO(I; "1.1.1"; "price")` | 25 | Test existente | Exacta | Pendiente |
| P-10 | Fila `1.1` | `ImportarAnexo`, base Anexo I | 50 | Test existente | Exacta | Pendiente |
| P-11 | `8.1`=10 y =33, fila `8.2` | `=vh(8.1)*2` | 20 y 66 | Test existente | Exacta | Pendiente |
| P-12 | Anexo I con norma 10 | `=TOTAL_ANEXO(I)` | 280 | Test existente | Exacta | Pendiente |
| P-13 | `8.1`=123,45, `Fijo` | — | VH 123,45 y total 123,45 | Test existente | Exacta | Pendiente |
| P-14 | `8.1`=5, `FormulaVH` `=10+10` | — | VH calculado 20; histórico sin cambiar | Test existente | Exacta | Pendiente |
| P-15 | Plantilla Reinicio completa con anexos I–V poblados | — | Totales de cada sección | **No disponible** | 0,01 | **Pendiente: falta referencia** |
| P-16 | `Prorrateo` con base histórica cero | — | ADNegocio: 0 con aviso; nuevo motor: crítica | Auditoría MISIÓN 001 | No aplica (cambio intencional) | Documentado |
| P-17 | Fila con error de fórmula | — | ADNegocio: 0; nuevo motor: bloqueado | Auditoría MISIÓN 001 | No aplica (cambio intencional) | Documentado |
| P-18 | `FC-DEMO-243.json` | Prorrateo, ImportarAnexo, Coeficiente 0,20 | Totales | **No disponible** | 0,01 | **Pendiente: falta referencia** |

Las diferencias P-16 y P-17 son correcciones deliberadas de defectos de ADNegocio y no se consideran fallos de paridad.

### Información que debe aportar el propietario

Para cerrar P-15 y P-18 hacen falta los resultados calculados por ADNegocio para esos documentos (exportados desde la aplicación o por su suite). Sin ellos, la paridad se limita a P-01…P-14.

## 8. Pruebas de interfaz (cuando exista la vista)

Edición y teclado (flechas, Tab, Enter, Escape, F2), copiar y pegar TSV, validación en línea, cambio de tema en caliente, escalado DPI 100/150/200 %, accesibilidad UIA, resoluciones 1024×720 (la del runner de CI) y 1920×1080, contraste AA con el selftest.

## 9. Regresión

Actualizar y mantener en verde `SelftestRecursos` (8 elementos de navegación), `ci/wpf-ui-smoke.ps1`, `DataExtractor.Platform.Tests`, `DataExtractor.Tests` y `DataExtractor.SqlValidation`. Comprobar que ninguna operación del módulo abre una conexión SQL: la prueba consiste en que el ensamblado del módulo no referencia `Microsoft.Data.SqlClient` ni `DataExtractor.Core`.
