# INFORME DE VALIDACIÓN — DATAEXTRACTOR WPF WINDOWS 004

**Misión:** DATAExtractor — Clean Clone, Build & Windows Validation 004  
**Fecha:** 2026-12-26  
**Repositorio:** https://github.com/Nardian90/data.git (privado)  
**Rama:** `feat/wpf-fluent-net10`  
**Directorio:** `C:\Users\Adrian\Downloads\DataExtractor-GitHub`  
**HEAD SHA:** `07a5568697bbe748979657f65a6b3744a00fabcf`  
**Ejecutivo:** categoría **3 — EJECUCIÓN CORRECTA** (ver §H)

---

## A. Entorno

| Concepto | Valor |
|---|---|
| Sistema operativo | Microsoft Windows 10 Pro |
| Versión | 10.0.16299 |
| Número de compilación | 16299 |
| Arquitectura | 64 bits |
| Procesador | Intel(R) Core(TM) i5-4440 CPU @ 3.10GHz |
| Núcleos lógicos | 4 |
| Memoria RAM | 7.89 GB |
| Espacio libre en C: | 74.5 GB |
| PowerShell | 5.1.16299.15 |
| Git | 2.51.0.windows.1 (PortableGit, `cmd\git.exe`) |
| Git exec-path | `C:/Users/Adrian/Desktop/PortableGit/mingw64/libexec/git-core` |
| Credential helper | `git-credential-manager.exe` (Windows Credential Manager) |
| .NET SDK | 10.0.405 (coincide con `global.json`, `rollForward: disable`) |
| .NET runtimes | Microsoft.NETCore.App 10.0.16; Microsoft.WindowsDesktop.App 10.0.16; Microsoft.AspNetCore.App 10.0.16 |
| SQL Server local | MSSQL$SQLEXPRESS (Running) — disponible, sin credenciales de prueba |

---

## B. Repositorio

