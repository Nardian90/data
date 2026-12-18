using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using DataExtractor.Core.Models;

namespace DataExtractor.Core.Services;

/// <summary>Gestor de perfiles de conexión (JSON en %LOCALAPPDATA%\DataExtractor).</summary>
public sealed class ConnectionProfileStore
{
    private static readonly string Dir =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DataExtractor");
    private static readonly string File = Path.Combine(Dir, "connections.json");

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public List<ConnectionProfile> Load()
    {
        try
        {
            if (!System.IO.File.Exists(File)) return NewDefault();
            var json = System.IO.File.ReadAllText(File);
            var list = JsonSerializer.Deserialize<List<ConnectionProfile>>(json, JsonOpts);
            return list ?? NewDefault();
        }
        catch
        {
            return NewDefault();
        }
    }

    public void Save(List<ConnectionProfile> profiles)
    {
        Directory.CreateDirectory(Dir);
        System.IO.File.WriteAllText(File, JsonSerializer.Serialize(profiles, JsonOpts));
    }

    /// <summary>
    /// REMEDIACIÓN 008 — persistencia transaccional para el guardado de UN perfil.
    /// Construye la lista resultante ANTES de escribir: si el perfil no encaja (nombre
    /// repetido con otro servidor/base, por ejemplo) o la escritura falla, se devuelve
    /// false y <c>connections.json</c> queda EXACTAMENTE como estaba (un perfil
    /// rechazado jamás sobrescribe el archivo). Sin secretos en el error.
    /// </summary>
    /// <param name="actuales">Lista viva de perfiles (AppState).</param>
    /// <param name="listaNueva">Lista persistida si el resultado es true.</param>
    /// <param name="error">Mensaje apto para pantalla si el resultado es false.</param>
    /// <param name="perfil">Perfil validado por la política que se quiere guardar.</param>
    public bool TrySave(List<ConnectionProfile> actuales, out List<ConnectionProfile> listaNueva, out string error, ConnectionProfile perfil)
    {
        listaNueva = new List<ConnectionProfile>(actuales.Count + 1);
        var reemplazado = false;
        foreach (var x in actuales)
        {
            if (string.Equals(x.Name, perfil.Name, StringComparison.Ordinal) && !ReferenceEquals(x, perfil))
            {
                listaNueva.Add(perfil);   // sustituye al existente con el mismo nombre
                reemplazado = true;
            }
            else
            {
                listaNueva.Add(x);         // los demás perfiles se conservan intactos
            }
        }
        if (!reemplazado) listaNueva.Add(perfil);
        try
        {
            Save(listaNueva);
            error = "";
            return true;
        }
        catch (Exception ex)
        {
            listaNueva = new List<ConnectionProfile>(actuales);   // sin cambios persistentes
            error = $"error de escritura ({ex.GetType().Name}); el archivo de perfiles no se modificó";
            return false;
        }
    }

    private static List<ConnectionProfile> NewDefault() => new()
    {
        new ConnectionProfile
        {
            Name = "Local (predeterminado)",
            Server = @".\SQLEXPRESS",
            Database = "PacoCabrera_ANALISIS",
            WindowsAuth = true,
        }
    };

    /// <summary>Construye la cadena de conexión (parámetros de solo lectura de la app).</summary>
    public static string BuildConnectionString(ConnectionProfile p, string? plainPassword = null)
    {
        var b = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder
        {
            DataSource = p.Server,
            InitialCatalog = p.Database,
            Encrypt = true,                       // cifrado en tránsito por defecto
            TrustServerCertificate = p.TrustServerCertificate, // solo entornos de prueba locales
            ConnectTimeout = 15,
            ApplicationName = "DataExtractor",
            MaxPoolSize = 5,
        };
        if (p.WindowsAuth)
        {
            b.IntegratedSecurity = true;
        }
        else
        {
            b.UserID = p.SqlUser ?? "";
            b.Password = plainPassword ?? "";
        }
        return b.ConnectionString;
    }
}

