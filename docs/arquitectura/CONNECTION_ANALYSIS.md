# CONNECTION_ANALYSIS — Cómo se conecta realmente el Excel

> Evidencia: `xl/connections.xml` (23 conexiones), `xl/queryTables/*.xml`, atributos de las partes. **Ninguna cadena con credenciales se reproduce en este documento ni en el repositorio** (redactadas como `[REDACTADO]`).

## 1. Resumen de la cadena de conexión principal

Las 8 consultas de negocio usan una única receta de conexión OLE DB clásica:

| Parámetro | Valor observado | Nota |
|---|---|---|
| Proveedor | `SQLOLEDB.1` | OLE DB heredado de MDAC (no Microsoft.Data.SqlClient ni MSOLEDBSQL 19) |
| Servidor | `192.168.26.200` | IP directa del servidor empresarial (SRVST), **sin instancia ni puerto** explícitos → puerto por defecto 1433 |
| Base de datos | `Initial Catalog=PacoCabrera` | Base Versat de producción histórica |
| Autenticación | SQL Server (`User ID` + `Password` embebidos en la cadena) | ⚠ credenciales dentro del libro |
| `Persist Security Info` | `True` | ⚠ permite que la capa superior vuelva a leer la contraseña |
| `Use Procedure for Prepare` | `1` | Preparación de comandos como procedimientos (parámetro por defecto del proveedor) |
| Encriptación TLS | **No configurada** (sin atributo `Encrypt`/`Use Encryption for Data`) | SQLOLEDB no cifra por defecto; tráfico TDS en claro en la LAN |
| Certificados | Sin verificación de servidor | No aplicable con SQLOLEDB |
| `Connect Timeout` | No configurado | Valores por defecto del proveedor |
| `Application Name` | No configurado | La sesión no es identificable en el servidor por nombre de app |

## 2. Cómo lo hace cada pieza

1. **Consulta externa clásica (queryTable):** cada hoja `BD*` tiene una queryTable ligada a una conexión por `connectionId`. El refresco ejecuta el objeto remoto (`"PacoCabrera"."dbo"."AsaldoCtacentro"`) y vuelca el resultado en la tabla estructurada de la hoja. Sin `refreshOnLoad`: refresco manual únicamente.
2. **Power Query / Mashup:** tres conexiones `Microsoft.Mashup.OleDb.1;Data Source=$Workbook$;Location=<nombre>` que exponen tablas internas (aterrizaje o modelo). Sin parte DataMashup en el archivo → **la receta M no es recuperable**; funcionalmente hoy actúan como puentes de lectura interna del libro.
3. **Modelo Power Pivot:** conexión `ThisWorkbookDataModel` (el motor tabular embebido consume las tablas cargadas); los pivotes de los tableros leen de caches asociados al modelo.
4. **Enlaces entre libros (WorksheetConnection, tipo 102):** `02-Areas.xlsm` (áreas y subgrupos), `02-Costo.xlsm` (`BDPlan`), `Costo.xlsx` (CATCC, Subelemento y variantes antiguas de Tabla_srvst_*). El libro **no es autosuficiente**: si los hermanos no están en su carpeta, los catálogos de área/partida y el plan no se refrescan.

## 3. Comportamiento esperado en el PC de la empresa

- La IP `192.168.26.200` es alcanzable solo en la red corporativa; fuera de ella el refresco falla (error OLE DB genérico al usuario).
- La autenticación SQL con usuario dedicado evita depender del dominio Windows, pero con `Persist Security Info=True` y contraseña embebida, **cualquiera con el archivo obtiene acceso a la base**.
- Sin TLS: la auditoría futura del servidor no puede acreditar confidencialidad del tráfico.
- No hay control de versiones ni de identidad en los datos: lo que hay en el libro es lo último que ese PC refrescó.

## 4. Traducción a la Modalidad B de DataExtractor (requerimiento FASE 3 de la misión)

| Aspecto del Excel | Decisión para DataExtractor | Justificación |
|---|---|---|
| IP directa + SQL auth | Perfil remoto con `Server=192.168.26.200` (y campo instancia/puerto opcional), usuario y contraseña por perfil | Mismo patrón de uso; perfil seleccionable, múltiples servidores |
| Contraseña embebida en el archivo | Contraseña cifrada con **DPAPI (CurrentUser)** en `connections.json`; nunca texto plano ni en logs | Mantiene portabilidad por usuario sin exponer el secreto |
| `Persist Security Info=True` | No replicable (Microsoft.Data.SqlClient no la necesita); la app guarda el perfil sin la contraseña visible | Reducción de superficie |
| SQLOLEDB sin TLS | `Microsoft.Data.SqlClient` con `Encrypt=true` por defecto; `TrustServerCertificate` opt-in marcado como "solo pruebas locales" | La app actual ya lo hace así (`ConnectionProfileStore.BuildConnectionString`) |
| Puerta 1433 implícita | Campo puerto explícito en el perfil | Claridad y soporte de instancias nombradas |
| Errores OLE DB genéricos | Mensajes de conexión clasificados (servidor inalcanzable, login fallido, base inexistente, certificado) | Experiencia y diagnóstico |
| Usuario con permisos amplios | Recomendación documentada: perfil SQL de **solo lectura** (SELECT) sobre PacoCabrera | Las consultas de la plataforma son fijas y de lectura |

## 5. Modalidad A (local) — continuidad

La modalidad local existente (`.\SQLEXPRESS`, `PacoCabrera`/`PacoCabrera_ANALISIS`, autenticación integrada Windows) se conserva sin cambios; el sistema de perfiles actual (`ConnectionProfileStore`, JSON en `%LOCALAPPDATA%\DataExtractor`, DPAPI) ya implementa la base requerida: se ampliará con el campo de puerto y la selección de perfil activo desde la interfaz (el Excel lo resuelve "hardcodeando" la IP; la plataforma debe resolverlo con perfiles).

## 6. Preguntas abiertas (verificar en Windows/red del propietario)

1. ¿Los objetos `dbo.A*` son vistas o procedimientos almacenados? (definir en el servidor; se necesita la definición para el catálogo de la plataforma).
2. ¿El usuario SQL embebido tiene solo SELECT o permisos mayores? (determinar y, si es posible, sustituir por un login de solo lectura).
3. ¿Los libros hermanos (`02-Areas`, `02-Costo`, `Costo.xlsx`) se actualizan manualmente o entre sí? (cadena de dependencias operativa).
4. ¿Existe alguna versión del archivo con parte DataMashup que permita recuperar el código M de las tres consultas `Consulta - *`?


## Corrección de seguridad (misión DB-REVERSE-002 §7/§9E)

- **Detectado**: `PasswordProtector` (`AppServices.cs`) degrada a **Base64** (que no es cifrado) cuando DPAPI falla, y `Unprotect` devuelve texto plano con `isProtected=false`.
- **Decisión**: eliminar el fallback. Si DPAPI falla, **el secreto no se guarda** (guardar es todo-o-nada); sin secretos en texto plano, sin `Persist Security Info=True`, `Encrypt=true` por defecto, sin aceptar certificados inválidos en silencio (TrustServerCertificate explícito y visible, nunca por defecto en remoto).
- **Pruebas requeridas** (P-SEC-1..3): DPAPI saboteado → perfil guardado sin contraseña y UI lo avisa; `connections.json` nunca contiene secreto reversible; logs sin secreto (grep negativo).
- Modalidad B verificada en laboratorio propio con SQL Auth aislado (127.0.0.1, usuario mínimo `db_datareader`), sin tocar producción ni reutilizar credenciales del Excel (ver `TEST_DATABASE_RUNBOOK.md`).
