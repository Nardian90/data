# Fichas de Costo — 01 · Arquitectura y modelo de dominio

- **Estado:** Especificación (MISIÓN 002, 2026-12-30)
- **Referencia estable:** `Nardian90/data` · `main` @ `893afef7dba7`
- **Entradas:** [Auditoría MISIÓN 001](referencia/MISION_001_INFORME_FICHAS_COSTO.md) y su [anexo de evidencia](referencia/MISION_001_ANEXO_EVIDENCIA.md)
- **Decisiones:** [ADR-FC-001](../decisions/ADR-FC-001-DELIMITACION-DOMINIO.md), [ADR-FC-007](../decisions/ADR-FC-007-INDEPENDENCIA-DOMINIOS.md)

## 1. Contexto y delimitación

Fichas de Costo es un dominio nuevo de DataExtractor. Calcula el costo y el precio de un producto o servicio a partir de una estructura de secciones y filas, con anexos de detalle, y guarda el resultado como documento local.

| Dentro del dominio | Fuera del dominio (nunca se referencia) |
|---|---|
| Modelo de ficha (cabecera, secciones, filas, anexos, firmas) | Acceso a SQL Server y bases Versat (solo lectura, y tampoco) |
| Motor de cálculo decimal y su lenguaje de fórmulas | Motor contable de `DataExtractor.Core/Contabilidad/*` |
| Validaciones técnicas y trazabilidad | Plan vs Real (`DesviacionEngine`, `PlanVsRealUseCase`) |
| Perfil metodológico y sus parámetros | Dashboards y el sistema de plantillas de BI |
| Plantillas de ficha | Inteligencia artificial y servicios en la nube |
| Almacenamiento documental JSON local | Usuarios, roles y permisos (no existen en DataExtractor) |
| Exportación XLSX/CSV e importación de documentos | Generación PDF hasta que se decida [ADR-FC-008](../decisions/ADR-FC-008-ESTRATEGIA-PDF.md) |

Los datos de otras bases solo podrán entrar en el futuro mediante una función de lectura diseñada aparte (ver [08 · Fronteras](08_FRONTERAS_Y_PRUEBAS.md)).

### Contexto del sistema

```mermaid
flowchart LR
  U[Usuario] -->|edita, calcula, guarda| FC
  subgraph DataExtractor
    FC[Fichas de Costo<br/>Modules.FichasCosto + vista WPF]
    APP[Shell de la aplicación<br/>MainWindow / navegación]
    BI[Dashboards / BI]
    PVR[Plan vs Real]
    MC[Motor contable<br/>rama pendiente, no en main]
    SQL[(SQL Server Versat<br/>solo lectura)]
    BI -.-> SQL
    PVR -.-> SQL
    MC -.-> SQL
  end
  APP -->|hostea la vista| FC
  FS[(Archivos JSON locales<br/>LOCALAPPDATA\DataExtractor\FichasCosto)]
  XLSX[Archivo XLSX / CSV]
  FC --> FS
  FC --> XLSX
  FC -.->|contrato de lectura futuro<br/>no implementar ahora| BI
  FC x--x MC
  FC x--x SQL
```

La línea continua es dependencia real; la discontinua es integración futura condicionada a un contrato; la cruzada es dependencia prohibida.

## 2. Estructura de proyectos y capas

Sigue las convenciones reales del repositorio (módulos `net10.0` que solo dependen de `Platform.Domain` y `Platform.Application`, como `DataExtractor.Modules.PlanReal`).

```mermaid
flowchart TB
  subgraph App[DataExtractor.App · net10.0-windows · WPF]
    V[Views/FichasCosto/FichasCostoView]
    VM[ViewModels/FichasCosto/*]
    EXP[Exportadores XLSX/CSV<br/>implementan contratos del módulo]
  end
  subgraph Mod[DataExtractor.Modules.FichasCosto · net10.0 · sin WPF ni SQL]
    direction TB
    C[Contratos<br/>interfaces de repositorio, motor, validación]
    D[Modelo<br/>entidades persistentes]
    P[Perfil<br/>perfil metodológico]
    M[Motor<br/>cálculo decimal + lenguaje de fórmulas]
    VA[Validacion<br/>incidencias]
    CO[Compatibilidad<br/>conversor desde ADNegocio]
    PS[Persistencia<br/>almacén JSON, migraciones]
  end
  DOM[DataExtractor.Platform.Domain]
  APP2[DataExtractor.Platform.Application]
  V --> VM --> C
  EXP --> C
  Mod --> DOM
  Mod --> APP2
```

