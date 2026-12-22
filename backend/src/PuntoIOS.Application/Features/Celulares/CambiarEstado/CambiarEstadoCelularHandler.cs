using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Celulares.Puertos;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Celulares;

namespace PuntoIOS.Application.Features.Celulares.CambiarEstado;

public sealed record CambiarEstadoCelularCommand(Guid CelularId, string? NuevoEstado);

/// <summary>
/// Cambio de estado manual (publicar, ocultar, archivar, restaurar…) según <see cref="MaquinaDeEstadosDeCelular"/>, con
/// auditoría del estado anterior y el nuevo. Publicar exige al menos una foto (409 <c>faltan_fotos</c>) y el precio de venta
/// (409 <c>celular_sin_precio</c>). Restaurar un
/// archivado vuelve a contar su IMEI: si mientras tanto se cargó otro celular con el mismo, 409 <c>imei_duplicado</c>.
/// Reservado y vendido no se alcanzan ni se dejan a mano: 409 <c>usar_reserva</c> o <c>usar_venta</c> (Fase 9: se
/// manejan con la reserva y la venta). Si lo reservó un pedido de la tienda, cualquier cambio responde 409
/// <c>reservado_por_pedido</c>. Corre con el celular bloqueado: la transición se valida contra el estado ya
/// confirmado y no se cruza con quitar la última foto, una reserva ni una venta.
/// </summary>
public sealed class CambiarEstadoCelularHandler(
    ICelularRepositorio celulares,
    IAuditoriaRepositorio auditoria,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    public Task<Resultado<CelularDto>> HandleAsync(CambiarEstadoCelularCommand comando, CancellationToken ct) =>
        celulares.EjecutarConCelularBloqueadoAsync(comando.CelularId, token => CambiarAsync(comando, token), ct);

    private async Task<Resultado<CelularDto>> CambiarAsync(CambiarEstadoCelularCommand comando, CancellationToken ct)
    {
        var celular = await celulares.ObtenerPorIdAsync(comando.CelularId, ct);
        if (celular is null)
        {
            return Resultado<CelularDto>.Falla(CelularValidacion.Inexistente());
        }

        if (await ReservadoPorPedido.ErrorAsync(celulares, celular, ct) is { } reservadoPorPedido)
        {
            return Resultado<CelularDto>.Falla(reservadoPorPedido);
        }

        if (string.IsNullOrWhiteSpace(comando.NuevoEstado) || !EstadosDeCelular.Catalogo.ContainsKey(comando.NuevoEstado))
        {
            return Resultado<CelularDto>.Falla(TipoError.Validacion, "estado_invalido", "El estado no existe.");
        }

        var nuevo = comando.NuevoEstado;
        // Primero manda el estado pedido; si no es reservado ni vendido, el estado actual.
        if ((UsarLaReservaOLaVenta(nuevo) ?? UsarLaReservaOLaVenta(celular.Estado)) is { } usarOtraVia)
        {
            return Resultado<CelularDto>.Falla(usarOtraVia);
        }

        if (!MaquinaDeEstadosDeCelular.PuedeTransicionar(celular.Estado, nuevo))
        {
            return Resultado<CelularDto>.Falla(
                TipoError.Conflicto,
                "transicion_invalida",
                $"No se puede pasar de \"{CelularValidacion.NombreDeEstado(celular.Estado)}\" a \"{CelularValidacion.NombreDeEstado(nuevo)}\".");
        }

        var fotos = await celulares.ListarFotosAsync(celular.Id, ct);
        if (nuevo == EstadosDeCelular.Disponible && fotos.Count == 0)
        {
            return Resultado<CelularDto>.Falla(CelularValidacion.FaltanFotos());
        }

        if (nuevo == EstadosDeCelular.Disponible && celular.PrecioVenta is null)
        {
            return Resultado<CelularDto>.Falla(CelularValidacion.SinPrecio());
        }

        if (celular.Estado == EstadosDeCelular.Archivado
            && await celulares.ObtenerNoArchivadoPorImeiAsync(celular.Imei, celular.Id, ct) is { } otro)
        {
            return Resultado<CelularDto>.Falla(CelularValidacion.ImeiDuplicado(otro));
        }

        var anterior = celular.Estado;
        celular.CambiarEstado(nuevo, fotos.Count);
        auditoria.Agregar(RegistroAuditoria.Registrar(
            local.LocalId,
            EntidadesAuditadas.Celular,
            celular.Id,
            AccionesAuditadas.EstadoCambiado,
            usuarioActual.GetCurrentUser()?.UsuarioId,
            reloj.GetUtcNow(),
            [new CambioDeCampo("estado", anterior, nuevo)]));
        await celulares.GuardarCambiosAsync(ct);

        return Resultado<CelularDto>.Ok(await FichaDeCelular.ArmarAsync(celulares, celular, fotos, usuarioActual, ct));
    }

    private static Error? UsarLaReservaOLaVenta(string estado) => estado switch
    {
        EstadosDeCelular.Reservado => ReservasYVentasErrores.UsarLaReserva(),
        EstadosDeCelular.Vendido => ReservasYVentasErrores.UsarLaVenta(),
        _ => null,
    };
}
