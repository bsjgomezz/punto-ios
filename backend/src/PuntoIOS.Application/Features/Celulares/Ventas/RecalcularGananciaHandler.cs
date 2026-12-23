using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Celulares.Puertos;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Celulares;

namespace PuntoIOS.Application.Features.Celulares.Ventas;

/// <param name="CostoTotal">El costo total que vio la persona al confirmar.</param>
public sealed record RecalcularGananciaCommand(Guid CelularId, decimal? CostoTotal);

/// <summary>
/// Copia el costo cargado después de vender en la venta que quedó sin costo y calcula su ganancia
/// (<c>POST /celulares/{id}/venta/recalcular-ganancia</c>), una sola vez y con el celular bloqueado. Vale para una venta a
/// mano, para la de un pedido web y para la de una venta de mostrador; siempre sobre la vigente. No escribe en el libro ni toca la caja: Ventas y Finanzas leen el costo de la venta, en el
/// día en que se vendió. 404 <c>celular_inexistente</c>; 409 <c>sin_venta</c>, <c>ganancia_ya_calculada</c>,
/// <c>costo_sin_cargar</c> o <c>costo_cambio</c> (el costo ya no es el visto), sin cambiar nada. Auditado
/// (<c>ganancia_recalculada</c>).
/// </summary>
public sealed class RecalcularGananciaHandler(
    ICelularRepositorio celulares,
    IAuditoriaRepositorio auditoria,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    public Task<Resultado<CelularDto>> HandleAsync(RecalcularGananciaCommand comando, CancellationToken ct) =>
        celulares.EjecutarConCelularBloqueadoAsync(comando.CelularId, token => RecalcularAsync(comando, token), ct);

    private async Task<Resultado<CelularDto>> RecalcularAsync(RecalcularGananciaCommand comando, CancellationToken ct)
    {
        var celular = await celulares.ObtenerPorIdAsync(comando.CelularId, ct);
        if (celular is null)
        {
            return Resultado<CelularDto>.Falla(CelularValidacion.Inexistente());
        }

        var venta = await FichaDeCelular.VentaDeAsync(celulares, celular, ct);
        if (venta is null)
        {
            return Resultado<CelularDto>.Falla(ReservasYVentasErrores.FaltaLaVenta());
        }

        if (venta.CostoTotalSnapshot is not null)
        {
            return Resultado<CelularDto>.Falla(ReservasYVentasErrores.YaCalculada());
        }

        if (await CostoDeVenta.CalcularAsync(celulares, celular, ct) is not { } costoTotal)
        {
            return Resultado<CelularDto>.Falla(ReservasYVentasErrores.FaltaElCosto());
        }

        if (comando.CostoTotal != costoTotal)
        {
            return Resultado<CelularDto>.Falla(ReservasYVentasErrores.CostoDistinto());
        }

        venta.CompletarCosto(costoTotal);
        auditoria.Agregar(RegistroAuditoria.Registrar(
            local.LocalId,
            EntidadesAuditadas.Celular,
            celular.Id,
            AccionesAuditadas.GananciaRecalculada,
            usuarioActual.GetCurrentUser()?.UsuarioId,
            reloj.GetUtcNow(),
            [
                new CambioDeCampo("costo_total", null, CelularEnVenta.FormatearMonto(venta.CostoTotalSnapshot)),
                new CambioDeCampo("ganancia", null, CelularEnVenta.FormatearMonto(venta.GananciaSnapshot)),
            ]));
        await celulares.GuardarCambiosAsync(ct);

        return Resultado<CelularDto>.Ok(
            await FichaDeCelular.ArmarAsync(celulares, celular, await celulares.ListarFotosAsync(celular.Id, ct), usuarioActual, ct));
    }
}
