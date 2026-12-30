# Fichas de Costo — 05 · Contratos técnicos C#

- **Estado:** Especificación (MISIÓN 002)
- **Decisiones:** [ADR-FC-005](../decisions/ADR-FC-005-CONTRATOS-CALCULO.md), [ADR-FC-004](../decisions/ADR-FC-004-PERSISTENCIA-JSON.md)
- **Referencia de estilo:** `DataExtractor.Platform.Application/ApplicationContracts.cs` (interfaces con prefijo `I`, clases `sealed`, `record` para valores), `DataExtractor.Modules.PlanReal` (módulo que solo depende de `Platform.Domain` y `Platform.Application`)

Las firmas son ilustrativas y suficientemente concretas para implementarlas sin volver a tomar decisiones. Todas viven en `DataExtractor.Modules.FichasCosto` salvo donde se indica.

## 1. Mapa de contratos

| Contrato | Responsabilidad | Implementado en | Consumido por |
|---|---|---|---|
| `IMotorCalculoFichas` | Ejecutar el canal de cálculo completo | Módulo (`Motor`) | Caso de uso de aplicación, pruebas |
| `IParserFormulas` | Analizar texto FCL y extraer referencias | Módulo (`Motor.Formulas`) | Motor, editor, conversor |
| `IValidadorFichas` | Validación estructural y de resultados | Módulo (`Validacion`) | Motor, caso de uso |
| `IRepositorioFichas` | Guardar, leer, listar, versionar fichas | Módulo (`Persistencia`) | Caso de uso |
| `IRepositorioPlantillas` | Plantillas de sistema y de usuario | Módulo (`Persistencia`) | Caso de uso |
| `IRepositorioPerfiles` | Perfiles metodológicos | Módulo (`Persistencia`) | Caso de uso |
| `IServicioImportacionFichas` | Validar y convertir documentos externos | Módulo (`Compatibilidad`) | Caso de uso |
| `IServicioExportacionFichas` | Formato de intercambio, XLSX y CSV | Módulo (intercambio) y `App` (XLSX/CSV con OpenXML) | Caso de uso |
| `IServicioVersionadoDocumental` | Migraciones y historial | Módulo (`Persistencia`) | Repositorio, caso de uso |
| `IGestorFichasCosto` | Caso de uso: orquesta lo anterior | Módulo (`Contratos` → `GestorFichasCosto`) | ViewModel |
| `IProveedorSnapshotFichasCosto` | Contrato de lectura para BI (futuro) | Módulo | Dashboards, cuando se decida |

No hay interfaz para el conversor de ADNegocio (lo usa solo `IServicioImportacionFichas`), ni para el evaluador de expresiones (es interno del parser), ni para el almacén de configuración del módulo (un archivo pequeño dentro de `Persistencia`).

## 2. Motor de cálculo

```csharp
namespace DataExtractor.Modules.FichasCosto.Motor;

public interface IMotorCalculoFichas
{
    string Version { get; }                       // "1.0.0"; se guarda en cada resultado
    ResultadoCalculo Calcular(FichaCosto ficha, OpcionesCalculo opciones, CancellationToken cancellationToken);
}

public sealed record OpcionesCalculo
{
    public bool RedondearPorFila { get; init; } = true;   // false solo en pruebas de diagnóstico
}

public sealed record ResultadoCalculo
{
    public required bool EsValida { get; init; }                 // sin incidencias críticas
    public required string VersionMotor { get; init; }
    public required PoliticaRedondeo Politica { get; init; }
    public required string IdPerfilUsado { get; init; }
    public required IReadOnlyList<ResultadoFila> Filas { get; init; }
    public required IReadOnlyList<ResultadoAnexo> Anexos { get; init; }
    public required IReadOnlyDictionary<string, decimal?> TotalesDeclarados { get; init; } // clave → valor; null si bloqueado
    public required IReadOnlyList<Incidencia> Incidencias { get; init; }
    public required IReadOnlyList<TrazaCalculo> Trazas { get; init; }
    public DateTimeOffset CalculadoUtc { get; init; }
}

public sealed record ResultadoFila
{
    public required Guid IdFila { get; init; }
    public required EstadoResultadoFila Estado { get; init; }   // Calculado | Advertido | Bloqueado
    public decimal? ValorHistorico { get; init; }               // null si Bloqueado
    public decimal? Total { get; init; }                        // null si Bloqueado
    public decimal? BaseTotal { get; init; }
    public decimal? BaseValorHistorico { get; init; }
    public decimal? CoeficienteAplicado { get; init; }
    public IReadOnlyList<Guid> Dependencias { get; init; } = Array.Empty<Guid>();
}

public enum EstadoResultadoFila { Calculado, Advertido, Bloqueado }
```

