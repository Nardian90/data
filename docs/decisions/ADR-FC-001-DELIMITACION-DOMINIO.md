# ADR-FC-001 — Delimitación del dominio Fichas de Costo

- **Estado:** Aceptada (MISIÓN 002; decisiones del propietario ratificadas)
- **Fecha:** 2026-12-30

## Contexto

La MISIÓN 001 concluyó que el módulo Fichas de Costo de ADNegocio es portable a DataExtractor con condiciones. DataExtractor es una aplicación de escritorio C#/WPF/.NET 10 con una solución modular en evolución: módulos que dependen solo de `Platform.Domain` y `Platform.Application`, un registro de módulos ceremonial y trabajo pendiente en ramas (PR #10, motor contable).

## Problema

Delimitar qué pertenece a Fichas de Costo y qué no, de modo que el nuevo dominio conviva con Extracción de datos, Plan vs Real, Dashboards y el futuro motor contable sin dependencias cruzadas.

## Alternativas

1. **Nuevo proyecto `DataExtractor.Modules.FichasCosto`** que solo depende de `Platform.Domain` y `Platform.Application`, con la vista en `App`.
2. Añadir el dominio dentro de `DataExtractor.Core`, junto a Consultas y Analytics (precedente del motor contable en la rama `feat/motor-contable-014`).
3. Convertir Fichas de Costo en un módulo del sistema de plantillas de Dashboards.

## Decisión

Alternativa 1. Fichas de Costo es un dominio independiente con su propio modelo, motor, perfil metodológico, persistencia documental JSON local y vista WPF. No referencia `DataExtractor.Core`, `Platform.Runtime`, `Platform.Infrastructure`, `AppState` ni SQL Server.

## Justificación

- Es la convención documentada y aplicada por el módulo Plan vs Real (`DataExtractor.Modules.PlanReal.csproj`).
- Evita arrastrar `Microsoft.Data.SqlClient` y OpenXML al motor de cálculo y cierra por construcción la posibilidad de escribir en bases Versat.
- Mantiene el motor comprobable sin WPF ni base de datos.

## Consecuencias

- Se crea un proyecto nuevo y se registra en `DataExtractor.slnx` y en `DataExtractor.App.csproj` (misión 003).
- La exportación XLSX/CSV se implementa fuera del módulo, sobre las celdas tipadas que este produce.
- La composición se hace en la vista, como hace hoy `PlanRealView.Componer()`.

## Riesgos

- Duplicación temporal de utilidades (escritura atómica de JSON) respecto del PR #10; se acepta para no depender de código no integrado.
- Si el motor contable se integra en `main`, deberá respetar esta frontera (ADR-FC-007).

## Condiciones de revisión

- Fusiones de los PR #9 y #10 en `main`.
- Aparición de un contenedor de dependencias o de una raíz de composición en la aplicación.
