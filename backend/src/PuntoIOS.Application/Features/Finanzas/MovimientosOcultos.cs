using PuntoIOS.Application.Common.Security;
using PuntoIOS.Domain.Finanzas;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Application.Features.Finanzas;

/// <summary>
/// Movimientos del libro que no ve cualquiera. Toda respuesta que muestra o suma movimientos los saca con esta única regla y avisa
/// que hay, sin decir cuántos ni cuánto. Los saldos y lo que tiene que haber en el cajón sí los cuentan: si no, al contar
/// faltaría plata.
/// <list type="bullet">
/// <item>Los retiros personales (y sus anulaciones): solo con finanzas.retiros.</item>
/// <item>Lo pagado por equipos y arreglos: solo con celulares.ver_costos, porque es el costo del equipo.</item>
/// </list>
/// </summary>
public static class MovimientosOcultos
{
    public const string Aviso = "Hay movimientos que no podés ver";

    /// <summary>Los orígenes que no ve quien consulta; vacío si los ve todos.</summary>
    public static IReadOnlyCollection<string> Para(ICurrentUserAccessor usuarioActual)
    {
        var permisos = usuarioActual.GetCurrentUser()?.Permisos ?? [];
        var ocultos = new List<string>();
        if (!permisos.Contains(Permisos.FinanzasRetiros))
        {
            ocultos.Add(OrigenesDeMovimientoDeDinero.Retiro);
        }

        if (!permisos.Contains(Permisos.CelularesVerCostos))
        {
            ocultos.Add(OrigenesDeMovimientoDeDinero.CompraCelular);
            ocultos.Add(OrigenesDeMovimientoDeDinero.ArregloCelular);
        }

        return ocultos;
    }
}