| Concepto | Valor |
|---|---|
| URL remota (`origin`) | `https://github.com/Nardian90/data.git` |
| Rama obligatoria | `feat/wpf-fluent-net10` |
| Rama activa (local) | `feat/wpf-fluent-net10` |
| HEAD SHA local | `07a5568697bbe748979657f65a6b3744a00fabcf` |
| HEAD SHA remoto (PR #7) | `07a5568697bbe748979657f65a6b3744a00fabcf` |
| Commit histórico conocido | `07a5568697bbe748979657f65a6b3744a00fabcf` — coincide |
| Sincronización local ↔ remoto | **Confirmada** (coinciden) |
| `git status --short` | Limpio (sin modificaciones) |
| PR #7 | Abierto, no mergeado, no borrador; base `main` |

**Verificaciones obligatorias Fase 4:** todas cumplidas (`.git` existe, `origin` apunta al oficial, rama activa correcta, HEAD coincide, `git status` limpio, sin modificaciones locales, sin otra rama descargada como versión de trabajo).

---

## C. Compilación

| Paso | Resultado | Detalle |
|---|---|---|
| `dotnet --version` | OK | 10.0.405 |
| `dotnet restore src\DataExtractor.slnx` | OK | 10 proyectos restaurados, exit code 0 |
| `dotnet build -c Release` | OK | 0 errores, 12 advertencias (CS86xx nullable, no bloqueantes) |
| `dotnet publish -c Release -r win-x64 --self-contained` | OK | SingleFile, autocontenido |
| Target | `net10.0-windows` | WPF nativo |
| Runtime | `win-x64` | |
| SelfContained | `true` | Runtime de .NET incluido |
| Publicación | `PublishSingleFile=true` | Ejecutable de un solo archivo |
| Ruta del ejecutable | `artifacts\publish\DataExtractor.exe` | |
| Tamaño | 62.62 MB (65.660.079 bytes) | |
| SHA-256 | `07996DBD7E24FA66A33A1B2E2EBABF0D9F9A7304BF0E9432087222F44791769A` | |

**Advertencias de compilación (12, no bloqueantes):**
- `ExportadorPlanReal.cs(51,21)`: CS8625 literal NULL en tipo no nullable
- `AlertDialog.cs(49,55)`: CS8602 desreferencia posiblemente NULL
- `SelftestContraste.cs(196,199,206,208)`: CS8600/CS8604 conversiones/argumentos nulos
- `Program.cs(2031,11)`: CS8602 desreferencia posiblemente NULL

---

## D. Pruebas

### Suite automatizada de la plataforma (`tests\DataExtractor.Platform.Tests`)
**Resultado: 209 OK · 0 FALLOS · 7 SKIP**

Los 7 SKIP se deben a:
- Falta de `DATAEXTRACTOR_TEST_WORKBOOK` (bloque [W] libro real)
- Falta de `DATAEXTRACTOR_TEST_CS` (bloque [I] integración con laboratorio SQL)
- Variantes específicas de Linux (bloques [U9], [U11], [U12], [U14-6], [U24-4])

Ningún SKIP se declaró como PASS.

### Selftests del ejecutable publicado

| Selftest | Resultado | Detalle |
|---|---|---|
| `--selftest-resources` | **PASS** | 57/57 comprobaciones (tema Fluent nativo, recursos, iconos, construcción de SplashWindow y MainWindow, navegación) |
| `--selftest-contraste` | **FAIL** | 552 medidos, 6 fallas, 0 no-medidos, 0 errores |

**Fallas de contraste WCAG (6):**
1. `ConexionesView/TextBlock(styled) [Dark] '?'`: #000000 sobre #1C1C1C = 1,23:1 (req 3:1, compuesto-alpha)
2. `ConsultasView/TextBlock(styled) [Dark] 'Vales de salida por recursos'`: #FFFFFF sobre #29B3CC = 2,5:1 (req 4,5:1)
3. `ConsultasView/TextBlock(styled) [Dark] 'Extracción · MODO A · ejecutable aquí'`: #B3F3FF sobre #29B3CC = 2,04:1 (req 4,5:1)
4. `ConsultasView/TextBlock(styled) [Dark] 'SQL embebido (tablas Versat inv_*/gen_*)'`: #FFFFFF sobre #29B3CC = 2,5:1 (req 4,5:1)
5. `ConexionesView/TextBlock(styled) [Light] '?'`: #FFFFFF sobre #F4F4F4 = 1,1:1 (req 3:1, compuesto-alpha)
6. `ConsultasView/TextBlock(styled) [Light] 'Extracción · MODO A · ejecutable aquí'`: #006173 sobre #29B3CC = 2,85:1 (req 4,5:1)

**Límite identificado:** las mediciones se realizan sobre controques del árbol visual real (selftest del exe), pero no cubren todas las superficies de la aplicación cargada. No se afirmó contraste completamente validado sobre superficies reales.

---

## E. Interfaz (validación visual real)

La aplicación se ejecutó desde `artifacts\publish\DataExtractor.exe` (no un binario antiguo). Se capturaron **21 imágenes PNG auténticas** en `artifacts\evidencias\`.

| Comprobación | Resultado | Evidencia |
|---|---|---|
| Abre sin excepciones | OK | `01_ventana_principal_inicio.png` |
| Maximizada inicialmente | OK | `WindowState = Maximized` (código) + captura |
| Barra de título nativa | OK | `System.Windows.Window` con chrome nativo |
| Minimizar / maximizar-restaurar / cerrar | OK | Controles de ventana estándar WPF |
| Sin errores XAML | OK | Arranque sin excepciones XAML |
| Sin ventanas congeladas | OK | `Responding = True` |
| Navegación: 6 secciones | OK | Capturas `02` a `07` (tema oscuro) |
| 1. Inicio | OK | `02_inicio.png` |
| 2. Conexiones | OK | `03_conexiones.png` |
| 3. Consultas | OK | `04_consultas.png` |
| 4. Plan vs Real | OK | `05_plan_vs_real.png` |
| 5. Diagnóstico | OK | `06_diagnostico.png` |
| 6. Configuración | OK | `07_configuracion.png` |
| Tema Oscuro | OK | Capturas `01`-`07`, `20`, `21` |
| Tema Claro | OK | Capturas `08`-`13` |
| Tema Sistema | OK | Capturas `14`-`19` |
| Modo DEMO identificado | OK | Título "DataExtractor — DEMO", indicador "Modo DEMO — datos sintéticos" |
| Datos sintéticos | OK | Dataset determinista (semilla fija), sin SQL |
| No afirma conexión SQL Server | OK | Modo Demo sin perfiles ni credenciales |
| Catálogo de consultas | OK | Valves de salida por recursos, Comparación vistas originales, Diagnóstico de base, Plan vs Real |
| DataGrid (encabezados, columnas, filas) | OK | `20_dark_consultas_datagrid.png`, `21_dark_consultas_datagrid_scroll.png` |

**Listado de capturas de evidencia (`artifacts\evidencias\`):**
1. `01_ventana_principal_inicio.png` — Ventana principal, tema oscuro, modo DEMO
2. `02_inicio.png` — Sección Inicio
3. `03_conexiones.png` — Sección Conexiones
4. `04_consultas.png` — Sección Consultas (catálogo)
5. `05_plan_vs_real.png` — Sección Plan vs Real
6. `06_diagnostico.png` — Sección Diagnóstico
7. `07_configuracion.png` — Sección Configuración (selector de temas)
8. `08_tema_claro_inicio.png` — Tema claro, Inicio
9. `09_tema_claro_conexiones.png` — Tema claro, Conexiones
10. `10_tema_claro_consultas.png` — Tema claro, Consultas
11. `11_tema_claro_plan_vs_real.png` — Tema claro, Plan vs Real
12. `12_tema_claro_diagnostico.png` — Tema claro, Diagnóstico
13. `13_tema_claro_configuracion.png` — Tema claro, Configuración
14. `14_tema_sistema_inicio.png` — Tema sistema, Inicio
15. `15_tema_sistema_conexiones.png` — Tema sistema, Conexiones
16. `16_tema_sistema_consultas.png` — Tema sistema, Consultas
17. `17_tema_sistema_plan_vs_real.png` — Tema sistema, Plan vs Real
18. `18_tema_sistema_diagnostico.png` — Tema sistema, Diagnóstico
19. `19_tema_sistema_configuracion.png` — Tema sistema, Configuración
20. `20_dark_consultas_datagrid.png` — DataGrid con datos, tema oscuro
21. `21_dark_consultas_datagrid_scroll.png` — DataGrid con scroll, tema oscuro

---

## F. SQL (conexiones)

### Configuración soportada por la aplicación
La clase `ConnectionProfile` y `ConexionesView` permiten definir:
- Servidor (ej. `.\SQLEXPRESS`)
- Base de datos / catálogo (ej. `PacoCabrera_ANALISIS`)
- Tipo de autenticación (Windows / SQL Server)
- Usuario
- Contraseña (cifrada con DPAPI de Windows)
- `Encrypt=true` por defecto
- `TrustServerCertificate` (soportado por Microsoft.Data.SqlClient)
- Perfiles múltiples, usuario de solo lectura

### Seguridad
- Contraseñas cifradas con **DPAPI** (ámbito de usuario), nunca en claro en `connections.json`
- `PasswordProtector` con política **fail-closed**: blob inválido, legado inseguro, fallo de cifrado → rechazo sin persistir
- Escritura atómica de `connections.json` (temporal + `File.Replace`)
- Los mensajes de error no filtran contraseñas ni blobs
- La suite de pruebas lee la conexión de `DATAEXTRACTOR_TEST_CS` (variable de entorno, no archivo)

### Conexión real
**NO VALIDADA.** No se dispuso de credenciales de prueba ni autorización expresa para conectar a una base de datos real. SQL Server Express está instalado y ejecutándose en el equipo, pero no se verificó conexión efectiva con `PacoCabrera_ANALISIS` ni se restauró el respaldo de la base de análisis.

---

## G. Problemas pendientes

| # | Problema | Evidencia | Prioridad |
|---|---|---|---|
| 1 | 6 fallas de contraste WCAG sobre fondo de acento `#29B3CC` (tema Dark y Light) | `selftest_contraste.json`, ratios 1,1:1 a 2,85:1 (req 3:1 / 4,5:1) | **Alta** |
| 2 | GitHub Actions CI fallando en `windows-wpf-ui-smoke` y `ci-windows` (último run: failure) | GitHub API, runs 51981386804 / 51981386781 | **Media** |
| 3 | 12 advertencias CS86xx (nullable) en compilación Release | Salida de `dotnet build` | **Baja** |
| 4 | Conexión SQL real no validada | Sin credenciales ni autorización de prueba | **Media** |
| 5 | Contraste WCAG no medido sobre superficies reales cargadas (solo árbol de controles) | Selftest limita a controles conectados | **Media** |

---

## H. Veredicto

**Categoría 3 — EJECUCIÓN CORRECTA**

La aplicación:
- ✅ Restaura dependencias (`dotnet restore`, 10 proyectos)
- ✅ Compila en Release (0 errores)
- ✅ Genera el ejecutable Windows x64 autocontenido single-file (`DataExtractor.exe`, 62.62 MB)
- ✅ Arranca y funciona la interfaz (ventana principal, 6 secciones, 3 temas, modo DEMO)
- ✅ Pasa las pruebas automatizadas (209 OK, 0 fallos)
- ✅ Pasa el selftest de recursos (57/57)

**No se clasifica como categoría 4 (VALIDACIÓN FUNCIONAL COMPLETA) porque faltan pruebas importantes:**
- Conexión SQL real no validada (sin credenciales/autorización)
- 6 fallas de contraste WCAG sin resolver
- Contraste no medido sobre superficies reales de la aplicación cargada

---

### Archivos entregados

| Ruta | Descripción |
|---|---|
| `artifacts\publish\DataExtractor.exe` | Ejecutable publicado (win-x64, self-contained, single-file) |
| `artifacts\evidencias\*.png` | 21 capturas de evidencia de la aplicación ejecutándose |
| `artifacts\INFORME_VALIDACION_WPF_WINDOWS_004.md` | Este informe |

### Repositorio validado
- Único clon de trabajo en `C:\Users\Adrian\Downloads\DataExtractor-GitHub`
- Rama `feat/wpf-fluent-net10`, HEAD `07a5568697...`, sincronizado con remoto y PR #7
- No se hicieron push, commits, merges ni modificaciones a `main`