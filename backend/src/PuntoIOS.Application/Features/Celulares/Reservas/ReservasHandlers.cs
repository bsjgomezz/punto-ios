using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Celulares.Puertos;
using PuntoIOS.Application.Features.Clientes;
using PuntoIOS.Application.Features.Finanzas;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Celulares;
using PuntoIOS.Domain.Finanzas;
using PuntoIOS.Domain.Locales;

namespace PuntoIOS.Application.Features.Celulares.Reservas;

/// <summary>Ajustes de reservas del local actual (<c>GET /celulares/ajustes-reservas</c>).</summary>
public sealed class ObtenerAjustesDeReservasHandler(ICelularRepositorio celulares, ILocalActual local)
{
    public async Task<Resultado<AjustesDeReservasDto>> HandleAsync(CancellationToken ct)
    {
        var actual = await celulares.ObtenerLocalAsync(local.LocalId, ct);
        return Resultado<AjustesDeReservasDto>.Ok(actual is null
            ? new AjustesDeReservasDto(Local.PorcentajeSenaPorDefecto, Local.HorasDeReservaPorDefecto)
            : new AjustesDeReservasDto(actual.PorcentajeSenaReserva, actual.HorasDeReserva));
    }
}

/// <param name="PorcentajeSena">0 a 100.</param>
/// <param name="HorasDeReserva">1 a 720.</param>
public sealed record CambiarAjustesDeReservasCommand(int? PorcentajeSena, int? HorasDeReserva);

/// <summary>
/// Cambia los ajustes de reservas (<c>PUT /celulares/ajustes-reservas</c>; la API exige celulares.vender y
/// celulares.ver_costos). 400 <c>porcentaje_sena_invalido</c> o <c>horas_de_reserva_invalidas</c> (el primero que falle),
/// con <c>errors</c> por campo (<c>porcentajeSena</c>, <c>horasDeReserva</c>). Si algo cambió queda
/// en la auditoría del local (<c>editado</c>). No toca las reservas ya hechas.
/// </summary>
public sealed class CambiarAjustesDeReservasHandler(
    ICelularRepositorio celulares,
    IAuditoriaRepositorio auditoria,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    public async Task<Resultado<AjustesDeReservasDto>> HandleAsync(CambiarAjustesDeReservasCommand comando, CancellationToken ct)
    {
        var porcentajeInvalido = comando.PorcentajeSena is not { } p || !Local.PorcentajeSenaEsValido(p);
        var horasInvalidas = comando.HorasDeReserva is not { } h || !Local.HorasDeReservaSonValidas(h);
        if (porcentajeInvalido || horasInvalidas)
        {
            return Resultado<AjustesDeReservasDto>.Falla(ReservasYVentasErrores.Ajustes(porcentajeInvalido, horasInvalidas));
        }

        var porcentaje = comando.PorcentajeSena!.Value;
        var horas = comando.HorasDeReserva!.Value;

        var actual = await celulares.ObtenerLocalAsync(local.LocalId, ct)
            ?? throw new InvalidOperationException("El local actual no existe.");
        var cambios = actual.CambiarAjustesDeReservas(porcentaje, horas);
        if (cambios.Count > 0)
        {
            auditoria.Agregar(RegistroAuditoria.Registrar(
                actual.Id,
                EntidadesAuditadas.Local,
                actual.Id,
                AccionesAuditadas.Editado,
                usuarioActual.GetCurrentUser()?.UsuarioId,
                reloj.GetUtcNow(),
                cambios));
            await celulares.GuardarCambiosAsync(ct);
        }

        return Resultado<AjustesDeReservasDto>.Ok(new AjustesDeReservasDto(actual.PorcentajeSenaReserva, actual.HorasDeReserva));
    }
}

/// <param name="VenceEn">Null = ahora + las horas de los ajustes del local.</param>
public sealed record ReservarCelularCommand(
    Guid CelularId, Guid? ClienteId, decimal? MontoSena, string? MetodoPagoSena, DateTimeOffset? VenceEn, string? Nota);

