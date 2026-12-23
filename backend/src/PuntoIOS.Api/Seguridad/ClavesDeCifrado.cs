using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.DataProtection;
using PuntoIOS.Application.Common.Security;

namespace PuntoIOS.Api.Seguridad;

/// <summary>
/// Dónde viven las claves con las que se cifran los códigos de seguimiento y de desbloqueo (Data Protection). Sin configurar
/// nada quedan en el perfil del usuario que corre la API (en Windows, protegidas con DPAPI: solo sirven en esa PC). Para un
/// servidor: <c>Cifrado:CarpetaDeClaves</c> (una carpeta que sobreviva a cada publicación y entre en los respaldos) y
/// <c>Cifrado:CertificadoRuta</c> con <c>Cifrado:CertificadoClave</c> (un .pfx que las cifra; la clave, por variable de
/// entorno). El plan de mudanza está en <c>docs/MUDANZA-CLAVES-DE-CIFRADO.md</c>.
/// </summary>
public static class ClavesDeCifrado
{
    public static IServiceCollection AddClavesDeCifrado(this IServiceCollection services, IConfiguration configuracion)
    {
        var proteccion = services.AddDataProtection().SetApplicationName("PuntoIOS");
        services.AddSingleton<ICifradoDeDatos, CifradoConDataProtection>();

        if (configuracion["Cifrado:CarpetaDeClaves"] is { } carpeta && !string.IsNullOrWhiteSpace(carpeta))
        {
            proteccion.PersistKeysToFileSystem(Directory.CreateDirectory(carpeta));
        }

        if (configuracion["Cifrado:CertificadoRuta"] is { } ruta && !string.IsNullOrWhiteSpace(ruta))
        {
            var certificado = Abrir(ruta, configuracion["Cifrado:CertificadoClave"]);
            proteccion.ProtectKeysWithCertificate(certificado).UnprotectKeysWithAnyCertificate(certificado);
        }

        return services;
    }

    /// <summary>Con carpeta propia y sin certificado, las claves quedan escritas sin cifrar: se avisa al arrancar.</summary>
    public static void AvisarSiLasClavesQuedanSinProteger(this WebApplication app)
    {
        if (!string.IsNullOrWhiteSpace(app.Configuration["Cifrado:CarpetaDeClaves"])
            && string.IsNullOrWhiteSpace(app.Configuration["Cifrado:CertificadoRuta"]))
        {
            app.Logger.LogWarning(
                "Cifrado:CarpetaDeClaves está configurada sin Cifrado:CertificadoRuta: las claves se guardan sin cifrar en esa carpeta.");
        }
    }

    private static X509Certificate2 Abrir(string ruta, string? clave)
    {
        try
        {
            var certificado = X509CertificateLoader.LoadPkcs12FromFile(ruta, clave);
            return certificado.HasPrivateKey
                ? certificado
                : throw new InvalidOperationException("El certificado de Cifrado:CertificadoRuta no trae su clave privada.");
        }
        catch (Exception ex) when (ex is CryptographicException or IOException or UnauthorizedAccessException)
        {
            // Mejor no arrancar que arrancar cifrando con otra clave: después no se podría leer.
            throw new InvalidOperationException(
                "No se pudo abrir el certificado de Cifrado:CertificadoRuta. Revisá la ruta, los permisos y Cifrado:CertificadoClave.", ex);
        }
    }
}