| Carpeta (namespace) | Contenido | ¿Persistente? |
|---|---|---|
| `Modelo` | `FichaCosto`, `CabeceraFicha`, `SeccionCosto`, `FilaCosto`, `Anexo`, `ColumnaAnexo`, `FilaAnexo`, `PlantillaFicha`, `FirmaDocumental`, `RegistroAuditoria` | Sí |
| `Perfil` | `PerfilMetodologico`, `ParametroMetodologico`, `ReglaCuadre` | Sí (catálogo versionado + copia dentro de cada ficha) |
| `Motor` | `MotorCalculoFichas`, `GrafoDependencias`, `EvaluadorFilas`, `PoliticaRedondeo` | No (transitorio) |
| `Motor.Formulas` | `TokenizerFormulas`, `ParserFormulas`, `ArbolExpresion`, `EvaluadorExpresiones` | No |
| `Validacion` | `Incidencia`, `TipoIncidencia`, `Severidad`, `ValidadorEstructural`, `ValidadorResultados` | No (su resultado sí se guarda como parte de la ficha) |
| `Contratos` | Interfaces de la sección 6 de [05 · Contratos](05_CONTRATOS_CSHARP.md) | — |
| `Compatibilidad` | `ConversorDocumentosADNegocio`, `InformeConversion` | No |
| `Persistencia` | `AlmacenDocumentosFichas`, `EscritorAtomico`, `MigradorDocumentos`, `SerializadorFichas` | Sí |

El proyecto **no** referencia `DataExtractor.Core`, `Platform.Runtime`, `Platform.Infrastructure` ni `App`. Así se evita el ciclo que hoy existe entre `Runtime` y `Modules.Demo` (`Runtime.csproj:13`) y se impide por construcción que el motor conozca SQL, WPF o el estado global `AppState`.

## 3. Catálogo funcional

| N.º | Capacidad | Etapa | Nota |
|---|---|---|---|
| F-01 | Crear ficha desde plantilla | Inicial | La plantilla puede ser del sistema o del usuario |
| F-02 | Editar datos generales | Inicial | Grupos definidos en [06 · WPF](06_ARQUITECTURA_WPF.md) |
| F-03 | Editar estructura de costos (filas, jerarquía, métodos) | Inicial | Editor tipo hoja de cálculo |
| F-04 | Calcular con motor decimal y fórmulas | Inicial | [02 · Motor](02_MOTOR_CALCULO.md) |
| F-05 | Validar técnicamente y mostrar incidencias | Inicial | Distinto de la aprobación contable |
| F-06 | Editar anexos con columnas y fórmulas | Inicial | Anexo I–V del modelo de ADNegocio y otros |
| F-07 | Guardar, recuperar, duplicar y versionar fichas | Inicial | [04 · Persistencia](04_PERSISTENCIA_JSON.md) |
| F-08 | Gestionar plantillas de usuario | Inicial | Las del sistema son de solo lectura |
| F-09 | Exportar XLSX/CSV de la ficha y de los anexos | Inicial | Con OpenXML ya existente |
| F-10 | Exportar e importar documentos de intercambio | Inicial | Compartir fichas entre equipos |
| F-11 | Firmas de elaboración y aprobación (texto) | Inicial | Sin imagen ni firma manuscrita |
| F-12 | Modo Experto | Inicial | Editor completo |
| F-13 | Vista previa e impresión | Inicial | La impresión es independiente del PDF |
| F-14 | Modo Asistido (construcción guiada) | Misión 007 | Debe guardar de verdad |
| F-15 | Reglas de cuadre declaradas en la plantilla | Misión 006 | Sustituyen las reglas cableadas de ADNegocio |
| F-16 | Importar documentos de ADNegocio | Misión 008 | Con conversión de fórmulas y aviso de ambigüedades |
| F-17 | PDF | Tras ADR-FC-008 | Tecnología pendiente de decisión |
| F-18 | Escenarios y simulación de coeficientes de anexo | Segunda etapa | Aprobado diferirlo |
| F-19 | Generación masiva | Segunda etapa | Aprobado diferirla |
| F-20 | Solver (buscar objetivo) | Investigar y aislar | No se incorpora por defecto |
| F-21 | Inteligencia artificial | Fuera del núcleo | No planeada |
| F-22 | Comparación de fichas y de versiones | Avanzada | En ADNegocio la tabla de comparación está huérfana |
| F-23 | Tasa de cambio y moneda destino en cabecera | Inicial | Tasa manual; sin servicios externos |