- **Errores:** el motor no lanza excepciones por problemas del documento; los devuelve como `Incidencia`. Solo lanza `OperationCanceledException` si se cancela.
- **Consistencia:** si `EsValida` es `false`, todo `TotalesDeclarados` que dependa de una fila `Bloqueado` es `null`. Nunca hay `0` por error.
- **Determinismo:** `Calcular` es puro; dos llamadas con la misma ficha y opciones producen resultados iguales salvo `CalculadoUtc`.

## 3. Parser de fórmulas

```csharp
namespace DataExtractor.Modules.FichasCosto.Motor.Formulas;

public interface IParserFormulas
{
    ResultadoParser<ArbolExpresion> Analizar(string texto, ContextoAnalisis contexto);
    IReadOnlyList<ReferenciaFormula> ExtraerReferencias(ArbolExpresion arbol);
}

public sealed record ContextoAnalisis
{
    public required IReadOnlyDictionary<Guid, string> FilasPorId { get; init; }      // id → concepto (para mensajes)
    public required IReadOnlySet<string> CodigosAnexo { get; init; }                 // "I", "II"…
    public required IReadOnlySet<string> ClavesParametro { get; init; }              // PARAM registrados
}

public sealed record ResultadoParser<T>(T? Valor, IReadOnlyList<Incidencia> Incidencias)
{
    public bool EsValido => Valor is not null && !Incidencias.Any(i => i.Severidad == Severidad.Critica);
}

public sealed record ReferenciaFormula(TipoReferencia Tipo, string Objetivo);
public enum TipoReferencia { Fila, Hijos, Anexo, Parametro, Cabecera }
```

- `Analizar` aplica la gramática y los límites de [03](03_LENGUAJE_FORMULAS.md); `ExtraerReferencias` alimenta el grafo sin evaluar nada.

## 4. Validación

```csharp
namespace DataExtractor.Modules.FichasCosto.Validacion;

public interface IValidadorFichas
{
    IReadOnlyList<Incidencia> ValidarEstructura(FichaCosto ficha);                   // etapa 1
    IReadOnlyList<Incidencia> ValidarResultados(FichaCosto ficha, ResultadoCalculo resultado); // etapa 7
}
```

`Incidencia`:

```csharp
public sealed record Incidencia
{
    public required TipoIncidencia Tipo { get; init; }
    public required Severidad Severidad { get; init; }        // Critica | Advertencia | Informacion
    public required string Mensaje { get; init; }
    public string? Sugerencia { get; init; }
    public Guid? IdFila { get; init; }
    public Guid? IdAnexo { get; init; }
    public string? ClaveColumna { get; init; }
    public (int Linea, int Columna)? PosicionFormula { get; init; }
    public IReadOnlyList<Guid> FilasRelacionadas { get; init; } = Array.Empty<Guid>();
}
```

## 5. Persistencia

```csharp
namespace DataExtractor.Modules.FichasCosto.Contratos;

public interface IRepositorioFichas
{
    Task<FichaCosto?> ObtenerAsync(Guid idFicha, CancellationToken cancellationToken);
    Task<IReadOnlyList<ResumenFicha>> ListarAsync(FiltroFichas filtro, CancellationToken cancellationToken);
    Task<EnvoltorioDocumento> GuardarAsync(FichaCosto ficha, string? hashEsperado, CancellationToken cancellationToken);
    Task<FichaCosto> DuplicarAsync(Guid idFicha, CancellationToken cancellationToken);
    Task ArchivarAsync(Guid idFicha, CancellationToken cancellationToken);
}

public sealed record ResumenFicha(Guid IdFicha, string Codigo, string Nombre, int VersionDocumento,
    EstadoDocumental Estado, DateTimeOffset ModificadoUtc);

public sealed record FiltroFichas(string? Texto = null, Guid? IdPlantilla = null, EstadoDocumental? Estado = null);
```

- `GuardarAsync` crea o reemplaza. `hashEsperado` es el `HashContenido` que el cliente cargó; si el archivo en disco tiene otro hash, lanza `ConflictoDeVersionException` y no escribe.
- Errores: `ConflictoDeVersionException`, `DocumentoInvalidoException`, `VersionEsquemaNoSoportadaException`, `IOException` (disco). Nunca devuelve una ficha parcial.
- Cancelación: se comprueba antes de empezar a escribir; una vez iniciado el reemplazo, la operación termina (es atómica).