/// <summary>
/// Reserva un celular con seña (<c>POST /celulares/{id}/reserva</c>). Corre con el celular bloqueado (<c>FOR UPDATE</c>):
/// de dos reservas simultáneas del mismo equipo, la segunda lo ve reservado y recibe 409 <c>celular_no_disponible</c>
/// (además, la base admite una sola reserva activa por celular). 400 <c>cliente_requerido</c>, <c>sena_invalida</c> (monto
/// mayor a cero y hasta el precio, método de pago válido), <c>vencimiento_invalido</c> (futuro y hasta 30 días),
/// <c>nota_invalida</c>; 404 <c>celular_inexistente</c> o <c>cliente_inexistente</c>; 409 <c>reservado_por_pedido</c> (lo
/// reservó un pedido de la tienda), <c>celular_no_disponible</c>, <c>sin_precio</c> o <c>ficha_anulada</c>. El celular pasa
/// a reservado con el precio copiado; queda auditado (<c>reservado</c>) y devuelve la ficha.
/// </summary>
public sealed class ReservarCelularHandler(
    ICelularRepositorio celulares,
    IAuditoriaRepositorio auditoria,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj,
    RegistradorDeMovimientosDeDinero movimientos)
{
    public async Task<Resultado<CelularDto>> HandleAsync(ReservarCelularCommand comando, CancellationToken ct)
    {
        var ahora = reloj.GetUtcNow();
        if (comando.ClienteId is not { } clienteId || clienteId == Guid.Empty)
        {
            return Resultado<CelularDto>.Falla(ReservasYVentasErrores.Cliente());
        }

        if (comando.MontoSena is not { } monto
            || !ReservaDeCelular.MontoSenaEsValido(monto, CelularEnVenta.MontoMaximo)
            || !ReservaDeCelular.MetodoDePagoEsValido(comando.MetodoPagoSena))
        {
            return Resultado<CelularDto>.Falla(ReservasYVentasErrores.Sena());
        }

        if (comando.VenceEn is { } vence && !ReservaDeCelular.VencimientoEsValido(vence, ahora, ahora))
        {
            return Resultado<CelularDto>.Falla(ReservasYVentasErrores.Vencimiento());
        }

        if (!ReservaDeCelular.NotaEsValida(comando.Nota))
        {
            return Resultado<CelularDto>.Falla(ReservasYVentasErrores.Nota());
        }

        return await celulares.EjecutarConCelularBloqueadoAsync(
            comando.CelularId, token => ReservarAsync(comando, clienteId, monto, ahora, token), ct);
    }

    private async Task<Resultado<CelularDto>> ReservarAsync(
        ReservarCelularCommand comando, Guid clienteId, decimal monto, DateTimeOffset ahora, CancellationToken ct)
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

        if (celular.Estado != EstadosDeCelular.Disponible)
        {
            return Resultado<CelularDto>.Falla(ReservasYVentasErrores.NoDisponible(celular.Estado));
        }

        if (celular.PrecioVenta is not { } precio)
        {
            return Resultado<CelularDto>.Falla(ReservasYVentasErrores.Precio());
        }

        if (await ValidarClienteAsync(celulares, clienteId, ct) is { } errorCliente)
        {
            return Resultado<CelularDto>.Falla(errorCliente);
        }

        if (!ReservaDeCelular.MontoSenaEsValido(monto, precio))
        {
            return Resultado<CelularDto>.Falla(ReservasYVentasErrores.Sena());
        }

        var venceEn = comando.VenceEn ?? ahora.AddHours(
            (await celulares.ObtenerLocalAsync(local.LocalId, ct))?.HorasDeReserva ?? Local.HorasDeReservaPorDefecto);
        var usuarioId = usuarioActual.GetCurrentUser()?.UsuarioId;
        var estadoAnterior = celular.Estado;
        var reserva = ReservaDeCelular.Crear(
            celular, clienteId, monto, comando.MetodoPagoSena!, venceEn, comando.Nota, usuarioId, ahora);
        celulares.AgregarReserva(reserva);
        auditoria.Agregar(AuditoriaDeReservas.Reservado(celular, reserva, estadoAnterior, usuarioId, ahora));

        // La seña entra al libro de dinero en la misma transacción (S31): es un anticipo, no una venta.
        var errorMovimiento = await movimientos.RegistrarIngresoPorMetodoPagoAsync(
            reserva.MetodoPagoSena,
            reserva.MontoSena,
            CategoriasDeMovimientoDeDinero.SenaReserva,
            OrigenesDeMovimientoDeDinero.Sena,
            reserva.Id,
            $"Seña reserva {celular.Marca} {celular.Modelo}".Trim(),
            usuarioId,
            ahora,
            ct);
        if (errorMovimiento is not null)
        {
            return Resultado<CelularDto>.Falla(errorMovimiento);
        }

        await celulares.GuardarCambiosAsync(ct);

        return Resultado<CelularDto>.Ok(
            await FichaDeCelular.ArmarAsync(celulares, celular, await celulares.ListarFotosAsync(celular.Id, ct), usuarioActual, ct));
    }

    /// <summary>404 <c>cliente_inexistente</c> o 409 <c>ficha_anulada</c>; null si se puede usar.</summary>
    internal static async Task<Error?> ValidarClienteAsync(ICelularRepositorio celulares, Guid clienteId, CancellationToken ct)
    {
        var clientes = await celulares.ObtenerClientesAsync([clienteId], ct);
        if (!clientes.TryGetValue(clienteId, out var cliente))
        {
            return ClienteValidacion.ClienteInexistente;
        }

        return cliente.Anulada ? ClienteValidacion.FichaAnulada : null;
    }
}

