# TARGET_ARCHITECTURE — Arquitectura propuesta para DataExtractor como plataforma

> Monolito modular de escritorio. Sin microservicios, sin plugins dinámicos, sin infraestructura distribuida. C#/.NET 10, WPF/MVVM, SQL Server vía Microsoft.Data.SqlClient, SQL Server Express 2022 como motor externo. Compatible con la solución actual (`net10.0` / `net10.0-windows`).

## 1. Principios rectores (derivados de la auditoría)

1. **Un solo flujo de datos → N salidas** (el Excel ya lo demuestra: una cadena AsaldoCtacentro+BDPlan alimenta 17 informes sin recalcular).
2. **El cálculo financiero es contrato del servidor** (`dbo.A*`): la plataforma consume resultados tipados y solo agrega/presenta; cualquier recálculo local exige demostración de paridad.
3. **Presentación desacoplada**: las reglas de negocio deben probarse sin WPF ni SQL (dominio puro).
4. **Evolución por strangler**: mantener el arranque validado en Windows (`78d9931`) y las capacidades existentes mientras se introducen los módulos nuevos.
5. **Seguridad por defecto**: solo lectura, credenciales DPAPI, Encrypt=true, sin datos de negocio en el repositorio.

## 2. Estructura de la solución objetivo

```text
src/
├── DataExtractor.App/          WPF + MVVM (shell, navegación, vistas, temas)
├── DataExtractor.Application/  Casos de uso y orquestación (sin referencias WPF)
├── DataExtractor.Domain/       Reglas y cálculos puros (decimal, sin I/O)
├── DataExtractor.Infrastructure/  SQL Server, archivos, exportadores, credenciales
└── DataExtractor.slnx
tests/
├── DataExtractor.Tests/        Suite de integración existente (T1-T13)
└── DataExtractor.Domain.Tests/ Pruebas unitarias de cálculo (sin BD ni UI)
```

Dependencias permitidas (regla corregida — misión DB-REVERSE-002 §9A):

- **Domain no depende de nadie**: sin referencias a Infrastructure, ni a WPF, ni a SQL, ni a Excel. Se prueba sin UI y sin conexión.
- **Application depende solo de Domain** y **define** sus abstracciones (puertos: `IConnectionFactory`, `IQueryRunner`, `IProfileStore`, `ICredentialVault`… viven en Application o Domain, no en Infrastructure).
- **Infrastructure implementa** esas abstracciones (Microsoft.Data.SqlClient, OpenXML, DPAPI, JSON). Infrastructure referencia Application/Domain; nunca al revés.
- **App (WPF) realiza la composición** mediante inyección de dependencias (`Microsoft.Extensions.DependencyInjection`): registra Implementaciones → Abstracciones y arranca Application.

```text
App ──► Application ──► Domain ◄── Infrastructure
 │            │  (define abstracciones)          │
 └────────────┴──────► Infrastructure (registra implementaciones en DI, solo en el Composition Root de App)
```

## 3. Módulos funcionales (declaración de capacidades)

| Módulo | Capacidades | Entradas | Salidas | Depende de |
|---|---|---|---|---|
| **Connections** | Perfiles dual (Windows / SQL), múltiples perfiles, puerto, DPAPI, probar conexión | Perfil activo | `IConnectionFactory`, cadena segura, estado | — |
| **QueryCatalog** | Consultas con id estable, SQL/objeto, parámetros tipados, columnas de salida, paginación, timeout, caché, versión, permisos, activo/inactivo | Catálogo (JSON versionado) | `QueryDefinition` | Connections |
| **DataEngine** | Ejecución cancelable, datasets tipados reutilizables, metadatos de ejecución (consulta+versión, perfil, parámetros, duración, filas, errores), carga/vacío/parcial/error diferenciados | `QueryDefinition` + parámetros | `PagedResult<T>` / `IAsyncEnumerable<T>` (streaming) + `ExecutionMetadata` | QueryCatalog, Connections |
| **Calculations** | Reglas de negocio puros: agregaciones, desviación plan-real, acumulados, regla de signos, política decimal y redondeo | `PagedResult<T>`/agregados + supuestos | Resultados calculados | Domain |
| **Budgets** | Escenarios, versiones, supuestos editables, comparación, trazabilidad a la consulta que los originó | Datasets + supuestos | Presupuestos versionados | Calculations |
| **Reporting** | Plantillas parametrizadas (equivalente funcional de la matriz `Correos`), exportación CSV/XLSX/PDF, paquetes por área | Resultados + plantilla | Archivos | DataEngine, Calculations |
| **Dashboard** | Modelo de widgets configurable (KPI, gráfico, tabla, comparación, alerta) con filtros compartidos Área/Año/Mes | Configuración + datasets | Vistas de widget | DataEngine, Calculations |
| **Config** | settings.json, catálogo de temas, registro de ejecuciones/logs | Preferencias | Configuración global | — |

