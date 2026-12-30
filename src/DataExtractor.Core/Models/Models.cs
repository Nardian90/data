using System.Collections.Generic;

namespace DataExtractor.Core.Models;

/// <summary>Perfil de conexión guardado (la contraseña se almacena cifrada con DPAPI).</summary>
public sealed class ConnectionProfile
{
    public string Name { get; set; } = "";
    public string Server { get; set; } = @".\SQLEXPRESS";
    public string Database { get; set; } = "PacoCabrera_ANALISIS";
    public bool WindowsAuth { get; set; } = true;
    public string? SqlUser { get; set; }
    public string? EncryptedPassword { get; set; }   // DPAPI (CurrentUser), nunca texto plano
    public bool TrustServerCertificate { get; set; } // solo para entornos de prueba locales
    public int CommandTimeoutSeconds { get; set; } = 90;
    public bool IsProtected { get; set; } = true;    // false SOLO en datos legados antiguos; desde 007/008 ya no se escribe false

    /// <summary>Identificador local estable del perfil (GUID generado por la aplicación al guardarlo; MISIÓN 015.1 §6.2).
    /// Permite asociar configuración —p. ej. el estado de cierre de los períodos— sin depender del nombre visible ni de
    /// servidor/base, y sin contener ningún secreto. Los perfiles antiguos lo reciben en su primer guardado.</summary>
    public string? LocalId { get; set; }

    /// <summary>
    /// REMEDIACIÓN 009 — copia completa del perfil. La vista trabaja SIEMPRE sobre un
    /// clon: la política y el cifrado se aplican a la copia, y solo si la persistencia
    /// en disco se confirma se sustituye el objeto en la lista viva (AppState.Perfiles).
    /// Así un rechazo o un fallo de escritura deja la memoria y el archivo con el
    /// estado ANTERIOR exacto (consistencia transaccional memoria+disco).
    /// </summary>
    public ConnectionProfile Clone() => new()
    {
        Name = Name, Server = Server, Database = Database, WindowsAuth = WindowsAuth,
        SqlUser = SqlUser, EncryptedPassword = EncryptedPassword,
        TrustServerCertificate = TrustServerCertificate, CommandTimeoutSeconds = CommandTimeoutSeconds,
        IsProtected = IsProtected,
    };
}

/// <summary>Estado/info del motor tras conectar.</summary>
public sealed class EngineInfo
{
    public string Version { get; set; } = "";
    public string Edition { get; set; } = "";
    public string Database { get; set; } = "";
    public string ConnectedUser { get; set; } = "";
    public string ServerName { get; set; } = "";
    public int CompatibilityLevel { get; set; }
    public string Collation { get; set; } = "";
}

/// <summary>Filtros del módulo Vales de salida (MODO A).</summary>
public sealed class ValesFiltros
{
    public DateTime FechaIni { get; set; } = new(2019, 6, 1);
    public DateTime FechaFin { get; set; } = DateTime.Today;
    public string? RecursoCodigo { get; set; }     // contiene
    public string? RecursoDescripcion { get; set; } // contiene
    public string? AlmacenCodigo { get; set; }      // código exacto
    public int? IdEstado { get; set; }
    public int? IdCentro { get; set; }
    public int? IdUsuario { get; set; }
    /// <summary>Ids de concepto seleccionados; null/empty = todos los de salida.</summary>
    public List<int> IdConceptos { get; set; } = new();
    /// <summary>Orden (columna whitelisted).</summary>
    public string Orden { get; set; } = "fecha";
    public bool OrdenDesc { get; set; }
    public int Pagina { get; set; } = 1;
    public int PorPagina { get; set; } = 200;
}

