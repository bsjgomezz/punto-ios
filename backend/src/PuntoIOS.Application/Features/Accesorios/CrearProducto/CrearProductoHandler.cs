using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Accesorios.Puertos;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Auditoria;

namespace PuntoIOS.Application.Features.Accesorios.CrearProducto;

/// <summary>Carga un accesorio nuevo (nace en borrador, sin variantes ni fotos). Queda registrado.</summary>
public sealed class CrearProductoHandler(
    IProductoRepositorio productos,
    IAuditoriaRepositorio auditoria,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    public async Task<Resultado<ProductoDto>> HandleAsync(DatosProductoPedido datos, CancellationToken ct)
    {
        if (AccesorioValidacion.ValidarProducto(datos) is { } error)
        {
            return Resultado<ProductoDto>.Falla(error);
        }

        var usuarioId = usuarioActual.GetCurrentUser()?.UsuarioId;
        var ahora = reloj.GetUtcNow();
        var producto = Producto.Registrar(local.LocalId, datos.ADominio(), usuarioId, ahora);

        productos.Agregar(producto);
        auditoria.Agregar(RegistroAuditoria.Registrar(
            local.LocalId, EntidadesAuditadas.Producto, producto.Id, AccionesAuditadas.Creado, usuarioId, ahora));
        await productos.GuardarCambiosAsync(ct);

        return Resultado<ProductoDto>.Ok(
            ProductoDto.Desde(producto, [], [], FichaDeProducto.PuedeVerCostos(usuarioActual)));
    }
}
