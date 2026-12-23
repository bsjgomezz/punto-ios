using System.Globalization;
using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Application.Features.MiCuenta;
using PuntoIOS.Application.Features.Pedidos.Puertos;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Pedidos;

namespace PuntoIOS.Application.Features.Pedidos.CrearPedido;

/// <summary>
/// Pedido nuevo desde el carrito. <c>Entrega</c>: retiro o envio. <c>Direccion</c>: obligatoria con envío (5 a 200).
/// <c>Nota</c>: opcional (hasta 500). <c>TotalVisto</c>: el total que vio el cliente, para detectar cambios de precio.
/// <c>FormaDePago</c>: whatsapp o transferencia (null o vacío = whatsapp). <c>CelularesVistos</c>: los celulares que
/// mostraba la pantalla al confirmar (null = ninguno, como una página de antes que no los conoce). <c>Ip</c>: la conexión
/// desde la que pide, para el tope diario. <c>EmailConfirmado</c>: lo que dice el token con el que pide.
/// </summary>
public sealed record CrearPedidoCommand(
    string Uid,
    string? Entrega,
    string? Direccion,
    string? Nota,
    decimal? TotalVisto,
    string? FormaDePago = null,
    IReadOnlyList<Guid>? CelularesVistos = null,
    string Ip = "",
    bool EmailConfirmado = false);

