# Fichas de Costo — 04 · Persistencia documental JSON

- **Estado:** Especificación (MISIÓN 002)
- **Decisión:** [ADR-FC-004 Persistencia documental JSON](../decisions/ADR-FC-004-PERSISTENCIA-JSON.md)
- **Decisión aprobada por el propietario:** archivos JSON locales versionados; sin escritura en bases Versat.

## 1. Dos formatos

| Formato | Uso | Dónde vive |
|---|---|---|
| **Canónico interno** | Guardar y recuperar fichas en este equipo | `%LOCALAPPDATA%\DataExtractor\FichasCosto\` |
| **De intercambio** | Compartir fichas o plantillas entre equipos | Archivo que el usuario elige (`*.fcdata.json`) |

Ambos usan el mismo modelo de documento (sección 2). El de intercambio añade `ExportadoPor`, `ExportadoUtc` y `Origen` («DataExtractor» o «ADNegocio»), y nunca incluye datos del equipo (rutas, usuario) ni credenciales. Importar siempre crea un documento nuevo; sustituir uno existente exige confirmación expresa y deja respaldo.

## 2. Documento canónico

Convenciones iguales a las de los almacenes existentes (`ConnectionProfileStore.JsonOpts`, `PlantillaDashboard.OpcionesJson`): nombres de propiedad tal cual en C# (PascalCase), sangrado, propiedades nulas omitidas, enumeraciones como texto.

**Los importes se guardan como cadenas en cultura invariable** (`"1250.00"`), con un `JsonConverter` propio. Motivo: un número JSON lo lee otra tecnología como `double` (JavaScript, Python) y perdería la semántica decimal; una cadena conserva el valor exacto. Dentro de DataExtractor el valor nunca pasa por `double`.

```json
{
  "Esquema": 1,
  "IdFicha": "3f2b9c1e-7a4d-4b6e-9c1a-2d5e8f0a1b2c",
  "VersionDocumento": 3,
  "HashContenido": "sha256:9b1f…",
  "CreadoUtc": "2026-12-30T10:15:02Z",
  "ModificadoUtc": "2026-12-30T11:02:44Z",
  "GeneradoPor": "DataExtractor 1.0.0 · MotorFichasCosto 1.0.0",
  "Documento": {
    "Estado": "ValidadaTecnicamente",
    "Aprobacion": "NoRequerida",
    "DerivadaDeVersion": 2,
    "Cabecera": {
      "Codigo": "FC-0001",
      "Nombre": "Servicio de mantenimiento",
      "Fecha": "2026-12-30",
      "Cantidad": "1",
      "UnidadMedida": "servicio",
      "Moneda": "CUP",
      "TasaCambio": null,
      "Modalidad": "Servicios"
    },
    "Politica": { "Version": 1, "EscalaInternaDivision": 10, "DecimalesDocumento": 2, "ModoRedondeo": "AwayFromZero", "RedondearPorFila": true },
    "PerfilUsado": { "Id": "…", "Nombre": "Genérico", "Version": 1, "Parametros": [ { "Clave": "AporteSeguridadSocial", "Valor": "0.14", "EstadoValidacion": "PendienteValidacionNormativa" } ] },
    "Secciones": [
      { "Id": "…", "Orden": 1, "Titulo": "Gasto material",
        "Filas": [ { "Id": "…", "Orden": 1, "Clasificacion": "1", "Concepto": "GASTO MATERIAL", "Metodo": "Formula", "FormulaTotal": "HIJOS" } ] }
    ],
    "Anexos": [],
    "Firmas": [],
    "Auditoria": [ { "FechaUtc": "2026-12-30T10:15:02Z", "Actor": "sistema", "Operacion": "Alta", "Detalle": "Creada desde la plantilla Reinicio" } ]
  }
}
```

`HashContenido` es el SHA-256 de la serialización canónica de `Documento`. En el ejemplo, `TasaCambio: null` se muestra solo para ilustrar el tipo; en un archivo real se omitiría.

## 3. Versionado

| Concepto | Campo | Regla |
|---|---|---|
| Versión del esquema | `Esquema` (entero) | Cada cambio incompatible suma 1. Se rechaza `Esquema` mayor que el soportado (`VersionEsquemaNoSoportada`) |
| Versión del documento | `VersionDocumento` (entero) | Aumenta con cada guardado que cambia el contenido. Las versiones cerradas (aprobadas o validadas) se copian al historial |
| Versión de plantilla | `PlantillaFicha.Version` | Las plantillas del sistema viajan con la aplicación; las del usuario se guardan igual que una ficha |
| Versión del perfil | `PerfilUsado.Version` | Copia dentro de la ficha: no cambia al modificar el catálogo |

### Migraciones

- Una migración por salto de esquema (`MigracionEsquema1A2`, …), encadenadas en orden. Cada una recibe el JSON como árbol (`JsonNode`) y devuelve el árbol migrado más una lista de cambios.
- Solo se migra hacia adelante. Un documento de esquema menor se migra al abrir; el archivo original se conserva en el historial con su esquema de origen.
- Nunca se borra un campo desconocido: se conserva bajo `Extensiones` para que una versión futura pueda interpretarlo.

### Recuperación de documentos corruptos

Un documento que no se puede leer o cuyo hash no coincide se trata como corrupto: se renombra a `*.invalido-AAAAMMDD-HHmmss`, no se sobrescribe, y la ficha aparece en el explorador como «no recuperable» con la opción de restaurar el respaldo o la última versión válida del historial.

## 4. Integridad de las operaciones

```mermaid
sequenceDiagram
  participant UI as ViewModel
  participant S as ServicioFichas (aplicación)
  participant R as AlmacenDocumentosFichas
  participant D as Disco
  UI->>S: Guardar(ficha, CancellationToken)
  S->>S: Validar esquema y reglas del agregado
  S->>S: Calcular hash del contenido
  S->>R: GuardarAsync(envoltorio)
  R->>D: Leer hash actual del archivo
  alt hash distinto del cargado
    R-->>S: ConflictoDeVersionException
    S-->>UI: conflicto (otra ventana guardó antes)
  else sin conflicto
    R->>D: Escribir <id>.tmp en la misma carpeta
    R->>D: Vaciar y cerrar; releer y verificar hash
    R->>D: Copiar el archivo actual a Respaldo\<id>.<versión>.json
    R->>D: File.Replace(tmp, actual, respaldo)
    R-->>S: envoltorio guardado
    S-->>UI: versión nueva
  end
