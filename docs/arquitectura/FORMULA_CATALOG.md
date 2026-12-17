# FORMULA_CATALOG — Fórmulas y reglas empresariales del libro 02-GE

> Hallazgo central: el motor de cálculo del Excel **no está en las celdas**. Las hojas contienen pocas fórmulas (≤ 36 por hoja; 0 en las hojas BD*). La aritmética de negocio vive en **tres capas**: (1) los objetos SQL `dbo.A*` del servidor, (2) las **agregaciones del modelo Power Pivot** y (3) el VBA de distribución. Este catálogo las separa y marca lo que es interpretación.

## 1. Reglas delegadas al servidor (fórmulas que DataExtractor no debe reinventar)

| Regla | Dónde se calcula | Evidencia | Nota |
|---|---|---|---|
| `Importe 2` (saldo/movimiento por cuenta-CC-subelemento-partida-mes) | Objeto `dbo.AsaldoCtacentro` | Campo del modelo; pivot caches lo agregan como `Suma de Importe 2` | Signo y moneda definidos en el servidor |
| `SaldoInvert` (saldo con naturaleza invertida) | Columna calculada **del modelo Power Pivot**, no de la vista SQL | Medida recuperada del ABF: `SaldoInvert = [Importe]*-1` (`PLAN_REAL_RECONSTRUCTION.md` §3) | Confirmado contra la definición recuperada: la vista **no** invierte el signo; `naturaleza` viaja como columna para que el consumidor decida la presentación (`SQL_OBJECT_CATALOG.md` §2) |
| `Expr1` | Objeto `dbo.AsaldoCtacentro` | Campo del modelo usado en pivotes como dimensión | **Resuelto**: `AsaldoCtacentro3.descripcion` — descripción de la cuenta contable por naturaleza (`CLASSIFIER_MAPPING.md` §5, `SQL_OBJECT_CATALOG.md` §2) |
| Acumulados de nómina (`A Cobrar`, `tiempo`, `tiempoacumulado`, `importeAcumulado`) | Objeto `dbo.AnonTodoADconCuenta` | Columnas de aterrizaje en `BDNom` | El servidor entrega acumulados ya calculados |
| Importes costo/venta CUP-CUC (`AactaConcProducc`, `Aventas`, `Acompras`, `ADisponta`) | Objetos respectivos | Columnas `PCosto*`, `ImpV*`, `ImpteCto*`, `Importe*` | La dualidad de monedas CUP/CUC llega resuelta |
| Comparación con plan (`BDPlan.Real`, `BDPlan.Key`) | Objeto/hoja `BDPlan` (datos almacenados en 02-GE; origen del vínculo: `02-Costo.xlsm`) | Columnas `Plan`, `Real`, `Key`, `Fecha` | `Real` no se almacena (se calcula en el modelo); la fórmula del `Key` no está en el libro, pero su composición fue **demostrada** contra las 2.664 filas: `Key = Areas & Partida & Subgrupo` (`PLAN_REAL_RECONSTRUCTION.md` §2) |

## 2. Agregaciones del modelo Power Pivot (medidas observadas)

Las agregaciones de pivote son implícitas (`Suma de X` / `StdDev de X`); las **medidas DAX del modelo sí fueron recuperadas** del ABF `item.data` (DB-REVERSE-002, `PLAN_REAL_RECONSTRUCTION.md` §3): `Suma de Importe 2 = SUM(...)`, `SaldoInvert = [Importe]*-1`, `StdDev de Importe = STDEV.S(...)`, `Expr1 = COUNTA(...)`. Semántica por tabla:

| Medida | Tabla origen | Uso observado en tableros |
|---|---|---|
| `Suma de Importe 2` | `Tabla_srvst_…_AsaldoCtacentro` | Real mensual por partida/subelemento/área (Desviaciones, Tablero*, AreaDet*) |
| `Suma de SaldoInvert` | `Tabla_srvst_…_AsaldoCtacentro` | Saldos por cuenta con signo invertido (TableroVI/DetTransp) |
| `Suma de Plan` | `BDPlan` | Presupuesto mensual por área/subgrupo/partida |
| `Suma de Importe` | `Tabla_srvst_…_Afzas80000` | Finanzas por entidad/documento |
| `Suma de Importe MT` / `Suma de Cantidad 2` | `Tabla_srvst_…_AInvGastoCCosto` | Consumo monetario y físico por producto/CC |
| `Suma de A Cobrar` / `Suma de tiempo` / `Suma de importeAcumulado` | `Tabla_srvst_…_AnonTodoAD` | Nómina acumulada (SerTiemp) |
| `StdDev de Importe` | `AsaldoCtacentro` | Variabilidad (un pivote de TablaDash) — indicador de dispersión, uso poco común que conviene confirmar con el propietario |

