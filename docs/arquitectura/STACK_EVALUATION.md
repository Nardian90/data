# STACK_EVALUATION — Evaluación tecnológica del stack de DataExtractor

> Responde a §8 de la misión DB-REVERSE-002: ¿es C#/.NET 10/WPF la tecnología más adecuada para una aplicación de escritorio potente, escalable y distribuible como ejecutable Windows? Evaluación con fuentes oficiales (diciembre 2026).

## 1. Stack actual

C# · .NET 10 · WPF · MVVM · Microsoft.Data.SqlClient · OpenXML · `dotnet publish` · `win-x64` · `SelfContained` · `PublishSingleFile`.

## 2. Hechos verificados (fuentes oficiales)

| Tecnología | Estado (dic 2026) | Fuente |
|---|---|---|
| **.NET 10** | LTS, publicado **11-nov-2025**, soporte hasta **14-nov-2028** (3 años; últimos 6 meses solo seguridad). Parche vigente 10.0.16. | dotnet.microsoft.com/platform/support/policy/dotnet-core |
| **WPF en .NET 10** | Activo y mantenido: mejoras de rendimiento (colecciones internas, automatización UI, fuentes), más controles Fluent (TextBox, DatePicker, GridSplitter…), unificación de clipboard con WinForms, +4.000 tests unitarios de System.Xaml/WindowsBase, limpieza de código legacy (CAS/XBAP). "New versions of WPF are released yearly with .NET." | learn.microsoft.com/dotnet/desktop/wpf/whats-new/net100 |
| **WinUI 3 / Windows App SDK** | "Recomendado para apps de escritorio Windows nuevas". Mínimo **Windows 10 1809 (17763)** — compatible con el Windows 10 Enterprise del propietario. Última línea 1.8; cadencia trimestral; también **mejora apps WPF existentes** (Windows App SDK funciona junto a WPF/WinForms: notificaciones, ciclo de vida, XAML Islands). | learn.microsoft.com/windows/apps/winui/winui3 y windows-app-sdk |
| **Avalonia UI** | Framework MIT multiplataforma (Windows/macOS/Linux/iOS/Android/WASM). Versiones activas 11.3.x y 12.2 (2026). **XPF** (runtime binario-compatible con WPF para macOS/Linux) y los componentes Pro/tools requieren **licencia comercial**; Enterprise ofrece LTS ≥5 años. No es WPF: portar exige reescribir la UI. | avaloniaui.net, github.com/AvaloniaUI/Avalonia/releases |
| **Publicación single-file** | Soportado; el tamaño grande con SelfContained es **esperado** (incluye runtime+frameworks). MSIX opcional para instalación gestionada. | learn.microsoft.com/dotnet/core/deploying/single-file/overview |

## 3. Evaluación por criterios (1-5, 5 mejor)

| Criterio | WPF (.NET 10) | WinUI 3 (WASDK 1.8) | Avalonia 11/12 |
|---|---|---|---|
| 1. Rendimiento tablas grandes (virtualización) | **5** — VirtualizingStackFilter/CollectionViews maduros; DataGrid/Lista virtualizados probados en el repo | 4 — ItemsRepeater virtualiza; DataGrid aún de comunidad | 4 — virtualización propia buena |
| 2. Integración con Windows (clic derecho, DPI, multi-monitor, IME) | **5** — nativo Win32/DirectX, 20 años de madurez | **5** — Fluent/shell moderno, mismo nivel nativo | 3 — capa de compatibilidad propia |
| 3. Estabilidad | **5** — 3 versiones LTS desde 2020 en producción masiva | 3 — 5 años de vida, aún con huecos de API/controles | 4 — producción demostrada, equipo externo a Microsoft |
| 4. Soporte LTS | **5** — ligado a .NET 10 → nov-2028 | 4 — cadencia corta del WASDK; runtime como NuGet | 3 — LTS de pago (Enterprise); MIT sin LTS garantizado |
| 5. Ecosistema .NET (SqlClient, OpenXML, DI, logging) | **5** | 5 (mismo .NET) | 4 (la mayoría portan; controles de terceros propios) |
| 6. Facilidad de generar ejecutable (`dotnet publish`) | **5** — ya funcionando (62 MB self-contained) | 4 — requiere runtime WASDK/MSIX o framework-dependent + installer | 4 — publish similar, más pasos para bundling nativo |
| 7. Memoria | 4 — madura, tuneable; single-file aumenta working set inicial | 4 | 4 |
| 8. Acceso a SQL Server | **5** — Microsoft.Data.SqlClient first-class | 5 | 5 |
| 9. Mantenimiento (MVVM, tooling, community) | **5** — patrón documentado por Microsoft, herramientas estables | 4 — documentación en pleno crecimiento | 4 |
| 10. Evolución futura a otras plataformas | 2 — Windows-only (XPF de Avalonia es la única vía binaria, comercial) | 2 — Windows-only | **5** — multiplataforma nativo |
| 11. Accesibilidad (UIA, narrador, alto contraste) | **5** — UIA maduro; .NET 10 mejoró automation y HighContrast | 4 | 3 |
| 12. Costo de migración desde el estado actual | **0** (ya está) | 2 — reescritura XAML + modelo de ventana nueva | 1 — reescritura completa de UI |

