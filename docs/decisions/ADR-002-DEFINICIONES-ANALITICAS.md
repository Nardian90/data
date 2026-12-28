# ADR-002 — Definiciones analíticas y agregación en SQL Server

- **Estado:** Aceptada (MISIÓN 012)
- **Fecha:** 2026-12-28

## Contexto

La MISIÓN 012 introduce KPI y dashboards sobre la base Versat real
(`PacoCabrera`, 87 142 filas en la vista de saldos). Las reglas contables
las proporciona el usuario (misión §14) y su validación es suya, no nuestra
(misión §4).

## Problema

Cómo calcular indicadores reutilizables por varios widgets (KPI, gráficos,
matriz, detalle) sin duplicar SQL, sin descargar tablas enteras a memoria y
sin que la presentación pueda redefinir la semántica contable.

## Alternativas

1. **Calcular en C# descargando filas** — descarga 87k filas para una tarjeta;
   incumple §25 y multiplica consultas.
2. **SQL por widget** — duplica fórmulas entre el KPI y su detalle; deriva
   en definiciones contradictorias (prohibido por §22).
3. **Definiciones analíticas declarativas + proveedor SQL único** con
   agregados `GROUP BY` en el motor y detalle paginado reutilizando el
   `ConsultaEjecutor` existente.
4. **Motor semántico universal** — explícitamente fuera de alcance (misión §24/§36).

## Decisión

Alternativa 3:

- `DefinicionAnalitica` (registro central): id, origen SQL, medida SQL con
  agregación, dimensiones, filtros permitidos, **regla aprobada por el
  usuario** (texto literal) y visualizaciones que admite.
- `ProveedorAnaliticoSql`: serie mensual, matriz de control, saldo
  acumulado, desgloses y detalle paginado; SQL parametrizado con tipos
  explícitos (`SqlDbType`), asíncrono y cancelable; **una consulta por
  definición por actualización**, compartida entre widgets.
- El detalle usa el MISMO SQL que el resumen (constantes compartidas
  `DetalleSelect`/`DetalleOrden`), vía el mismo ejecutor que las 8 consultas.

## Justificación

La vista `dbo.AsaldoCtacentro` ya contiene el agregado natural
(cuenta × subelemento × mes con `Importe`); pedirle `SUM()` agrupado es más
barato y más exacto que materializar en el cliente (los tiempos medidos en
la fase `kpi` son de milisegundos). La regla contable queda escrita en la
definición y es la única fuente de verdad: el editor visual no la toca.

## Consecuencias

- Positivas: cero SQL duplicado; KPI y detalle no pueden divergir; agregar
  una definición nueva es declarativo y queda reutilizable por cualquier
  plantilla.
- Negativas: el proveedor crecerá con cada familia de indicadores (aceptado:
  mejor eso que fórmulas dispersas); las definiciones viven en código, así
  que una regla contable corregida exige un commit (coherente con la
  responsabilidad contable del usuario).