```

- **Validación antes de guardar:** un documento que no cumple el esquema o las reglas del agregado (sección 7 de [01](01_ARQUITECTURA_Y_DOMINIO.md)) no se escribe.
- **Escritura atómica:** archivo temporal en la misma carpeta, verificación por relectura y `File.Replace` con copia de respaldo. Una interrupción deja como máximo un `.tmp` huérfano que se limpia al arrancar.
- **Detección de conflictos:** el guardado compara el hash del archivo en disco con el que se cargó; si cambió, se rechaza con `ConflictoDeVersionException`.
- **Respaldo y restauración:** cada reemplazo conserva la versión anterior en `Respaldo\`. Antes de una migración o de una sustitución por importación se copia el documento completo a `Respaldo\<id>\AAAAMMDD-HHmmss\`.
- **Sobrescritura accidental:** prohibido guardar sobre otro `IdFicha`; la sustitución por importación es una operación distinta que pide confirmación y deja respaldo.

## 5. Organización física

Sigue el patrón de `%LOCALAPPDATA%\DataExtractor\` que ya usan `connections.json`, `appsettings.json` y `Dashboards\`. El módulo usa una subcarpeta propia para no mezclar archivos:

```
%LOCALAPPDATA%\DataExtractor\FichasCosto\
  config.json                 política por defecto, última carpeta de exportación
  Fichas\<id>.json            versión actual de cada ficha
  Historial\<id>\v<n>.json    versiones cerradas (inmutables)
  Plantillas\Usuario\<id>.json
  Perfiles\<id>.json          perfiles metodológicos del usuario
  Respaldo\<id>\...\          copias anteriores a reemplazos y migraciones
  *.invalido-AAAAMMDD-HHmmss  documentos corruptos apartados
```

Las plantillas del sistema y el perfil general no son archivos: viajan como recursos embebidos en el ensamblado del módulo y se leen con la misma validación.

Las fichas no dependen de la base de datos conectada, así que no se separan por perfil de conexión.

## 6. Dependencia con trabajo aún no integrado

El PR #10 (abierto, no en `main`) añade `src/DataExtractor.Core/Services/PersistenciaJsonAtomica.cs`. **El diseño no depende de él**: el módulo define su propio `EscritorAtomico` porque, además de reemplazar, verifica el hash y conserva respaldo. Si el PR #10 se integra, se podrá evaluar reutilizar esa utilidad sin cambiar los contratos de esta especificación.

## 7. Importación y exportación

### Importación (`*.fcdata.json` o documento de ADNegocio)

1. Leer el archivo con límite de tamaño (20 MB) y codificación UTF-8.
2. Identificar el origen por el campo `Origen`. Si es de ADNegocio, pasar por `ConversorDocumentosADNegocio`.
3. Validar el esquema; migrar si es de una versión anterior; rechazar si es posterior.
4. Validar las reglas del agregado y la ausencia de claves prohibidas (`password`, `connectionString`, `token`, `secret`).
5. Calcular el motor **sin guardar**: la importación muestra las incidencias antes de confirmar.
6. Crear siempre un `IdFicha` nuevo. Sustituir una ficha existente es una acción aparte, con confirmación y respaldo.

### Exportación

- Escribe el formato de intercambio con `ExportadoUtc`, `ExportadoPor` (nombre de usuario de Windows si está disponible) y `Origen`.
- Una ficha no `ValidadaTecnicamente` exporta con `"Estado": "Borrador"` o el que tenga; el importador lo conserva.
- La exportación XLSX/CSV es un producto distinto, sin retorno: nunca se importa desde ahí.
