# Motor contable de DataExtractor (MISIÓN 014)

> Arquitectura del clasificador, la jerarquía, las reglas de cálculo y el
> catálogo unificado de componentes KPI/Cuadre. Todo lo descrito está
> implementado en `src/DataExtractor.Core/Contabilidad/` y verificado por las
> fases `motor` y `sintetico` de la suite de validación (evidencias en
> `artifacts/evidencias/014/`).

## 1. Arquitectura

```
SQL Server (dbo.AsaldoCtacentro, solo lectura)
        │  MotorContableSql.CargarAsync — UNA consulta agregada
        │  GROUP BY (Cuenta, Año, Mes, cierre) ≈ 15 722 filas medidas
        ▼
DatosContables (movimientos agregados en memoria, inicio histórico dinámico)
        │
        ├── AccountingClassificationEngine ──► InfoCuenta (clasificación/naturaleza/tipo)
        │        ├── Capa A: NomencladorOficial (Resolución 494/2016, versión "494/2016")
        │        └── Capa B: ClasificadorEmpresarial (JSON del perfil, precedencia)
        ├── ConstructorJerarquia ──► nodos padre VIRTUALES + navegación
        ├── MotorSaldos ──► reglas 5.1/5.2/5.3 (reales/nominales/memorándum)
        └── EvaluadorComponentes ──► KPI y Cuadres del catálogo unificado
                    └── CatalogoComponentes (JSON versionado + plantillas del sistema)
```

El motor es **independiente** (misión §3): no referencia SQL, ni WPF, ni el
Dashboard. `MotorContableSql` es el único adaptador de datos; sustituir la
fuente (otra base compatible) = implementar otro cargador que produzca
`DatosContables` (véase §8).

## 2. Clasificador por capas (misión §3.1–3.3)

**Capa A — NomencladorOficial** (`NomencladorOficial.cs`): **242 rangos de
cuenta y 266 subcuentas** de uso obligatorio del Anexo 1 de la Resolución
494/2016 del MFP (GOC-2016-977-EX39). Procedencia: OCR de la Gaceta
(misión 014) **corregido página a página contra el original** (páginas 3–16
del PDF) en la auditoría MISIÓN 015 y conciliado uno a uno con el Anexo 1 en la
MISIÓN 015.1 §7 (`ci/nomenclador_conciliacion.py`, evidencia en
`artifacts/evidencias/015/conciliacion_nomenclador.md`): 242 rangos y 266 subcuentas
coinciden con la Gaceta; respecto de la versión 014 se incorporaron 8 códigos nuevos y
39 entradas del segundo régimen (Capital Contable / Empresas de Seguro), 2 subcuentas
nuevas, 6 subcuentas con la cuenta matriz corregida (421–424) y todas las descripciones
reproducen el texto oficial. Listas de solo lectura (`IReadOnlyList` no mutable) y versionadas
(`Version = "494/2016"`). El Anexo 1 define dos regímenes que comparten
códigos (PATRIMONIO NETO estatal / CAPITAL CONTABLE no estatal, y 50.1–50.2
«Excepto Empresas de Seguro» / 50.3–50.4 «Empresas de Seguro»): el régimen
se elige en la capa empresarial (`ClasificadorEmpresarial.Regimen`). Las
entradas no corregidas mantienen los acentos simplificados por el OCR (solo
afecta a la presentación, nunca al cálculo); las «Aclaraciones generales»
del Anexo (p. ej. ceros a la izquierda prescindibles) están documentadas pero
**no incorporadas** al clasificador.

Clases del nomenclador (Anexo 1, OCR): 10 Activos (1xx–3xx), 20 Pasivos
(4xx–5xx), 30 Patrimonio/Capital (6xx), 40 Gastos de producción (7xx),
50 Cuentas nominales (50.1 deudoras 8xx, 50.2 acreedoras 9xx), 60 Cuenta de
cierre (999).

**Capa B — ClasificadorEmpresarial** (JSON en el perfil): excepciones por
código exacto, descripciones, agrupaciones y **reglas de prefijo
configurables** (el tratamiento de 0/8/9 de la misión §3.1 es configuración,
no constante). Precedencia: `empresarial > oficial > prefijo`. La capa
oficial jamás se modifica y la personalización sobrevive a actualizaciones
del nomenclador (registra las versiones usadas).

**Naturaleza ≠ signo**: la naturaleza (deudora/acreedora/mixta) es declarativa;
el signo almacenado en la base se conserva siempre (misión §3.1). La 900 es
Acreedora según el nomenclador y sus importes llegan negados: ambas cosas
coexisten sin transformación.

