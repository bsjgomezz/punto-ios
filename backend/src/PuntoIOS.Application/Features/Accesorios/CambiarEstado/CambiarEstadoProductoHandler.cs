using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Accesorios.Puertos;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Auditoria;

namespace PuntoIOS.Application.Features.Accesorios.CambiarEstado;

public sealed record CambiarEstadoProductoCommand(Guid ProductoId, string? Estado);

/// <summary>
/// Cambio de estado manual según <see cref="MaquinaDeEstadosDeProducto"/> (borrador → publicado ↔ oculto; cualquiera →
/// archivado, terminal), con auditoría del estado anterior y el nuevo. Publicar exige al menos una foto (409
/// <c>faltan_fotos</c>) y al menos una variante activa (409 <c>faltan_variantes</c>); una transición no permitida da 409
/// <c>transicion_invalida</c>. Corre con el producto bloqueado. Exige el permiso de gestión del tipo (S29b).
/// </summary>
public sealed class CambiarEstadoProductoHandler(
    IProductoRepositorio productos,
    IAuditoriaRepositorio auditoria,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    public Task<Resultado<ProductoDto>> HandleAsync(CambiarEstadoProductoCommand comando, CancellationToken ct) =>
        productos.EjecutarConProductoBloqueadoAsync(comando.ProductoId, token => CambiarAsync(comando, token), ct);

    private async Task<Resultado<ProductoDto>> CambiarAsync(CambiarEstadoProductoCommand comando, CancellationToken ct)
    {
        var producto = await productos.ObtenerPorIdAsync(comando.ProductoId, ct);
        if (producto is null)
        {
            return Resultado<ProductoDto>.Falla(AccesorioValidacion.ProductoInexistente());
        }

        if (AccesoPorTipo.Exigir(usuarioActual, producto.Tipo, AccionSobreProducto.Gestionar) is { } prohibido)
        {
            return Resultado<ProductoDto>.Falla(prohibido);
        }

        if (string.IsNullOrWhiteSpace(comando.Estado) || !EstadosDeProducto.Catalogo.ContainsKey(comando.Estado))
        {
            return Resultado<ProductoDto>.Falla(TipoError.Validacion, "estado_invalido", "El estado no existe.");
        }

        var nuevo = comando.Estado;
        if (!MaquinaDeEstadosDeProducto.PuedeTransicionar(producto.Estado, nuevo))
        {
            return Resultado<ProductoDto>.Falla(
                TipoError.Conflicto,
                "transicion_invalida",
                $"No se puede pasar de \"{EstadosDeProducto.Nombre(producto.Estado)}\" a \"{EstadosDeProducto.Nombre(nuevo)}\".");
        }

        var fotos = await productos.ListarFotosAsync(producto.Id, ct);
        var variantes = await productos.ListarVariantesAsync(producto.Id, ct);
        var activas = variantes.Count(v => v.Activa);
        if (nuevo == EstadosDeProducto.Publicado && fotos.Count == 0 && TiposDeAccesorio.ExigeFotoParaPublicar(producto.Tipo))
        {
            return Resultado<ProductoDto>.Falla(AccesorioValidacion.FaltanFotos());
        }

        if (nuevo == EstadosDeProducto.Publicado && activas == 0)
        {
            return Resultado<ProductoDto>.Falla(AccesorioValidacion.FaltanVariantes());
        }

        var anterior = producto.Estado;
        producto.CambiarEstado(nuevo, fotos.Count, activas);
        auditoria.Agregar(RegistroAuditoria.Registrar(
            local.LocalId,
            EntidadesAuditadas.Producto,
            producto.Id,
            AccionesAuditadas.EstadoCambiado,
            usuarioActual.GetCurrentUser()?.UsuarioId,
            reloj.GetUtcNow(),
            [new CambioDeCampo("estado", anterior, nuevo)]));
        await productos.GuardarCambiosAsync(ct);

        return Resultado<ProductoDto>.Ok(
            ProductoDto.Desde(producto, fotos, variantes, FichaDeProducto.PuedeVerCostos(usuarioActual, producto)));
    }
}
