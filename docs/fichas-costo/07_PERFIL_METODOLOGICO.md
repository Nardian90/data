# Fichas de Costo — 07 · Perfil metodológico y reglas contables

- **Estado:** Especificación (MISIÓN 002)
- **Relacionados:** [02 · Motor, sección 8](02_MOTOR_CALCULO.md), [ADR-FC-005](../decisions/ADR-FC-005-CONTRATOS-CALCULO.md)

## 1. Separación de responsabilidades

El motor ejecuta operaciones matemáticas y no conoce tasas ni estructuras obligatorias. El **perfil metodológico** describe los parámetros y reglas de una metodología de cálculo de costos. Una ficha declara el perfil que usa y guarda una **copia** de sus parámetros.

```mermaid
flowchart LR
  CAT[Catálogo de perfiles<br/>versionado] -->|copia al crear la ficha| F[FichaCosto.PerfilUsado]
  F -->|PARAM clave → valor| M[Motor]
  PL[PlantillaFicha] -->|fórmulas con PARAM| F
  CAT -.->|modificación posterior| X[No altera fichas existentes]
```

## 2. Modelo

```csharp
public sealed record PerfilMetodologico
{
    public required Guid Id { get; init; }
    public required string Nombre { get; init; }
    public required int Version { get; init; }
    public DateOnly? VigenciaDesde { get; init; }
    public DateOnly? VigenciaHasta { get; init; }
    public required string FuenteDocumental { get; init; }   // cita o «sin fuente»
    public required EstadoValidacionPerfil EstadoValidacion { get; init; }
    public string? AprobadoPor { get; init; }
    public DateTimeOffset? AprobadoUtc { get; init; }
    public required IReadOnlyList<ParametroMetodologico> Parametros { get; init; }
    public required IReadOnlyList<ReglaCuadre> Reglas { get; init; }
}

public enum EstadoValidacionPerfil { Borrador, PendienteValidacionContable, ValidadoContablemente, ValidadoNormativamente }

public sealed record ParametroMetodologico
{
    public required string Clave { get; init; }            // p. ej. "AporteSeguridadSocial"
    public required string Nombre { get; init; }
    public required decimal Valor { get; init; }
    public required UnidadParametro Unidad { get; init; }  // Coeficiente | Porcentaje | Importe
    public required EstadoValidacionParametro EstadoValidacion { get; init; }
    public string? Fundamento { get; init; }               // referencia documental o vacío
}

public sealed record ReglaCuadre
{
    public required Guid IdFilaObjetivo { get; init; }
    public required TipoReglaCuadre Tipo { get; init; }     // SumaDeFilas | ProporcionDeFilas | Formula
    public required IReadOnlyList<Guid> IdsFilasOperando { get; init; }
    public decimal? Factor { get; init; }                   // para ProporcionDeFilas
    public required Severidad SeveridadIncumplimiento { get; init; }
    public string? Descripcion { get; init; }
}
```

`ReglaCuadre` sustituye a las 13 reglas cableadas a los ids `1…16` de ADNegocio (`src/lib/cost-engine/validations.ts:230-467`). La regla «el total de costos es la suma de sus componentes» se declara en la plantilla, apuntando a `Guid` de filas, y el motor la verifica en la etapa 7.

## 3. Parámetros detectados en ADNegocio

Todos ellos están **pendientes de validación contable y normativa**. Se registran para que la plantilla «Reinicio» pueda reproducirse, no como reglas universales.

| Clave | Nombre | Valor en ADNegocio | Dónde aparece en ADNegocio | Estado |
|---|---|---|---|---|
| `VacacionesSobreSalarios` | Vacaciones sobre salarios | 9,09 % | `src/lib/data/costpro-reinicio.ts:94-98` | Pendiente de validación normativa |
| `AporteSeguridadSocial` | Contribución a la seguridad social | 14 % | `costpro-reinicio.ts:384`; `validations.ts:18-19` | Pendiente |
| `ImpuestoFuerzaTrabajo` | Impuesto sobre la fuerza de trabajo | 5 % | `costpro-reinicio.ts:392`; `validations.ts:20-21` | Pendiente |
| `UtilidadSobreCosto` | Utilidad sobre total de costos y gastos | 30 % | `costpro-reinicio.ts:434-436` («por defecto según Res 148/2023», afirmación interna sin cita) | Pendiente |
| `ImpuestoVentasEnPrecio` | Impuesto sobre ventas y servicios incluido en el precio | 10 % del precio final (`13.2 / 0.9 × 0.1`) | `costpro-reinicio.ts:451`; `validations.ts:22-23` | Pendiente |
| `ContribucionSeguridadSocialSalarios` | Contribución sobre salarios (certificación) | 1/11 | `validations.ts:16-17` | Pendiente; sin fila equivalente en la plantilla Reinicio |
| `LimiteUtilidadSobreCosto` | Relación utilidad/costo máxima (aviso) | 30 % | `validations.ts:24-25` | Pendiente |
| `LimiteCoeficienteIndirectosProduccion` | Coeficiente de gastos indirectos máximo, producción | 1,5 | `validations.ts:27-28` | Pendiente |
| `LimiteCoeficienteIndirectosServicios` | Coeficiente de gastos indirectos máximo, servicios | 1,0 | `validations.ts:26-27` | Pendiente |

Las tres modalidades (producción, servicios, comercialización) y la estructura de 16 secciones se consideran asimismo decisiones de diseño de ADNegocio presentadas como «Res. 148/2023» sin cita al texto.

## 4. Reglas para no inventar fundamentos

1. Ningún parámetro se marca `ValidadoNormativamente` sin una referencia documental concreta aportada por el propietario y revisada por un contador.
2. El estado inicial de todos los parámetros importados es `PendienteValidacionContable`.
3. La interfaz muestra el estado junto al parámetro y en la vista previa («ficha calculada con el perfil X v1, pendiente de validación contable»).
4. Una ficha cuyo perfil tenga parámetros pendientes **no puede** marcarse `Aprobada` hasta que el propietario defina una política que lo permita.

## 5. Reproducibilidad

- `FichaCosto.PerfilUsado` contiene los parámetros con su valor y estado en el momento del cálculo.
- Modificar un parámetro del catálogo crea una versión nueva del perfil; las fichas existentes conservan la suya.
- Una ficha puede «actualizar al perfil X v2» de forma explícita: crea una versión nueva del documento, recalcula y registra el cambio en auditoría, mostrando las diferencias antes de confirmar.
- La traza de cálculo anota la clave y la versión de cada parámetro usado.

## 6. Perfil inicial del sistema

| Perfil | Contenido | Propósito |
|---|---|---|
| `General v1` | Sin parámetros; sin reglas de cuadre | Para fichas libres |
| `Reinicio-ADNegocio v1` | Los nueve parámetros de la sección 3, todos pendientes de validación; reglas de cuadre de la plantilla Reinicio | Reproducir la metodología de 16 secciones y poder comparar resultados con ADNegocio |

Ambos viajan como recursos embebidos. El propietario podrá crear perfiles propios desde la interfaz cuando se implemente la gestión de perfiles (misión 008).
