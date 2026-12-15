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

Dependencias permitidas (siempre hacia el interior): `App → Application → Domain`; `Application/Domain → Infrastructure` solo vía interfaces (inyección de dependencias con el contenedor nativo `Microsoft.Extensions.DependencyInjection`).

## 3. Módulos funcionales (declaración de capacidades)

| Módulo | Capacidades | Entradas | Salidas | Depende de |
|---|---|---|---|---|
| **Connections** | Perfiles dual (Windows / SQL), múltiples perfiles, puerto, DPAPI, probar conexión | Perfil activo | `IConnectionFactory`, cadena segura, estado | — |
| **QueryCatalog** | Consultas con id estable, SQL/objeto, parámetros tipados, columnas de salida, paginación, timeout, caché, versión, permisos, activo/inactivo | Catálogo (JSON versionado) | `QueryDefinition` | Connections |
| **DataEngine** | Ejecución cancelable, datasets tipados reutilizables, metadatos de ejecución (consulta+versión, perfil, parámetros, duración, filas, errores), carga/vacío/parcial/error diferenciados | `QueryDefinition` + parámetros | `DataSet<T>` + `ExecutionMetadata` | QueryCatalog, Connections |
| **Calculations** | Reglas de negocio puros: agregaciones, desviación plan-real, acumulados, regla de signos, política decimal y redondeo | `DataSet<T>` + supuestos | Resultados calculados | Domain |
| **Budgets** | Escenarios, versiones, supuestos editables, comparación, trazabilidad a la consulta que los originó | Datasets + supuestos | Presupuestos versionados | Calculations |
| **Reporting** | Plantillas parametrizadas (equivalente funcional de la matriz `Correos`), exportación CSV/XLSX/PDF, paquetes por área | Resultados + plantilla | Archivos | DataEngine, Calculations |
| **Dashboard** | Modelo de widgets configurable (KPI, gráfico, tabla, comparación, alerta) con filtros compartidos Área/Año/Mes | Configuración + datasets | Vistas de widget | DataEngine, Calculations |
| **Config** | settings.json, catálogo de temas, registro de ejecuciones/logs | Preferencias | Configuración global | — |

## 4. Contrato central: `DataSet<T>`

La pieza que evita duplicación (requerimiento §2 de la misión): toda consulta produce un dataset tipado con metadatos; presupuestos, informes, dashboard y conciliación consumen **el mismo dataset**.

```csharp
public sealed class DataExtract<T>
{
    public string QueryId { get; init; }          // p.ej. "conta.saldoctacentro"
    public string QueryVersion { get; init; }
    public ConnectionSnapshot Connection { get; init; }  // perfil, sin secretos
    public IReadOnlyDictionary<string, object?> Parameters { get; init; }
    public DateTimeOffset ExecutedAt { get; init; }
    public TimeSpan Duration { get; init; }
    public int RowCount { get; init; }
    public ExecutionOutcome Outcome { get; init; }  // Completed | Empty | Partial | Error
    public IReadOnlyList<T> Rows { get; init; }
}
```

## 5. Catálogo de consultas — primera carga (derivada del Excel, sin inventar)

| Id | Origen (objeto servidor) | Mapeo con el Excel | Uso previsto |
|---|---|---|---|
| `conta.saldoctacentro` | `dbo.AsaldoCtacentro` | Q1 → BDCont → modelo | Desviaciones plan-real, tableros, saldo por cuenta |
| `inv.gastoccosto` | `dbo.AInvGastoCCosto` | Q2 → BDVales | MODO A existente (equivalente funcional) |
| `nom.todoadcuenta` | `dbo.AnonTodoADconCuenta` | Q3 → BDNom | Nómina acumulada |
| `vtas.ventas` | `dbo.Aventas` | Q4 → BDFact | Ventas/facturación |
| `prod.actaconc` | `dbo.AactaConcProducc` | Q5 → BDActa | Actas de conciliación |
| `fin.fzas80000` | `dbo.Afzas80000` | Q6 → BDFinan | Finanzas/entidades |
| `inv.compras` | `dbo.Acompras` | Q7 → BDEntrada | Compras |
| `inv.disponta` | `dbo.ADisponta` | Q8 → BDExist | Existencias |
| `plan.bdplan` | plan (hoy en `02-Costo.xlsm`) | BDPlan | Presupuesto del ejercicio (pendiente decidir: migrar a tabla SQL o importar) |

MODO B (vistas Versat `AInvGastoCCostoAlmacen`) permanece disponible para comparación. La definición SQL de los objetos se completará desde el servidor (pendiente §G del informe).

## 6. Reutilización futura (módulo Cuadres, ejemplo de la misión)

Un futuro módulo de Cuadres consume sin copiar lógica: Connections (perfil), QueryCatalog (`conta.saldoctacentro`), DataEngine (datasets), Calculations (agregaciones comunes), Reporting (exportaciones), Config (settings). Solo aporta sus reglas propias dentro de `Domain` y sus vistas dentro de `App`.

## 7. Estrategia de migración (strangler)

1. R0 mantiene `App/Core/Tests` tal cual y corrige D1/D2/D3.
2. R1 introduce `Infrastructure`/`Application`/`Domain` moviendo gradualmente `ConnectionProfileStore`, `ValesRepository` y `Exporters` tras interfaces (los usos existentes cambian de namespace, no de comportamiento).
3. R2+ añade módulos nuevos (QueryCatalog → DataEngine → Calculations → Reporting → Dashboard → Budgets).
4. Cada incremento pasa las puertas de Windows (`ACCEPTANCE_CRITERIA.md`) antes de fusionarse.

## 8. Tecnologías acordadas y excluidas

**Sí:** C#/.NET 10 LTS, WPF+MVVM, Microsoft.Data.SqlClient, SQL Server Express 2022, OpenXML (XLSX), PDF vía generación propia con librerías open-source sin licencias comerciales, JSON (System.Text.Json), DI nativa.
**No:** Python, Node.js, ODBC de Excel, FastAPI, Docker, MySQL/PostgreSQL, microservicios, plugins dinámicos, dependencias comerciales o de pago.
