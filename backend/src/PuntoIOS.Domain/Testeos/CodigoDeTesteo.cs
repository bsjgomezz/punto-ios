using System.Security.Cryptography;
using System.Text;
using PuntoIOS.Domain.Clientes;

namespace PuntoIOS.Domain.Testeos;

/// <summary>
/// Código de un testeo: 10 caracteres aleatorios (50 bits, CSPRNG) en Base32 de Crockford. Es corto porque también se escribe
/// a mano cuando la cámara del equipo no anda y no se puede escanear el QR. Alcanza porque vence a las 2 horas, sirve una
/// sola vez y la consulta tiene límite por IP. En la base solo se guarda su huella.
/// </summary>
public static class CodigoDeTesteo
{
    private const string Alfabeto = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";

    public const int Largo = 10;

    public static string Generar() => RandomNumberGenerator.GetString(Alfabeto, Largo);

    /// <summary>
    /// Corrige lo que se confunde al escribirlo (mismas reglas que <see cref="CodigoSeguimiento.Normalizar"/>). Null si no
    /// puede ser un código.
    /// </summary>
    public static string? Normalizar(string? texto) =>
        texto is { Length: <= 40 } && CodigoSeguimiento.Normalizar(texto) is { Length: Largo } codigo ? codigo : null;

    /// <summary>Huella SHA-256 (hex) del código normalizado: es lo que se guarda y se busca.</summary>
    public static string Huella(string normalizado) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.ASCII.GetBytes(normalizado)));
}
