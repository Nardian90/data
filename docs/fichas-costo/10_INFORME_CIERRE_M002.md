# Fichas de Costo — 10 · Informe de cierre de la MISIÓN 002

- **Fecha:** 2026-12-30
- **Tipo de misión:** arquitectura, diseño de dominio, especificaciones y contratos. Sin implementación funcional.
- **Rama:** `docs/fichas-costo-mision-002-20261230`, creada desde `main` @ `893afef7dba7`
- **Modelo:** GLM 5.4

## 1. Preflight

| Comprobación | Resultado |
|---|---|
| Entorno | Reciclado desde la misión anterior (los clones temporales desaparecieron; se conservaron los entregables de la MISIÓN 001) |
| `main` de `Nardian90/data` | `893afef7dba7` (2026-12-28), sin cambios desde la MISIÓN 001 |
| PR #10 (MISIÓN 015) | Abierto; 32 archivos sobre `feat/dashboard-functional-maturity-013`; añade `Core/Contabilidad/*`, `PersistenciaJsonAtomica.cs`, pruebas y smoke. **No está en `main` y este diseño no depende de él** |
| PR #9 (motor contable 014) | Fusionado solo en la rama 013; `main` no contiene `Core/Contabilidad` |
| Solución | 11 proyectos; arquitectura autorizada C# / WPF / .NET 10; sin contenedor de dependencias; MVVM manual; persistencia JSON con `System.Text.Json`; pruebas de consola sin framework |
| Visibilidad del repositorio | Público (la misión lo considera privado) |

## 2. Entregables

Documentación en `docs/fichas-costo/`:

| Archivo | Cubre |
|---|---|
| `README.md` | Índice, decisiones tomadas y pendientes |
| `01_ARQUITECTURA_Y_DOMINIO.md` | Arquitectura general, catálogo funcional, entidades persistentes y transitorias, identidad estable, ciclo de vida (diagramas de contexto, capas, entidades, estados) |
| `02_MOTOR_CALCULO.md` | Contrato del motor: canal de cálculo, precisión decimal, redondeo, métodos, grafo de dependencias, incidencias, trazabilidad |
| `03_LENGUAJE_FORMULAS.md` | Especificación y gramática EBNF, límites, seguridad, conversión desde ADNegocio |
| `04_PERSISTENCIA_JSON.md` | Modelo JSON canónico, versionado y migraciones, integridad, organización física, intercambio |
| `05_CONTRATOS_CSHARP.md` | Contratos C# con firmas, errores, cancelación y reglas de consistencia |
| `06_ARQUITECTURA_WPF.md` | Navegación, pantallas, editor tipo hoja de cálculo, MVVM, rendimiento, diseño visual |
| `07_PERFIL_METODOLOGICO.md` | Parámetros y reglas contables versionados; tasas pendientes de validación |
| `08_FRONTERAS_Y_PRUEBAS.md` | Independencia de otros dominios y estrategia de pruebas con matrices y paridad |
| `09_ROADMAP.md` | Misiones 003 a 010 |
| `referencia/MISION_001_*.md` | Informe y anexo de la auditoría previa, como entrada versionada |

Decisiones en `docs/decisions/`: `ADR-FC-001` a `ADR-FC-008`.

## 3. Trazabilidad con los entregables exigidos

| Entregable exigido | Dónde está |
|---|---|
| 1. Arquitectura general del dominio | 01, secciones 1 y 2 |
| 2. Modelo de dominio y relaciones | 01, secciones 4, 5 y 7 |
| 3. Catálogo funcional | 01, sección 3 |
| 4. Contrato del motor de cálculo | 02 completo; 05, sección 2 |
| 5. Especificación de fórmulas | 03, secciones 1, 2, 4 y 6 |
| 6. Gramática EBNF | 03, sección 3 |
| 7. Especificación de precisión decimal | 02, sección 3 |
| 8. Modelo JSON canónico | 04, secciones 1 y 2 |
| 9. Política de versionado y migraciones | 04, sección 3 |
| 10. Contratos C# | 05 completo |
| 11. Arquitectura WPF | 06, secciones 1, 3, 4 y 5 |
| 12. Modelo de navegación | 06, sección 1 |
| 13. Integración futura con otros dominios | 08, sección 1; 05, sección 8 |
| 14. Estrategia de pruebas | 08, secciones 2 a 9 |
| 15. ADR | `docs/decisions/ADR-FC-001…008` |
| 16. Roadmap | 09 |
| 17. Informe de cierre | Este documento |
| Diagramas Mermaid | Contexto y capas (01), entidades (01), ciclo de vida (01), flujo de cálculo y grafo (02), perfil (07), persistencia (04) |

## 4. Revisión de coherencia

- Los nombres de tipo (`FichaCosto`, `FilaCosto`, `MetodoCalculo`, `ResultadoCalculo`, `Incidencia`) son los mismos en 01, 02, 05 y 07.
- Los seis métodos de 02 coinciden con la enumeración de 01 y con las matrices de 08.
- La política de redondeo de 02 coincide con el `Politica` del JSON de 04 y con el parámetro de `REDONDEO` de 03.
- Los identificadores estables de 01 son los que usan `ref`/`vh` en 03 y el conversor de 03, sección 7.
- El ciclo de vida de 01, sección 6 coincide con `IGestorFichasCosto.CambiarEstadoAsync` (05) y con el roadmap (004 y 009).
- Ningún documento introduce dependencia de código ajeno a `main`.

## 5. Decisiones que siguen pendientes

| Pendiente | Quién la resuelve | Afecta a |
|---|---|---|
| Modo de redondeo por defecto (`AwayFromZero` provisional) | Propietario con validación contable | ADR-FC-002; misión 003 |
| Fundamento normativo de las tasas importadas (14 %, 5 %, 9,09 %, 30 %, 10 %) | Propietario y contador | 07; fichas `Aprobada` |
| Política de aprobación contable | Propietario | 01, sección 6; misión 004 |
| Tecnología de PDF y licencia | Propietario | ADR-FC-008; misión 008 |
| Resultados de referencia de ADNegocio (P-15 y P-18) | Propietario | 08, sección 7; misiones 003 y 009 |
| Solver: investigar y aislar | Propietario | Misión 010 |

## 6. Lo que no se hizo

- No se escribió código funcional, no se modificó ningún `.csproj`, ninguna ventana, el shell, la navegación, el motor contable, Plan vs Real ni Dashboards.
- No se ejecutó ninguna prueba de ADNegocio; los valores de paridad proceden de su archivo de pruebas y están marcados como pendientes de verificación.
- No se verificaron las licencias de las librerías de PDF con su documentación oficial.
- No se modificó ni cerró el PR #10.
- No se comprobó el comportamiento exacto del redondeo de la división de `decimal` en .NET 10; la especificación evita depender de él.

## 7. Control de cambios

El PR de esta misión contiene exclusivamente documentación: la carpeta `docs/fichas-costo/`, los ocho ADR y una entrada en `CHANGELOG.md`. No se ha fusionado nada; la fusión requiere autorización del propietario.