public sealed record ExtenderReservaCommand(Guid CelularId, DateTimeOffset? VenceEn);

/// <summary>
/// Cambia el vencimiento de la reserva activa (<c>PUT /celulares/{id}/reserva/vencimiento</c>), con el celular y la reserva
/// bloqueados. 400 <c>vencimiento_invalido</c> (futuro y hasta 30 días desde que se creó la reserva); 404
/// <c>celular_inexistente</c>; 409 <c>reserva_no_activa</c>. Auditado (<c>reserva_extendida</c>).
/// </summary>
public sealed class ExtenderReservaHandler(
    ICelularRepositorio celulares,
    IAuditoriaRepositorio auditoria,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    public async Task<Resultado<CelularDto>> HandleAsync(ExtenderReservaCommand comando, CancellationToken ct)
    {
        var ahora = reloj.GetUtcNow();
        if (comando.VenceEn is not { } venceEn || venceEn <= ahora)
        {
            return Resultado<CelularDto>.Falla(ReservasYVentasErrores.Vencimiento());
        }

        return await celulares.EjecutarConCelularBloqueadoAsync(comando.CelularId, async token =>
        {
            var celular = await celulares.ObtenerPorIdAsync(comando.CelularId, token);
            if (celular is null)
            {
                return Resultado<CelularDto>.Falla(CelularValidacion.Inexistente());
            }

            var reserva = await ReservaActivaBloqueadaAsync(celulares, celular.Id, token);
            if (reserva is null)
            {
                return Resultado<CelularDto>.Falla(ReservasYVentasErrores.NoActiva());
            }

            if (!ReservaDeCelular.VencimientoEsValido(venceEn, reserva.CreadaEn, ahora))
            {
                return Resultado<CelularDto>.Falla(ReservasYVentasErrores.Vencimiento());
            }

            var usuarioId = usuarioActual.GetCurrentUser()?.UsuarioId;
            var anterior = reserva.Extender(venceEn, ahora);
            auditoria.Agregar(AuditoriaDeReservas.Registrar(celular, AccionesAuditadas.ReservaExtendida, usuarioId, ahora,
            [
                new CambioDeCampo("reserva", null, reserva.Id.ToString()),
                new CambioDeCampo("vence_en", AuditoriaDeReservas.Fecha(anterior), AuditoriaDeReservas.Fecha(reserva.VenceEn)),
            ]));
            await celulares.GuardarCambiosAsync(token);

            return Resultado<CelularDto>.Ok(await FichaDeCelular.ArmarAsync(
                celulares, celular, await celulares.ListarFotosAsync(celular.Id, token), usuarioActual, token));
        }, ct);
    }

    /// <summary>La reserva activa del celular, ya bloqueada y releída (dentro del bloqueo del celular), o null.</summary>
    internal static async Task<ReservaDeCelular?> ReservaActivaBloqueadaAsync(
        ICelularRepositorio celulares, Guid celularId, CancellationToken ct)
    {
        var reserva = await celulares.ObtenerReservaActivaAsync(celularId, ct);
        if (reserva is null)
        {
            return null;
        }

        // Toda escritura de la reserva pasa antes por el bloqueo del celular; bloquearla también deja explícito el orden.
        await celulares.BloquearReservaAsync(reserva.Id, ct);
        return reserva.EstaActiva ? reserva : null;
    }
}

