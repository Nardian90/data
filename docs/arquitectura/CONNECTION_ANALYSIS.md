# CONNECTION_ANALYSIS — Cómo se conecta realmente el Excel

> Evidencia: `xl/connections.xml` (23 conexiones), `xl/queryTables/*.xml`, atributos de las partes. **Ninguna cadena con credenciales se reproduce en este documento ni en el repositorio** (redactadas como `[REDACTADO]`).

## 1. Resumen de la cadena de conexión principal

Las 8 consultas de negocio usan una única receta de conexión OLE DB clásica:

| Parámetro | Valor observado | Nota |
|---|---|---|
| Proveedor | `SQLOLEDB.1` | OLE DB heredado de MDAC (no Microsoft.Data.SqlClient ni MSOLEDBSQL 19) |
| Servidor | `192.168.26.200` | IP directa del servidor empresarial (SRVST), **sin instancia ni puerto explícitos**. No se identificó instancia ni puerto efectivos: 1433 es el valor por defecto de SQL Server, pero **no fue verificado** — el puerto real debe confirmarse en la configuración del servidor o mediante una conexión validada |
| Base de datos | `Initial Catalog=PacoCabrera` | Base Versat de producción histórica |
| Autenticación | SQL Server (`User ID` + `Password` embebidos en la cadena) | ⚠ credenciales dentro del libro |
| `Persist Security Info` | `True` | ⚠ permite que la capa superior vuelva a leer la contraseña |
| `Use Procedure for Prepare` | `1` | Preparación de comandos como procedimientos (parámetro por defecto del proveedor) |
| Encriptación TLS | **No configurada en la cadena** (sin atributo `Encrypt`/`Use Encryption for Data`) | El cliente no solicita cifrado. La negociación efectiva del protocolo y el estado de `Force Encryption` del servidor **no fueron inspeccionados**: no se afirma que el tráfico haya viajado en texto claro (ver §1.1) |
| Certificados | Sin verificación de servidor | No aplicable con SQLOLEDB |
| `Connect Timeout` | No configurado | Valores por defecto del proveedor |
| `Application Name` | No configurado | La sesión no es identificable en el servidor por nombre de app |

### 1.1 Estado real del cifrado TLS (precisado por DOC-CONSISTENCY-003)

La ausencia de la propiedad `Encrypt` en la cadena **no demuestra por sí sola** que toda la comunicación se haya producido en texto claro. Distinción obligada:

| Nivel | Estado | Evidencia |
|---|---|---|
| Cifrado solicitado en la cadena | **No** (sin `Encrypt`/`Use Encryption for Data`) | `xl/connections.xml` (23 conexiones) |
| Negociación efectiva del protocolo | **No observada** — no se capturó ni inspeccionó tráfico TDS | Sin acceso a la red del propietario en la misión |
| Configuración `Force Encryption` del servidor | **No inspeccionada** — sin acceso a `SRVST` | Pendiente de verificar en Windows/red del propietario |
| Conclusión demostrable | La cadena no pide cifrado; SQLOLEDB no cifra por defecto, pero el servidor podría forzarlo a nivel de conexión | — |

**Regla del expediente**: no presentar como hecho ningún estado del tráfico real no comprobado. La comprobación requiere (a) leer la configuración de `SRVST` (`Force Encryption`, certificado) o (b) una conexión validada con inspección de la negociación.

## 2. Cómo lo hace cada pieza

