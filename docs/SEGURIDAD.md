# Seguridad y respaldo

Este documento recoge las cinco precauciones acordadas para el repositorio y cómo se aplican en la práctica.

## 1. Repositorio privado

- El repositorio se creó como **Private**. No convertirlo en público bajo ningún concepto.
- Comprobación periódica en GitHub: **Settings → General → Danger Zone → Change visibility** debe seguir en Private.
- Los colaboradores se agregan por invitación y con el mínimo permiso necesario.

## 2. Solo lo necesario para reconstruir la aplicación

**Sí se versiona:**

- Código fuente C#, XAML y archivos de configuración del proyecto (`.csproj`, `.sln`).
- Documentación (`docs/`, `README.md`).
- Consultas SQL y validaciones (`sql/`).
- Historial de cambios (`CHANGELOG.md`).

**No se versiona:**

- Binarios ni artefactos de compilación (`bin/`, `obj/`, `.vs/`, `publish/`, DLL, EXE, paquetes NuGet).
- Archivos de usuario del IDE (`*.suo`, `*.user`).
- Datos, respaldos o resultados de extracciones.

Criterio general: cualquiera que clone el repositorio debe poder reconstruir la aplicación compilando; si un archivo se puede regenerar, no se sube.

## 3. Cero secretos y cero datos reales

**Nunca subir:** contraseñas, claves API, cadenas de conexión privadas, tokens, certificados ni datos reales del entorno PacoCabrera.

**Dónde van las credenciales en su lugar:**

- Variables de entorno del equipo, o
- Un archivo local ignorado por Git (por ejemplo `secrets.json`, excluido en `.gitignore`), o
- El gestor de secretos de Windows.

**Comprobación antes de cada commit:**

```bash
git status          # revisar qué se va a subir
git diff --staged   # revisar el contenido exacto
```

**Si un secreto se subió por error:**

1. Rotar/cambiar de inmediato la credencial comprometida (contraseña, clave o token). Este paso va siempre primero.
2. Eliminar el secreto del historial con `git filter-repo` o BFG Repo-Cleaner y forzar el push.
3. Revisar el historial para confirmar que no quedó en commits antiguos.

Nota: borrar el archivo en un commit nuevo NO lo elimina del historial; por eso la rotación de la credencial es siempre el primer paso.

## 4. Sin carpetas temporales ni generadas

- `bin/`, `obj/`, `.vs/` y demás carpetas generadas están excluidas en `.gitignore`.
- Antes de hacer `git add .`, comprobar que `git status` solo muestra código fuente, documentación y consultas SQL.

## 5. Copia de respaldo externa

- GitHub **no sustituye** una copia de seguridad de la base de datos: el repositorio protege el código, no los datos.
- Aplicar una política 3-2-1: tres copias (trabajo + local + externa), dos medios distintos, una fuera del equipo.
- Los respaldos de la base de datos se guardan fuera de este repositorio (la carpeta `backups/` está excluida por `.gitignore`).
- Probar la restauración de forma periódica: una copia que nunca se ha restaurado no está verificada.

## Excepciones

Cualquier excepción a estas reglas (por ejemplo, incluir un archivo de datos de ejemplo) requiere revisión explícita antes de añadirlo, y debe tratarse siempre de datos ficticios, nunca reales.
