using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Operaciones;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Celulares.Puertos;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Celulares;
using PuntoIOS.Domain.Operaciones;

namespace PuntoIOS.Application.Features.Celulares.Costos;

/// <param name="CostoCompra">En pesos; null = sin cargar.</param>
/// <param name="FormaDePago">Un código de <see cref="FormasDePagoDelCosto"/>; null = sin decirlo (<see cref="PagosDeCostos.Leer"/>).</param>
/// <param name="MontoPagado">Cuánta plata se puso; null = todo el costo.</param>
/// <param name="OperacionId">Id del envío que puso la pantalla (opcional): repetirlo no registra de nuevo (<see cref="OperacionesUnicas"/>).</param>
public sealed record CambiarCostoCompraCommand(
    Guid CelularId, decimal? CostoCompra, string? FormaDePago = null, decimal? MontoPagado = null, Guid? OperacionId = null);

/// <summary>Como <see cref="CambiarCostoCompraCommand"/>, para un arreglo.</summary>
public sealed record AgregarGastoCommand(
    Guid CelularId,
    string? Concepto,
    decimal? Monto,
    string? FormaDePago = null,
    decimal? MontoPagado = null,
    Guid? OperacionId = null);

/// <param name="GastoId">El arreglo, o null para la compra del equipo.</param>
public sealed record CambiarPagoDeCostoCommand(
    Guid CelularId, Guid? GastoId, string? FormaDePago, decimal? MontoPagado, Guid? OperacionId = null);

/// <summary>Pasos comunes de los costos: correr una sola vez con el celular bloqueado y auditar cómo se pagó.</summary>
internal static class CambioDeCostos
{
    /// <summary>
    /// El id de operación se reserva antes de bloquear el celular. Repetir el envío devuelve los costos como están ahora, sin
    /// registrar nada.
    /// </summary>
    public static Task<Resultado<CostosCelularDto>> UnaVezAsync(
        ICelularRepositorio celulares,
        OperacionesUnicas operaciones,
        Guid celularId,
        Guid? operacionId,
        string tipo,
        object contenido,
        Func<CancellationToken, Task<Resultado<CostosCelularDto>>> cambiar,
        CancellationToken ct) =>
        celulares.EjecutarConCelularBloqueadoAsync(
            celularId,
            cambiar,
            (conElCelular, token) => operaciones.EjecutarAsync(
                operacionId, tipo, contenido, _ => celularId, (id, t) => CostosAsync(celulares, id, t), conElCelular, token),
            ct);

    private static async Task<Resultado<CostosCelularDto>> CostosAsync(ICelularRepositorio celulares, Guid celularId, CancellationToken ct)
    {
        var celular = (await celulares.ObtenerPorIdAsync(celularId, ct))!;
        return Resultado<CostosCelularDto>.Ok(await ArmarAsync(celulares, celular, ct));
    }

    public static async Task<CostosCelularDto> ArmarAsync(ICelularRepositorio celulares, CelularEnVenta celular, CancellationToken ct) =>
        CostosCelularDto.Desde(
            celular, await celulares.ListarGastosAsync(celular.Id, ct), await FichaDeCelular.VentaDeAsync(celulares, celular, ct));

    /// <summary>Los campos de la forma y el monto que cambiaron (vacío si quedó igual).</summary>
    public static IEnumerable<CambioDeCampo> Cambios(PagoDeCosto? anterior, PagoDeCosto? nuevo)
    {
        if (anterior?.FormaDePago != nuevo?.FormaDePago)
        {
            yield return new CambioDeCampo("forma_de_pago", anterior?.FormaDePago, nuevo?.FormaDePago);
        }

        if (anterior?.Monto != nuevo?.Monto)
        {
            yield return new CambioDeCampo(
                "monto_pagado", CelularEnVenta.FormatearMonto(anterior?.Monto), CelularEnVenta.FormatearMonto(nuevo?.Monto));
        }
    }
}