## 4. Entidades

### 4.1 Persistentes (forman parte del documento o de un catálogo versionado)

```mermaid
classDiagram
  class FichaCosto {
    +Guid Id
    +int Esquema
    +int VersionDocumento
    +EstadoDocumental Estado
    +EstadoAprobacionContable Aprobacion
    +CabeceraFicha Cabecera
    +List~SeccionCosto~ Secciones
    +List~Anexo~ Anexos
    +List~FirmaDocumental~ Firmas
    +SnapshotPerfil PerfilUsado
    +PoliticaRedondeo Politica
    +List~RegistroAuditoria~ Auditoria
  }
  class CabeceraFicha {
    +string Codigo
    +string Nombre
    +DateOnly Fecha
    +decimal Cantidad
    +string UnidadMedida
    +string Moneda
    +decimal? TasaCambio
    +Modalidad Modalidad
  }
  class SeccionCosto {
    +Guid Id
    +int Orden
    +string Titulo
    +List~FilaCosto~ Filas
  }
  class FilaCosto {
    +Guid Id
    +Guid? IdPadre
    +int Orden
    +string? Clasificacion
    +string Concepto
    +decimal? ValorHistorico
    +string? FormulaVH
    +string? FormulaTotal
    +MetodoCalculo Metodo
    +ReferenciaBase? Base
    +decimal? Coeficiente
  }
  class Anexo {
    +Guid Id
    +string Codigo
    +string Titulo
    +List~ColumnaAnexo~ Columnas
    +List~FilaAnexo~ Filas
  }
  class ColumnaAnexo {
    +string Clave
    +string Titulo
    +TipoDatoColumna Tipo
    +string? Formula
  }
  class FilaAnexo {
    +Guid Id
    +int Orden
    +string? Clasificacion
    +Dictionary~string,decimal?~ Numeros
    +Dictionary~string,string~ Textos
  }
  class PerfilMetodologico {
    +Guid Id
    +string Nombre
    +int Version
    +DateOnly VigenciaDesde
    +EstadoValidacionPerfil Estado
    +List~ParametroMetodologico~ Parametros
    +List~ReglaCuadre~ Reglas
  }
  class PlantillaFicha {
    +Guid Id
    +string Nombre
    +int Version
    +bool Sistema
    +FichaCosto DocumentoBase
  }
  class RegistroAuditoria {
    +DateTime FechaUtc
    +string Actor
    +OperacionAuditoria Operacion
    +string Detalle
  }
  FichaCosto *-- "1" CabeceraFicha
  FichaCosto *-- "1..*" SeccionCosto
  SeccionCosto *-- "1..*" FilaCosto
  FilaCosto --> "0..1" FilaCosto : IdPadre
  FichaCosto *-- "0..*" Anexo
  Anexo *-- "1..*" ColumnaAnexo
  Anexo *-- "0..*" FilaAnexo
  FichaCosto ..> "1" PerfilMetodologico : copia del perfil usado
  PlantillaFicha ..> "1" FichaCosto : DocumentoBase

  class MetodoCalculo {
    <<enumeration>>
    Fijo
    Formula
    Prorrateo
    Coeficiente
    ImportarAnexo
    Anexo
  }
  class ReferenciaBase {
    +Guid? IdFila
    +Guid? IdAnexo
    +AlcanceAnexo? Alcance
  }
  FilaCosto --> "0..1" ReferenciaBase
```

Justificación de cada entidad:

