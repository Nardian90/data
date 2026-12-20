# Seguridad y respaldo

Este documento recoge las cinco precauciones acordadas para el repositorio y cómo se aplican en el código real de DataExtractor.

## 1. Repositorio privado

- El repositorio debe permanecer **Private** permanentemente. En esta integración se comprobó la visibilidad real (estaba pública) y se cambió a Private, verificándolo con una consulta anónima (404) y otra autenticada.
- Comprobación periódica en GitHub: **Settings → General → Danger Zone → Change visibility** debe seguir en Private.
- Los colaboradores se agregan por invitación y con el mínimo permiso necesario.

## 2. Solo lo necesario para reconstruir la aplicación

**Se versiona:**

- Código fuente C#/XAML y configuración de proyectos (`src/`, `tests/`, `Directory.Build.props`, `.slnx`).
- Documentación (`docs/`, `README.md`), consultas SQL (`sql/`) e historial (`CHANGELOG.md`).

**No se versiona:**

- Binarios y artefactos (`bin/`, `obj/`, `.vs/`, `publish/`, DLL, EXE, paquetes NuGet).
- Archivos de usuario del IDE (`*.suo`, `*.user`).
- Datos, respaldos, exportaciones y resultados de consultas.

Criterio: cualquiera que clone el repositorio debe poder reconstruir la aplicación compilando; si un archivo se puede regenerar, no se sube.

## 3. Cero secretos y cero datos reales

**Nunca subir:** contraseñas, claves API, tokens, cadenas de conexión con credenciales, certificados, claves privadas, ni datos reales del entorno PacoCabrera (incluidos resultados de consultas: conteos y sumas del negocio).

**Cómo gestiona los secretos la aplicación:**

- Las contraseñas de los perfiles de conexión se cifran con **DPAPI de Windows** (ámbito usuario actual) en `%LOCALAPPDATA%\DataExtractor\connections.json`. **Fail closed (FINAL REVIEW 007):** si DPAPI falla o no hay Windows, la contraseña NO se guarda — el usuario ve un error claro y puede usar autenticación de Windows; las contraseñas guardadas por versiones anteriores en el formato inseguro antiguo (`isProtected=false`) se rechazan y hay que reintroducirlas. Nunca se guardan en texto plano, ni en Base64 de texto claro, ni en el repositorio. La suite de plataforma lo verifica en el bloque [U9].

- **REMEDIACIÓN 008 (cierre del defecto de persistencia):** además del cifrado, la app ya no puede RE-persistir una contraseña heredada sin protección. La política `ProfilePasswordPolicy` es el único punto que decide qué credencial se guarda: un perfil SQL heredado (`isProtected=false`) solo vuelve a guardarse cuando el usuario reintroduce la contraseña (queda cifrada con DPAPI y marcada); si no la reintroduce, el guardado se rechaza con un mensaje claro y `connections.json` queda exactamente como estaba (el perfil no se pierde ni se modifica silenciosamente). Un fallo de cifrado jamás deja media escritura. Los blobs DPAPI son del **usuario actual de Windows** en ese equipo: no son portables entre usuarios ni entre máquinas. La suite lo verifica en el bloque [U10] con casos de persistencia reales.
- La cadena de conexión se construye en código (`ConnectionProfileStore.BuildConnectionString`) con `Encrypt=true` por defecto; `TrustServerCertificate` solo se activa manualmente para instancias locales de prueba.
- La suite de pruebas lee la conexión de la variable de entorno `DATAEXTRACTOR_TEST_CS` y los valores de referencia de `oracle.local.json`, archivo local **excluido por `.gitignore`** (contiene cifras reales de la base).

**Decisiones de sanitización aplicadas durante la integración del código (2026-12):**

- Se eliminó del proyecto de pruebas una cadena de conexión con credencial real que venía en el paquete original (nunca llegó a publicarse; la credencial debe rotarse por precaución).
- Los valores de referencia exactos de la base real (totales, sumas, conteos) se movieron al mecanismo de oráculo local no versionado en lugar de versionarlos.
- El log de pruebas y las exportaciones de ejemplo del paquete original (`EVIDENCIAS/`) se quedaron fuera del repositorio; se conservan en la copia local del usuario.

**Comprobación antes de cada commit:**

```bash
git status          # revisar qué se va a subir
git diff --staged   # revisar el contenido exacto
```

**Si un secreto se subió por error:**

1. Rotar/cambiar de inmediato la credencial comprometida. Este paso va siempre primero.
2. Eliminar el secreto del historial con `git filter-repo` o BFG Repo-Cleaner y forzar el push.
3. Revisar el historial para confirmar que no quedó en commits antiguos.

Nota: borrar el archivo en un commit nuevo NO lo elimina del historial; por eso la rotación de la credencial es siempre el primer paso.

## 4. Sin carpetas temporales ni generadas

- `bin/`, `obj/`, `.vs/`, `publish/` y `*.log` están excluidos en `.gitignore`.
- **REMEDIACIÓN 010 (persistencia atómica):** ninguna escritura de `connections.json` toca directamente el archivo definitivo. `ConnectionProfileStore.SaveCore` es el único núcleo de escritura: serializa el contenido nuevo (mismo formato), crea un temporal único en el MISMO directorio (mismo volumen), escribe el contenido completo con `Flush(true)` y sustituye el definitivo con `File.Replace` (o `File.Move` atómico si el original no existe). Ante cualquier fallo —temporal incompleto o sustitución fallida— el archivo original queda **byte a byte intacto** y los temporales se eliminan. La eliminación de perfiles (`TryDelete`/`BorrarPerfil`) es transaccional: la lista viva de `AppState` y la interfaz solo se actualizan DESPUÉS de confirmar el reemplazo del archivo. Verificado por el bloque [U12] (incluida la sustitución real `File.Replace` de NTFS en el runner Windows).

- Antes de `git add .`, comprobar que `git status` solo muestra código fuente, documentación y consultas SQL.

## 5. Copia de respaldo externa

- GitHub **no sustituye** una copia de seguridad de la base de datos: el repositorio protege el código, no los datos.
- Aplicar una política 3-2-1: tres copias (trabajo + local + externa), dos medios distintos, una fuera del equipo.
- El respaldo de la base (`.bak`) y las exportaciones se guardan fuera del repositorio (`backups/`, `*.bak`, `*.csv`, `*.xlsx`, `*.mdf` están excluidos por `.gitignore`).
- Probar la restauración de forma periódica (ver [RESTAURACION_BASE.md](RESTAURACION_BASE.md)): una copia que nunca se ha restaurado no está verificada.

## Excepciones

Cualquier excepción a estas reglas (por ejemplo, incluir un archivo de datos de ejemplo) requiere revisión explícita antes de añadirlo, y debe tratarse siempre de datos ficticios, nunca reales.


## Modo Demo (PR #5) — aislamiento de credenciales

El módulo `DataExtractor.Modules.Demo` referencia SOLO `Platform.Application` y
`Core` (modelos): **es incapaz por construcción de abrir SQL**, leer el libro
`02-GE.xlsm`, invocar DPAPI o tocar `connections.json` (verificado por U15-8 sobre
código sin comentarios y por el csproj sin referencia a Infrastructure). Al entrar
al Demo, la conexión Real activa se desconecta y las credenciales en memoria se
descartan: nunca coexiste estado Real+Demo. Exportaciones con sufijo `_DEMO` y
fila de metadatos de origen sintético. La única escritura nueva (`appsettings.json`
de tema) no contiene secretos.
