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

**Capa A — NomencladorOficial** (`NomencladorOficial.cs`): 234 rangos de
cuenta y 264 subcuentas de uso obligatorio extraídos del Anexo 1 de la
Resolución 494/2016 del MFP (GOC-2016-977-EX39) mediante OCR de la Gaceta
proporcionada como referencia documental. Solo lectura y versionado
(`Version = "494/2016"`). Los acentos están simplificados por el OCR;
**cualquier divergencia con el documento original debe validarse con el
propietario** antes de usarse como regla contable (misión §3.3).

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

1. El nomenclador oficial proviene de OCR: los acentos están simplificados y
   pueden existir erratas de transcripción. Validación con el documento
   original: pendiente del propietario (misión §3.3).
2. La clasificación por defecto para códigos fuera de los rangos legibles
   del OCR usa el prefijo (documentado en `ClasificacionPorDefecto`).
3. La interpretación contable de todos los resultados corresponde al
   propietario: el motor implementa las reglas confirmadas y las evidencias
   demuestran coincidencia con SQL/Excel, no significado contable.
4. El cuadre de memorándum evalúa el saldo a (año, mes) con la regla real
   (cierres+ordinarios); una lectura «neto histórico bruto» es una variante
   posible (componente personalizado con selector exacto).