## 4. Contrato central: resultados de datos (corregido — misión DB-REVERSE-002 §9B)

La pieza que evita duplicación: toda consulta produce resultados tipados con metadatos; presupuestos, informes, dashboard y conciliación consumen **la misma extracción**. `IReadOnlyList<T>` **no es la representación única** (una tabla de 240k filas — `AnonTodoADconCuenta` mide eso en la base real — no puede materializarse dos veces en memoria):

```csharp
// Interfaz de usuario / informes: página acotada + totales
public sealed class PagedResult<T>
{
    public IReadOnlyList<T> Items { get; init; }   // solo la página pedida
    public long TotalCount { get; init; }           // COUNT del servidor
    public int Page { get; init; }
    public int PageSize { get; init; }
    public bool HasMore { get; init; }
    // + ExecutionMetadata (ver abajo)
}

// Streaming / exportación: memoria O(1) — conserva la exportación XLSX SAX existente
public interface IQueryRunner
{
    Task<PagedResult<T>> RunPageAsync<T>(QueryDefinition q, ParamValues p,
        PageRequest page, CancellationToken ct);
    IAsyncEnumerable<T> StreamAsync<T>(QueryDefinition q, ParamValues p,
        CancellationToken ct);   // SqlCommand.ExecuteReader + yield; nunca buffer completo
}

// Metadatos de ejecución en TODOS los casos
public sealed class ExecutionMetadata
{
    public string QueryId { get; init; }
    public string QueryVersion { get; init; }
    public ConnectionSnapshot Connection { get; init; }   // perfil, sin secretos
    public IReadOnlyDictionary<string, object?> Parameters { get; init; }
    public DateTimeOffset ExecutedAt { get; init; }
    public TimeSpan Duration { get; init; }
    public long RowCount { get; init; }
    public ExecutionOutcome Outcome { get; init; }   // Completed | Empty | Partial | Error
    public string? Error { get; init; }               // clasificado, sin datos del registro
}
```

Reglas de la corrección:

1. **Modelos tipados para cálculo** (los agregados del módulo Calculations operan sobre `decimal`, no sobre `object`).
2. **Cancelación** en todas las operaciones (`CancellationToken` hasta `SqlCommand.Cancel`).
3. **Límites de memoria explícitos**: página por defecto (p. ej. 5.000 filas), tope configurable; exportar siempre en flujo (SAX ya existente en el repo).
4. **Políticas de caché explícitas**: cada `QueryDefinition` declara `CachePolicy` (None | ByParams | Singleton) y TTL; sin caché implícita por sesión.
5. Los widgets del Dashboard consumen `PagedResult` o agregados precalculados por el módulo Calculations — jamás abren su propia conexión.

## 5. Catálogo de consultas (corregido — misión DB-REVERSE-002 §9C)

El QueryCatalog contiene **exclusivamente consultas aprobadas**: definiciones con identificador estable, SQL u objeto servidor, parámetros tipados con validación, columnas de salida, versión, timeout, permiso requerido y estado activo/inactivo. **Ninguna consulta arbitraria** (texto libre del usuario) se ejecuta contra la base empresarial; el catálogo se versiona en el repositorio y solo el administrador de la plataforma aprueba altas. La definición SQL de cada objeto ya está verificada contra la base real (ver `SQL_OBJECT_CATALOG.md`).

| Id | Origen (objeto servidor, VERIFICADO) | Tipo real | Mapeo con el Excel | Uso previsto |
|---|---|---|---|---|
| `conta.saldoctacentro` | `dbo.AsaldoCtacentro` | VIEW (15 col., sin parámetros) | Q1 → BDCont (18 col: 15 + 3 fórmula) → modelo | Desviaciones plan-real, tableros, saldo por cuenta |
| `inv.gastoccosto` | `dbo.AInvGastoCCosto` | VIEW (24 col., UNION ALL, **ref. 3 partes**) | Q2 → BDVales | MODO A existente (equivalente funcional) |
| `nom.todoadcuenta` | `dbo.AnonTodoADconCuenta` | VIEW (19 col., UNION ALL ×5) | Q3 → BDNom | Nómina acumulada |
| `vtas.ventas` | `dbo.Aventas` | VIEW (27 col., filtros fijos) | Q4 → BDFact | Ventas/facturación |
| `prod.actaconc` | `dbo.AactaConcProducc` | VIEW (25 col., conceptos fijos) | Q5 → BDActa | Actas de conciliación |
| `fin.fzas80000` | `dbo.Afzas80000` | VIEW (22 col., **ref. 3 partes**) | Q6 → BDFinan | Finanzas/entidades |
| `inv.compras` | `dbo.Acompras` | VIEW (24 col., códigos concepto fijos) | Q7 → BDEntrada | Compras |
| `inv.disponta` | `dbo.ADisponta` | VIEW (14 col.) | Q8 → BDExist | Existencias |
| `plan.bdplan` | BDPlan del libro (2.664 filas, Año 2026) | datos en 02-GE | BDPlan (Plan, Key verificada) | Presupuesto del ejercicio (decisión pendiente: tabla SQL propia o importación) |