/// <summary>
/// Cambia el costo de compra del celular y cómo se pagó (solo quien gestiona celulares y además tiene celulares.ver_costos: lo
/// exige la API). Es un caso de uso aparte de la edición de la ficha, así editar la ficha sin el permiso de costos nunca lo pisa.
/// Archivado, o vendido con costo en su venta: 409 <c>costos_no_editables</c>. De un vendido sin costo se puede cargar, y eso
/// todavía no cambia la venta (<see cref="Ventas.RecalcularGananciaHandler"/>). La plata puesta sale del libro y, si cambia, la
/// anterior vuelve (<see cref="PagosDeCostos"/>): 400 <c>forma_de_pago_invalida</c>, <c>forma_de_pago_requerida</c> o
/// <c>monto_pagado_invalido</c>. Queda en el historial (solo lo ve quien tiene el permiso). Corre con el celular bloqueado.
/// </summary>
public sealed class CambiarCostoCompraHandler(
    ICelularRepositorio celulares,
    IAuditoriaRepositorio auditoria,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj,
    OperacionesUnicas operaciones,
    PagosDeCostos pagos)
{
    public Task<Resultado<CostosCelularDto>> HandleAsync(CambiarCostoCompraCommand comando, CancellationToken ct) =>
        CambioDeCostos.UnaVezAsync(
            celulares,
            operaciones,
            comando.CelularId,
            comando.OperacionId,
            TiposDeOperacion.CostoDeCelular,
            comando with { OperacionId = null },
            token => CambiarAsync(comando, token),
            ct);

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

        var pagoAnterior = celular.PagoCompra;
        var pedido = PagosDeCostos.Leer(
            new PagoPedido(comando.FormaDePago, comando.MontoPagado), comando.CostoCompra, celular.CostoCompra, pagoAnterior);
        if (!pedido.EsExitoso)
        {
            return Resultado<CostosCelularDto>.Falla(pedido.Error!);
        }

        var usuarioId = usuarioActual.GetCurrentUser()?.UsuarioId;
        var pago = await pagos.AplicarAsync(PagosDeCostos.Costo.DeCompra(celular), pagoAnterior, pedido.Valor, usuarioId, ct);
        if (!pago.EsExitoso)
        {
            return Resultado<CostosCelularDto>.Falla(pago.Error!);
        }

        var cambio = celular.CambiarCostoCompra(comando.CostoCompra, venta);
        celular.AnotarPagoDeCompra(pago.Valor);
        List<CambioDeCampo> cambios = [.. cambio is null ? [] : new[] { cambio }, .. CambioDeCostos.Cambios(pagoAnterior, pago.Valor)];
        if (cambios.Count > 0)
        {
            auditoria.Agregar(RegistroAuditoria.Registrar(
                local.LocalId,
                EntidadesAuditadas.Celular,
                celular.Id,
                cambio is null ? AccionesAuditadas.PagoDeCostoCambiado : AccionesAuditadas.CostoCompraCambiado,
                usuarioId,
                reloj.GetUtcNow(),
                cambios));
            await celulares.GuardarCambiosAsync(ct);
        }

        return Resultado<CostosCelularDto>.Ok(
            CostosCelularDto.Desde(celular, await celulares.ListarGastosAsync(celular.Id, ct), venta));
    }
}

/// <summary>
/// Agrega un gasto de reacondicionamiento (concepto de 1 a 120 caracteres y monto mayor a cero, en pesos) y cómo se pagó. Mismos
/// permisos, estados y reglas del pago que el costo de compra. Queda en el historial y devuelve los costos recalculados.
/// </summary>
public sealed class AgregarGastoHandler(
    ICelularRepositorio celulares,
    IAuditoriaRepositorio auditoria,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj,
    OperacionesUnicas operaciones,
    PagosDeCostos pagos)
{
    public Task<Resultado<CostosCelularDto>> HandleAsync(AgregarGastoCommand comando, CancellationToken ct) =>
        CambioDeCostos.UnaVezAsync(
            celulares,
            operaciones,
            comando.CelularId,
            comando.OperacionId,
            TiposDeOperacion.ArregloDeCelular,
            comando with { OperacionId = null },
            token => AgregarAsync(comando, token),
            ct);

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

        var pedido = PagosDeCostos.Leer(new PagoPedido(comando.FormaDePago, comando.MontoPagado), comando.Monto, null, null);
        if (!pedido.EsExitoso)
        {
            return Resultado<CostosCelularDto>.Falla(pedido.Error!);
        }

        var usuarioId = usuarioActual.GetCurrentUser()?.UsuarioId;
        var ahora = reloj.GetUtcNow();
        var gasto = celular.RegistrarGasto(comando.Concepto!, comando.Monto!.Value, usuarioId, ahora, venta);
        var pago = await pagos.AplicarAsync(
            PagosDeCostos.Costo.DeArreglo(celular, gasto.Concepto), null, pedido.Valor, usuarioId, ct);
        if (!pago.EsExitoso)
        {
            return Resultado<CostosCelularDto>.Falla(pago.Error!);
        }

        gasto.AnotarPago(pago.Valor);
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
                .. CambioDeCostos.Cambios(null, gasto.Pago),
            ]));
        await celulares.GuardarCambiosAsync(ct);

        return Resultado<CostosCelularDto>.Ok(
            CostosCelularDto.Desde(celular, await celulares.ListarGastosAsync(celular.Id, ct), venta));
    }
}