1. **Consulta externa clásica (queryTable):** cada hoja `BD*` tiene una queryTable ligada a una conexión por `connectionId`. El refresco ejecuta el objeto remoto (`"PacoCabrera"."dbo"."AsaldoCtacentro"`) y vuelca el resultado en la tabla estructurada de la hoja. Sin `refreshOnLoad`: refresco manual únicamente.
2. **Power Query / Mashup:** tres conexiones `Microsoft.Mashup.OleDb.1;Data Source=$Workbook$;Location=<nombre>` que exponen tablas internas (aterrizaje o modelo). La parte DataMashup **fue localizada y decodificada por CONTINUATION-005** (`customXml/item41.xml`): las tres consultas M solo construyen dimensiones desde ListObjects del propio libro (OP, Areas, Subgrupos) — la tabla de hechos del modelo NO procede de estas consultas visibles (modelo congelado). Funcionalmente actúan como puentes de lectura interna.
3. **Modelo Power Pivot:** conexión `ThisWorkbookDataModel` (el motor tabular embebido consume las tablas cargadas); los pivotes de los tableros leen de caches asociados al modelo.
4. **Enlaces entre libros (WorksheetConnection, tipo 102):** `02-Areas.xlsm` (áreas y subgrupos), `02-Costo.xlsm` (`BDPlan`), `Costo.xlsx` (CATCC, Subelemento y variantes antiguas de Tabla_srvst_*). Precisado por DOC-CONSISTENCY-003 — cuatro niveles distintos:
   - **Dependencias originales del flujo de actualización**: los hermanos son el *origen* con el que esos catálogos se refrescan.
   - **Datos almacenados físicamente en 02-GE.xlsm**: `CATCAreas` (86 filas), `ClasifCC` (56), `ClasfSubelementos` (158) y `BDPlan` (2.664 filas de datos, valores completos) — verificado leyendo las celdas del propio libro (`CLASSIFIER_MAPPING.md` §1).
   - **Valores en caché disponibles para la reconstrucción actual**: los anteriores, más las tablas del modelo (`CATCC_2`, `CatSubgrupos(_2)`, `Subelemento`, `Calendar`, 8 `Tabla_srvst_*`) con sus valores cacheados.
   - **Dependencias realmente necesarias para refrescar información**: los hermanos solo hacen falta si se quiere **volver a actualizar** esos catálogos/plan desde su origen.

   **Conclusión corregida**: NO es obligatorio disponer de los libros hermanos para reproducir el modelo inicial con los datos ya almacenados en 02-GE.xlsm. Son una **dependencia de refresco**, no un requisito de disponibilidad de los datos.

## 3. Comportamiento esperado en el PC de la empresa

- La IP `192.168.26.200` es alcanzable solo en la red corporativa; fuera de ella el refresco falla (error OLE DB genérico al usuario).
- La autenticación SQL con usuario dedicado evita depender del dominio Windows, pero con `Persist Security Info=True` y contraseña embebida, **cualquiera con el archivo obtiene acceso a la base**.
- La cadena no solicita cifrado; mientras no se inspeccione la configuración de `SRVST` (`Force Encryption`, certificado) ni se observe la negociación, no puede afirmarse ni descartarse que el tráfico haya viajado protegido (ver §1.1).
- No hay control de versiones ni de identidad en los datos: lo que hay en el libro es lo último que ese PC refrescó.

## 4. Traducción a la Modalidad B de DataExtractor (requerimiento FASE 3 de la misión)

| Aspecto del Excel | Decisión para DataExtractor | Justificación |
|---|---|---|
| IP directa + SQL auth | Perfil remoto con `Server=192.168.26.200` (y campo instancia/puerto opcional), usuario y contraseña por perfil | Mismo patrón de uso; perfil seleccionable, múltiples servidores |
| Contraseña embebida en el archivo | Contraseña cifrada con **DPAPI (CurrentUser)** en `connections.json`; nunca texto plano ni en logs | Mantiene portabilidad por usuario sin exponer el secreto |
| `Persist Security Info=True` | No replicable (Microsoft.Data.SqlClient no la necesita); la app guarda el perfil sin la contraseña visible | Reducción de superficie |
| SQLOLEDB sin `Encrypt` en la cadena (estado del tráfico real no comprobado — §1.1) | `Microsoft.Data.SqlClient` con `Encrypt=true` por defecto; `TrustServerCertificate` opt-in marcado como "solo pruebas locales" | La app actual ya lo hace así (`ConnectionProfileStore.BuildConnectionString`); con esto la plataforma sí garantiza cifrado en su propio tráfico |
| Instancia/puerto sin identificar en la cadena | Campo instancia/puerto explícito en el perfil | Claridad y soporte de instancias nombradas; el valor real de `SRVST` se fija tras verificarlo con una conexión validada |
| Errores OLE DB genéricos | Mensajes de conexión clasificados (servidor inalcanzable, login fallido, base inexistente, certificado) | Experiencia y diagnóstico |
| Usuario con permisos amplios | Recomendación documentada: perfil SQL de **solo lectura** (SELECT) sobre PacoCabrera | Las consultas de la plataforma son fijas y de lectura |