public sealed record CancelarReservaCommand(Guid CelularId, string? Motivo);

/// <summary>
/// El personal cancela la reserva activa (<c>POST /celulares/{id}/reserva/cancelar</c>): la seña queda por decidir y el
/// celular, oculto hasta que se vuelva a publicar. 400 <c>motivo_requerido</c> o <c>motivo_invalido</c> (3 a 200); 404
/// <c>celular_inexistente</c>; 409 <c>reserva_no_activa</c>. Auditado (<c>reserva_cancelada</c>).
/// </summary>
public sealed class CancelarReservaHandler(
    ICelularRepositorio celulares,
    IAuditoriaRepositorio auditoria,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    public async Task<Resultado<CelularDto>> HandleAsync(CancelarReservaCommand comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.Motivo))
        {
            return Resultado<CelularDto>.Falla(ReservasYVentasErrores.FaltaMotivo());
        }

        if (!ReservaDeCelular.MotivoEsValido(comando.Motivo))
        {
            return Resultado<CelularDto>.Falla(ReservasYVentasErrores.Motivo());
        }

        var ahora = reloj.GetUtcNow();
        return await celulares.EjecutarConCelularBloqueadoAsync(comando.CelularId, async token =>
        {
            var celular = await celulares.ObtenerPorIdAsync(comando.CelularId, token);
            if (celular is null)
            {
                return Resultado<CelularDto>.Falla(CelularValidacion.Inexistente());
            }

            var reserva = await ExtenderReservaHandler.ReservaActivaBloqueadaAsync(celulares, celular.Id, token);
            if (reserva is null)
            {
                return Resultado<CelularDto>.Falla(ReservasYVentasErrores.NoActiva());
            }

            var usuarioId = usuarioActual.GetCurrentUser()?.UsuarioId;
            var estadoAnterior = celular.Estado;
            reserva.Cancelar(celular, comando.Motivo, usuarioId, ahora);
            auditoria.Agregar(AuditoriaDeReservas.Finalizada(
                celular, reserva, AccionesAuditadas.ReservaCancelada, estadoAnterior, usuarioId, ahora));
            await celulares.GuardarCambiosAsync(token);

            return Resultado<CelularDto>.Ok(await FichaDeCelular.ArmarAsync(
                celulares, celular, await celulares.ListarFotosAsync(celular.Id, token), usuarioActual, token));
        }, ct);
    }
}

public sealed record DecidirSenaCommand(Guid ReservaId, string? Destino);

