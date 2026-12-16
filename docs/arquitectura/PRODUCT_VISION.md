# PRODUCT_VISION — Visión estratégica y propuesta de valor de DataExtractor

> **Documento rector del expediente.** Define qué es DataExtractor como producto, el valor que debe aportar a las empresas y los criterios con los que se juzgan las decisiones técnicas. El resto de los documentos de `docs/arquitectura/` se interpreta subordinado a esta visión: cuando una decisión de implementación entre en tensión con ella, prevalece la visión.

**Estado:** vigente · **Versión:** 1.0 · **Incorporado al expediente:** 2026-12-16 · **Autor:** propietario del producto.

---

## 1. Propósito del producto

DataExtractor no es simplemente una herramienta para extraer datos de SQL Server, importar archivos Excel o reproducir informes existentes.

Es una plataforma modular de inteligencia, planificación, análisis y gestión empresarial, diseñada para aportar capacidades que sistemas transaccionales como VERSAT no ofrecen o no resuelven con la flexibilidad requerida.

Su propuesta de valor consiste en transformar información empresarial procedente de diferentes fuentes en modelos organizados, herramientas de planificación, indicadores de gestión, análisis, reportes y mecanismos de control que permitan a las empresas mejorar su gestión y toma de decisiones.

DataExtractor debe complementar los sistemas transaccionales, no intentar sustituirlos innecesariamente.

## 2. Principio fundamental: los datos deben generar valor

La importación de información no constituye el resultado final del producto. Es el punto de partida.

El sistema debe ser capaz de:

- Importar información desde bases de datos, VERSAT, Excel y otras fuentes que se incorporen en el futuro.
- Identificar, organizar y relacionar la información.
- Normalizar estructuras y clasificar registros.
- Validar integridad, consistencia y calidad de los datos.
- Mantener la trazabilidad entre los resultados analíticos y sus fuentes originales.
- Reutilizar un mismo conjunto de datos en diferentes módulos, cálculos, indicadores, planes y reportes.

Debe existir una separación clara entre los datos originales, los datos normalizados, el modelo semántico empresarial y los resultados calculados.

No se deben duplicar innecesariamente las reglas de negocio ni implementar cálculos diferentes para cada pantalla.

## 3. Planificación empresarial flexible

Uno de los módulos centrales será la planificación empresarial.

No debe limitarse a reproducir el presupuesto de un Excel específico. Debe proporcionar infraestructura para que cada empresa pueda construir y administrar sus propios modelos de planificación.

Debe permitir:

- Crear planes desde cero o a partir de plantillas.
- Configurar períodos, años, meses y horizontes de planificación.
- Definir áreas, centros de costo, cuentas, partidas, productos y otras dimensiones.
- Incorporar fórmulas y reglas de cálculo configurables.
- Comparar Plan vs. Real.
- Analizar desviaciones en valores absolutos y relativos.
- Crear escenarios, versiones y previsiones.
- Establecer metas, límites y responsables.
- Consolidar información desde distintos niveles organizativos.

El objetivo es que las plantillas prediseñadas faciliten el trabajo inicial, pero nunca constituyan una limitación para el usuario avanzado.

## 4. Analítica, KPI, dashboards y reportes

La plataforma debe incluir un sistema de analítica empresarial configurable.

Los usuarios deben disponer de plantillas profesionales de dashboards, indicadores y reportes, así como herramientas para construir sus propias vistas.

Debe contemplar:

- KPI financieros, económicos, operativos y de gestión.
- Indicadores configurables mediante fórmulas y parámetros.
- Objetivos, umbrales, alertas y tendencias.
- Análisis histórico y comparativo.
- Filtros y segmentación por diferentes dimensiones.
- Desglose desde indicadores consolidados hasta los registros que los originan.
- Diseñador de dashboards.
- Diseñador de reportes.
- Exportación y distribución controlada de informes.

La experiencia debe ser suficientemente sencilla para un usuario sin conocimientos avanzados de Excel y suficientemente potente para un analista experto.