| Entidad | Por qué es necesaria | Observaciones |
|---|---|---|
| `FichaCosto` | Raíz del agregado; es la unidad que se guarda, versiona, aprueba y comparte | Contiene copia del perfil y de la política de redondeo para ser reproducible |
| `CabeceraFicha` | Identifica el producto o servicio y sus parámetros | El porcentaje de capacidad instalada es un valor **derivado** (cantidad ÷ nivel de producción) y no se guarda |
| `SeccionCosto` | Agrupa filas con un título | Solo de primer nivel: la jerarquía fina vive en `FilaCosto.IdPadre` |
| `FilaCosto` | Un concepto de costo | Lleva el método de cálculo y las fórmulas |
| `Anexo`, `ColumnaAnexo`, `FilaAnexo` | Detalle que alimenta a las filas (materias primas, salarios, depreciación, dietas) | La columna con `Formula` es de solo lectura para el usuario |
| `PlantillaFicha` | Punto de partida de nuevas fichas | Las del sistema viajan como recursos embebidos; las del usuario, en JSON |
| `PerfilMetodologico`, `ParametroMetodologico`, `ReglaCuadre` | Separan las reglas metodológicas (tasas, cuadres) del motor matemático | Ver [02 · Motor, sección 8](02_MOTOR_CALCULO.md) |
| `FirmaDocumental` | Responsables de elaborar, revisar y aprobar | Tres roles, texto libre; no acredita identidad |
| `RegistroAuditoria` | Trazabilidad de quién cambió qué y cuándo | Se conserva en cada versión del documento |

`ProductoOrServicio` no se modela como entidad aparte: en el modelo original el producto es la cabecera de la ficha. Si en el futuro se conecta con el inventario, se añadirá un identificador externo en `CabeceraFicha`. `VersionDocumento` tampoco es una entidad: es un entero del agregado más las copias inmutables del historial (sección 5 de [04 · Persistencia](04_PERSISTENCIA_JSON.md)).

### 4.2 Transitorias (solo existen durante el cálculo)

| Objeto | Contenido |
|---|---|
| `GrafoDependencias` | Nodos (fila, anexo, columna de anexo) y aristas de dependencia |
| `ArbolExpresion` | Resultado de analizar una fórmula |
| `ResultadoCalculo` | Filas calculadas, incidencias, totales declarados, trazas, si es válida |
| `ResultadoFila` | Valor histórico y total calculados, estado (`Calculado`, `Advertido`, `Bloqueado`), incidencias |
| `TrazaCalculo` | Por fila: método aplicado, fórmula original y normalizada, entradas, redondeos aplicados |
| `Incidencia` | Tipo, severidad, fila o anexo afectado, mensaje, sugerencia |
| `InformeConversion` | Resultado de importar un documento de ADNegocio |

## 5. Identidad y relaciones

### 5.1 Identificadores

- Toda ficha, sección, fila, anexo, columna de anexo y fila de anexo tiene un `Guid` generado por la aplicación. Ese `Guid` es la **única identidad** usada en fórmulas y referencias.
- `Clasificacion` (por ejemplo `13.2`) es un atributo **opcional y editable** de la fila. Conserva la correspondencia con la numeración histórica de ADNegocio y sirve para clasificar y para buscar, pero nunca identifica.
- `Orden` es un entero que define la posición visual entre hermanos. Se renumera al reorganizar, sin tocar fórmulas.
- La numeración visible (`4.1.2`) se **calcula** al mostrar: posición de la sección, de la fila y de la fila padre. No se guarda.

### 5.2 Reglas de referencia

| Referencia | Cómo se expresa | Qué resuelve |
|---|---|---|
| A otra fila | `ref("<guid>")`, `vh("<guid>")` | Una fila concreta; si no existe, incidencia crítica `ReferenciaInexistente` |
| A los hijos | `HIJOS` | Suma de los totales de las filas con `IdPadre` igual al de la fila actual |
| Base de un método | `ReferenciaBase.IdFila` o `IdAnexo` | Fila base o anexo base del método de cálculo |
| A un anexo | `ANEXO("<código>")`, `TOTAL_ANEXO("<código>")` | Importe del anexo para la clasificación de la fila, o su total |
| A un parámetro | `PARAM("<clave>")` | Valor de un parámetro del perfil metodológico usado por la ficha |
| Por clasificación | Solo desde el conversor de ADNegocio | Se traduce a `ref("<guid>")` antes de guardar |

Borrar una fila deja referencias colgantes, que el motor reporta como críticas en la siguiente validación. La interfaz debe advertir antes de borrar una fila referenciada.

### 5.3 Correspondencia con ADNegocio