/// <summary>
/// El local decide la seña de una reserva vencida o cancelada (<c>POST /celulares/reservas/{reservaId}/sena</c>):
/// devuelta o retenida, una sola vez. Con el celular y la reserva bloqueados. 400 <c>destino_invalido</c>; 404
/// <c>reserva_inexistente</c>; 409 <c>reserva_activa</c> (todavía no venció ni se canceló) o <c>sena_ya_decidida</c>
/// (ya devuelta, retenida o aplicada a la venta). Auditado en el celular (<c>sena_devuelta</c> / <c>sena_retenida</c>).
/// </summary>
public sealed class DecidirSenaHandler(
    ICelularRepositorio celulares,
    IAuditoriaRepositorio auditoria,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj,
    RegistradorDeMovimientosDeDinero movimientos)
{
    public async Task<Resultado<ReservaDto>> HandleAsync(DecidirSenaCommand comando, CancellationToken ct)
    {
        var destino = comando.Destino?.Trim();
        if (!DestinosDeSena.EsDecision(destino))
        {
            return Resultado<ReservaDto>.Falla(ReservasYVentasErrores.Destino());
        }

        var leida = await celulares.ObtenerReservaAsync(comando.ReservaId, ct);
        if (leida is null)
        {
            return Resultado<ReservaDto>.Falla(ReservasYVentasErrores.Inexistente());
        }

        var ahora = reloj.GetUtcNow();
        return await celulares.EjecutarConCelularBloqueadoAsync(leida.CelularId, async token =>
        {
            await celulares.BloquearReservaAsync(comando.ReservaId, token);
            var reserva = await celulares.ObtenerReservaAsync(comando.ReservaId, token);
            if (reserva is null)
            {
                return Resultado<ReservaDto>.Falla(ReservasYVentasErrores.Inexistente());
            }

            if (reserva.DestinoSena == DestinosDeSena.Pendiente)
            {
                return Resultado<ReservaDto>.Falla(ReservasYVentasErrores.SigueActiva());
            }

            if (reserva.DestinoSena != DestinosDeSena.PorDecidir)
            {
                return Resultado<ReservaDto>.Falla(ReservasYVentasErrores.YaDecidida(reserva.DestinoSena));
            }

            var usuarioId = usuarioActual.GetCurrentUser()?.UsuarioId;
            reserva.DecidirSena(destino!, usuarioId, ahora);
            auditoria.Agregar(RegistroAuditoria.Registrar(
                reserva.LocalId,
                EntidadesAuditadas.Celular,
                reserva.CelularId,
                destino == DestinosDeSena.Devuelta ? AccionesAuditadas.SenaDevuelta : AccionesAuditadas.SenaRetenida,
                usuarioId,
                ahora,
                [
                    new CambioDeCampo("reserva", null, reserva.Id.ToString()),
                    new CambioDeCampo("monto_sena", null, CelularEnVenta.FormatearMonto(reserva.MontoSena)),
                    new CambioDeCampo("destino_sena", DestinosDeSena.PorDecidir, reserva.DestinoSena),
                ]));

            // Devuelta: sale la plata de la misma cuenta donde entró la seña (S31). Retenida: la plata ya estaba, no se mueve.
            if (destino == DestinosDeSena.Devuelta)
            {
                var errorMovimiento = await movimientos.RevertirAsync(
                    OrigenesDeMovimientoDeDinero.Sena,
                    reserva.Id,
                    TiposDeMovimientoDeDinero.Ingreso,
                    "Devolución de seña",
                    usuarioId,
                    ahora,
                    token,
                    new ContrapartidaSinOriginal(
                        reserva.MetodoPagoSena, reserva.MontoSena, CategoriasDeMovimientoDeDinero.SenaReserva));
                if (errorMovimiento is not null)
                {
                    return Resultado<ReservaDto>.Falla(errorMovimiento);
                }
            }

            await celulares.GuardarCambiosAsync(token);

            var clientes = await celulares.ObtenerClientesAsync([reserva.ClienteId], token);
            return Resultado<ReservaDto>.Ok(ReservaDto.Desde(reserva, clientes));
        }, ct);
    }
}

/// <summary>
/// Reservas del local (<c>GET /celulares/reservas</c>). <c>estado</c>: <c>activas</c> (por defecto; la que vence primero
/// adelante), <c>por_decidir</c> (señas de reservas vencidas o canceladas sin decidir, la más reciente primero) o
/// <c>todas</c> (la más nueva primero); otro valor → 400 <c>estado_invalido</c>.
/// </summary>
public sealed class ListarReservasHandler(ICelularRepositorio celulares)
{
    public async Task<Resultado<PagedResult<ReservaResumenDto>>> HandleAsync(
        string? estado, PageRequest pagina, CancellationToken ct)
    {
        var filtro = string.IsNullOrWhiteSpace(estado) ? FiltrosDeReservas.Activas : estado.Trim();
        if (!FiltrosDeReservas.EsValido(filtro))
        {
            return Resultado<PagedResult<ReservaResumenDto>>.Falla(ReservasYVentasErrores.Estado());
        }

        var resultado = await celulares.ListarReservasAsync(filtro, pagina, ct);
        var clienteIds = resultado.Items.Select(f => f.Reserva.ClienteId).Distinct().ToList();
        var clientes = clienteIds.Count == 0
            ? new Dictionary<Guid, ClienteDeCelular>()
            : await celulares.ObtenerClientesAsync(clienteIds, ct);
        return Resultado<PagedResult<ReservaResumenDto>>.Ok(new PagedResult<ReservaResumenDto>(
            resultado.Items.Select(f => ReservaResumenDto.Desde(f, clientes)).ToList(),
            resultado.Page,
            resultado.PageSize,
            resultado.TotalCount));
    }
}