**Tipo de cuenta → regla de cálculo**: `Real` (1–7) usa cierres+ordinarios;
`Nominal` (8–9) usa ordinarios sin cierre; `Memorandum` (0) neto de control;
`Cierre` (999).

## 3. Jerarquía contable (misión §4)

- El código integral es TEXTO de longitud variable (medido: 3 a 20 dígitos,
  con espacios finales en algunos códigos — se recortan sin perder dígitos).
- Nivel 0: cuenta general (primeros 3 caracteres). Hoja: código integral.
- Niveles intermedios: **configurables** por la empresa
  (`ConstructorJerarquia.NivelesIntermedios`); no se inventan niveles.
- Las cuentas padre son **nodos virtuales**: no existen como registros; su
  valor es la agregación de sus descendientes.
- **Sin doble contabilización** (regla crítica): el importe vive SOLO en las
  hojas; los totales se calculan sumando hojas (verificado: total del árbol
  ≡ Σ de todos los registros originales).
- Navegación `NavegacionJerarquia`: raíz → último nivel, búsqueda por código,
  ruta, importes agregados.

## 4. Reglas de cálculo (misión §5 — confirmadas por el usuario)

### 4.1 Reales (1–7) — regla 5.1
```
Saldo(Y, M) = Σ cierres(años < Y) + Σ ordinarios(año Y, meses ≤ M)
```
El inicio histórico es **dinámico**: el mínimo ejercicio con registros de los
datos (configurable). Verificado contra SQL directo en 7 cuentas a 2022/09
(Prueba B, 7/7 exactas).

**Semántica de los cierres (inspección 014, documentada)**: la fila
«Cierre de Ejercicio» del año N es el asiento que anula los movimientos
ordinarios de ese año — `cierre(N) = −Σ ordinarios(N)` verificado con
exactitud decimal en la 7000050 (cierre 2021 = +91 782 423,24 = −ordinarios
2021) y en la 9000020 (cierre 2019 = +23 613 195,42). Con la regla 5.1 los
saldos resultan exactamente los validados en Excel.

### 4.2 Nominales (8–9) — regla 5.2
```
Acumulado(Y, M) = Σ ordinarios(año Y, meses 1..M)   // EXCLUYendo cierres
```
Signos originales conservados (Prueba A: 900·2022 = −175 931 098,07 ≡ SQL).

### 4.3 Memorándum (0xx) — regla 5.3
Neto de control (configurable como cuadre con tolerancia). Medido: neto
0,00 en todos los años cerrados; **−1 357,08 en el 2026 abierto** (incidencia
real que el cuadre detecta como Incumple).

## 5. Catálogo unificado de componentes (misión §6)

Un solo sistema para KPI y Cuadres (`CatalogoComponentes`): comparten
persistencia JSON versionada (con recuperación de archivos dañados y
protección de plantillas del sistema), filtros, períodos, presentación e
integración con el Dashboard — **pero no semántica** (misión §9).

**Motor de expresiones CONTROLADO**: una expresión es una lista de
`OperandoCuadre { Signo(±1), SelectorCuenta }` — un modelo tipado validado
al guardar. NO hay SQL arbitrario, NO hay evaluación de código del usuario,
NO hay strings interpretadas.

**Cuadres individuales** (misión §7.2): `ModoCuentaIndividual` evalúa CADA
cuenta general del rango por separado (731 cumple y 725 incumple se
reportan separados; jamás una suma global).

**Estados** (misión §6.3): Cumple / Incumple / DatosInsuficientes / NoAplicable
/ ErrorCalculo. Tolerancia configurable (una diferencia dentro de tolerancia
no es incumplimiento). Severidad: Informativa / Advertencia / Critica.

**Plantillas del sistema** (misión §7): cuadre de memorándum, control mensual
710–799 (individual), KPI 900, KPI saldos reales, KPI resultado nominal.

## 6. Integración con el Dashboard (misión §9)

- `InstanciaWidget.ComponenteId`: los widgets pueden renderizar componentes
  del catálogo (compatibles con las plantillas v2 existentes de la MISIÓN 013).
- La recarga del dashboard carga el modelo contable (una consulta) solo si
  hay widgets de componente; todos los componentes comparten ese modelo.
- Los cuadres incumplidos destacan (severidad crítica en rojo) sin saturar:
  el estado agregado es el título y el detalle se abre con un clic.
- El drill-down (`DetalleComponenteView`) conserva el contexto y llega hasta
  los registros paginados, con exportación CSV del resultado del componente.

