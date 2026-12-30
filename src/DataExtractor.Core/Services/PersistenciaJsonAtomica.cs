using System;
using System.IO;

namespace DataExtractor.Core.Services;

/// <summary>
/// MISIÓN 015 (hardening de persistencia): escritura ATÓMICA de archivos JSON de configuración.
/// Antes, los catálogos (componentes, plantillas de dashboard, clasificador empresarial) escribían
/// directamente sobre el archivo de destino con File.WriteAllText: un corte de proceso o disco lleno
/// a mitad de escritura dejaba un JSON truncado que el cargador descartaba (pérdida silenciosa de la
/// personalización). Ahora se escribe en un archivo temporal del mismo directorio y se sustituye el
/// destino con File.Move (atómico en el mismo volumen); si falla la escritura, el destino anterior
/// queda intacto.
/// </summary>
public static class PersistenciaJsonAtomica
{
    public static void WriteAllTextAtomic(string rutaDestino, string contenido)
    {
        var directorio = Path.GetDirectoryName(Path.GetFullPath(rutaDestino)) ?? throw new ArgumentException("Ruta sin directorio.", nameof(rutaDestino));
        Directory.CreateDirectory(directorio);
        var temporal = Path.Combine(directorio, "." + Path.GetFileName(rutaDestino) + ".tmp-" + Guid.NewGuid().ToString("N"));
        try
        {
            File.WriteAllText(temporal, contenido);
            File.Move(temporal, rutaDestino, overwrite: true);
        }
        finally
        {
            try { if (File.Exists(temporal)) File.Delete(temporal); } catch { /* limpieza best-effort */ }
        }
    }
}
