# ADR-003 — Correcciones de la revisión del PR #4 (misión REM-003)

**Estado:** aceptado · **Fecha:** 2026-12-17 · **Base:** `fa8f70c` (REM-002)

## Contexto

La revisión independiente de REM-002 detectó una **regresión crítica de granularidad temporal** y defectos asociados de moneda, truncación y CI. Todos confirmados en el laboratorio antes de corregir (BASELINE_REM_003 del paquete).

## Decisiones

| Defecto | Decisión | Implementación |
|---|---|---|
| B — Meses fundidos (`MAX([Mes.])` sin `[Mes.]` en GROUP BY) | El mes pasa a ser DIMENSIÓN de la clave del hecho Real; nada puede representar el período de varios meses | `[Mes.]` en GROUP BY de SELECT y COUNT; ORDER BY desempata con clave completa (mes+moneda); **GD-1 verificado por mes DESDE la consulta principal** (antes solo por-mes); la clave multimes del baseline (7040020/01171/81009) produce 3 filas con 7.200/152.800/12.300 en sus meses reales |
| C — Filtro SQL por moneda ocultaba CUC/MLC/desconocidas | Política explícita: **Plan CUP se compara exclusivamente con Real CUP**, pero ninguna moneda se oculta: el SQL no filtra por moneda; el motor separa por moneda; no comparable ⇒ fila visible con `EsComparable=false` y `Desviacion=null` (ausencia de medida, nunca «0−Real»); desconocida ⇒ error del lector; totales solo CUP con indicadores `FilasMonedaNoComparable` e `ImportePorMonedaNoComparable` | `RealMes/RealSubelemento/PlanRealRow` llevan `Moneda`; `EstadoComparacion`; columnas Moneda+Comparabilidad en WPF y exportación («—» para desviación ausente) |
| D — Una sola página presentada como completa | Recorrido de TODAS las páginas con orden determinista + verificación de cobertura contra `TotalItems`; fuente incompleta ⇒ error explícito | `ConsultarBaseAsync` reescrito; `RealQueryFilters` → record inmutable (`with { Pagina }`); pruebas con fake de 250.000 filas (PG3/PG4) y fuente trunca (PG5) |
| E — XLSX síncrono bloqueante y archivo incompleto | Escritura en `Task.Run` sobre temporal atómico; cancelación/fallo ⇒ sin archivo; conteo de registros informado | `StreamReportExporter.ExportAsync` reescrito; pruebas: 3.000 filas, culturas es-ES/en-US, fórmulas neutralizadas, cancelación sin restos |
| F — Prueba tautológica (`>=0`) y cobertura insuficiente | Suite reescrita: 96 verificaciones, cero tautologías; multimoneda con fixtures sintéticos (el laboratorio es 100 % CUP y NO valida multimoneda por sí solo — declarado) | `tests/DataExtractor.Platform.Tests/Program.cs` |
| G — CI roja (run 49974723743, 0 jobs) | Causa raíz: `name:` con «: » sin entrecomillar ⇒ YAML inválido (reproducido con parser local; las anotaciones no eran accesibles por PAT sin permiso Checks — documentado). Corregido entrecomillando; además la suite Vales exige laboratorio (exit 2 sin conexión) ⇒ en CI se ejecuta solo con `secrets.DATAEXTRACTOR_TEST_CS` | `.github/workflows/ci.yml` reescrito y validado localmente; modo CI de la suite de plataforma verificado: 64 OK / 0 fallos / 1 SKIP, exit 0 |

## Verificación

- Suite de plataforma: **96 OK / 0 FALLOS / 0 SKIP** (33 monedas/motor/precisión/plan/clasificación + 6 paginación/export + 3 registro + 5 libro + 49 integración) — GD-1 por mes desde la consulta principal y GD-2 intactos al céntimo.
- Regresión Vales: **52/52**.
- Build Debug y Release: **0 errores / 0 advertencias**. Publish win-x64 OK.
- Cobertura de paginación con mes: 6.273/6.273 claves únicas (era 1.022 con meses fundidos).
