# Fichas de Costo — especificación técnica

Dominio nuevo de DataExtractor para calcular costos y precios con motor decimal, anexos y plantillas. Esta carpeta contiene el diseño técnico producido en la **MISIÓN 002** (2026-12-30) sobre `main` @ `893afef7dba7`. No incluye código funcional: la implementación se organiza en el [roadmap](09_ROADMAP.md).

## Orden de lectura

| Documento | Contenido |
|---|---|
| [01 · Arquitectura y dominio](01_ARQUITECTURA_Y_DOMINIO.md) | Contexto, proyectos, catálogo funcional, entidades, identidad estable, ciclo de vida |
| [02 · Motor de cálculo](02_MOTOR_CALCULO.md) | Canal de cálculo, aritmética decimal, política de redondeo, métodos, grafo de dependencias, incidencias |
| [03 · Lenguaje de fórmulas](03_LENGUAJE_FORMULAS.md) | Gramática EBNF, funciones registradas, límites, seguridad, conversión desde ADNegocio |
| [04 · Persistencia JSON](04_PERSISTENCIA_JSON.md) | Documento canónico, versionado, integridad, organización física, importación y exportación |
| [05 · Contratos C#](05_CONTRATOS_CSHARP.md) | Interfaces y tipos que implementarán las misiones siguientes |
| [06 · Arquitectura WPF](06_ARQUITECTURA_WPF.md) | Navegación, pantallas, editor tipo hoja de cálculo, MVVM, rendimiento, diseño visual |
| [07 · Perfil metodológico](07_PERFIL_METODOLOGICO.md) | Parámetros y reglas contables versionados, pendientes de validación |
| [08 · Fronteras y pruebas](08_FRONTERAS_Y_PRUEBAS.md) | Independencia de otros dominios y matrices de pruebas y paridad |
| [09 · Roadmap](09_ROADMAP.md) | Misiones 003 a 010 |
| [10 · Informe de cierre](10_INFORME_CIERRE_M002.md) | Resultado de la MISIÓN 002 y trazabilidad |

Decisiones: [ADR-FC-001](../decisions/ADR-FC-001-DELIMITACION-DOMINIO.md) · [002](../decisions/ADR-FC-002-MOTOR-DECIMAL.md) · [003](../decisions/ADR-FC-003-LENGUAJE-FORMULAS.md) · [004](../decisions/ADR-FC-004-PERSISTENCIA-JSON.md) · [005](../decisions/ADR-FC-005-CONTRATOS-CALCULO.md) · [006](../decisions/ADR-FC-006-ARQUITECTURA-WPF.md) · [007](../decisions/ADR-FC-007-INDEPENDENCIA-DOMINIOS.md) · [008](../decisions/ADR-FC-008-ESTRATEGIA-PDF.md)

Entradas de la auditoría previa: [informe de la MISIÓN 001](referencia/MISION_001_INFORME_FICHAS_COSTO.md) y [anexo de evidencia](referencia/MISION_001_ANEXO_EVIDENCIA.md).

## Decisiones ya tomadas por el propietario

C# / WPF / .NET 10; persistencia JSON local; bases Versat solo lectura; independencia del motor contable y de BI; compartir mediante exportación e importación; PDF tras ADR; generación masiva y escenarios en segunda etapa; IA fuera del núcleo; solver por investigar; `decimal` de extremo a extremo.

## Pendientes de decisión o validación

- Modo de redondeo por defecto (validación contable) — [ADR-FC-002](../decisions/ADR-FC-002-MOTOR-DECIMAL.md).
- Tecnología de PDF — [ADR-FC-008](../decisions/ADR-FC-008-ESTRATEGIA-PDF.md).
- Fundamento normativo de las tasas importadas de ADNegocio — [07 · Perfil metodológico](07_PERFIL_METODOLOGICO.md).
- Resultados de referencia de ADNegocio para la paridad — [08, sección 7](08_FRONTERAS_Y_PRUEBAS.md).