## 7. Rendimiento (misión §13, medido)

| Operación | Medido |
|---|---|
| Carga del modelo (1 consulta, 15 722 filas) | 1 486 ms |
| Evaluación de un componente | 2–16 ms |
| Jerarquía completa (154 generales, 688 nodos) | 19 ms |
| Serie mensual (12 puntos) | 11 ms |
| Catálogo | 5 ms |

## 8. Cómo incorporar otro clasificador u otra base

- **Otro clasificador contable**: aportar otro `NomencladorOficial` (o una
  lista de rangos) al constructor de `AccountingClassificationEngine`; la capa
  empresarial y las reglas de prefijo son configuración.
- **Otra base compatible**: implementar un cargador que produzca
  `DatosContables` (cuenta, ejercicio, mes, cierre, importe con signo). El
  resto del motor no cambia. La base de origen jamás se escribe.

## 9. Limitaciones y validaciones pendientes

1. El nomenclador oficial se corrigió contra el original en la MISIÓN 015
   (rangos, subcuentas y descripciones truncadas); el resto de las
   descripciones conserva los acentos simplificados por el OCR y no se
   verificó una a una. El régimen aplicable a la entidad (estatal / no
   estatal / empresas de seguro) debe confirmarlo el propietario.
2. La clasificación por defecto para códigos fuera de los rangos legibles
   del OCR usa el prefijo (documentado en `ClasificacionPorDefecto`).
3. La interpretación contable de todos los resultados corresponde al
   propietario: el motor implementa las reglas confirmadas y las evidencias
   demuestran coincidencia con SQL/Excel, no significado contable.
4. El cuadre de memorándum evalúa el saldo a (año, mes) con la regla real
   (cierres+ordinarios); una lectura «neto histórico bruto» es una variante
   posible (componente personalizado con selector exacto).

## 10. Adenda MISIÓN 015 — auditoría adversarial y endurecimiento

Hallazgos corregidos (detalle con causa raíz, reproducción y prueba de
regresión en `artifacts/INFORME_AUDITORIA_015.md`):

- **Jerarquía (H-01):** un nodo que era padre y hoja a la vez (la cuenta
  general `646` tiene registros propios y subcuentas) perdía sus propios
  importes al agregar. Ahora `Importe(nodo) = ImportePropio + Σ hijos`.
- **Widgets de la 012 (H-02):** las consultas mensuales mezclaban el cierre
  de ejercicio (`[Mes] = 'Cierre de Ejercicio'`, `[Mes.] = 12`) con diciembre;
  el acumulado `saldo-731` sumaba todas las filas hasta el corte sin la
  regla 5.1. Ambas aplican ahora la misma regla que el motor.
- **Selector exacto y series (H-03/H-04):** el selector exacto de un cuadre
  sumaba todo el ejercicio incluido el cierre y meses posteriores al corte.
- **Memorándum (H-17):** el neto a un corte (año, mes) excluía el cierre del
  ejercicio consultado y los movimientos de ejercicios posteriores.
- **Catálogo:** versionado real, escritura atómica, eliminación recuperable
  (`.eliminado-*`), archivos no cargados informados (y apartados como
  `.invalido-*`), copias de trabajo en el editor, plantillas del sistema
  protegidas también frente a «Desactivar».
- **Filtros:** las filas sin centro de costo (`[C Costo] IS NULL`, 12 956 en
  la base real) son seleccionables mediante el marcador «(sin centro de costo)».

Pendiente de validación del responsable contable (no se cambió ninguna regla):
la lectura del widget `saldo-731` antes y después de la corrección, la
convivencia de dos semánticas para los dos códigos que son prefijo de otros
(`6991   1`, `6992   1`: hoja en el árbol, prefijo en el motor) y el régimen
del nomenclador aplicable a la entidad.

## 11. Adenda MISIÓN 015.1 — cierre de auditoría, validación preventiva y conciliación

### 11.1 Regla 5.1 también en SQL (proveedor analítico)

El predicado `HastaCorteRegla51` de `ProveedorAnaliticoSql.cs` (widget `saldo-731`,
desgloses y detalle del saldo acumulado) implementa exactamente la regla 5.1:

```sql
([Mes] = 'Cierre de Ejercicio' AND TRY_CONVERT(int,[Año]) >= @inicio AND TRY_CONVERT(int,[Año]) < @ej)
OR ([Mes] <> 'Cierre de Ejercicio' AND TRY_CONVERT(int,[Año]) = @ej AND [Mes.] <= @mes)
```

