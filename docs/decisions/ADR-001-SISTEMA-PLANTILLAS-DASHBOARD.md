# ADR-001 — Sistema de plantillas de dashboard y persistencia JSON

- **Estado:** Aceptada (MISIÓN 012)
- **Fecha:** 2026-12-28

## Contexto

La MISIÓN 012 exige un sistema de dashboards configurable (misión §5), no una
ventana rígida. La aplicación es un producto de escritorio mono-usuario
con perfiles de conexión locales; no hay servidor de aplicación ni base de
datos de la aplicación.

## Problema

Cómo representar plantillas del sistema, dashboards personalizados y
widgets, y dónde persistir la configuración del usuario, permitiendo migrar
mañana a una base de datos sin reescribir el sistema.

## Alternativas

1. **Dashboards fijos por XAML** — simple, pero cada nuevo panel exige
   reprogramar; contradice la visión de plataforma.
2. **Serialización de objetos C# (BinaryFormatter/direct cast)** — inseguro
   (ejecución de código), imposible de migrar o auditar.
3. **JSON versionado en el perfil local** (`%LocalAppData%/DataExtractor/Dashboards`)
   con abstracción `IDashboardTemplateStore` — archivos inspeccionables,
   migrables, triviales de sincronizar o mover a SQL Server después.
4. **SQLite/SQL Server desde ya** — infraestructura desproporcionada hoy y
   acopla el diseño al almacén.

## Decisión

Alternativa 3: cuatro conceptos separados (plantilla / dashboard
personalizado / widget / definición analítica), catálogo de widgets con
capacidades declaradas, y `JsonDashboardTemplateStore` con:

- **Envoltorio con `esquema` versionado** (v1) y punto único de migración.
- **Validación al guardar**: identificadores de definiciones y widgets
  registrados, cuadrícula 12 columnas, tamaños acotados.
- **Protección del sistema**: las plantillas del sistema viven en el código;
  el store rechaza guardar/eliminar sobre sus ids.
- **Recuperación**: un JSON dañado se renombra a `*.invalido-<ts>` y la
  galería sigue funcionando.
- **Exportación/importación controlada**: el JSON nunca contiene SQL ni
  credenciales — solo identificadores registrados (verificado por prueba).

## Justificación

El riesgo dominante es el rediseño en misiones posteriores; JSON + interfaz
lo minimiza con el menor coste hoy. Las reglas de negocio (reglas contables
del usuario) quedan en las `DefinicionAnalitica` del código, no en el JSON:
la personalización del usuario solo toca presentación (misión §6.D).

## Consecuencias

- Positivas: nuevas plantillas sin tocar código; migración futura a BD =
  nueva implementación de la interfaz; los archivos de usuario son
  inspeccionables y portables.
- Negativas: sin bloqueo multiusuario de archivos (irrelevante hoy, se
  documentó para FASE 6); el versionado exige disciplina en cada cambio de
  esquema (probado por la fase `plantillas`: 11 OK).