```csharp
public interface IRepositorioPlantillas
{
    IReadOnlyList<PlantillaFicha> ListarSistema();                       // recursos embebidos
    Task<IReadOnlyList<ResumenPlantilla>> ListarUsuarioAsync(CancellationToken cancellationToken);
    Task<PlantillaFicha> ObtenerAsync(Guid idPlantilla, CancellationToken cancellationToken);
    Task GuardarUsuarioAsync(PlantillaFicha plantilla, CancellationToken cancellationToken);
    Task EliminarUsuarioAsync(Guid idPlantilla, CancellationToken cancellationToken);
}

public interface IRepositorioPerfiles
{
    Task<IReadOnlyList<PerfilMetodologico>> ListarAsync(CancellationToken cancellationToken);
    Task<PerfilMetodologico> ObtenerAsync(Guid idPerfil, CancellationToken cancellationToken);
    Task GuardarAsync(PerfilMetodologico perfil, CancellationToken cancellationToken);
}

public interface IServicioVersionadoDocumental
{
    Task<JsonNode> MigrarAsync(JsonNode documento, int esquemaOrigen, CancellationToken cancellationToken);
    Task<IReadOnlyList<int>> ListarVersionesAsync(Guid idFicha, CancellationToken cancellationToken);
    Task<EnvoltorioDocumento> ObtenerVersionAsync(Guid idFicha, int version, CancellationToken cancellationToken);
    Task RestaurarVersionAsync(Guid idFicha, int version, CancellationToken cancellationToken); // crea una nueva versión
}
```

## 6. Caso de uso de aplicación

```csharp
public interface IGestorFichasCosto
{
    Task<FichaCosto> CrearDesdePlantillaAsync(Guid idPlantilla, CancellationToken cancellationToken);
    Task<ResultadoCalculo> CalcularAsync(FichaCosto ficha, CancellationToken cancellationToken);
    Task<EnvoltorioDocumento> GuardarAsync(FichaCosto ficha, string? hashEsperado, CancellationToken cancellationToken);
    Task<InformeImportacion> ImportarAsync(string rutaArchivo, CancellationToken cancellationToken);
    Task ExportarIntercambioAsync(Guid idFicha, string rutaDestino, CancellationToken cancellationToken);
    Task<FichaCosto> DuplicarAsync(Guid idFicha, CancellationToken cancellationToken);
    Task<FichaCosto> CambiarEstadoAsync(Guid idFicha, TransicionEstado transicion, string actor, CancellationToken cancellationToken);
}
```

`GestorFichasCosto` es la **única** entrada de la interfaz. Orquesta repositorios, validador y motor, y aplica las reglas de ciclo de vida ([01, sección 6](01_ARQUITECTURA_Y_DOMINIO.md)). Se construye en la raíz de composición (la vista) con instancias concretas, igual que `PlanRealView.Componer()`.

## 7. Importación y exportación

```csharp
public interface IServicioImportacionFichas
{
    Task<InformeImportacion> InspeccionarAsync(string rutaArchivo, CancellationToken cancellationToken); // sin guardar
    Task<FichaCosto> ImportarAsync(string rutaArchivo, CancellationToken cancellationToken);             // crea una nueva
}

public sealed record InformeImportacion(bool EsValido, string Origen, int EsquemaOrigen,
    IReadOnlyList<Incidencia> Incidencias, InformeConversion? Conversion, FichaCosto? VistaPrevia);

public interface IServicioExportacionFichas
{
    Task ExportarIntercambioAsync(FichaCosto ficha, string rutaDestino, CancellationToken cancellationToken);
}
```

La exportación XLSX/CSV reutiliza el patrón de `IReportExporter` / `CeldaExport` de `Platform.Application`: el módulo produce las celdas tipadas (`CeldaExport`) y una implementación en `App` o `Platform.Infrastructure` las escribe con OpenXML. Así el módulo no referencia OpenXML.

## 8. Frontera futura con BI

```csharp
public interface IProveedorSnapshotFichasCosto
{
    Task<IReadOnlyList<SnapshotFichaCosto>> ObtenerSnapshotsAsync(FiltroSnapshot filtro, CancellationToken cancellationToken);
}

public sealed record SnapshotFichaCosto(Guid IdFicha, int VersionDocumento, string Codigo, string Nombre,
    string Moneda, string UnidadMedida, decimal CostoTotal, decimal? CostoUnitario, decimal? PrecioVenta,
    DateTimeOffset Fecha, string Estado, string IdPerfil, int VersionPerfil,
    IReadOnlyList<ComponenteSnapshot> Componentes);

public sealed record ComponenteSnapshot(string Titulo, decimal Valor, decimal Porcentaje);
```

No se implementa en las misiones iniciales. Queda aquí para que la MISIÓN que lo incorpore no tenga que inventar el contrato ([08 · Fronteras](08_FRONTERAS_Y_PRUEBAS.md)).

## 9. Reglas de consistencia entre contratos

1. Ningún contrato acepta `double` ni `float`.
2. Todos los métodos que tocan disco o pueden tardar reciben `CancellationToken` y devuelven `Task`.
3. Los errores del dominio viajan en `ResultadoCalculo`/`InformeImportacion`; los errores de infraestructura, como excepciones tipadas.
4. Ninguna implementación referencia `AppState`, `ConsultaEjecutor`, `SqlConnection` ni tipos de WPF.
5. Los identificadores de fila que cruzan un contrato son siempre `Guid`.
