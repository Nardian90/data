# CURRENT_ARCHITECTURE — Estado técnico de DataExtractor

> Auditoría del código en la referencia verificada `fix/arranque-conexiones` @ `78d9931` (cuyos cambios ya fueron fusionados a `main` vía PR #2 — árbol idéntico). Volumen: 3.580 líneas C#/XAML en 3 proyectos.

## 1. Composición de la solución

| Proyecto | Tipo | Contenido | Líneas |
|---|---|---|---|
| `src/DataExtractor.App` | WPF (`net10.0-windows`, `UseWPF`, WinExe, `AssemblyName=DataExtractor`) | Shell, 6 vistas, ViewModel global, estilos | ~2.000 |
| `src/DataExtractor.Core` | Librería (`net10.0`) | Modelos, repositorio SQL, servicios (perfiles, exportadores) | ~1.100 |
| `tests/DataExtractor.Tests` | Consola (`net10.0`) | Suite de integración T1-T13 | ~300 |
| Solución | `src/DataExtractor.slnx` | 3 proyectos | — |
| Build común | `Directory.Build.props` | `EnableWindowsTargeting=true` (compila en CI Linux) | — |

## 2. Componentes por capa

**Presentación (App):**
- `App.xaml`: sistema de estilos propio (paleta: fondo `#F4F6F9`, sidebar `#1E2A38`, primario `#2563EB`, éxito/aviso/error `#059669/#D97706/#DC2626`), estilos de controles (Input, InputPass, Combo, Botones).
- `MainWindow.xaml(.cs)`: shell con sidebar (nav a 6 módulos), indicador de conexión (elipse + texto `EstadoConexion`/`ConexionDetalle`), notificador de toasts (`Notificar`), temporizador de notificaciones.
- Vistas: `InicioView` (estado del motor), `ConexionesView` (CRUD de perfiles + probar conexión, DPAPI para contraseñas), `ConsultasView` (lanza MODO A/B), `ValesView` (filtros, paginación, exportaciones CSV/XLSX, cancelación), `DiagnosticoView` (verificación de esquema 19 tablas, rango, comparación A↔B), `ConfigView` (timeout/filas por página, abrir logs).
- `MainWindowViewModel` (`INotifyPropertyChanged`): estado global de conexión (`EstadoConexion`, `ConexionDetalle`), apoyado por singleton `AppState` (perfiles, perfil activo, contraseña en memoria, `ValesRepository`).

**Core:**
- `Models/Models.cs`: `ConnectionProfile` (contraseña cifrada DPAPI, `TrustServerCertificate`, timeout), `EngineInfo`, `ValesFiltros`, `ValeSalida`, totales, catálogos.
- `Data/SqlQueries.cs`: consultas fijas parametrizadas (MODO A `ValesSelect`, catálogos, diagnóstico, MODO B vista `AInvGastoCCostoAlmacen`, comparación), reglas: solo SELECT, límite de fecha exclusivo, orden por whitelist, paginación OFFSET/FETCH.
- `Data/ValesRepository.cs`: acceso de solo lectura con `Microsoft.Data.SqlClient`, `AddFiltros` con `SqlParameter`, cancelación vía `CancellationToken`, `GetEngineInfoAsync`, `GetEsquemaCheckAsync`, `GetVistaBAsync`, `GetComparacionAsync`.
- `Services/AppServices.cs`: `ConnectionProfileStore` (JSON en `%LOCALAPPDATA%\DataExtractor`, DPAPI CurrentUser, `Encrypt=true` por defecto), `AppSettings`, `Credencial` (DPAPI).
- `Services/Exporters.cs`: exportación en flujo — CSV con BOM (StreamWriter por bloques) y XLSX por OpenXML SAX (no carga todo en memoria).

**Tests:**
- `Program.cs`: 13 bloques (T1 motor, T2 esquema 19 tablas, T3 rango, T4 catálogos, T5 MODO A histórico, T6 último día, T7 paginación, T8 filtros, T9 regla de signos, T10 MODO B + comparación, T11 exportaciones, T12 cancelación, T13 no-modificación) — **57 comprobaciones definidas en el repo** (46 `Check` + 11 `CheckLong`). La credencial es externa (variable de entorno) desde la sanitización de la misión anterior.

## 3. Publicación

`DataExtractor.App.csproj` ya declara `RuntimeIdentifier=win-x64`, `SelfContained=true`, `PublishSingleFile=true` (con `app.manifest`, DPI PerMonitorV2). Última publicación verificada en el entorno de integración: ~62-65 MB; el usuario confirma ejecución correcta en Windows 10 (seis vistas, conexión local, exportaciones).

## 4. Defectos conocidos (confirmados en el código vigente — no ocultos)

| # | Defecto | Ubicación | Efecto | Corrección propuesta |
|---|---|---|---|---|
| D1 | `InicioVm` **no implementa `INotifyPropertyChanged`** | `Views/InicioView.xaml.cs` (clase `InicioVm`) | Las tarjetas de Inicio no reciben cambios de propiedad tras el primer render (el `Refrescar()` muta propiedades sin notificar) | Implementar INPC en `InicioVm` (o reutilizar `ObservableObject`) |
| D2 | Indicador de conexión con **rojo fijado localmente en XAML** | `MainWindow.xaml:61` (`<Ellipse ... Fill="#EF4444">`) | El valor local vence sobre los estilos/triggers; el estado base no puede re-tematizarse y cualquier estado no contemplado queda rojo | Quitar el `Fill` local y definir el color por estilo + DataTriggers (estados: Sin conexión/Probando/Conectado/Error) |
| D3 | **Deuda de rendimiento MODO B** (`ComparacionAB`): en la ejecución real del propietario en Windows, 4 comprobaciones fallaron por timeout de 240 s | Comparación A↔B (`GetComparacionAsync` contra la vista Versat `AInvGastoCCostoAlmacen`) | La comparación histórica completa no termina en 240 s | Optimizar la comparación (agregación SQL previa, claves reducidas) como incremento propio; **no mezclarla con la ingeniería inversa del Excel** |

## 5. Divergencias de suite detectadas (registro honesto)

- El repo define 57 comprobaciones; el informe de Windows del propietario reporta 52 (48 OK + 4 fallos por timeout). La suite local del propietario difiere en versión/nombres (`ComparacionAB` no existe como literal en el repo; el bloque equivalente es T10 MODO B). **No se oculta ni se re-clasifica ningún fallo**: los 4 timeouts son deuda reconocida (D3).
- El entorno de integración (Linux) puede compilar y publicar (`EnableWindowsTargeting`), pero **no ejecuta WPF ni conecta a la base Versat**: las pruebas funcionales gráficas y de integración completa solo son ejecutables en Windows con la base restaurada.

### 5.1 Naturaleza real del test runner (corregido — misión DB-REVERSE-002 §9D)

La suite T1-T13 **es una aplicación de consola, no un proyecto VSTest**: se ejecuta con

```powershell
dotnet run --project tests/DataExtractor.Tests -c Release
```

(no con `dotnet test`; el proyecto no referencia `Microsoft.NET.Test.Sdk` ni genera resultados TRX). La suite escribe un resumen y **debe terminar con código de salida distinto de cero cuando alguna comprobación falla**; eso ya permite usarla como puerta en CI (`dotnet run ...; if ($LASTEXITCODE -ne 0) { exit 1 }`). `dotnet test` **no es evidencia** de esta suite y viceversa: la evidencia válida es la salida de la consola + código de exit. Migrar a VSTest/xUnit queda registrado como mejora de infraestructura, no como requisito de paridad.

Evidencia adicional de esta misión: la misma `ComparacionAB` que agotaba 240 s en Windows completó 2025 completo contra la base real en **841 ms** en el laboratorio (paridad exacta; ver `DATABASE_REVERSE_ENGINEERING.md` §7) — el timeout es deuda de entorno, no de la consulta.

## 6. Capacidades presentes vs. requeridas por la plataforma

| Capacidad (misión PLATFORM) | Estado actual |
|---|---|
| Motor de conexiones (dual A/B, perfiles múltiples, puerto) | Base presente (`ConnectionProfileStore`); falta campo puerto y selección de perfil por defecto desde UI |
| Catálogo central de consultas | Ausente (consultas fijas en `SqlQueries.cs`) — punto de partida válido |
| Datasets tipados reutilizables con metadatos de ejecución | Ausente |
| Motor de cálculos (dominio puro) | Ausente (regla de signos delegada a SQL) |
| Presupuestos/escenarios | Ausente |
| Dashboard configurable | Ausente (solo Diagnostico/Vales) |
| Sistema visual/temas | Base de estilos presente; sin temas claro/oscuro/sistema ni chrome personalizado |
| Exportaciones | CSV/XLSX en flujo presentes; PDF ausente |
| Distribución (correo) | Ausente (el Excel la hace con Outlook/VBA) |

## 7. Decisiones de conservación

- **Se conserva** el arranque corregido (`78d9931`), la capa Core (repositorio, consultas fijas, exportadores en flujo), el almacenamiento DPAPI de perfiles y la suite T1-T13 como base de regresión.
- **No se reemplaza ninguna implementación funcional** en esta misión: la propuesta evolutiva está en `TARGET_ARCHITECTURE.md` y se ejecutará por incrementos (ver `ROADMAP.md`).