En ADNegocio la clasificación de una fila es su **posición** (`sección.fila[.hijo]`, con índices desde 1; `src/lib/cost-engine/shared-mapping.ts:492-494`), y `ref()` resuelve primero por clasificación y luego por id (`index.ts:499-528`). El conversor de importación reconstruye esa numeración a partir del documento importado, localiza la fila correspondiente y reescribe la referencia con su `Guid` nuevo. La numeración histórica se conserva además en `Clasificacion`. El procedimiento completo está en [03 · Lenguaje de fórmulas, sección 7](03_LENGUAJE_FORMULAS.md).

## 6. Ciclo de vida documental

La validación técnica y la aprobación contable son **dos cosas distintas**. Que el motor termine sin incidencias críticas solo significa que la ficha es aritméticamente consistente. La aprobación contable y normativa exige una política explícita del propietario y no se presume.

```mermaid
stateDiagram-v2
  [*] --> Borrador : crear desde plantilla
  Borrador --> EnEdicion : primer cambio
  EnEdicion --> ValidacionPendiente : solicitar validación
  ValidacionPendiente --> ValidadaTecnicamente : sin incidencias críticas
  ValidacionPendiente --> EnEdicion : con incidencias críticas
  ValidadaTecnicamente --> EnEdicion : editar (invalida el sello)
  ValidadaTecnicamente --> PendienteRevision : enviar a revisión
  PendienteRevision --> EnEdicion : devuelta por el revisor
  PendienteRevision --> Aprobada : aprobación explícita
  Aprobada --> Archivada : archivar
  EnEdicion --> Archivada : descartar
  Borrador --> Archivada : descartar
  Archivada --> [*]
```

| Estado | Significado | Condición de entrada |
|---|---|---|
| `Borrador` | Creada desde una plantilla; aún sin datos propios | Creación |
| `EnEdicion` | Con cambios sin sellar | Cualquier edición |
| `ValidacionPendiente` | Se ha pedido validar y el cálculo está en curso | Solicitud del usuario |
| `ValidadaTecnicamente` | Último cálculo sin incidencias críticas; el contenido tiene sello (hash) | Resultado del motor |
| `PendienteRevision` | Enviada a revisión contable | Acción explícita del usuario |
| `Aprobada` | Aprobada por un responsable según la política vigente | Acción explícita registrada en auditoría |
| `Archivada` | Fuera de uso; solo se puede duplicar | Archivar o descartar |

Reglas:

1. `AprobacionContable` es independiente del estado y toma los valores `NoRequerida`, `Pendiente`, `Aprobada` o `Rechazada`. Por defecto es `NoRequerida` hasta que el propietario defina una política de aprobación.
2. Toda edición de una ficha `ValidadaTecnicamente` o `Aprobada` la devuelve a `EnEdicion` y elimina el sello. Una ficha `Aprobada` no se edita: el cambio crea una **versión nueva** en `Borrador`, con `DerivadaDeVersion` apuntando a la anterior.
3. Solo se pueden exportar como definitivas las fichas `ValidadaTecnicamente` o `Aprobada`. Las demás exportan con la marca «borrador».
4. `Archivada` es terminal. Duplicar una ficha archivada crea una nueva en `Borrador`.
5. Cada transición escribe un `RegistroAuditoria` con actor, fecha y operación.

## 7. Reglas de consistencia del agregado

- Los `Guid` son únicos dentro de la ficha.
- `IdPadre` debe apuntar a una fila de la misma sección, y la jerarquía no puede tener ciclos.
- Una fila con hijas y método distinto de `Fijo` se calcula como la suma de sus hijas.
- Una fila con método `Prorrateo`, `Coeficiente`, `ImportarAnexo` o `Anexo` debe tener `Base`; si no, incidencia `DatosIncompletos`.
- Una fila con método `Coeficiente` debe tener `Coeficiente`.
- Las claves de columna de un anexo son únicas en ese anexo y coinciden con las claves usadas por sus filas.
- `CabeceraFicha.Cantidad` es mayor que cero en una ficha `ValidadaTecnicamente`; si es cero, incidencia de advertencia y los costos unitarios no se calculan.
- `PerfilUsado` y `Politica` son copias: modificar el catálogo de perfiles no altera las fichas existentes.