/// <summary>
/// La cuenta de cliente pasa su carrito a pedido (<c>POST /mi-cuenta/pedidos</c>). Todo corre en una transacción con la
/// cuenta bloqueada y, <c>FOR NO KEY UPDATE</c>, los celulares del carrito y después las variantes (cada grupo por id): un
/// mismo celular nunca queda en dos pedidos. En orden: 404
/// <c>cuenta_inexistente</c>; 400 <c>entrega_invalida</c> / <c>direccion_invalida</c> / <c>nota_invalida</c> /
/// <c>total_invalido</c> / <c>forma_de_pago_invalida</c>; 409 <c>transferencia_no_disponible</c> (el local no cargó sus
/// datos bancarios), <c>perfil_incompleto</c> (con <c>campos</c>), <c>carrito_vacio</c>, <c>demasiados_pedidos</c> (3
/// activos), <c>carrito_desactualizado</c> (los celulares del carrito no son exactamente los vistos); 403
/// <c>email_sin_confirmar</c> (hay celulares y el email de la cuenta no está confirmado); 409
/// <c>demasiados_celulares</c> (con <c>maximo</c>), <c>celulares_no_disponibles</c> (con <c>celulares</c>; nunca se piden
/// solo los accesorios), <c>sin_stock_suficiente</c> (con <c>items</c>) y <c>precios_cambiaron</c>. Con celulares, además 429
/// <c>demasiados_pedidos_de_celulares</c> si en 24 horas ya hubo muchos con ese teléfono o desde esa conexión. Si todo
/// está bien reserva el stock y los celulares, crea el pedido pendiente (vence a las
/// <see cref="PedidosOptions.HorasDeReserva"/> horas), vacía el carrito, lo audita (<c>creado</c>, y <c>reservado</c> en cada
/// celular) y avisa a quienes tienen pedidos.gestionar.
/// </summary>
public sealed class CrearPedidoHandler(
    ICuentaClienteRepositorio cuentas,
    IPedidoRepositorio pedidos,
    IAuditoriaRepositorio auditoria,
    NotificadorDePedidos notificador,
    ILocalActual local,
    ITopeDiarioPorConexion topePorConexion,
    PedidosOptions opciones,
    TimeProvider reloj)
{
    public async Task<Resultado<PedidoDto>> HandleAsync(CrearPedidoCommand comando, CancellationToken ct)
    {
        var cuenta = await cuentas.ObtenerPorFirebaseUidAsync(comando.Uid, ct);
        if (cuenta is null)
        {
            return Resultado<PedidoDto>.Falla(CuentaDelCliente.ErrorCuentaInexistente);
        }

        var entrega = comando.Entrega?.Trim();
        if (entrega is null || !PedidoDeTienda.EntregaEsValida(entrega))
        {
            return Falla(TipoError.Validacion, PedidosErrores.EntregaInvalida, "Elegí cómo recibís el pedido: retiro en el local o envío.");
        }

        if (!PedidoDeTienda.DireccionEsValida(entrega, comando.Direccion))
        {
            return Falla(
                TipoError.Validacion,
                PedidosErrores.DireccionInvalida,
                $"Escribí la dirección de envío (de {PedidoDeTienda.LargoMinimoDireccion} a {PedidoDeTienda.LargoMaximoDireccion} caracteres).");
        }

        if (!PedidoDeTienda.NotaEsValida(comando.Nota))
        {
            return Falla(
                TipoError.Validacion, PedidosErrores.NotaInvalida, $"La nota admite hasta {PedidoDeTienda.LargoMaximoNota} caracteres.");
        }

        if (comando.TotalVisto is not { } totalVisto || totalVisto < 0)
        {
            return Falla(TipoError.Validacion, PedidosErrores.TotalInvalido, "Falta el total del carrito.");
        }

        var formaDePago = string.IsNullOrWhiteSpace(comando.FormaDePago) ? FormasDePago.Whatsapp : comando.FormaDePago.Trim();
        if (!FormasDePago.Catalogo.ContainsKey(formaDePago))
        {
            return Falla(
                TipoError.Validacion,
                PedidosErrores.FormaDePagoInvalida,
                "Elegí cómo pagás: coordinando por WhatsApp o por transferencia.");
        }

        var cuentaId = cuenta.Id;
        return await pedidos.EjecutarEnTransaccionAsync(
            token => CrearAsync(
                cuentaId, entrega, comando.Direccion, comando.Nota, totalVisto, formaDePago, comando.CelularesVistos ?? [], comando.Ip,
                comando.EmailConfirmado, token),
            ct);
    }

    private async Task<Resultado<PedidoDto>> CrearAsync(
        Guid cuentaId,
        string entrega,
        string? direccion,
        string? nota,
        decimal totalVisto,
        string formaDePago,
        IReadOnlyList<Guid> celularesVistos,
        string ip,
        bool emailConfirmado,
        CancellationToken ct)
    {
        await pedidos.BloquearCuentaAsync(cuentaId, ct);

        // Releída con la cuenta bloqueada: el perfil que se copia es el de este momento.
        var cuenta = await cuentas.ObtenerPorIdAsync(cuentaId, ct);
        if (cuenta is null)
        {
            return Resultado<PedidoDto>.Falla(CuentaDelCliente.ErrorCuentaInexistente);
        }

        var datosDelLocal = (await pedidos.ObtenerLocalAsync(local.LocalId, ct))?.DatosParaTransferir;
        if (formaDePago == FormasDePago.Transferencia && datosDelLocal is null)
        {
            return Resultado<PedidoDto>.Falla(PedidosErrores.SinTransferencia());
        }

        var faltan = PedidoDeTienda.CamposFaltantesDelPerfil(cuenta);
        if (faltan.Count > 0)
        {
            return Resultado<PedidoDto>.Falla(PedidosErrores.Perfil(faltan));
        }

        var carrito = await pedidos.ListarCarritoAsync(cuentaId, ct);
        var celularesDelCarrito = await pedidos.ListarCelularesDelCarritoAsync(cuentaId, ct);
        if (carrito.Count == 0 && celularesDelCarrito.Count == 0)
        {
            return Resultado<PedidoDto>.Falla(PedidosErrores.Vacio());
        }

        if (await pedidos.ContarActivosAsync(cuentaId, ct) >= PedidoDeTienda.MaximoActivosPorCuenta)
        {
            return Resultado<PedidoDto>.Falla(PedidosErrores.Demasiados());
        }

        // Una página de antes no muestra los iPhones guardados en la cuenta: nunca se pide algo que el cliente no vio.
        var celularIds = celularesDelCarrito.Select(c => c.CelularId).ToList();
        if (!celularIds.ToHashSet().SetEquals(celularesVistos))
        {
            return Resultado<PedidoDto>.Falla(PedidosErrores.CarritoCambiado());
        }

        // Un iPhone queda apartado horas: solo para quien confirmó que el email es suyo. Los accesorios no lo piden.
        if (celularIds.Count > 0 && !emailConfirmado)
        {
            return Resultado<PedidoDto>.Falla(PedidosErrores.FaltaConfirmarElEmail());
        }

        // Con la cuenta bloqueada nadie más le suma reservados: dos pedidos a la vez no pasan el tope entre los dos.
        if (celularIds.Count > 0
            && await pedidos.ContarCelularesSinPagarAsync(cuentaId, ct) + celularIds.Count
                > PedidoDeTienda.MaximoCelularesSinPagarPorCuenta)
        {
            return Resultado<PedidoDto>.Falla(PedidosErrores.MuchosCelulares());
        }

        if (celularIds.Count > 0)
        {
            var hoy = reloj.GetUtcNow();
            var delTelefono = await pedidos.ListarPedidosConCelularesDelTelefonoAsync(cuenta.Telefono!, hoy.AddDays(-1), ct);
            var maximo = Math.Max(1, opciones.PedidosConCelularPorDiaPorTelefono);
            if (delTelefono.Count >= maximo)
            {
                return Resultado<PedidoDto>.Falla(
                    PedidosErrores.MuchosPedidosDeCelulares(delTelefono[^maximo].AddDays(1) - hoy));
            }
        }

        var enTienda = await ReservasDePedido.BloquearCelularesAsync(pedidos, celularIds, ct);
        var noDisponibles = celularIds.Where(id => enTienda.GetValueOrDefault(id) is not { SeVende: true }).ToList();
        if (noDisponibles.Count > 0)
        {
            return Resultado<PedidoDto>.Falla(PedidosErrores.SinCelulares(noDisponibles
                .Select(id => (id, enTienda.GetValueOrDefault(id) is { SePuedeNombrar: true } c ? c.Celular.NombreComercial : null))
                .ToList()));
        }

        var ids = carrito.Select(i => i.VarianteId).ToList();
        await pedidos.BloquearVariantesAsync(ids, ct);
        var variantes = await pedidos.ObtenerVariantesAsync(ids, ct);

        var sinStock = new List<ItemSinStockDto>();
        foreach (var item in carrito)
        {
            var enVenta = variantes.GetValueOrDefault(item.VarianteId);
            var disponible = enVenta is { SeVende: true } ? Math.Max(0, enVenta.Variante.Disponible) : 0;
            if (disponible < item.Cantidad)
            {
                sinStock.Add(new ItemSinStockDto(item.VarianteId, disponible));
            }
        }

        if (sinStock.Count > 0)
        {
            return Resultado<PedidoDto>.Falla(PedidosErrores.SinStock(sinStock));
        }

        var items = carrito
            .Select(i =>
            {
                var enVenta = variantes[i.VarianteId];
                return ItemDePedido.Crear(
                    enVenta.Variante.Id,
                    enVenta.Producto.Id,
                    enVenta.Producto.Nombre,
                    enVenta.Variante.Nombre,
                    enVenta.Variante.Precio,
                    i.Cantidad);
            })
            .ToList();
        var celulares = celularIds.Select(id => CelularDePedido.Desde(enTienda[id].Celular, enTienda[id].PortadaFotoId)).ToList();
        var total = items.Sum(i => i.Subtotal) + celulares.Sum(c => c.Precio);
        if (total != totalVisto)
        {
            return Resultado<PedidoDto>.Falla(PedidosErrores.Precios(total));
        }

        // Lo último antes de reservar: un pedido que no se llega a hacer no gasta un lugar de la conexión.
        if (celulares.Count > 0
            && topePorConexion.Tomar(ip, Math.Max(1, opciones.PedidosConCelularPorDiaPorIp)) is { } espera)
        {
            return Resultado<PedidoDto>.Falla(PedidosErrores.MuchosPedidosDeCelulares(espera));
        }

        foreach (var item in carrito)
        {
            variantes[item.VarianteId].Variante.Reservar(item.Cantidad);
            pedidos.QuitarDelCarrito(item);
        }

        foreach (var celular in celularesDelCarrito)
        {
            pedidos.QuitarDelCarrito(celular);
        }

        var ahora = reloj.GetUtcNow();
        var numero = await pedidos.ReservarNumeroAsync(ct);
        var pedido = PedidoDeTienda.Crear(
            local.LocalId,
            numero,
            cuenta,
            entrega,
            direccion,
            nota,
            items,
            ahora,
            Math.Max(1, opciones.HorasDeReserva),
            formaDePago,
            celulares);
        pedidos.Agregar(pedido);
        ReservasDePedido.ReservarCelulares(auditoria, pedido, enTienda, ahora);
        auditoria.Agregar(RegistroAuditoria.Registrar(
            local.LocalId,
            EntidadesAuditadas.Pedido,
            pedido.Id,
            AccionesAuditadas.Creado,
            null,
            ahora,
            [
                new CambioDeCampo("numero", null, pedido.Numero),
                new CambioDeCampo("cuenta_cliente", null, cuenta.Id.ToString()),
                new CambioDeCampo("entrega", null, pedido.Entrega),
                new CambioDeCampo("unidades", null, pedido.CantidadDeUnidades.ToString(CultureInfo.InvariantCulture)),
                new CambioDeCampo("total", null, pedido.Total.ToString("0.00", CultureInfo.InvariantCulture)),
            ]));
        await notificador.PedidoCreadoAsync(pedido, ahora, ct);
        await pedidos.GuardarCambiosAsync(ct);

        return Resultado<PedidoDto>.Ok(PedidoDto.Desde(pedido, datosDelLocal, ahora));
    }

    private static Resultado<PedidoDto> Falla(TipoError tipo, string codigo, string mensaje) =>
        Resultado<PedidoDto>.Falla(tipo, codigo, mensaje);
}