/// <summary>
/// Marca pagado lo que se debía o corrige el medio o la plata puesta, del equipo o de un arreglo, sin tocar el costo. Por eso vale en
/// cualquier estado, también vendido o archivado. La plata sale con la fecha de este momento. 400
/// <c>forma_de_pago_requerida</c>, <c>forma_de_pago_invalida</c> o <c>monto_pagado_invalido</c>; 404
/// <c>celular_inexistente</c> o <c>gasto_inexistente</c>; 409 <c>costo_sin_cargar</c>.
/// </summary>
public sealed class CambiarPagoDeCostoHandler(
    ICelularRepositorio celulares,
    IAuditoriaRepositorio auditoria,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj,
    OperacionesUnicas operaciones,
    PagosDeCostos pagos)
{
    public async Task<Resultado<CostosCelularDto>> HandleAsync(CambiarPagoDeCostoCommand comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.FormaDePago))
        {
            return Resultado<CostosCelularDto>.Falla(
                TipoError.Validacion, PagosDeCostos.FormaRequerida, "Elegí cómo lo pagaste.");
        }

        return await CambioDeCostos.UnaVezAsync(
            celulares,
            operaciones,
            comando.CelularId,
            comando.OperacionId,
            comando.GastoId is null ? TiposDeOperacion.PagoDeCosto : TiposDeOperacion.PagoDeArreglo,
            comando with { OperacionId = null },
            token => CambiarAsync(comando, token),
            ct);
    }

    private async Task<Resultado<CostosCelularDto>> CambiarAsync(CambiarPagoDeCostoCommand comando, CancellationToken ct)
    {
        var celular = await celulares.ObtenerPorIdAsync(comando.CelularId, ct);
        if (celular is null)
        {
            return Resultado<CostosCelularDto>.Falla(CelularValidacion.Inexistente());
        }

        var gasto = comando.GastoId is { } gastoId ? await celulares.ObtenerGastoAsync(celular.Id, gastoId, ct) : null;
        if (comando.GastoId is not null && gasto is null)
        {
            return Resultado<CostosCelularDto>.Falla(CelularValidacion.GastoInexistente());
        }

        if ((gasto?.Monto ?? celular.CostoCompra) is not { } costo)
        {
            return Resultado<CostosCelularDto>.Falla(ReservasYVentasErrores.FaltaElCostoPorPagar());
        }

        var anterior = gasto is null ? celular.PagoCompra : gasto.Pago;
        var pedido = PagosDeCostos.Leer(new PagoPedido(comando.FormaDePago, comando.MontoPagado), costo, costo, anterior);
        if (!pedido.EsExitoso)
        {
            return Resultado<CostosCelularDto>.Falla(pedido.Error!);
        }

        var usuarioId = usuarioActual.GetCurrentUser()?.UsuarioId;
        var pago = await pagos.AplicarAsync(
            gasto is null ? PagosDeCostos.Costo.DeCompra(celular) : PagosDeCostos.Costo.DeArreglo(celular, gasto.Concepto),
            anterior,
            pedido.Valor,
            usuarioId,
            ct);
        if (!pago.EsExitoso)
        {
            return Resultado<CostosCelularDto>.Falla(pago.Error!);
        }

        var cambios = CambioDeCostos.Cambios(anterior, pago.Valor).ToList();
        if (cambios.Count > 0)
        {
            if (gasto is null)
            {
                celular.AnotarPagoDeCompra(pago.Valor);
            }
            else
            {
                gasto.AnotarPago(pago.Valor);
                cambios.Insert(0, new CambioDeCampo("arreglo", null, gasto.Concepto));
            }

            auditoria.Agregar(RegistroAuditoria.Registrar(
                local.LocalId,
                EntidadesAuditadas.Celular,
                celular.Id,
                AccionesAuditadas.PagoDeCostoCambiado,
                usuarioId,
                reloj.GetUtcNow(),
                cambios));
            await celulares.GuardarCambiosAsync(ct);
        }

        return Resultado<CostosCelularDto>.Ok(await CambioDeCostos.ArmarAsync(celulares, celular, ct));
    }
}

/// <summary>
/// Quita (borra) un gasto de reacondicionamiento. Mismos permisos y estados que agregarlo; el concepto y el monto quitados
/// quedan en el historial. Si había salido plata, vuelve con un movimiento contrario: los del libro no se borran.
/// </summary>
public sealed class EliminarGastoHandler(
    ICelularRepositorio celulares,
    IAuditoriaRepositorio auditoria,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj,
    PagosDeCostos pagos)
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

        var usuarioId = usuarioActual.GetCurrentUser()?.UsuarioId;
        var devuelto = await pagos.AplicarAsync(
            PagosDeCostos.Costo.DeArreglo(celular, gasto.Concepto), gasto.Pago, null, usuarioId, ct);
        if (!devuelto.EsExitoso)
        {
            return Resultado<bool>.Falla(devuelto.Error!);
        }

        celulares.QuitarGasto(gasto);
        auditoria.Agregar(RegistroAuditoria.Registrar(
            local.LocalId,
            EntidadesAuditadas.Celular,
            celularId,
            AccionesAuditadas.GastoEliminado,
            usuarioId,
            reloj.GetUtcNow(),
            [
                new CambioDeCampo("concepto", gasto.Concepto, null),
                new CambioDeCampo("monto", CelularEnVenta.FormatearMonto(gasto.Monto), null),
                .. CambioDeCostos.Cambios(gasto.Pago, null),
            ]));
        await celulares.GuardarCambiosAsync(ct);

        return Resultado<bool>.Ok(true);
    }
}