/// <summary>Fila de vale de salida (una línea de recurso por documento).</summary>
public sealed class ValeSalida
{
    public int IdDocumento { get; set; }
    public int IdMovimiento { get; set; }
    public int NumeroVale { get; set; }
    public string ControlManual { get; set; } = "";
    public DateTime Fecha { get; set; }
    public string Estado { get; set; } = "";
    public string CodConcepto { get; set; } = "";
    public string Concepto { get; set; } = "";
    public string TipoDocumento { get; set; } = "";
    public string CodAlmacen { get; set; } = "";
    public string Almacen { get; set; } = "";
    public string CodRecurso { get; set; } = "";
    public string Recurso { get; set; } = "";
    public string UM { get; set; } = "";
    public decimal Cantidad { get; set; }
    public decimal Precio { get; set; }
    public decimal ImporteCUP { get; set; }
    public decimal ImporteMLC { get; set; }
    public string CodAreaDestino { get; set; } = "";
    public string AreaDestino { get; set; } = "";
    public string Responsable { get; set; } = "";
    public string ConfirmadoPor { get; set; } = "";
}

/// <summary>Totales/indicadores de una consulta de vales.</summary>
public sealed class ValesTotales
{
    public long Lineas { get; set; }
    public long Vales { get; set; }
    public long Recursos { get; set; }
    public decimal TotalCantidad { get; set; }
    public decimal TotalCUP { get; set; }
    public decimal TotalMLC { get; set; }
    public TimeSpan Duracion { get; set; }
}

/// <summary>Elemento de catálogo (concepto, almacén, estado, área, responsable).</summary>
public sealed class CatalogoItem
{
    public int Id { get; set; }
    public string Codigo { get; set; } = "";
    public string Descripcion { get; set; } = "";
    public string? Extra { get; set; }   // p.ej. tipo doc o signo
    public override string ToString() => $"{Codigo} — {Descripcion}";
}

/// <summary>Fila del MODO B (vista original AInvGastoCCostoAlmacen).</summary>
public sealed class VistaBRow
{
    public DateTime Fecha { get; set; }
    public int Numero { get; set; }
    public string CodCC { get; set; } = "";
    public string DescCC { get; set; } = "";
    public string CodOP { get; set; } = "";
    public string OP { get; set; } = "";
    public string Codigo { get; set; } = "";
    public string DescProducto { get; set; } = "";
    public decimal Cantidad { get; set; }
    public decimal ImporteCUP { get; set; }
    public decimal ImporteCUC { get; set; }
    public string Almacen { get; set; } = "";
    public string Partida { get; set; } = "";
    public string Subelemento { get; set; } = "";
    public string DescSubelemento { get; set; } = "";
    public string CuentaCUP { get; set; } = "";
    public string CuentaCUC { get; set; } = "";
    public string CtaInvCUP { get; set; } = "";
    public string UM { get; set; } = "";
    public string NumCtrl { get; set; } = "";
    public string Estado { get; set; } = "";
    public string OrdenTrabajo { get; set; } = "";
}

/// <summary>Resultado de la comparación MODO A ↔ MODO B.</summary>
public sealed class ComparacionResultado
{
    public long LineasExterna { get; set; }
    public long LineasVista { get; set; }
    public long ClavesCoincidentes { get; set; }
    public long SoloEnExterna { get; set; }
    public long SoloEnVista { get; set; }
    public decimal SumCantidadExterna { get; set; }
    public decimal SumCantidadVista { get; set; }
    public decimal SumImporteExterna { get; set; }
    public decimal SumImporteVista { get; set; }
    public string? ErrorVista { get; set; }
    public List<DiferenciaClave> Diferencias { get; set; } = new();
}

public sealed class DiferenciaClave
{
    public string Fecha { get; set; } = "";
    public int Numero { get; set; }
    public string Codigo { get; set; } = "";
    public string Tipo { get; set; } = "";      // SOLO_EXTERNA | SOLO_VISTA | REPETICIONES
    public int NExterna { get; set; }
    public int NVista { get; set; }
}

/// <summary>Comprobación de esquema (tablas requeridas).</summary>
public sealed class TablaCheck
{
    public string Tabla { get; set; } = "";
    public bool Existe { get; set; }
    public long Filas { get; set; }
}
