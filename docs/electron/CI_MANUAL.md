# Procedimiento de CI bajo demanda (MANUAL-CI-OPTIMIZATION-001)

**Principio: DataExtractor no compila ni genera instaladores automáticamente
cuando se modifica el código.** Toda ejecución de CI es manual.

## Estado tras esta misión

`.github/workflows/windows-ci.yml` se dispara **EXCLUSIVAMENTE** con
`workflow_dispatch` (antes: `push` a la rama del PR + `pull_request` a main =
**dos ejecuciones Windows por cada push**, con el instalador generado siempre).

### Modos de ejecución

| Modo | Qué hace | Cuándo usarlo | Coste aprox. |
|---|---|---|---|
| `validation` **(por defecto)** | npm ci → ESLint → TypeScript strict → Vitest → build de verificación tsc+vite (SIN empaquetado). No genera .exe. | Validar cualquier cambio de código | ~4–5 min × 2 (Windows) |
| `windows_installer` | TODO lo anterior + ODBC Driver 18 + electron-builder NSIS+Portable + verificación honesta de firma + **smoke REAL** (ventana+renderer+preload con `--smoke-test`) + artefactos | Solo cuando el propietario pide expresamente el instalador | ~10 min × 2 |

La generación de `.exe` requiere **seleccionar expresamente**
`windows_installer`; nunca ocurre con el valor por defecto.

### Cómo se ejecuta (tras el merge de la PR #6)

GitHub exige que el archivo del workflow con `workflow_dispatch` exista en la
**rama predeterminada (main)** para que el disparo manual esté disponible en la
UI/API ([documentación oficial](https://docs.github.com/en/actions/how-tos/manage-workflow-runs/manually-run-a-workflow)).

**Hoy `windows-ci.yml` NO está en main** (vive solo en
`rebuild/electron-typescript-v1`, PR #6 sin fusionar). Consecuencias:

1. El botón *Run workflow* de la pestaña Actions **no mostrará este workflow**
   hasta que la PR #6 se fusione (operación que requiere autorización expresa
   del propietario y queda FUERA de esta misión).
2. Mientras tanto el workflow está **inerte**: sin triggers automáticos, no
   consume cuota, y no se ejecuta por sí mismo en ningún evento.
3. No se ha implementado ningún mecanismo para saltarse la restricción (ni
   merge parcial del workflow a main, ni workflow auxiliar): respetar la
   restricción de GitHub es parte del diseño.

**Tras el merge autorizado**, el procedimiento será:

1. Validación manual: GitHub → repo → pestaña **Actions** → *windows-ci* →
   **Run workflow** → rama `rebuild/electron-typescript-v1` (o la que proceda)
   → modo `validation` → ejecutar.
2. Instalador Windows: mismo camino → modo **`windows_installer`** → al
   terminar, descargar el artefacto **`DataExtractor-Windows`**
   (`DataExtractor-Setup-1.0.0.exe` NSIS + `DataExtractor-Portable-1.0.0.exe`,
   retención 30 días, SIN firma digital: NotSigned, posible SmartScreen).
3. Pruebas del instalador en Windows 10: seguir
   `docs/electron/CHECKLIST_WINDOWS10.md` (14 comprobaciones).
4. Prueba de conexión SQL Server: `scripts/probar-pacocabrera.ps1` en la red
   de la empresa y después el flujo desde la propia app (validaciones
   distintas: System.Data.SqlClient ≠ Tedious/msnodesqlv8).
5. Autenticación integrada: comprobaciones 8–9 del checklist (requiere
   dominio/infraestructura real).
6. Validación final antes de autorizar el merge: CI verde en ambos modos,
   checklist completo PENDIENTE→OK, revisión de código (Codex) evaluada.

## Contexto de infraestructura (cuota agotada)

Entre las ~23:17 y 23:31 UTC del 2026-12-20, **12 runs fallaron en ~3 s sin
runner asignado** (`runner_id=0`, 0 pasos, logs vacíos), tanto para `windows-ci`
como para un workflow mínimo `ubuntu-latest` y también con el workflow idéntico
al último run verde: **clasificación A (infraestructura/cuota de la cuenta)**,
no defectos de código. Consumo de diciembre atribuido a este repo: ~230 runs
con runner, ~540 min wall (≈1080 min facturados con Windows ×2). El
doble-disparo push+pull_request fue la principal fuente de desperdicio, y
esta misión lo elimina.

Los fallos de código reales de las misiones previas (TypeScript, ESLint,
Vitest, electron-builder) están resueltos y verificados en Linux: tsc strict
0 errores, ESLint 0, Vitest 75 PASS / 5 SKIP (laboratorio).
