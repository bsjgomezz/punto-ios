using PuntoIOS.Application.Common.Archivos;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.CatalogoPublico;
using PuntoIOS.Application.Features.Celulares.Fotos;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Application.Features.MiCuenta;
using PuntoIOS.Application.Features.Pedidos.Puertos;
using PuntoIOS.Domain.Pedidos;

namespace PuntoIOS.Application.Features.Pedidos;

/// <summary>
/// La foto de un celular de un pedido de la cuenta (<c>GET /mi-cuenta/pedidos/{id}/celulares/{celularId}/foto</c>), también
/// si el equipo ya no está en la tienda. 404 <c>foto_inexistente</c> uniforme: también si el pedido no existe o es ajeno, si
/// el celular no es del pedido, o si falta el archivo.
/// </summary>
public sealed class ObtenerFotoDeMiCelularHandler(
    ICuentaClienteRepositorio cuentas, IPedidoRepositorio pedidos, IAlmacenDeArchivos almacen)
{
    public async Task<Resultado<ArchivoDeFotoCelular>> HandleAsync(
        string uid, Guid pedidoId, Guid celularId, CancellationToken ct)
    {
        var cuenta = await cuentas.ObtenerPorFirebaseUidAsync(uid, ct);
        if (cuenta is null)
        {
            return Resultado<ArchivoDeFotoCelular>.Falla(CuentaDelCliente.ErrorCuentaInexistente);
        }

        var pedido = await pedidos.ObtenerDeLaCuentaAsync(pedidoId, cuenta.Id, ct);
        return await FotoDeCelularDePedido.AbrirAsync(pedidos, almacen, pedido, celularId, ct);
    }
}

/// <summary>
/// La misma foto para el panel (<c>GET /pedidos/{id}/celulares/{celularId}/foto</c>), con el celular en cualquier estado.
/// 404 <c>foto_inexistente</c>.
/// </summary>
public sealed class ObtenerFotoDeCelularDePedidoHandler(IPedidoRepositorio pedidos, IAlmacenDeArchivos almacen)
{
    public async Task<Resultado<ArchivoDeFotoCelular>> HandleAsync(Guid pedidoId, Guid celularId, CancellationToken ct) =>
        await FotoDeCelularDePedido.AbrirAsync(
            pedidos, almacen, await pedidos.ObtenerPorIdAsync(pedidoId, ct), celularId, ct);
}

internal static class FotoDeCelularDePedido
{
    /// <summary>La portada que tenía el celular al pedirlo: la dice la copia del pedido, no la ficha.</summary>
    public static async Task<Resultado<ArchivoDeFotoCelular>> AbrirAsync(
        IPedidoRepositorio pedidos, IAlmacenDeArchivos almacen, PedidoDeTienda? pedido, Guid celularId, CancellationToken ct)
    {
        if (pedido?.Celulares.FirstOrDefault(c => c.CelularId == celularId)?.FotoId is not { } fotoId
            || await pedidos.ObtenerFotoDeCelularAsync(celularId, fotoId, ct) is not { } foto
            || await almacen.AbrirAsync(foto.Ruta, ct) is not { } contenido)
        {
            return Resultado<ArchivoDeFotoCelular>.Falla(CatalogoPublicoErrores.SinFoto);
        }

        return Resultado<ArchivoDeFotoCelular>.Ok(new ArchivoDeFotoCelular(contenido, foto.TipoContenido));
    }
}
