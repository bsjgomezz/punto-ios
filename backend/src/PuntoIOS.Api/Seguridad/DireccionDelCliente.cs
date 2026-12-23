using System.Net;
using System.Net.Sockets;

namespace PuntoIOS.Api.Seguridad;

/// <summary>
/// La clave con la que todos los límites por IP reconocen a quien llama. Una IPv4 escrita como IPv6 (::ffff:1.2.3.4) se pasa a
/// IPv4, y una IPv6 se agrupa por su red /64: es lo que un proveedor le da a una casa o a un teléfono, que puede usar millones
/// de direcciones distintas adentro. Sin IP conocida se usa "desconocida", que funciona como una más.
/// </summary>
public static class DireccionDelCliente
{
    public const string Desconocida = "desconocida";

    private const int BytesDeLaRed = 8;

    public static string Clave(HttpContext http) => Clave(http.Connection.RemoteIpAddress);

    public static string Clave(IPAddress? direccion)
    {
        if (direccion is null)
        {
            return Desconocida;
        }

        if (direccion.IsIPv4MappedToIPv6)
        {
            return direccion.MapToIPv4().ToString();
        }

        if (direccion.AddressFamily != AddressFamily.InterNetworkV6 || IPAddress.IsLoopback(direccion))
        {
            return direccion.ToString();
        }

        var bytes = direccion.GetAddressBytes();
        Array.Clear(bytes, BytesDeLaRed, bytes.Length - BytesDeLaRed);
        return $"{new IPAddress(bytes)}/64";
    }
}