**Veredicto por criterios**: WPF gana o empata en 1-9 y 11-12 para un producto Windows-only empresarial; Avalonia solo domina el criterio 10 (multiplataforma), que **no es requisito** del propietario (ejecutable Windows distribuible).

## 4. Análisis de costos de migración

- **A WinUI 3**: reescritura de XAML (namespaces, ventana/App modelo nuevo), controles equivalentes al 70-80 %, pérdida temporal de productividad de 1-2 meses por vista; a cambio Fluent moderno. **Riesgo**: controles enterprise (grids avanzados) aún de terceros; el proyecto usa DataGrid/paginación propias ya funcionales.
- **A Avalonia**: reescritura completa de la capa de presentación (XAML no binario-compatible sin XPF comercial), nueva curva de tooling; beneficio real solo si se exige Linux/macOS o web.
- **Costo de quedarse**: 0 directo; WPF recibe inversión anual de Microsoft dentro de cada .NET (evidencia .NET 10: rendimiento, Fluent, clipboard).

## 5. Opciones de publicación (distribución del EXE)

| Opción | Tamaño | Ventajas | Desventajas | Recomendación |
|---|---|---|---|---|
| **Self-contained single-file** (actual) | ~62 MB | cero dependencias, copiar y ejecutar, sin instalador ni admin | tamaño (runtime incluido); lenta primera escritura; native DLLs sueltos si hay P/Invoke | **Mantener como canal principal** |
| Framework-dependent (FDD) | ~5-15 MB | actualizaciones de runtime centralizadas | exige instalar .NET Desktop Runtime en cada puesto | opcional interno si estandarizan los puestos |
| **MSIX** | medio | instalación/desinstalación gestionada, firma, auto-actualización | requiere modo desarrollador o firma/Intune; restricciones de filesystem (MSIX packaging de apps de escritorio) | para cuando exista gestión de parque (siguiente fase) |
| Instalador clásico (MSI/InnoSetup) | medio | familiar para TI; sin sandbox | mantener actualizaciones manualmente | alternativa razonable a MSIX |

**El tamaño actual (~62 MB) no es un defecto**: es el costo documentado de incluir el runtime (fuente oficial: "the single file… is large since it includes the runtime and the framework libraries"). Distinguir escalabilidad arquitectural (módulos, consultas, streaming) del tamaño del binario.

## 6. Decisión (ratificada con evidencia)

**Conservar C# / .NET 10 / WPF.** Es LTS hasta nov-2028, con desarrollo activo demostrable (notas oficiales .NET 10), integración Windows máxima, coste de migración cero y sin ventaja técnica medible de WinUI 3 o Avalonia para un producto Windows-only. Reevaluar si: (a) aparece requisito multiplataforma real → Avalonia; (b) el shell Fluent se vuelve imprescindible → WinUI 3 o XAML Islands con Windows App SDK **sobre** WPF (sin reescritura).

Pauta de adopción incremental permitida **sin migración**: usar Windows App SDK dentro de WPF para notificaciones/ciclo de vida moderno cuando se necesiten.

## 7. Implicaciones para la arquitectura (ninguna reescritura)

La arquitectura objetivo (Application/Domain/Infrastructure + App WPF) es independiente del framework de UI: si algún día migrara, solo Presentation cambiaría. Esto ya estaba diseñado así; la evaluación lo confirma como correcto.