## 5. Extensión hacia costos y contabilidad

La arquitectura debe permitir incorporar progresivamente módulos especializados, sin que sea necesario reconstruir el núcleo de la plataforma.

Entre ellos:

### Gestión de costos
- Fichas de costo.
- Estructuras de costos.
- Materiales, salarios, gastos indirectos y otros componentes.
- Cálculos y análisis de costos unitarios y totales.
- Comparaciones entre costos planificados y reales.
- Configuración de metodologías y reglas de costeo.

### Motor de validaciones contables
- Reglas de igualdad y consistencia entre saldos.
- Validación de relaciones entre cuentas.
- Comprobación de porcentajes y proporciones.
- Validaciones de cierres contables.
- Detección de saldos anormales y diferencias.
- Reglas personalizadas por empresa, período, cuenta o grupo de cuentas.

Las reglas deben ser configurables, versionadas y auditables. No deben quedar dispersas como condiciones rígidas dentro del código.

Ejemplo conceptual: verificar que Activo = Pasivo + Patrimonio, o comprobar que el saldo de una cuenta representa un porcentaje determinado de un conjunto de cuentas. Las expresiones, signos, tolerancias y cuentas involucradas deben poder parametrizarse conforme a la regla contable aplicable.

### Operaciones contables asistidas
En fases posteriores, la plataforma podrá preparar operaciones tales como cierres de cuentas, cálculos de traspaso, generación de comprobantes y propuestas de asientos contables.

Por ejemplo, analizar una cuenta de proceso como la 700, determinar los importes que deben cerrarse y preparar el comprobante correspondiente, sujeto a reglas contables verificadas y autorización del usuario.

Estas funcionalidades requieren controles de seguridad, vista previa, aprobación, trazabilidad, registro de ejecución y mecanismos para evitar operaciones duplicadas o no autorizadas. No deben realizar escrituras directas en sistemas externos sin una integración expresamente diseñada y autorizada.

## 6. Dos niveles de experiencia: usuario inicial y usuario experto

La plataforma debe atender dos niveles de utilización:

**Modo guiado:** el usuario dispone de plantillas profesionales, asistentes de configuración, indicadores predefinidos, informes y dashboards listos para utilizar.

**Modo avanzado:** el usuario puede modificar plantillas, crear modelos, definir dimensiones, configurar fórmulas, establecer reglas, construir dashboards y diseñar reportes a su medida.

No se deben crear dos plataformas distintas. Ambos niveles deben utilizar el mismo motor de datos, cálculos, reglas y visualización.

## 7. Principios arquitectónicos obligatorios

La arquitectura debe ser modular y extensible. Se debe evitar un monolito rígido y también evitar introducir microservicios o complejidad innecesaria.

El núcleo debe proporcionar servicios reutilizables de:

- Integración e importación de datos.
- Normalización y validación.
- Modelo semántico empresarial.
- Motor de consultas y cálculos.
- Motor de fórmulas y reglas.
- Planificación y escenarios.
- KPI y analítica.
- Construcción de dashboards.
- Diseño y generación de reportes.
- Auditoría, permisos y trazabilidad.

Los módulos especializados deben consumir estos servicios en lugar de implementar sus propios motores aislados.

Las reglas de negocio deben estar separadas de la interfaz, ser comprobables mediante pruebas automatizadas y conservar su definición y versión.

## 8. Desarrollo por etapas: visión amplia, ejecución disciplinada

Esta visión define el destino del producto, no significa que todos los módulos deban implementarse simultáneamente.

El desarrollo debe avanzar por fases con entregables verificables:

1. Estabilización técnica, seguridad y confiabilidad de conexiones.
2. Importación, normalización y catálogo de datos.
3. Motor común de consultas, cálculos y reglas.
4. Planificación empresarial y análisis Plan vs. Real.
5. KPI, dashboards y reportes configurables.
6. Gestión de costos y fichas de costo.
7. Validaciones y controles contables.
8. Operaciones contables asistidas y autorizadas.

