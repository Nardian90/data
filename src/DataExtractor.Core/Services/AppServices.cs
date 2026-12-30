using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using DataExtractor.Core.Models;

namespace DataExtractor.Core.Services;

/// <summary>Gestor de perfiles de conexión (JSON en %LOCALAPPDATA%\DataExtractor).</summary>
public sealed class ConnectionProfileStore
{
    // REMEDIACIÓN 011 — rutas de INSTANCIA (antes estáticas): el constructor público
    // conserva exactamente el almacenamiento de producción; el constructor internal
    // SOLO para pruebas recibe un directorio aislado. Ningún ajuste público permite
    // redirigir el almacenamiento de producción.
    private readonly string _dir;
    private readonly string _file;

    /// <summary>
    /// Producción: almacenamiento en <c>%LOCALAPPDATA%\DataExtractor</c> (idéntico
    /// a como era estático). Los consumidores existentes no cambian.
    /// REMEDIACIÓN 012: NO encadena al constructor internal (que valida
    /// laboratorios bajo temp): la ruta de producción se asigna directamente y
    /// queda exactamente como estaba, fuera del alcance de la validación.
    /// </summary>
    public ConnectionProfileStore()
    {
        _dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DataExtractor");
        _file = Path.Combine(_dir, "connections.json");
    }

    /// <summary>
    /// REMEDIACIÓN 011 — constructor SOLO para pruebas: directorio aislado propio de
    /// cada prueba (bajo <c>Path.GetTempPath()</c>). internal: invisible para la app
    /// y para cualquier consumidor externo; no constituye configuración pública.
    /// REMEDIACIÓN 012 — blindado: SOLO admite directorios descendientes ESTRICTOS
    /// de <c>Path.GetTempPath()</c>; la validación no realiza ninguna E/S.
    /// </summary>
    internal ConnectionProfileStore(string dir)
    {
        _dir = ValidarDirectorioLaboratorio(dir);
        _file = Path.Combine(_dir, "connections.json");
    }

