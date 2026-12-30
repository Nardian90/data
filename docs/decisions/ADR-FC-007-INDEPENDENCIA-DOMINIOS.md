# ADR-FC-007 — Independencia entre dominios

- **Estado:** Aceptada
- **Fecha:** 2026-12-30

## Contexto

El propietario ratificó la independencia funcional y arquitectónica respecto del motor contable, la independencia de Inteligencia de Negocio y el uso exclusivamente local de las fichas. El motor contable vive en ramas que no están en `main` (PR #9 y #10).

## Problema

Garantizar que Fichas de Costo funcione por sí mismo y que una futura integración con BI o con el motor contable no cree dependencias cruzadas.

## Alternativas

1. Integrar Fichas de Costo en el motor contable o en el sistema de plantillas de Dashboards.
2. Dominio independiente con contratos de lectura explícitos para los consumidores futuros.
3. Dominio independiente sin ningún contrato previsto.

## Decisión

Alternativa 2. Fichas de Costo no referencia Dashboards, Plan vs Real, el motor contable ni el acceso a SQL. Se define, sin implementar, `IProveedorSnapshotFichasCosto` para que BI lea datos normalizados. Ninguna ficha se convierte en asiento contable.

## Justificación

- Cumple las decisiones aprobadas.
- Un contrato de lectura versionado permite integrar más adelante sin tocar el motor.
- Evita depender de código de ramas no integradas.

## Consecuencias

- BI no mostrará fichas hasta que se implemente el contrato en una misión futura.
- El módulo se puede probar y usar sin conexión SQL y en modo Demo (mostrando «sin datos»).

## Riesgos

- Duplicación de conceptos (componentes, jerarquías) con el motor contable si este se integra; se resuelve en el contrato, no compartiendo tipos.

## Condiciones de revisión

- Fusión de los PR #9 y #10 en `main`.
- Solicitud explícita de integrar fichas en Dashboards o en la contabilidad.