## 5. Modalidad A (local) — continuidad

La modalidad local existente (`.\SQLEXPRESS`, `PacoCabrera`/`PacoCabrera_ANALISIS`, autenticación integrada Windows) se conserva sin cambios; el sistema de perfiles actual (`ConnectionProfileStore`, JSON en `%LOCALAPPDATA%\DataExtractor`, DPAPI) ya implementa la base requerida: se ampliará con el campo de puerto y la selección de perfil activo desde la interfaz (el Excel lo resuelve "hardcodeando" la IP; la plataforma debe resolverlo con perfiles).

## 6. Preguntas (estado precisado por DOC-CONSISTENCY-003)

**RESUELTA en la misión DB-REVERSE-002**: los ocho objetos `dbo.A*` son **vistas (VIEW)**, con definiciones recuperadas íntegras y columnas verificadas contra la base de pruebas real (`SQL_OBJECT_CATALOG.md`; ninguna tiene parámetros). Se retira de la lista.

Siguen abiertas (verificar en Windows/red del propietario):

1. ¿El usuario SQL embebido tiene solo SELECT o permisos mayores? (determinar y, si es posible, sustituir por un login de solo lectura).
2. ¿Los libros hermanos (`02-Areas`, `02-Costo`, `Costo.xlsx`) se actualizan manualmente o entre sí? (cadena de dependencias operativa; hoy solo consta que 02-GE los consume — ver `WORKFLOWS.md` W6).
3. ~~¿Existe alguna versión del archivo con parte DataMashup?~~ **RESUELTO por CONTINUATION-005**: la parte DataMashup está en el propio archivo (`customXml/item41.xml`, Base64 en XML UTF-16); el M de las tres consultas fue recuperado y documentado en `WORKBOOK_INVENTORY.md` §5.


## Corrección de seguridad (misión DB-REVERSE-002 §7/§9E — estado precisado por DOC-CONSISTENCY-003)

| Estado | Elemento | Detalle |
|---|---|---|
| **Defecto detectado** | Fallback Base64 de `PasswordProtector` (`AppServices.cs:100`) | **Vigente hoy** en el código (@`78d9931`): si DPAPI falla, la contraseña se guarda en Base64 (que no es cifrado); `Unprotect` devuelve texto plano con `isProtected=false`. |
| **Decisión de diseño** | Eliminar el fallback; el guardado es todo-o-nada | Si DPAPI falla, **el secreto no se guarda**. Sin `Persist Security Info=True`, `Encrypt=true` por defecto, `TrustServerCertificate` explícito y visible (nunca por defecto en remoto). |
| **Criterio de aceptación** | P-SEC-1..3 (ver `ACCEPTANCE_CRITERIA.md` §3) | (P-SEC-1) DPAPI saboteado → perfil guardado **sin** contraseña y la UI lo avisa; (P-SEC-2) `connections.json` nunca contiene secreto reversible; (P-SEC-3) logs sin secreto (grep negativo). |
| **Implementación** | **PENDIENTE** (R1/R6 — `TARGET_ARCHITECTURE.md` §9, `ROADMAP.md`) | Ningún cambio de código ha sido realizado. Las misiones DB-REVERSE-002 y DOC-CONSISTENCY-003 son documentales: no implementan R0. |
| **Prueba ejecutada** | **NINGUNA** sobre el fix | P-SEC-1..3 aún no se han ejecutado (requieren la implementación). Lo verificado en laboratorio, sin tocar código: la Modalidad B funciona con SQL Auth aislado (127.0.0.1, usuario mínimo `db_datareader`) — ver `TEST_DATABASE_RUNBOOK.md`. |