- `@inicio` es el inicio histórico efectivo: el configurado para la entidad o, si no existe, el
  primer ejercicio de los DATOS (`MIN(TRY_CONVERT(int,[Año]))` **sin filtros**, resuelto una sola
  vez por instancia). Nunca un año fijo; un filtro de moneda o centro de costo no lo altera.
- El modelo en memoria aplica la misma regla: con filtros dimensionales, `MotorContableSql` toma
  el inicio del origen sin filtros (`InicioSinFiltrosAsync`), también cuando el filtro no devuelve
  filas.
- Antes (observación P2 del PR #10) el proveedor dejaba entrar los movimientos ordinarios de
  ejercicios anteriores.

### 11.2 Detalle reconciliado con el saldo

`MotorContableSql.DetalleAsync(..., incluirCierres: true, cuentaReal: true)` devuelve, para una
cuenta **real**, exactamente los registros de la regla 5.1: cierres de ejercicios anteriores
(`[inicio, ej)`) y ordinarios del ejercicio hasta el mes de corte, cada uno con ejercicio,
período, importe original y tipo («Cierre de ejercicio anterior» / «Movimiento ordinario del
ejercicio»). La suma de todas las páginas es el saldo del motor. El inicio se pasa como parámetro
(una subconsulta escalar dentro del `OR` obligaba a SQL Server a reevaluarla por fila: más de
72 s de CPU en la base real).

En cuentas **nominales y de memorándum** (reglas 5.2/5.3) los cierres no forman parte del
acumulado: el detalle «con cierres» los muestra marcados «Cierre de ejercicio» como información,
y cubre todo el ejercicio hasta el mes de corte (`[Mes.] <= @mes`), nunca solo el mes seleccionado.

### 11.3 Registros descartados

El cargador cuenta los **registros originales** de cada grupo descartado (año no numérico o
cuenta nula) mediante `COUNT(*)`, no el número de grupos; la UI informa esa cifra. En la base
real son 0.

### 11.4 Estado del período y dictámenes preventivos

Un saldo distinto de cero en un período **abierto** no es un incumplimiento definitivo. El
estado se declara explícitamente; **nunca se deduce** de los datos ni de la fecha del ordenador:

| Período consultado | Diferencia ≤ tolerancia | Diferencia > tolerancia |
|---|---|---|
| Abierto | Dentro de tolerancia (provisional) | **Desviación provisional** |
| Cerrado | Cumple | Incumple |
| Sin definir | Sin dictamen | Sin dictamen |

`DatosInsuficientes`, `NoAplicable` y `ErrorCalculo` se conservan con prioridad. Los controles
de frecuencia anual usan el **cierre anual declarado** del ejercicio (nunca el estado de
diciembre). Los KPI operativos no llevan dictamen y no cambian. Cambiar el estado no altera
importes, signos ni registros: solo la interpretación.

Granularidad y persistencia (`ConfiguracionContableStore`, `%LOCALAPPDATA%\DataExtractor\contabilidad.json`):

- Entidad → ejercicio → período («2026|11»). El estado de un mes tiene prioridad sobre el
  declarado para el ejercicio entero; «Todo el ejercicio» fija los doce meses.
- Cierre anual explícito por ejercicio; si no se declaró, vale el del ejercicio entero.
- La entidad se identifica por el identificador local estable del perfil (`ConnectionProfile.LocalId`,
  asignado al guardarlo; sobrevive a renombrar) y, en perfiles antiguos, por `nombre|servidor|base`.
  Nunca solo el nombre visible; nunca credenciales.
- Escritura atómica; si el archivo no se puede cargar (esquema futuro o ilegible) se informa, se
  arranca vacío y se conserva una copia exacta antes de la primera escritura; esquema 1 → 2 sin
  pérdida. La base contable de origen no se modifica.

Caso real (salva de noviembre de 2026, período abierto según el responsable): 725 = 267 319,51,
731 = 2 006 131,25 y memorándum = −1 357,08 se muestran como **desviaciones provisionales**; al
declarar el período cerrado se reevalúan con las mismas cifras.

### 11.5 Nomenclador conciliado

`ci/nomenclador_conciliacion.py` compara la versión anterior, el archivo actual y las páginas
494–507 de la Gaceta; la tabla auditable está en
`artifacts/evidencias/015/conciliacion_nomenclador.md`: 242 rangos y 266 subcuentas coinciden
uno a uno (códigos, clase/régimen, descripción y naturaleza). Frente a la versión 014: 8 códigos
nuevos, 39 entradas del segundo régimen, 130 sin cambio y 65 con descripción restaurada.
