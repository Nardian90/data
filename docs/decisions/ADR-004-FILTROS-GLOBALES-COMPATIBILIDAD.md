# ADR-004 — Filtros globales del dashboard y compatibilidad por definición

- **Estado:** Aceptada (MISIÓN 013)
- **Fecha:** 2026-12-29

## Contexto

La MISIÓN 012 introdujo filtros globales mínimos (ejercicio y período). La
MISIÓN 013 exige filtros «realmente funcionales» con búsqueda incremental,
multi-selección y contexto conservado, sobre cinco definiciones analíticas
cuyas reglas contables fijan el prefijo de cuenta de cada una.

## Problema

Qué filtros ofrecen valor global, cómo evitar que contradigan las reglas de
las definiciones, y cómo garantizar que ningún widget ignore un filtro en
silencio ni que la aplicación de un filtro dispare consultas inesperadas.

## Alternativas

1. **Todos los filtros de la fuente como globales** (cuenta, subelemento,
   partida, moneda, centro) — contradice reglas aprobadas (una cuenta global
   vaciaría la definición 900) y llena la barra de controles decorativos.
2. **Filtros solo por widget** — pierde la exploración coordinada que pide la
   misión y multiplica consultas.
3. **Filtros dimensionales globales (centro de costo, moneda) + temporales
   (ejercicio/período) con semántica declarada por definición**, aplicación
   por pasos y herencia configurable por widget.**

## Decisión

Alternativa 3, con estas reglas:

- **Dimensionales SQL** (aplican al predicado): centro de costo
  (multi-selección `IN (@ccN…)`) y moneda. Valores solo de catálogos SQL,
  enlazados como parámetros.
- **Semántica declarada por definición** (misma tabla en
  `docs/FILTROS_DATAEXTRACTOR.md` §6.3): ejercicio es filtro en las nominales
  y CORTE en la 731; período es presentación/corte, nunca filtro.
- **Cuenta/subcuenta NO son globales**: cada definición fija su prefijo por
  regla aprobada; profundizar por subcuenta es función del drill-down.
- **Aplicación por pasos**: los cambios marcan «modificado» y solo consultan
  con «Aplicar filtros»; «Descartar cambios» restaura. Sin consultas
  sorpresivas.
- **Herencia por widget**: por defecto hereda; si no hereda, usa centros
  específicos y su cabecera muestra el chip «filtros propios» — nunca
  silencio.
- **Cache por (definición, filtros efectivos)**: los widgets con los mismos
  filtros comparten UNA consulta por actualización.

## Justificación

El riesgo dominante es romper la integridad del indicador (un filtro que
contradice la regla contable) o confundir al usuario (filtros decorativos,
consultas sorpresa). La medición real documentó además que la cuenta 900
lleva `[C Costo] NULL en 2026: el filtro aplicado con rigor la deja vacía —
se documenta, no se «corrige».

## Consecuencias

- Positivas: exploración coordinada real (fase `filtrosdash`: 10 OK contra
  SQL directo), cero consultas duplicadas, comportamiento predecible.
- Negativas: añadir una dimensión global nueva exige declarar su semántica
  en cada definición (coste deliberado: protege la integridad).