Dimensión temporal compartida: tabla `Calendar` con jerarquía `Year → Month → DateColumn` y campo `Month Number`; todos los tableros filtran por Año/Mes a través de ella.

## 3. Fórmulas de hoja (celda a celda)

| Hoja | # | Fórmula (patrón) | Función |
|---|---:|---|---|
| `Correos` | 36 | `=$E$33&"\"&LEFT(D1,2)&".pdf"` | Construye la ruta del PDF por área (`<carpeta>\<NN-Area>.pdf`) a partir de la zona de exportación y el código del área |
| `Correos` | — | `=G1&"; "&J1` y `=+C1&" revise el adjunto…"` | Ensambla listas de destinatarios y cuerpos de correo |
| `Correos` | — | `=+B1`, referencias cruzadas | Normalización de la matriz de configuración |
| `Inicio` | 1 | Fórmula aislada de apoyo al menú | Navegación/decoración |
| `Tablero*`/`Desviaciones`/`SerTiemp` | 1-4 c/u | Referencias y apoyos aislados | Los valores provienen de pivotes, no de fórmulas |
| `BD*` | 0-5 | Practicamente nulas | Datos crudos del servidor |

**Lectura:** la capa de fórmulas de celda es de **ensamblado de salida** (rutas PDF, correos), no de cálculo financiero.

## 4. Reglas de proceso embebidas en VBA

| Regla | Procedimiento | Semántica |
|---|---|---|
| Kiosco al abrir | `Workbook_Open` | Pantalla completa, sin barra de fórmulas/pestañas, hojas protegidas (`AllowUsingPivotTables:=True`), menú desbloqueado |
| Acceso | `InicSes` + hoja `Usuarios` | Validación de usuario/contraseña/perfil contra la hoja (⚠ texto plano) |
| Refresco de presentación | `ActTablaHoja` | Refresca **todas las TD de la hoja activa** (el dato se refresca aparte) |
| Exportación ejecutiva | `GuardarInformeConDetalle` | Exporta `TableroIII + AreaDetIII` a un único PDF `01-InformeMetunas.pdf` en la carpeta de `Correos!E34` |
| Distribución por área | `Correo01…17` + `EnviarMensajesTodos` | Por cada área: lee destinatario/asunto/cuerpo/adjuntos de la fila correspondiente de `Correos`, adjunta el PDF del área y **envía con Outlook en nombre de un buzón corporativo** (redactado) |
| Correos especiales | `CorreoInformeGeneral`, `CorreoComedor`, `CorreoTransp`, `CorreoMediosProt`, `CorreosTaxi` | Variantes con filas/rangos distintos de la misma matriz |
| Progreso | `ProgresBar` | Barra decorativa (5 × 1 s); **no refleja trabajo real** |

## 5. Implicaciones para la plataforma (estrategia decimal y de paridad)

1. **El cálculo financiero es responsable del servidor** (`dbo.A*`). La plataforma debe reutilizar esos objetos (Modo B) y tratar sus salidas como contratos tipados; cualquier recálculo local debe demostrar paridad (ver `ACCEPTANCE_CRITERIA.md` §4).
2. **Moneda doble CUP/CUC** atraviesa todos los objetos: el modelo de datos debe tipar ambas monedas explícitamente (`decimal(19,4)` recomendado) y la plataforma no debe mezclarlas en agregaciones.
3. **Redondeo:** las sumas del Excel (`Suma de Importe 2`) usan aritmética de punto flotante del modelo; DataExtractor debe calcular en `decimal` y definir la política de presentación (2 decimales en informes, sin redondeo en acumulados) — los casos de prueba dorados se construirán contra los valores del Excel un mes típico.
4. **Plan vs Real** = `Suma de Plan` − `Suma de Importe 2` por área/subgrupo/partida/mes (interpretación del layout de `Desviaciones`/caches 5,7,8,16,17,18): regla a confirmar con el propietario antes de implementarla como criterio de aceptación.
5. Las reglas VBA de exportación (nombres `NN-Area.pdf`, plantilla de asunto/cuerpo en `Correos`) son la especificación funcional del módulo de **Reportes/Distribución** de la plataforma.
