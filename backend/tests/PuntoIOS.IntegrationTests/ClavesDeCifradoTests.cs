using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using PuntoIOS.Api.Seguridad;
using PuntoIOS.Application.Common.Security;

namespace PuntoIOS.IntegrationTests;

/// <summary>Dónde se guardan y cómo se protegen las claves con las que se cifran los códigos de seguimiento y de desbloqueo.</summary>
public sealed class ClavesDeCifradoTests : IDisposable
{
    private const string ClaveDelCertificado = "una-clave-de-prueba";

    private readonly string _raiz = Directory.CreateTempSubdirectory("puntoios-claves-").FullName;

    private string Carpeta => Path.Combine(_raiz, "claves");

    [Fact]
    public void Con_carpeta_y_certificado_otra_maquina_descifra_lo_mismo_y_las_claves_no_quedan_a_la_vista()
    {
        var certificado = CrearCertificado();
        var cifrado = Cifrador(Carpeta, certificado).Cifrar("482913");

        // "Otra máquina": un proceso nuevo con la misma carpeta y el mismo certificado.
        Assert.Equal("482913", Cifrador(Carpeta, certificado).Descifrar(cifrado));

        var clave = File.ReadAllText(Assert.Single(Directory.GetFiles(Carpeta, "key-*.xml")));
        Assert.Contains("EncryptedData", clave);
        Assert.DoesNotContain("<masterKey", clave);

        // Con la carpeta sola no alcanza.
        Assert.Throws<CryptographicException>(() => Cifrador(Carpeta).Descifrar(cifrado));
    }

    [Fact]
    public void Sin_configurar_queda_como_siempre()
    {
        var opciones = Servicios([]).GetRequiredService<IOptions<KeyManagementOptions>>().Value;

        Assert.Null(opciones.XmlRepository);
        Assert.Null(opciones.XmlEncryptor);
        Assert.Equal(
            "PuntoIOS",
            Servicios([]).GetRequiredService<IOptions<DataProtectionOptions>>().Value.ApplicationDiscriminator);
    }

    [Fact]
    public void Un_certificado_que_no_se_puede_abrir_no_deja_arrancar_y_no_muestra_la_clave()
    {
        var certificado = CrearCertificado();

        var error = Assert.Throws<InvalidOperationException>(() => Servicios(new()
        {
            ["Cifrado:CertificadoRuta"] = certificado,
            ["Cifrado:CertificadoClave"] = "otra-clave-secreta",
        }));

        Assert.Contains("Cifrado:CertificadoRuta", error.Message);
        Assert.DoesNotContain("otra-clave-secreta", error.ToString());
        Assert.Throws<InvalidOperationException>(() => Servicios(new() { ["Cifrado:CertificadoRuta"] = Path.Combine(_raiz, "no-existe.pfx") }));
    }

    private string CrearCertificado()
    {
        using var rsa = RSA.Create(2048);
        var pedido = new CertificateRequest("CN=PuntoIOS prueba", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificado = pedido.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        var ruta = Path.Combine(_raiz, "claves.pfx");
        File.WriteAllBytes(ruta, certificado.Export(X509ContentType.Pkcs12, ClaveDelCertificado));
        return ruta;
    }

    private static ICifradoDeDatos Cifrador(string carpeta, string? certificado = null) =>
        Servicios(new()
        {
            ["Cifrado:CarpetaDeClaves"] = carpeta,
            ["Cifrado:CertificadoRuta"] = certificado,
            ["Cifrado:CertificadoClave"] = certificado is null ? null : ClaveDelCertificado,
        }).GetRequiredService<ICifradoDeDatos>();

    private static ServiceProvider Servicios(Dictionary<string, string?> configuracion) =>
        new ServiceCollection()
            .AddLogging()
            .AddClavesDeCifrado(new ConfigurationBuilder().AddInMemoryCollection(configuracion).Build())
            .BuildServiceProvider();

    public void Dispose() => Directory.Delete(_raiz, recursive: true);
}
