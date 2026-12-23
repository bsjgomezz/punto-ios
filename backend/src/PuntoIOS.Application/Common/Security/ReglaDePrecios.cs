using PuntoIOS.Application.Common.Results;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Application.Common.Security;

/// <summary>
/// Los precios los pone quien tiene precios.definir. Los demás venden, reservan y entregan al precio que ya está puesto: un
/// número distinto responde 403 <see cref="Codigo"/> sin cambiar nada.
/// </summary>
public static class ReglaDePrecios
{
    public const string Codigo = "precio_no_permitido";

    public static bool PuedeDefinir(ICurrentUserAccessor usuarioActual) =>
        usuarioActual.GetCurrentUser()?.Permisos?.Contains(Permisos.PreciosDefinir) == true;

    /// <summary>
    /// Null si el <paramref name="pedido"/> es el que corresponde (o no vino ninguno) o si quien lo manda puede definir precios.
    /// </summary>
    public static Error? Exigir(
        ICurrentUserAccessor usuarioActual, decimal? pedido, decimal? corresponde, params (string Clave, object? Valor)[] datos) =>
        pedido is null || pedido == corresponde || PuedeDefinir(usuarioActual) ? null : NoPermitido(corresponde, datos);

    /// <summary><paramref name="corresponde"/>: el precio vigente, por si cambió mientras la pantalla estaba abierta.</summary>
    public static Error NoPermitido(decimal? corresponde = null, params (string Clave, object? Valor)[] datos)
    {
        var extra = datos.ToDictionary(d => d.Clave, d => d.Valor);
        if (corresponde is not null)
        {
            extra["precio"] = corresponde;
        }

        return new Error(
            TipoError.Prohibido,
            Codigo,
            corresponde is null
                ? "El precio lo pone Gestión."
                : "El precio lo cambia Gestión. Actualizá la página para ver el que corresponde.",
            extra);
    }
}
