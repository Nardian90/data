# PRODUCT_VISION — Visión estratégica y propuesta de valor de DataExtractor

> **Documento rector del expediente.** Define qué es DataExtractor como producto, el valor que debe aportar a las empresas y los criterios con los que se juzgan las decisiones técnicas. El resto de los documentos de `docs/arquitectura/` se interpreta subordinado a esta visión: cuando una decisión de implementación entre en tensión con ella, prevalece la visión.

**Estado:** vigente · **Versión:** 1.1 · **Incorporado al expediente:** 2026-12-16 (fecha civil local del propietario, Cuba, UTC-5; los commits de GitHub de esa jornada llevan marcas UTC) · **Autor:** propietario del producto. Revisión DOC-CONSISTENCY-003: §10.1 aclaración de jerarquía con restricciones obligatorias; sin cambios en las secciones 1-9. CONTINUATION-005: sin cambios de contenido en la visión; actualiza la referencia de estado de la reconciliación en §10.1 (cerrada con evidencia).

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

## 10. Correspondencia con el expediente técnico (estado al 2026-12-16)

| Área de la visión (§) | Documento técnico | Estado de cobertura |
|---|---|---|
| §2 Importar/normalizar/trazar | `DATA_LINEAGE.md`, `CLASSIFIER_MAPPING.md`, `SQL_OBJECT_CATALOG.md` | Cubierto en análisis: linaje, mapeo 18/18 y catálogo de los 8 objetos VIEW verificados. La implementación en la plataforma es R1-R2 (`ROADMAP.md`). |
| §3 Planificación flexible | `PLAN_REAL_RECONSTRUCTION.md`, `ROADMAP.md` R3/R5 | Paridad Plan vs Real demostrada (BDPlan.Key 2.664/2.664; GD-1..GD-4); infraestructura de escenarios = R5. |
| §4 KPI/dashboards/reportes | `UI_DESIGN_SPEC.md` (KpiCard, SlicerBar), `ROADMAP.md` R4/R7 | Especificado; sin implementar (R4+). |
| §5 Costos y contabilidad | — | **Sin cobertura en R0-R9**: requiere plan propio (fases 6-8 de §8). |
| §6 Modo guiado/avanzado | `UI_DESIGN_SPEC.md`, `TARGET_ARCHITECTURE.md` §3 | Especificado (plantillas + configurabilidad del QueryCatalog); sin implementar. |
| §7 Principios arquitectónicos | `TARGET_ARCHITECTURE.md` (monolito modular, motores comunes), `STACK_EVALUATION.md` | Propuesta ratificada; el código actual es App/Core/Tests (R1 lo introduce). |
| §8 Desarrollo por etapas | `ROADMAP.md` R0-R9, `ACCEPTANCE_CRITERIA.md` | Alineado: la fase 1 del plan (estabilización) = R0-R1; el MVP Desviaciones = fases 2-4. |
| §9 Criterio de éxito | `ACCEPTANCE_CRITERIA.md` §4 (casos dorados) | Verificación por paridad con el Excel; aplicable desde R3. |

### 10.1 Jerarquía de la visión frente a restricciones obligatorias (DOC-CONSISTENCY-003)

La visión gobierna la **dirección estratégica y los criterios de valor empresarial**; es la instancia superior para juzgar hacia dónde evoluciona el producto. Sin embargo, **la visión no invalida restricciones obligatorias** de:

- seguridad (protección de credenciales, eliminación del fallback Base64, cifrado),
- integridad de datos (paridad, casos dorados, no alterar cifras),
- privacidad (no publicar datos de negocio, anonimización),
- permisos y autorizaciones explícitas del propietario,
- cumplimiento normativo,
- criterios de aceptación acordados (`ACCEPTANCE_CRITERIA.md`).

Cuando exista tensión entre una aspiración de producto y una restricción obligatoria, el agente debe **presentar una alternativa que preserve ambas en la mayor medida posible** y documentar el compromiso adoptado (qué se conserva de la aspiración, qué restricción se satisface y qué se difiere). La visión no se usa para justificar saltarse una puerta de calidad, una prueba de seguridad ni una autorización pendiente.