Cada fase debe demostrar valor funcional antes de avanzar.

## 9. Criterio definitivo de éxito

DataExtractor no será exitoso por tener muchas pantallas, importar miles de filas o reproducir fielmente un libro Excel.

Será exitoso cuando un usuario empresarial pueda importar información, obtener herramientas de gestión útiles desde plantillas prediseñadas, analizar su negocio con libertad y construir progresivamente sus propios modelos, indicadores, dashboards y reportes sin depender de un especialista en Excel o programación.

La tecnología debe servir a este propósito. No se debe permitir que las decisiones de implementación reduzcan la visión del producto a una simple herramienta de extracción de datos.

---

## 10. Correspondencia con el expediente técnico

> Nota de integración añadida al incorporar la visión al expediente (16-dic-2026): relación entre las áreas de esta visión y los documentos técnicos que la desarrollan, con su cobertura actual. Registro honesto, sin presentar como existente lo que está planificado.

| Área de la visión | Documentos que la desarrollan | Cobertura actual |
|---|---|---|
| Propósito y principio «los datos deben generar valor» (§1-2) | `DATA_LINEAGE.md` (trazabilidad origen→resultado), `TARGET_ARCHITECTURE.md` §4 (dataset tipado único con `ExecutionMetadata`; una extracción → N consumos) | Parcial: el modelo semántico y la normalización plenos quedan como ampliación futura |
| Planificación empresarial flexible (§3) | `PLAN_REAL_RECONSTRUCTION.md` (reglas Plan/Real/Desviación verificadas contra la base de pruebas), `CLASSIFIER_MAPPING.md` (dimensiones Área/CC/Subelemento/Subgrupo/Partida/Mes), `ROADMAP.md` R3/R5 | R3 reproduce el flujo de referencia; plantillas y escenarios configurables en R5 |
| Analítica, KPI, dashboards y reportes (§4) | `TARGET_ARCHITECTURE.md` §3 (módulos Dashboard/Reporting), `UI_DESIGN_SPEC.md` (KpiCard, SlicerBar, diseñador), `ROADMAP.md` R4/R7 | Planificada (R4/R7), no implementada |
| Extensión a costos y contabilidad (§5) | — | **Sin cobertura en R0-R9**: fases 6-8 de la visión; requerirán expediente y criterios de aceptación propios cuando les corresponda |
| Dos niveles de experiencia (§6) | `UI_DESIGN_SPEC.md` §5 (experiencia guiada y avanzada sobre el mismo motor), `WORKFLOWS.md` (uso real del Excel de referencia) | Parcial |
| Principios arquitectónicos obligatorios (§7) | `TARGET_ARCHITECTURE.md` §1-§3 (monolito modular, motores comunes, dependencias hacia el dominio), `STACK_EVALUATION.md` (stack ratificado: C#/.NET 10/WPF) | Vigente como regla de diseño |
| Desarrollo por etapas (§8) | `ROADMAP.md` (R0-R9 con puertas), `ACCEPTANCE_CRITERIA.md` (puertas de calidad y casos dorados) | Fases 1-5 de la visión ↔ R0-R7 (la normalización y el modelo semántico plenos quedan como ampliación); fases 6-8 pendientes de planificación propia |
| Trazabilidad, auditoría y seguridad (transversal) | `ACCEPTANCE_CRITERIA.md` §3, `CONNECTION_ANALYSIS.md` (corrección DPAPI sin fallback Base64), `TEST_DATABASE_RUNBOOK.md` (laboratorio y casos dorados GD-1..GD-4) | Vigente |

**Regla de interpretación:** la visión define el destino del producto; el roadmap define el orden de ejecución. Ningún incremento debe reducir la visión a «una simple herramienta de extracción de datos», y ninguna fase avanza con defectos críticos de integridad, seguridad o confiabilidad pendientes en sus dependencias.
