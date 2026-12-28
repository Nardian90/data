# INFORME MISIÓN 011 — VALIDACIÓN SQL REAL DE DATAEXTRACTOR

**DataExtractor — módulo Consultas (8 consultas integradas) contra la base real `PacoCabrera`**

- **Fecha:** 2026-12-28 · **Rama:** `feat/wpf-fluent-net10` (PR #7, sin merge) · **Base:** `df68834` → **HEAD final:** este informe
- **Veredicto: MISIÓN 011 — COMPLETADA.** Las ocho consultas fueron ejecutadas contra SQL Server real, comparadas celda a celda con SQL directo, sus filtros/paginación/exportación comprobados y dos defectos P0/P1 corregidos con evidencia reproducible. Suite nueva: **303 OK · 0 FALLOS** · regresión íntegra: T1–T13 **52 OK · 0 FALLOS** y plataforma **213 OK · 0 FALLOS**.

---

## 1. Estado inicial del repositorio

| Comprobación | Resultado |
|---|---|
| Rama correcta | ✅ `feat/wpf-fluent-net10` (clone limpio; el entorno Z.ai se había reciclado parcialmente y el clon anterior no existía) |
| HEAD remoto real | ✅ `df68834` (el anticipado por la misión) — clonado en ese punto exacto |
| HEAD local = remoto | ✅ `df68834` sincronizado; árbol de trabajo limpio, sin modificaciones ajenas pendientes |
| `main` | ✅ No tocado (PR #7 sigue abierto) |
| Informe MISIÓN 010 | ✅ Leído: D-009-1 y D-009-2 CORREGIDOS, smoke 105 OK · 0 FAIL, matriz completa |
| Ocho consultas y mecanismo de conexión | ✅ Revisados antes de tocar nada (§6): `ConsultaRegistro`/`ConsultaDefinicion` (8 SQL fijos) + `ConsultaEjecutor` (TDS directo con `Microsoft.Data.SqlClient` 6.1.1) |
| Pruebas existentes | ✅ Identificadas para no duplicar: suite T1–T13 (MODO A, vales) y Platform structural (S/U) — la nueva suite 011 cubre exclusivamente las 8 consultas del módulo Consultas |

## 2. HEAD inicial y final

- **Inicial:** `df68834` (verificado contra `origin/feat/wpf-fluent-net10`).
- **Final:** el commit de esta misión (informe + correcciones + suite `tests/DataExtractor.SqlValidation` + evidencias `artifacts/evidencias/011/`).

## 3. Entorno utilizado (Z.ai)

| Recurso | Valor real medido |
|---|---|
| SO | Debian GNU/Linux 13 (trixie), PID 1 = tini (sin systemd) |
| CPU / RAM | 2 núcleos · 3,9 GB (3,4 GB disponibles) |
| Disco | 9,9 GB raíz; ~3,3 GB libres al momento de restaurar |
| Docker | ❌ No disponible (sin `docker`) |
| Privilegios | Usuario `z` sin sudo (sin root) |
| .NET SDK | 10.0.405 reinstalado en modo usuario (`dotnet --version` = 10.0.405) |
| Red de SQL Server | **Solo 127.0.0.1:1433** (`mssql.conf network.ipaddress = 127.0.0.1`); sin exposición pública |

## 4. Viabilidad de Z.ai para ejecutar SQL Server

**Conclusión: VIABLE — sin Docker y sin root**, mediante una técnica reproducible en 4 pasos:

1. **Descarga** del `.deb` oficial `mssql-server_16.0.4335.5-4` del repositorio Ubuntu 22.04 de Microsoft (292 MB).
2. **Extracción sin instalación**: `dpkg-deb -x` a un directorio del usuario (1,3 GB; no se ejecuta ningún postinst).
3. **Rutas absolutas**: el binario `sqlservr` exige `/opt/mssql` y `/var/opt/mssql`; sin root se recrearon con **user namespaces** (`unshare -Ur -m`): `tmpfs` sobre `/opt` y `/var/opt` (permitido en este kernel 5.10) + `mount --rbind` de los directorios reales — replicando el layout exacto del contenedor Docker oficial, que también arranca `sqlservr` sin privilegios de root.
4. **Librerías**: solo 3 SONAME ausentes en Debian 13 (`libldap-2.5.so.0`, `liblber-2.5.so.0`, `libsss_nss_idmap.so.0`) resueltas extrayendo `libldap-2.5-0` (bookworm) y `libsss-nss-idmap0` (trixie) + `LD_LIBRARY_PATH`. Tras esto, `ldd` reporta 0 dependencias faltantes.

Instancia: **SQL Server 2022 Developer Edition 16.0.4335.5 (X64)**, memoria limitada a 1600 MB (`memory.memorylimitmb`), EULA aceptado, instancia efímera exclusiva de la misión con datos en directorio del usuario. La elección de 2022 es deliberada: el backup proviene de **SQL Server 2019** y la documentación del proyecto (`docs/RESTAURACION_BASE.md`) valida expresamente «restaurable en 2019 o 2022»; además la entrega original (Misión 002) certificó su suite contra 2022.

## 5. Procedimiento de descarga y restauración

| Paso | Resultado |
|---|---|
| Enlace de Google Drive | ✅ Accesible; página de advertencia de análisis de virus (archivo grande) resuelta con el token de confirmación |
| Descarga | ✅ 343.496.193 bytes en 8,5 s (ZIP) → contiene `PacoCabrera_backup_2026_12_07_220009_8034473.bak` (1.027.694.080 bytes ≈ 980 MB) |
| Integridad | ✅ `unzip -t` OK; **SHA-256 = `ceb5bd64f2ad269842d5663446327bd236d0c1e4d81c84f01da844dcb45558ff`** — **idéntico al documentado** en `docs/RESTAURACION_BASE.md` |
| Formato | ✅ `RESTORE VERIFYONLY` → OK; MTF con firma `TAPE` y `Microsoft SQL Server` legible en cabecera |
| `RESTORE HEADERONLY` | ✅ DatabaseName **PacoCabrera** (nombre original), SoftwareVersion **15.0.4430** (SQL Server 2019, exactamente lo documentado), BackupType 1 (completo), Compressed 0, RecoveryModel SIMPLE, ServerName `srvst`, collation `SQL_Latin1_General_Pref_CP850_CI_AS`, CompatibilityLevel 150, BackupFinishDate 2026-12-07 22:02:31, sin checksums |
| `RESTORE FILELISTONLY` | ✅ Archivos lógicos **`METUNAS`** (datos, 1.025.900.544 B) y **`METUNAS_log`** (log, 851.968 B) — detectados, no asumidos |
| Restauración | ✅ `RESTORE DATABASE [PacoCabrera] ... WITH MOVE 'METUNAS' → /var/opt/mssql/data/PacoCabrera.mdf, MOVE 'METUNAS_log' → ..._log.ldf, RECOVERY` — **2,2 s** (motor SQL real; el `.bak` original no se modifica en ningún paso) |
| Estado final | ✅ `PacoCabrera` **ONLINE**, collation `SQL_Latin1_General_Pref_CP850_CI_AS` |

> Nota de diseño: la base se restauró con su **nombre original `PacoCabrera`** porque 5 de las 8 consultas calificaban `[PacoCabrera].[dbo].…` a la base por su nombre. Antes de restaurar se reprodujo el escenario contrario como evidencia (conectado a `master`): la consulta 2 falla con **Error 208 «Invalid object name 'PacoCabrera.dbo.AactaConcProducc'»** — es el comportamiento actual si la base se restaura bajo otro nombre (p. ej. `PacoCabrera_ANALISIS` como sugiere la documentación). Esto motivó la normalización a nombres de 2 partes (§17, corrección 3).

## 6. Versión de SQL Server

- **Motor que CREÓ el backup:** SQL Server 2019 (15.0.4430) — por metadatos del propio backup (HEADERONLY).
- **Motor de validación:** SQL Server 2022 Developer 16.0.4335.5 (RTM-CU28-GDR) — restauración de 2019→2022 soportada y documentada por el proyecto.

## 7. Inventario técnico de la base restaurada

| Objeto | Valor |
|---|---|
| Estado / nombre | ONLINE · `PacoCabrera` · 981 MB |
| Tablas de usuario | **1429** (coincide exactamente con lo documentado) |
| Vistas | **187** (coincide) |
| Procedimientos / funciones / índices | 1.936 / 106 / 2.317 |
| Usuarios de base | 82 |

**Los 8 objetos de las consultas existen — los ocho son VISTAS** (no tablas):

| Consulta | Objeto | Tipo real | Columnas | Dependencias (resumen) |
|---|---|---|---|---|
| 1 saldocuentacentro | dbo.AsaldoCtacentro | VIEW | 15 | → AsaldoCtacentro2/3 |
| 2 actaconcproducc | dbo.AactaConcProducc | VIEW | 25 | → ADispon4/6, cos_aperturasub, gen_*, inv_* |
| 3 invgastoccosto | dbo.AInvGastoCCosto | VIEW | 24 | → AInvGastoCCostoAlmacen/Custodio |
| 4 afzas80000 | dbo.Afzas80000 | VIEW | 22 | → AFzasEdicion80000, AfzasNoEdicion80000 |
| 5 ventas | dbo.Aventas | VIEW | 27 | → Fac_* (facturación), inv_*, gen_* |
| 6 disponibilidad | dbo.ADisponta | VIEW | 14 | → ADispon2ta/5Fta/7PFta, inv_existencia* |
| 7 compras | dbo.Acompras | VIEW | 24 | → fin_oblig*, con_cuenta, inv_*, gen_* |
| 8 nontodoadeudocuenta | dbo.AnonTodoADconCuenta | VIEW | 19 | → AnomBonTodoAD, AnomCPagoTodoAD, Anom* |

Además existen las 19 tablas Versat del MODO A (validadas por la suite T2: 19/19) y la vista MODO B `AInvGastoCCostoAlmacen`. **Ningún objeto requerido falta.**

## 8. Usuario y permisos de prueba (sin exponer credenciales)

| Cuenta | Rol en la misión | Permisos |
|---|---|---|
| `sa` (instancia efímera) | Solo restauración/inventario | No usado por DataExtractor |
| `dataextractor_ro` | **Conexión de DataExtractor para TODA la validación** | `GRANT SELECT` exclusivamente en las 8 vistas + 19 tablas Versat + vista MODO B + `VIEW DEFINITION`; sin roles (`sysadmin=0`, `db_datareader=0`); verificado: SELECT ✓ (87.142 filas), UPDATE denegado (error 229), DDL denegado (error 262) |
| `dataextractor_noperm` | Fase de errores | `CONNECT` sin grants de SELECT |

Contraseñas generadas aleatoriamente, guardadas con `chmod 600` en `work/sqlserver/instance/.../secrets/` **fuera del repositorio**; nunca impresas en logs ni commiteadas (auditoría: `grep` de `Password=` sobre los 19 archivos de evidencia → limpio).

## 9. Resultado individual de las ocho consultas (ANTES de corregir)

Ejecutadas **tal como estaban implementadas** (evidencia `artifacts/evidencias/011/asis_*.txt`):

| Consulta | Resultado as-implemented |
|---|---|
| 1–8 (las ocho) | ❌ **Error 137** «Must declare the scalar variable» al consultar SIN filtros (el ejecutor no declara parámetros no fijados por el usuario) — y con esquema corregido emergería el **error 207** «Invalid column name»: las definiciones referenciaban **columnas inventadas** que no existen en ninguna vista real |
| Estructural (52 FALLAS) | Todas las definiciones declaraban columnas inexistentes (p. ej. `CentroCosto`, `Periodo` en AsaldoCtacentro; `NumeroVenta`, `Cliente` en Aventas; `Adeudo`, `Estado` en AnonTodoADconCuenta…) y `TipoOrigen="Tabla"` cuando los 8 objetos son vistas |

**Clasificación antes de corregir: 8/8 FALLIDAS.** La causa raíz es concluyente: las definiciones se escribieron contra un esquema **hipotético** sin ejecutarlas nunca contra la base real (las columnas reales son p. ej. `C Costo`, `Desc Producto`, `Importe CUP`, `NumCons`, `A Cobrar`… con espacios y nombres del ERP Versat).

## 10. Comparación directa SQL Server vs DataExtractor (DESPUÉS de corregir)

Método: cada consulta se ejecuta (a) con `SqlCommand` directo (referencia) y (b) con el **código real de la app** (`ConsultaEjecutor.EjecutarAsync` — mismo Core que la app WPF); comparación **celda a celda con tipos exactos** (decimal con escala completa, DateTime, NULL, cadenas ordinales) en las 3 primeras páginas de cada consulta, más `TotalFilas` vs `COUNT` directo, más recorrido completo del multiset con hashes de fila (paginación §11).

**Resultado: 32/32 comprobaciones idénticas — ninguna divergencia de valores, tipos, columnas, orden, decimales, fechas ni NULL.** Evidencia: `suite_011_comparacion.txt`.

## 11. Validación de filtros

Por cada campo filtrable de cada consulta (29 campos): filtro vacío (referencia), filtro con **valor real muestreado de los datos** (comparado contra COUNT directo con el mismo predicado), valor inexistente (0 filas, sin error), caracteres especiales (`%ñ_'"[]`), tipo incorrecto en filtros numéricos (degradación controlada por `TRY_CONVERT`, sin excepción), filtros combinados (≤ filas que sin filtro) y **límites de fecha con referencia independiente**: rango de 1 día ≡ `CAST(col AS date) = @d` y rango de 2 días ≡ `CAST(col AS date) BETWEEN` (el último día entra completo por el límite superior exclusivo `fecha < DATEADD(day, 1, @Fin)`).

**Resultado: 106 OK · 0 FALLOS.** Evidencia: `suite_011_filtros.txt`. Observaciones de datos (no defectos): `ADisponta` y `AnonTodoADconCuenta` **no tienen columna de fecha** (las definiciones corregidas ya no ofrecen filtro temporal y lo documentan); el filtro LIKE trata `%`/`_` del usuario como comodines (semántica heredada del MODO A, documentada).

## 12. Validación de paginación

Por cada consulta: **recorrido completo** de todas las páginas (200/página en vistas ≤10k filas; 5000/página en las grandes para no penalizar el recorrido con cientos de páginas profundas de OFFSET), verificando (a) filas recorridas = total exacto, (b) **multiset idéntico al SQL directo** (hash por fila ordenado), (c) última página parcial exacta, (d) página fuera de rango → 0 filas sin error, (e) cambio de tamaño 50/200/1000, (f) navegación 3→1→3 estable.

**Resultado: 8/8 consultas sin duplicados ni omisiones** (52 OK · 0 FALLOS). El `ORDER BY` de las definiciones corregidas cubre **todas** las columnas de salida (orden total determinista) — verificado por la fase estructura. Nota de datos: las vistas contienen filas con contenido **exactamente idéntico** (duplicidad en los DATOS del ERP: p. ej. 1.290 en AsaldoCtacentro, 14 en AnonTodoADconCuenta) — el multiset contra el directo demuestra que la paginación las entrega todas sin perder ninguna. Evidencia: `suite_011_paginacion_*.txt` (8 archivos).

## 13. Validación de exportación

Usa el **mismo Core que la app** (`ConsultaEjecutor.LeerEnFlujoAsync`, en flujo, sin materializar la página) y reescribe el CSV con la MISMA lógica de la vista (separador `;`, comillas dobles, BOM UTF-8). El archivo se **relee** con un parser de estados (soporta campos multilínea) y se compara celda a celda con el conjunto original.

**Resultado: 16 OK · 0 FALLOS** — encabezados exactos, 100 % de las filas, decimales y fechas conservados con exactitud, NULL como vacío, caracteres especiales y **saltos de línea dentro de campos** (12 filas de Aventas los contienen) correctamente entrecomillados y recuperados. Evidencia: `suite_011_exportacion.txt`.

## 14. Pruebas de conexión y errores

| Escenario | Resultado |
|---|---|
| Servidor incorrecto (puerto sin escucha, `Connect Timeout=4`) | ✅ Error claro en 3,6 s; **sin credenciales en el mensaje** |
| Base inexistente | ✅ «Cannot open database "PacoCabrera_NO_EXISTE"…» |
| Usuario incorrecto / contraseña incorrecta | ✅ Error 18456 claro; sin credenciales en el mensaje |
| Usuario sin permisos (CONNECT sin SELECT) | ✅ SELECT denegado con error 229 claro |
| Cancelación de consulta (`CancellationToken`) | ✅ `OperationCanceledException` propagada y tratada por la app |
| Campos de conexión de la UI | ✅ Coherentes (servidor, base, autenticación Windows/SQL) — no se cambió el diseño, tal como exige la misión |

**Resultado: 9 OK · 0 FALLOS.** Evidencia: `suite_011_errores.txt`. Limitaciones documentadas (§19): timeout de comando no disparable con este volumen de datos, y la pérdida de conexión a mitad de consulta se validó vía cancelación (mecanismo equivalente de interrupción del canal que la app trata con el mismo camino de excepción).

## 15. Rendimiento (datos reales, SQL vs aplicación)

| Consulta | Filas | SQL directo (5000) | DataExtractor COUNT+pág 200 | Página 200 | GC delta |
|---|---|---|---|---|---|
| saldocuentacentro | 87.142 | 1.010 ms | 1.278 ms (SQL 1.276) | 6 KB | 171 KB |
| actaconcproducc | 19.677 | 225 ms | 291 ms | 27 KB | 286 KB |
| invgastoccosto | 106.354 | 1.635 ms | 2.978 ms | 26 KB | 266 KB |
| afzas80000 | 11.116 | 745 ms | 1.365 ms | 31 KB | 304 KB |
| ventas | 21.593 | 900 ms | 1.700 ms | 26 KB | 249 KB |
| disponibilidad | 6.845 | 142 ms | 241 ms | 21 KB | 229 KB |
| compras | 8.284 | 135 ms | 224 ms | 31 KB | 306 KB |
| nontodoadeudocuenta | 240.175 | 2.646 ms | 3.523 ms | 20 KB | 280 KB |

El tiempo domina en el **servidor** (las vistas agregan sobre las tablas Versat); la capa de aplicación añade <10 %. Sin optimizaciones prematuras: no se tocaron índices ni planes. Observación documentada (no defecto): el OFFSET profundo hace que la página N reordene todo el conjunto (a 200/página en la vista de 240k → 1.201 páginas); el recorrido completo fue correcto, y se recomanda paginación por clave (keyset) como mejora futura. Evidencia: `suite_011_rendimiento.txt`.

## 16. Defectos encontrados

| Defecto | Gravedad | Evidencia |
|---|---|---|
| **D-011-1** — Las 8 definiciones referencian columnas **inexistentes** (esquema inventado): error 207 latente; `TipoOrigen="Tabla"` en 8 vistas; 5 consultas con calificación rígida `[PacoCabrera]` que rompe si la base se restaura con otro nombre (reproducido: error 208) | **P0** | `asis_estructura.txt` (52 FALLAS), análisis celda a celda §7–§9 |
| **D-011-1b** — El ejecutor nunca declara los parámetros de filtros no fijados → **error 137** al consultar sin filtros (sucede SIEMPRE que un filtro queda vacío, incluso con esquema correcto) | **P0** | `asis_ejecucion.txt` (8/8 errores 137) |
| **D-011-2** — La exportación en flujo ejecuta el SQL con `OFFSET @Skip … FETCH @Take` **sin declarar** esos parámetros → error 137 al exportar | **P1** | Análisis de `LeerEnFlujoAsync` (el comentario «sin paginación» era falso: el SQL de definición siempre lleva OFFSET/FETCH) |
| **D-011-3** — Metadatos incorrectos: tipo «Tabla» y descripciones que citan columnas inventadas | P2 (incluido en D-011-1) | §7 inventario |
| Observación UI: los ComboBox de filtros Estado/Moneda/Almacén no cargan opciones (solo «(todos)») — el usuario no puede fijarlos desde la interfaz aunque la capa de datos los soporta | P3 (sin corrección: fuera del alcance SQL de esta misión) | Código de `ConstruirFiltros` |
| Observación exportación: el CSV usa `v.ToString()` (dependiente de la cultura de Windows); los DATOS no se alteran, solo su representación | P3 | §13 |

## 17. Correcciones realizadas (mínimas y demostradas)

1. **`ConsultaDefinicion.cs` (D-011-1):** las 8 definiciones reescritas contra el **esquema real verificado** (columnas reales con alias legibles en salida; `WHERE` solo sobre columnas reales; `ORDER BY` cubriendo todas las columnas de salida = orden total determinista que garantiza paginación sin duplicar/omitir; nombres de 2 partes `[dbo].X` — funcionan con cualquier perfil cuya base contenga las vistas; `TipoOrigen="Vista"`; filtros de fecha con límite superior exclusivo del proyecto; **sin** filtros de fecha en ADisponta/AnonTodoADconCuenta porque sus vistas no tienen columna de fecha — documentado en la propia descripción; `TRY_CONVERT` para los filtros numéricos escritos en cuadros de texto (`@NumeroCompra`, `@Ano`), el mismo patrón que ya usaba `SqlQueries.ValesFiltros`). Se añade `ParametrosNulos()` que declara todos los parámetros de filtros de la definición.
2. **`EspacioConsultaView.xaml.cs` (D-011-1b):** `LeerFiltros` siembra TODOS los parámetros de la definición (null los no usados) antes de sobrescribir con los valores del usuario.
3. **`ConsultaEjecutor.cs` (D-011-2):** `LeerEnFlujoAsync` declara `@Skip=0` / `@Take=int.MaxValue` (todas las filas) antes de ejecutar.
4. **Nueva suite `tests/DataExtractor.SqlValidation`** (§18) + `ci/run_evidence_011.sh` + documentación en `tests/README.md`.

Reglas respetadas: no se cambió ningún resultado esperado para hacer pasar pruebas (las expectativas son referencias SQL independientes o recuentos del propio motor); no se ocultaron excepciones; los asserts estructurales existentes S2–S5 se conservaron y siguen pasando; la app mantiene `ConsultaRegistro` con 8 consultas y el mapeo `_desde→Ini/_hasta→Fin`.

## 18. Pruebas de regresión

| Suite | Resultado |
|---|---|
| Nueva suite 011 (7 fases + 8 recorridos de paginación) | ✅ **303 OK · 0 FALLOS** |
| Suite existente T1–T13 (MODO A, vales — misma capa Core) contra la base restaurada | ✅ **52 OK · 0 FALLOS** (T13: totales idénticos → la base no se modificó) |
| Platform structural (S/U, 213 comprobaciones) | ✅ **213 OK · 0 FALLOS · 8 SKIP** |
| Build completo de la solución (incluida la App WPF con el cambio de vista, `EnableWindowsTargeting`) | ✅ **0 errores** (Core sin advertencias nuevas) |
| Integridad del `.bak` tras TODAS las pruebas | ✅ SHA-256 idéntico al original |

## 19. Limitaciones

1. **UI WPF en Linux:** la suite valida la **capa de datos real** (Core) que la app usa; la ejecución visual/UIA de la ventana sigue siendo responsabilidad del smoke test de Windows en CI (sin cambios en esta misión más allá de `LeerFiltros`).
2. **Escenario de timeout de comando** no disparable con este volumen (todas <4 s); se validó la cancelación (mecanismo de interrupción equivalente).
3. **Pérdida de conexión a mitad de consulta**: validada vía cancelación de `CancellationToken`; no se simuló un `KILL` externo durante la ejecución.
4. **Combos de filtro vacíos** y **cultura del CSV** (§16, observaciones P3): documentadas, no corregidas (fuera del alcance SQL; propuestas para la siguiente misión).
5. La instancia SQL Server es efímera del entorno Z.ai (modo usuario); en Windows del usuario se replica con `docs/RESTAURACION_BASE.md` y la suite 011 con `DATAEXTRACTOR_TEST_CS`.

## 20. Recomendaciones para la siguiente misión

1. Poblar los ComboBox de filtros (Estado/Moneda/Almacén/Centro) desde el propio catálogo de la vista (consulta de distintos en el mismo perfil de solo lectura).
2. CSV con `CultureInfo.InvariantCulture` (o separador configurable) para independizar la representación de la cultura de Windows.
3. Evaluar paginación por clave (keyset) para vistas grandes (>100k filas) si se navega a páginas profundas con frecuencia.
4. Extender el CI de Windows con la suite 011 cuando haya una instancia SQL disponible en el runner (hoy queda como suite local por variable de entorno, igual que T1–T13).
5. Mostrar en la biblioteca el `TipoOrigen` real («Vista») — ya corregido en los metadatos; verificar su presentación visual en el smoke.

---

## Tabla resumen

| Consulta | SQL directo | DataExtractor | Coincidencia | Tiempo | Estado |
|---|---|---|---|---|---|
| Saldo de cuenta y centro (AsaldoCtacentro) | 87.142 filas · 8 col | 87.142 filas · 8 col | 100 % celda a celda (3 págs + TotalFilas + multiset completo) | 1.278 ms | **VALIDADA** |
| Actas de conciliación (AactaConcProducc) | 19.677 · 13 col | 19.677 · 13 col | 100 % celda a celda | 291 ms | **VALIDADA** |
| Inventario y gastos por CC (AInvGastoCCosto) | 106.354 · 12 col | 106.354 · 12 col | 100 % celda a celda | 2.978 ms | **VALIDADA** |
| Finanzas 80000 (Afzas80000) | 11.116 · 11 col | 11.116 · 11 col | 100 % celda a celda | 1.365 ms | **VALIDADA** |
| Ventas (Aventas) | 21.593 · 11 col | 21.593 · 11 col | 100 % celda a celda | 1.700 ms | **VALIDADA** |
| Disponibilidad (ADisponta) | 6.845 · 10 col | 6.845 · 10 col | 100 % celda a celda | 241 ms | **VALIDADA** |
| Compras (Acompras) | 8.284 · 13 col | 8.284 · 13 col | 100 % celda a celda | 224 ms | **VALIDADA** |
| No todo adeudo con cuenta (AnonTodoADconCuenta) | 240.175 · 13 col | 240.175 · 13 col | 100 % celda a celda | 3.523 ms | **VALIDADA** |

> Estado **antes** de las correcciones de esta misión: 8/8 **FALLIDAS** (D-011-1/D-011-1b, evidencia `asis_*.txt`). Todos los tiempos: COUNT + página 200, usuarios/permisos §8, misma base, instancia 2022 §4.