MODO B (vistas Versat `AInvGastoCCostoAlmacen`) permanece para comparación; su paridad con la consulta externa quedó **demostrada** (12 meses 2025: 11.235 líneas, sumas exactas — ver PLAN_REAL_RECONSTRUCTION §4.2).

## 6. Reutilización futura (módulo Cuadres, ejemplo de la misión)

Un futuro módulo de Cuadres consume sin copiar lógica: Connections (perfil), QueryCatalog (`conta.saldoctacentro`), DataEngine (datasets), Calculations (agregaciones comunes), Reporting (exportaciones), Config (settings). Solo aporta sus reglas propias dentro de `Domain` y sus vistas dentro de `App`.

## 7. Estrategia de migración (strangler)

1. R0 mantiene `App/Core/Tests` tal cual, corrige D1/D2 y deja D3 **medido y registrado** como deuda (su resolución es R9 — ver `ROADMAP.md` R0/R9 y `ACCEPTANCE_CRITERIA.md` §2).
2. R1 introduce `Infrastructure`/`Application`/`Domain` moviendo gradualmente `ConnectionProfileStore`, `ValesRepository` y `Exporters` tras interfaces (los usos existentes cambian de namespace, no de comportamiento).
3. R2+ añade módulos nuevos (QueryCatalog → DataEngine → Calculations → Reporting → Dashboard → Budgets).
4. Cada incremento pasa las puertas de Windows (`ACCEPTANCE_CRITERIA.md`) antes de fusionarse.

## 8. Tecnologías acordadas y excluidas

**Sí:** C#/.NET 10 LTS, WPF+MVVM, Microsoft.Data.SqlClient, SQL Server Express 2022, OpenXML (XLSX), PDF vía generación propia con librerías open-source sin licencias comerciales, JSON (System.Text.Json), DI nativa. La evaluación completa con fuentes oficiales está en `STACK_EVALUATION.md` (decisión ratificada: conservar WPF/.NET 10; WinUI 3 y Avalonia no muestran ventaja técnica medible para un producto Windows-only).
**No:** Python, Node.js, ODBC de Excel, FastAPI, Docker, MySQL/PostgreSQL, microservicios, plugins dinámicos, dependencias comerciales o de pago.

## 9. Correcciones de credenciales (misión DB-REVERSE-002 §9E)

- **Eliminar el fallback Base64** de `PasswordProtector` (hoy en `AppServices.cs:100`: si DPAPI falla, guarda la contraseña en Base64, que **no es cifrado**).
- Regla: si la protección del secreto falla, **no se guarda el secreto**; el usuario lo reintroduce. El guardado de credenciales es todo-o-nada.
- Sin secretos en texto plano, sin tokens en Git, sin contraseñas en logs, sin `Persist Security Info=True`; mantener `Encrypt=true`; no aceptar certificados inválidos en silencio (`TrustServerCertificate` solo explícito y visible en el perfil, nunca por defecto en remoto).
- Prueba de seguridad requerida: (P-SEC-1) con DPAPI saboteado, guardar perfil → el perfil se guarda **sin** contraseña y la UI lo indica; (P-SEC-2) `connections.json` en disco nunca contiene la contraseña reversible; (P-SEC-3) logs sin secreto (grep negativo).

**Estado (precisado por DOC-CONSISTENCY-003)**: lo anterior es una **decisión de diseño y un requisito de implementación pendiente**, no un cambio realizado. El defecto Base64 sigue presente en el código vigente (@`78d9931`); ninguna línea ha sido modificada y P-SEC-1..3 no se han ejecutado. Desglose completo de estados (defecto detectado / decisión / criterio / implementación pendiente / prueba no ejecutada) en la sección «Corrección de seguridad» de `CONNECTION_ANALYSIS.md`.
