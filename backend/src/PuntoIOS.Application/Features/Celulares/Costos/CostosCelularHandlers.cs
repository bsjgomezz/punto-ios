using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Celulares.Puertos;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Celulares;

namespace PuntoIOS.Application.Features.Celulares.Costos;

/// <param name="CostoCompra">En pesos; null = sin cargar.</param>
public sealed record CambiarCostoCompraCommand(Guid CelularId, decimal? CostoCompra);

public sealed record AgregarGastoCommand(Guid CelularId, string? Concepto, decimal? Monto);

/// <summary>
/// Cambia el costo de compra del celular (solo quien gestiona celulares y además tiene celulares.ver_costos: lo exige la
/// API). Es un caso de uso aparte de la edición de la ficha, así editar la ficha sin el permiso de costos nunca lo pisa.
/// Archivado, o vendido con costo en su venta: 409 <c>costos_no_editables</c>. De un vendido sin costo se puede cargar, y eso
/// todavía no cambia la venta (<see cref="Ventas.RecalcularGananciaHandler"/>). Queda en el historial (solo lo ve quien tiene el permiso). Corre con
/// el celular bloqueado.
/// </summary>
public sealed class CambiarCostoCompraHandler(
    ICelularRepositorio celulares,
    IAuditoriaRepositorio auditoria,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    public Task<Resultado<CostosCelularDto>> HandleAsync(CambiarCostoCompraCommand comando, CancellationToken ct) =>
        celulares.EjecutarConCelularBloqueadoAsync(comando.CelularId, token => CambiarAsync(comando, token), ct);

    private async Task<Resultado<CostosCelularDto>> CambiarAsync(CambiarCostoCompraCommand comando, CancellationToken ct)
    {
        var celular = await celulares.ObtenerPorIdAsync(comando.CelularId, ct);
        if (celular is null)
        {
            return Resultado<CostosCelularDto>.Falla(CelularValidacion.Inexistente());
        }

        var venta = await FichaDeCelular.VentaDeAsync(celulares, celular, ct);
        if (!celular.AdmiteCambiosDeCostosCon(venta))
        {
            return Resultado<CostosCelularDto>.Falla(CelularValidacion.CostosNoEditables(celular.Estado));
        }

        if (comando.CostoCompra is { } costo && !CelularEnVenta.CostoEsValido(costo))
        {
            return Resultado<CostosCelularDto>.Falla(CelularValidacion.CostoInvalido());
        }

        if (celular.CambiarCostoCompra(comando.CostoCompra, venta) is { } cambio)
        {
            auditoria.Agregar(RegistroAuditoria.Registrar(
                local.LocalId,
                EntidadesAuditadas.Celular,
                celular.Id,
                AccionesAuditadas.CostoCompraCambiado,
                usuarioActual.GetCurrentUser()?.UsuarioId,
                reloj.GetUtcNow(),
                [cambio]));
            await celulares.GuardarCambiosAsync(ct);
        }

        return Resultado<CostosCelularDto>.Ok(
            CostosCelularDto.Desde(celular, await celulares.ListarGastosAsync(celular.Id, ct), venta));
    }
}

/// <summary>
/// Agrega un gasto de reacondicionamiento (concepto de 1 a 120 caracteres y monto mayor a cero, en pesos). Mismos permisos y
/// estados que el costo de compra. Queda en el historial y devuelve los costos recalculados.
/// </summary>
public sealed class AgregarGastoHandler(
    ICelularRepositorio celulares,
    IAuditoriaRepositorio auditoria,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    public Task<Resultado<CostosCelularDto>> HandleAsync(AgregarGastoCommand comando, CancellationToken ct) =>
        celulares.EjecutarConCelularBloqueadoAsync(comando.CelularId, token => AgregarAsync(comando, token), ct);

    private async Task<Resultado<CostosCelularDto>> AgregarAsync(AgregarGastoCommand comando, CancellationToken ct)
    {
        var celular = await celulares.ObtenerPorIdAsync(comando.CelularId, ct);
        if (celular is null)
        {
            return Resultado<CostosCelularDto>.Falla(CelularValidacion.Inexistente());
        }

        var venta = await FichaDeCelular.VentaDeAsync(celulares, celular, ct);
        if (!celular.AdmiteCambiosDeCostosCon(venta))
        {
            return Resultado<CostosCelularDto>.Falla(CelularValidacion.CostosNoEditables(celular.Estado));
        }

        if (CelularValidacion.ValidarGasto(comando.Concepto, comando.Monto) is { } error)
        {
            return Resultado<CostosCelularDto>.Falla(error);
        }

        var usuarioId = usuarioActual.GetCurrentUser()?.UsuarioId;
        var ahora = reloj.GetUtcNow();
        var gasto = celular.RegistrarGasto(comando.Concepto!, comando.Monto!.Value, usuarioId, ahora, venta);
        celulares.AgregarGasto(gasto);
        auditoria.Agregar(RegistroAuditoria.Registrar(
            local.LocalId,
            EntidadesAuditadas.Celular,
            celular.Id,
            AccionesAuditadas.GastoAgregado,
            usuarioId,
            ahora,
            [
                new CambioDeCampo("concepto", null, gasto.Concepto),
                new CambioDeCampo("monto", null, CelularEnVenta.FormatearMonto(gasto.Monto)),
            ]));
        await celulares.GuardarCambiosAsync(ct);

        return Resultado<CostosCelularDto>.Ok(
            CostosCelularDto.Desde(celular, await celulares.ListarGastosAsync(celular.Id, ct), venta));
    }
}

/// <summary>
/// Quita (borra) un gasto de reacondicionamiento. Mismos permisos y estados que agregarlo; el concepto y el monto quitados
/// quedan en el historial.
/// </summary>
public sealed class EliminarGastoHandler(
    ICelularRepositorio celulares,
    IAuditoriaRepositorio auditoria,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    public Task<Resultado<bool>> HandleAsync(Guid celularId, Guid gastoId, CancellationToken ct) =>
        celulares.EjecutarConCelularBloqueadoAsync(celularId, token => EliminarAsync(celularId, gastoId, token), ct);

    private async Task<Resultado<bool>> EliminarAsync(Guid celularId, Guid gastoId, CancellationToken ct)
    {
        var celular = await celulares.ObtenerPorIdAsync(celularId, ct);
        if (celular is null)
        {
            return Resultado<bool>.Falla(CelularValidacion.Inexistente());
        }

        var gasto = await celulares.ObtenerGastoAsync(celularId, gastoId, ct);
        if (gasto is null)
        {
            return Resultado<bool>.Falla(CelularValidacion.GastoInexistente());
        }

        var venta = await FichaDeCelular.VentaDeAsync(celulares, celular, ct);
        if (!celular.AdmiteCambiosDeCostosCon(venta))
        {
            return Resultado<bool>.Falla(CelularValidacion.CostosNoEditables(celular.Estado));
        }

        celulares.QuitarGasto(gasto);
        auditoria.Agregar(RegistroAuditoria.Registrar(
            local.LocalId,
            EntidadesAuditadas.Celular,
            celularId,
            AccionesAuditadas.GastoEliminado,
            usuarioActual.GetCurrentUser()?.UsuarioId,
            reloj.GetUtcNow(),
            [
                new CambioDeCampo("concepto", gasto.Concepto, null),
                new CambioDeCampo("monto", CelularEnVenta.FormatearMonto(gasto.Monto), null),
            ]));
        await celulares.GuardarCambiosAsync(ct);

        return Resultado<bool>.Ok(true);
    }
}