    /// <summary>
    /// REMEDIACIÓN 012 — valida que <paramref name="dir"/> sea un laboratorio de
    /// pruebas legítimo: descendiente ESTRICTO de <c>Path.GetTempPath()</c> (la raíz
    /// temporal queda rechazada como laboratorio). Validación puramente léxica
    /// sobre rutas normalizadas: un rechazo NO crea, lee, escribe ni borra nada.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// Ruta vacía, relativa, externa al temp, raíz temporal o con escape «..».
    /// </exception>
    private static string ValidarDirectorioLaboratorio(string dir)
    {
        if (string.IsNullOrWhiteSpace(dir))
            throw new ArgumentException("Laboratorio de pruebas vacío.", nameof(dir));

        // Normalización completa: resuelve «..», «.», separadores mixtos y produce el
        // separador canónico del SO. GetFullPath ancla las relativas al directorio
        // ACTUAL del proceso: solo se aceptan absolutas ya en la entrada.
        var full = Path.GetFullPath(dir);
        if (!Path.IsPathRooted(dir))
            throw new ArgumentException(
                $"La ruta de laboratorio debe ser absoluta ('{dir}' es relativa).", nameof(dir));

        // Comparación sensible al sistema de archivos del SO: Windows insensible a
        // mayúsculas (NTFS); Linux/Unix sensible a bytes (Ordinal).
        var comparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;
        var fullTemp = Path.GetFullPath(Path.GetTempPath());

        // Rechazo de la RAÍZ temporal como laboratorio (laboratorio ≠ temp entero).
        if (string.Equals(full, fullTemp, comparison))
            throw new ArgumentException(
                $"La raíz temporal ('{fullTemp}') no es un laboratorio válido: se exige un subdirectorio propio.", nameof(dir));

        // Límite de DIRECTORIO, no prefijo ingenuo: C:\\TempLab NO desciende de
        // C:\\Temp. Descendiente estricto ⇔ la ruta empieza por temp + separador.
        var tempConSeparador = fullTemp.EndsWith(Path.DirectorySeparatorChar)
            ? fullTemp
            : fullTemp + Path.DirectorySeparatorChar;
        if (!full.StartsWith(tempConSeparador, comparison))
            throw new ArgumentException(
                $"Directorio de laboratorio EXTERNO a Path.GetTempPath() ('{full}' no está bajo '{tempConSeparador}').", nameof(dir));

        // El límite de directorio ya elimina todo escape («..» normalizado fuera del
        // temp). Defensa en profundidad NECESARIA para rutas verbatim («\\?\...»),
        // que GetFullPath NO normaliza en Windows y conservarían un «..» latente.
        // Coste deliberado (fail-closed): nombres legítimos que CONTIENEN '..'
        // («a..», «lab../») también se rechazan — aceptable en un ctor solo-pruebas.
        // Residual conocido: la validación es puramente LÉXICA (sin E/S, por
        // directiva de la misión 012), así que un symlink dentro del temp que apunte
        // fuera no se detecta aquí; los laboratorios de la suite los crea ella misma
        // con Directory.CreateDirectory, sin enlaces.
        if (full.Contains(".." + Path.DirectorySeparatorChar) || full.EndsWith(".." + Path.DirectorySeparatorChar, comparison) || full.EndsWith("..", comparison))
            throw new ArgumentException(
                $"Ruta de laboratorio con escape ascendente ('{full}').", nameof(dir));

        return full;
    }

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public List<ConnectionProfile> Load()
    {
        try
        {
            if (!System.IO.File.Exists(_file)) return NewDefault();
            var json = System.IO.File.ReadAllText(_file);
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
        SaveCore(profiles, null, null);
    }

    /// <summary>
    /// REMEDIACIÓN 010 — procedimiento de escritura ATÓMICA del archivo de perfiles.
    /// Ningún guardado escribe directamente sobre <c>connections.json</c>:
    ///  1. Serializa el contenido nuevo (mismas opciones de formato que siempre).
    ///  2. Crea un temporal ÚNICO en el MISMO directorio (mismo volumen → el reemplazo
    ///     es atómico; un directorio distinto rompería la atomicidad).
    ///  3. Escribe el contenido COMPLETO y vacía los buffers con Flush(true)
    ///     (sincronización física; en Windows también el metadata del stream).
    ///  4. Sustituye el definitivo con una operación de reemplazo atómica:
    ///     File.Replace si el original existe (conserva incluso los atributos del
    ///     original y deja el .bak limpiado al final), File.Move(atómico) si no
    ///     existe. NUNCA borrar-renombrar: File.Delete+Rename tendría una ventana
    ///     sin archivo y perdería el original si el rename falla.
    ///  5. Ante cualquier fallo (temporal incompleto, sustitución fallida) el
    ///     ORIGINAL queda BYTE A BYTE intacto y los temporales se eliminan.
    /// Sin dependencias externas; formato JSON idéntico al existente.
    /// </summary>
    /// <param name="profiles">Lista a persistir.</param>
    /// <param name="tempWriter">
    /// Punto de inyección de pruebas (REMEDIACIÓN 010, Fase D): sustituye la
    /// creación+escritura del temporal. Producción pasa null (escritura real).
    /// Permite simular un fallo PARCIAL (algunos bytes escritos y excepción) sin
    /// recurrir a trucos de solo-lectura.
    /// </param>
    /// <param name="replacer">
    /// Punto de inyección de pruebas para la operación de sustitución (paso 4).
    /// Producción pasa null (File.Replace/File.Move reales).
    /// </param>
    internal void SaveCore(List<ConnectionProfile> profiles,
        Func<string, string, Stream>? tempWriter,
        Action<string, string, bool>? replacer)
    {
        // MISIÓN 015.1 §6.2: identificador local estable (sin secretos) para la configuración por entidad;
        // se genera una sola vez, en el primer guardado, y no cambia aunque se renombre el perfil.
        foreach (var perfil in profiles)
            if (string.IsNullOrWhiteSpace(perfil.LocalId)) perfil.LocalId = Guid.NewGuid().ToString("N");

        // Paso 1: serializar TODO el contenido nuevo en memoria.
        var json = JsonSerializer.Serialize(profiles, JsonOpts);

        Directory.CreateDirectory(_dir);
        var temp = Path.Combine(_dir, ".connections.tmp." + Guid.NewGuid().ToString("N"));
        var backup = temp + ".bak";
        try
        {
            // Pasos 2-3: temporal único en el mismo directorio + contenido completo
            // + Flush(true). Con inyector de pruebas (solo pruebas): el delegado
            // recibe (rutaTemporal, contenido) y es responsable de abrir el stream.
            if (tempWriter is null)
            {
                using (var fs = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (var w = new StreamWriter(fs, System.Text.Encoding.UTF8))
                {
                    w.Write(json);
                    w.Flush();
                    fs.Flush(true);   // vacía buffers OS y solicita sincronización física
                }
            }
            else
            {
                using var s = tempWriter(temp, json);
                // el inyector de pruebas decide cuánto escribe antes de lanzar
            }

            // Paso 4: sustitución atómica del archivo definitivo.
            var existe = System.IO.File.Exists(_file);
            if (replacer is null)
            {
                if (existe)
                    System.IO.File.Replace(temp, _file, backup);   // atómico: NTFS/Windows 10, mismo volumen
                else
                    System.IO.File.Move(temp, _file);              // atómico cuando el destino no existe
            }
            else
            {
                replacer(temp, _file, existe);   // solo pruebas
            }
        }
        catch
        {
            // Paso 5: ante cualquier fallo el original queda intacto; temporales fuera.
            try { if (System.IO.File.Exists(temp)) System.IO.File.Delete(temp); } catch { }
            try { if (System.IO.File.Exists(backup)) System.IO.File.Delete(backup); } catch { }
            throw;   // el fallo sube: los llamadores transaccionales deciden el mensaje
        }
        finally
        {
            // Éxito: limpiar el .bak que dejó File.Replace (el temporal ya fue movido).
            try { if (System.IO.File.Exists(backup)) System.IO.File.Delete(backup); } catch { }
        }
    }

    /// <summary>
    /// REMEDIACIÓN 010 — eliminación transaccional de UN perfil por nombre.
    /// Devuelve false si la persistencia falla, SIN tocar la lista viva ni el
    /// archivo (el Store no conoce AppState: la vista actualiza memoria/UI solo
    /// tras confirmar con este true). Sin secretos en el mensaje de error.
    /// </summary>
    public bool TryDelete(List<ConnectionProfile> actuales, out List<ConnectionProfile> listaNueva, out string error, string name)
        => TryDeleteCore(actuales, out listaNueva, out error, name, null, null);

    /// <summary>Variante INTERNAL con puntos de inyección de pruebas (REMEDIACIÓN 010, Fase D).</summary>
    internal bool TryDelete(List<ConnectionProfile> actuales, out List<ConnectionProfile> listaNueva, out string error, string name,
        Func<string, string, Stream>? tempWriter, Action<string, string, bool>? replacer)
        => TryDeleteCore(actuales, out listaNueva, out error, name, tempWriter, replacer);

    private bool TryDeleteCore(List<ConnectionProfile> actuales, out List<ConnectionProfile> listaNueva, out string error, string name,
        Func<string, string, Stream>? tempWriter, Action<string, string, bool>? replacer)
    {
        // Lista nueva SIN modificar la viva (nada de RemoveAll sobre 'actuales').
        listaNueva = new List<ConnectionProfile>(actuales.Count);
        foreach (var x in actuales)
            if (!string.Equals(x.Name, name, StringComparison.Ordinal))
                listaNueva.Add(x);
        try
        {
            SaveCore(listaNueva, tempWriter, replacer);   // atómico
            error = "";
            return true;
        }
        catch (Exception ex)
        {
            listaNueva = new List<ConnectionProfile>(actuales);   // fallo: la 'nueva' se descarta
            error = $"no se pudo actualizar el archivo de perfiles ({ex.GetType().Name}); el perfil y el archivo permanecen intactos";
            return false;
        }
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
            SaveCore(listaNueva, null, null);   // REMEDIACIÓN 010: sustitución atómica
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

    /// <summary>
    /// Des cifra un valor DPAPI. REMEDIACIÓN 009 — cuatro categorías de error,
    /// todas controladas y distinguibles, con mensajes aptos para pantalla (sin
    /// blobs, contraseñas ni datos sensibles) y fail-closed garantizado:
    ///  1. Legado inseguro (isProtected=false) → <see cref="PasswordLegacyInsecureException"/>.
    ///  2. Plataforma no compatible (no-Windows) → <see cref="PlatformNotSupportedException"/>.
    ///  3. Blob inválido (no es Base64) → InvalidOperationException ("no es un blob DPAPI válido").
    ///  4. Error criptográfico de DPAPI (blob corrupto, ilegible o de OTRO usuario/equipo:
    ///     ProtectedData.Unprotect lanza CryptographicException) → InvalidOperationException
    ///     con mensaje propio. Antes (007/008) esta excepción ESCAPABA de Unprotect sin
    ///     control — cerrado en 009.
    /// Nunca hay fallback a Base64 ni texto plano: si no se puede descifrar, no se devuelve nada.
    /// </summary>
    public static string Unprotect(string stored, bool isProtected)
    {
        if (!isProtected)
            throw new PasswordLegacyInsecureException();
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException(
                "Las contraseñas cifradas con DPAPI solo pueden leerse en Windows.");
        byte[] bytes;
        try
        {
            bytes = Convert.FromBase64String(stored);
        }
        catch (FormatException ex)
        {
            throw new InvalidOperationException(
                "El valor guardado de la contraseña no es un blob DPAPI válido.", ex);
        }
        try
        {
            return UnprotectWin(bytes);
        }
        catch (System.Security.Cryptography.CryptographicException ex)
        {
            // Blob DPAPI corrupto, ilegible o cifrado para otro usuario/equipo.
            // Sin secretos en el mensaje; el blob original nunca se incluye.
            throw new InvalidOperationException(
                "No se pudo descifrar la contraseña guardada (blob DPAPI ilegible, corrupto o " +
                "creado para otro usuario o equipo). Reintroduzca la contraseña y guarde el perfil " +
                "para volver a cifrarla con DPAPI.", ex);
        }
        catch (InvalidOperationException)
        {
            // Otro error controlado ya traducido (mensaje seguro): se reenvía tal cual.
            throw;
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
