using DataExtractor.Core.Models;

namespace DataExtractor.Core.Services;

/// <summary>
/// Política de persistencia de credenciales SQL en perfiles de conexión — REMEDIACIÓN 008.
///
/// Cierre definitivo del defecto P1 de FINAL REVIEW 007: <c>LeerEditor()</c> solo cifraba
/// la contraseña cuando el usuario escribía una nueva, de modo que un perfil HEREDADO
/// (<c>WindowsAuth=false</c>, <c>IsProtected=false</c>, <c>EncryptedPassword</c> con Base64
/// de texto claro) se volvía a persistir SIN cambios al guardar. Esta política es el
/// ÚNICO punto que decide qué credencial puede escribirse en <c>connections.json</c>;
/// la vista WPF la invoca y en ningún caso la sustituye.
///
/// Contrato fail-closed:
///  1. Un perfil SQL heredado sin DPAPI JAMÁS vuelve a persistirse: si el usuario no
///     reintroduce la contraseña, <see cref="Apply"/> lanza
///     <see cref="LegacyPasswordRejectException"/> y el guardado se aborta.
///  2. Contraseña nueva escrita: se cifra con el delegado <paramref name="protect"/>
///     (DPAPI en producción) y se marca <c>IsProtected=true</c>. Si el cifrado falla,
///     la excepción se propaga y NADA se persiste (no hay ruta alternativa).
///  3. Autenticación de Windows: se elimina cualquier contraseña SQL (no se usa) y el
///     perfil se guarda con normalidad.
///  4. Contraseña existente con DPAPI válido: se conserva tal cual (no se re-cifra).
///  5. Perfil SQL nuevo sin contraseña: se guarda sin contraseña (comportamiento de
///     diseño: el motor SQL decide si acepta el inicio de sesión vacío).
///
/// El delegado <paramref name="protect"/> es inyectable UNICAMENTE para pruebas de la
/// política (fallos de cifrado, cifrados sintéticos deterministas); en producción la vista
/// no lo pasa y se usa <see cref="PasswordProtector.Protect"/>. Nunca se sustituye DPAPI
/// por Base64, AES embebido u otra solución casera.
/// </summary>
public static class ProfilePasswordPolicy
{
    /// <summary>
    /// El perfil trae una contraseña heredada sin DPAPI y el usuario no la reintrodujo.
    /// El guardado se aborta (fail closed); el mensaje es apto para pantalla (sin secretos).
    /// </summary>
    public sealed class LegacyPasswordRejectException : Exception
    {
        public LegacyPasswordRejectException() : base(
            "Este perfil conserva una contraseña en un formato antiguo inseguro. " +
            "Reintrodúzcala para guardarla cifrada con DPAPI, o cambie a autenticación de Windows.") { }
    }

    /// <summary>
    /// Aplica la política al perfil que va a persistirse. Devuelve el mismo perfil
    /// modificado in place, o lanza para abortar el guardado:
    ///  - <see cref="LegacyPasswordRejectException"/>: heredado inseguro sin reintroducir.
    ///  - la excepción del delegado de cifrado (DPAPI): fallo de cifrado, no se persiste.
    /// </summary>
    /// <param name="p">Perfil construido a partir del editor (la contraseña NO se toca allí).</param>
    /// <param name="typedPassword">Contraseña escrita en el editor (vacía/nula si no hay).</param>
    /// <param name="protect">Cifrador (DPAPI en producción; sustituible solo en pruebas).</param>
    public static void Apply(ConnectionProfile p, string? typedPassword, Func<string, string>? protect = null)
    {
        protect ??= PasswordProtector.Protect;

        if (p.WindowsAuth)
        {
            // Autenticación integrada: la contraseña SQL no se usa y no se persiste.
            p.EncryptedPassword = null;
            p.IsProtected = true;
            return;
        }

        if (!string.IsNullOrEmpty(typedPassword))
        {
            // Contraseña nueva o reintroducida: DPAPI o nada (fail closed). Si protect
            // lanza, la excepción sube y el llamador NO debe guardar el perfil.
            p.EncryptedPassword = protect(typedPassword);
            p.IsProtected = true;
            return;
        }

        // Sin contraseña nueva: la existente solo se conserva si es DPAPI válido.
        // Un heredado isProtected=false con valor JAMÁS se re-persiste (defecto 007).
        if (!string.IsNullOrEmpty(p.EncryptedPassword) && !p.IsProtected)
            throw new LegacyPasswordRejectException();

        // Sin valor (perfil nuevo sin contraseña) o blob DPAPI válido: se conserva tal cual.
    }
}