/// <summary>
/// Cifrado DPAPI (CurrentUser) para contraseñas SQL.
///
/// FINAL REVIEW 007 (fail-closed, P1): si DPAPI falla NO se persiste el secreto en
/// ninguna forma reversible (Base64 de texto claro incluido). Protect lanza una
/// excepción controlada y el llamador debe abortar el guardado con un mensaje claro.
/// En sistemas sin DPAPI (p. ej. Linux) tampoco se simula seguridad: se lanza.
/// Unprotect rechaza los legados isProtected=false (contraseñas guardadas en claro
/// por versiones anteriores) con PasswordLegacyInsecureException para exigir su
/// reintroducción — nunca los devuelve en claro silenciosamente.
/// </summary>
public static class PasswordProtector
{
    /// <summary>Contraseña guardada por una versión anterior sin DPAPI (isProtected=false). Debe reintroducirse.</summary>
    public sealed class PasswordLegacyInsecureException : Exception
    {
        public PasswordLegacyInsecureException() : base(
            "La contraseña guardada usa un formato antiguo inseguro (sin DPAPI). " +
            "Vuelva a introducirla para volver a guardarla cifrada.") { }
    }

    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    private static byte[] ProtectWin(string plain) =>
        System.Security.Cryptography.ProtectedData.Protect(
            System.Text.Encoding.UTF8.GetBytes(plain), null,
            System.Security.Cryptography.DataProtectionScope.CurrentUser);

    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    private static string UnprotectWin(byte[] bytes) =>
        System.Text.Encoding.UTF8.GetString(System.Security.Cryptography.ProtectedData.Unprotect(
            bytes, null, System.Security.Cryptography.DataProtectionScope.CurrentUser));

    /// <summary>FAIL-CLOSED: devuelve el valor DPAPI o lanza; jamás persiste texto claro ni Base64 de texto claro.</summary>
    public static string Protect(string plain)
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException(
                "El cifrado de contraseñas requiere Windows (DPAPI CurrentUser). " +
                "No se guarda la contraseña sin cifrar.");
        try
        {
            return Convert.ToBase64String(ProtectWin(plain));
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(
                "No se pudo cifrar la contraseña con DPAPI; NO se guardará sin cifrar (fail closed). " +
                "Vuelva a intentarlo o utilice autenticación de Windows.", ex);
        }
    }

    /// <summary>Des cifra un valor DPAPI. Rechaza legados sin protección (isProtected=false).</summary>
    public static string Unprotect(string stored, bool isProtected)
    {
        if (!isProtected)
            throw new PasswordLegacyInsecureException();
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException(
                "Las contraseñas cifradas con DPAPI solo pueden leerse en Windows.");
        try
        {
            return UnprotectWin(Convert.FromBase64String(stored));
        }
        catch (FormatException ex)
        {
            throw new InvalidOperationException(
                "El valor guardado de la contraseña no es un blob DPAPI válido.", ex);
        }
    }
}

/// <summary>Log local simple (sin contraseñas ni datos empresariales).</summary>
public sealed class AppLogger
{
    private static readonly object Lock = new();
    private static readonly string Dir =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DataExtractor", "logs");
    private const int MaxBytes = 2 * 1024 * 1024;

    public static void Info(string msg)  => Write("INFO ", msg);
    public static void Warn(string msg)  => Write("WARN ", msg);
    public static void Error(string msg) => Write("ERROR", msg);
    public static void Error(string msg, Exception ex) => Write("ERROR", msg + " :: " + ex.GetType().Name + ": " + ex.Message);

    private static void Write(string level, string msg)
    {
        try
        {
            Directory.CreateDirectory(Dir);
            var path = Path.Combine(Dir, $"dataextractor_{DateTime.Now:yyyyMMdd}.log");
            lock (Lock)
            {
                if (System.IO.File.Exists(path))
                {
                    var fi = new FileInfo(path);
                    if (fi.Length > MaxBytes) System.IO.File.Delete(path); // rotación simple
                }
                System.IO.File.AppendAllText(path, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {level} {msg}\n");
            }
        }
        catch
        {
            // nunca romper la app por el log
        }
    }
}
