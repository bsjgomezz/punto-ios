using System.Globalization;
using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Operaciones;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Accesorios.Stock;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Celulares.Puertos;
using PuntoIOS.Application.Features.Celulares.Reservas;
using PuntoIOS.Application.Features.Celulares.Ventas;
using PuntoIOS.Application.Features.Clientes.Puertos;
using PuntoIOS.Application.Features.Finanzas;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Application.Features.Mostrador.Puertos;
using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Celulares;
using PuntoIOS.Domain.Finanzas;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Mostrador;
using PuntoIOS.Domain.Operaciones;

namespace PuntoIOS.Application.Features.Mostrador.RegistrarVenta;

/// <param name="OperacionId">Id del envío que puso la pantalla (opcional): repetirlo no registra de nuevo (<see cref="OperacionesUnicas"/>).</param>
public sealed record RegistrarVentaDeMostradorCommand(
    IReadOnlyList<ItemDeVentaPedido>? Items,
    string? MetodoPago,
    Guid? ClienteId,
    string? Nota,
    IReadOnlyList<CelularDeVentaPedido>? Celulares = null,
    Guid? OperacionId = null);

/// <summary>
/// Registra una venta de mostrador (S30b) de accesorios y celulares en UNA transacción, todo o nada: con los celulares y
/// después las variantes bloqueados <c>FOR NO KEY UPDATE</c> (cada grupo por id), por cada accesorio registra un movimiento
/// <c>venta</c> (motivo "Venta V-000045"). Vende solo lo disponible
/// (<c>StockActual − StockReservado</c>): lo reservado por pedidos web o reparaciones no se toca (409
/// <c>sin_stock_suficiente</c> con <c>items</c>). Precio por unidad: el de lista o uno menor con
/// ventas_mostrador.descuento (403 <c>sin_permiso_descuento</c>; 400 <c>precio_invalido</c> si es mayor, cero o con más de
/// 2 decimales). Validaciones: 1–50 renglones entre accesorios y celulares (400 <c>items_invalidos</c>) sin repetir variante (400
/// <c>variantes_repetidas</c>), cantidad 1–999 (400 <c>cantidad_invalida</c>), método de pago del catálogo (400
/// <c>metodo_pago_invalido</c>), nota hasta 300 (400 <c>nota_invalida</c>), cliente opcional existente y no anulado (400
/// <c>cliente_inexistente</c>), variante del local (400 <c>variante_inexistente</c>), activa y de un producto no archivado
/// (409 <c>variante_no_disponible</c>) que no sea un repuesto (409 <c>repuesto_no_se_vende</c>).
/// Cada línea guarda una copia del costo de la variante al vender (costo promedio
/// del inventario; null si no tiene), que el resumen financiero usa como costo de lo vendido. Audita la venta y el
/// movimiento de cada producto; avisa stock bajo si cruza el mínimo.
/// <para>
/// Llevar celulares pide además celulares.vender (403 <c>sin_permiso_celulares</c>). Cada uno va una sola vez (400
/// <c>celulares_repetidos</c>), con su garantía (400 <c>garantia_invalida</c>) y al precio de lista, u otro con precios.definir (403
/// <c>precio_no_permitido</c>; 400 <c>precio_invalido</c>), y tiene que estar disponible y con precio: si no, 409 <c>celulares_no_disponibles</c> con todos los
/// que fallan en <c>celulares</c>. Se vende con su <see cref="VentaDeCelular"/> (garantía, costo y ganancia copiados, auditado
/// como <c>vendido</c> sin costos), que no escribe en el libro: el único ingreso es el de esta venta, por el total.
/// </para>
/// </summary>
public sealed class RegistrarVentaDeMostradorHandler(
    OperacionesUnicas operaciones,
    IVentaDeMostradorRepositorio ventas,
    IClienteRepositorio clientes,
    IAuditoriaRepositorio auditoria,
    NotificadorDeStockBajo notificador,
    IDirectorioDeUsuarios directorio,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj,
    RegistradorDeMovimientosDeDinero movimientos,
    ICelularRepositorio celulares)
{
    public async Task<Resultado<VentaDeMostradorDto>> HandleAsync(RegistrarVentaDeMostradorCommand comando, CancellationToken ct)
    {
        if (comando.Celulares is { Count: > 0 } && !Puede(Permisos.CelularesVender))
        {
            return Resultado<VentaDeMostradorDto>.Falla(ErroresDeMostrador.SinPermisoCelulares());
        }

        if (Validar(comando) is { } error)
        {
            return Resultado<VentaDeMostradorDto>.Falla(error);
        }

        var items = (comando.Items ?? [])
            .Select(i => (VarianteId: i.VarianteId!.Value, Cantidad: i.Cantidad!.Value, i.PrecioUnitario))
            .ToList();
        var pedidos = (comando.Celulares ?? [])
            .Select(c => (CelularId: c.CelularId!.Value, c.Precio, Garantia: c.Garantia!))
            .ToList();
        return await ventas.EjecutarEnTransaccionAsync(
            transaccion => operaciones.EjecutarAsync(
                comando.OperacionId,
                TiposDeOperacion.VentaMostrador,
                comando with { OperacionId = null },
                venta => venta.Id,
                RecuperarAsync,
                token => RegistrarAsync(comando, items, pedidos, token),
                transaccion),
            ct);
    }

    /// <summary>La venta que ya se registró con ese id de operación.</summary>
    private async Task<Resultado<VentaDeMostradorDto>> RecuperarAsync(Guid id, CancellationToken ct) =>
        Resultado<VentaDeMostradorDto>.Ok(
            await FichaDeVenta.ArmarAsync((await ventas.ObtenerPorIdAsync(id, ct))!, ventas, directorio, clientes, ct));

    private bool Puede(string permiso) => usuarioActual.GetCurrentUser()?.Permisos?.Contains(permiso) == true;

    private async Task<Resultado<VentaDeMostradorDto>> RegistrarAsync(
        RegistrarVentaDeMostradorCommand comando,
        List<(Guid VarianteId, int Cantidad, decimal? PrecioUnitario)> items,
        List<(Guid CelularId, decimal? Precio, string Garantia)> pedidos,
        CancellationToken ct)
    {
        if (comando.ClienteId is { } clienteId
            && await clientes.ObtenerPorIdAsync(clienteId, ct) is not { EstaAnulada: false })
        {
            return Resultado<VentaDeMostradorDto>.Falla(ErroresDeMostrador.ClienteInexistente());
        }

        // Los celulares se bloquean antes que las variantes y todo se lee después de bloquear.
        var celularIds = pedidos.Select(p => p.CelularId).ToList();
        await ventas.BloquearCelularesAsync(celularIds, ct);
        var enVenta = await ventas.ObtenerCelularesAsync(celularIds, ct);
        var noDisponibles = celularIds
            .Where(id => enVenta.GetValueOrDefault(id) is not { SeVendeEnMostrador: true })
            .Select(id => new CelularConProblemaDto(id, enVenta.GetValueOrDefault(id)?.NombreComercial ?? "Un celular que no existe"))
            .ToList();
        if (noDisponibles.Count > 0)
        {
            return Resultado<VentaDeMostradorDto>.Falla(ErroresDeMostrador.CelularesNoDisponibles(noDisponibles));
        }

        foreach (var pedido in pedidos)
        {
            if (ReglaDePrecios.Exigir(
                    usuarioActual, pedido.Precio, enVenta[pedido.CelularId].PrecioVenta, ("celularId", pedido.CelularId)) is { } sinPermiso)
            {
                return Resultado<VentaDeMostradorDto>.Falla(sinPermiso);
            }
        }

        var ids = items.Select(i => i.VarianteId).ToList();
        await ventas.BloquearVariantesAsync(ids, ct);
        var variantes = await ventas.ObtenerVariantesAsync(ids, ct);

        var puedeDescontar = Puede(Permisos.VentasMostradorDescuento);
        var faltantes = new List<ItemSinStockDto>();
        var lineas = new List<ItemDeVentaDeMostrador>();
        foreach (var item in items)
        {
            if (!variantes.TryGetValue(item.VarianteId, out var enStock))
            {
                return Resultado<VentaDeMostradorDto>.Falla(ErroresDeMostrador.VarianteInexistente(item.VarianteId));
            }

            var (variante, producto) = enStock;
            if (producto.Tipo == TiposDeAccesorio.Repuesto)
            {
                return Resultado<VentaDeMostradorDto>.Falla(ErroresDeMostrador.RepuestoNoSeVende(item.VarianteId, producto.Nombre));
            }

            if (!variante.Activa || producto.Estado == EstadosDeProducto.Archivado)
            {
                return Resultado<VentaDeMostradorDto>.Falla(ErroresDeMostrador.VarianteNoDisponible(item.VarianteId));
            }

            var precio = item.PrecioUnitario ?? variante.Precio;
            if (!VentaDeMostrador.PrecioUnitarioEsValido(precio, variante.Precio))
            {
                return Resultado<VentaDeMostradorDto>.Falla(ErroresDeMostrador.PrecioInvalido(item.VarianteId));
            }

            if (precio < variante.Precio && !puedeDescontar)
            {
                return Resultado<VentaDeMostradorDto>.Falla(ErroresDeMostrador.SinPermisoDescuento());
            }

            if (variante.Disponible < item.Cantidad)
            {
                faltantes.Add(new ItemSinStockDto(
                    variante.Id, producto.Nombre, variante.Nombre, item.Cantidad, Math.Max(variante.Disponible, 0)));
                continue;
            }

            // El costo (promedio del inventario) se copia en la línea: es el costo de lo vendido del resumen (ADR-0002).
            lineas.Add(ItemDeVentaDeMostrador.Crear(
                variante.Id, producto.Id, producto.Nombre, variante.Nombre, variante.Sku, producto.Tipo, item.Cantidad,
                variante.Precio, precio, variante.Costo));
        }

        if (faltantes.Count > 0)
        {
            return Resultado<VentaDeMostradorDto>.Falla(ErroresDeMostrador.SinStockSuficiente(faltantes));
        }

        lineas.AddRange(pedidos.Select(p =>
            ItemDeVentaDeMostrador.DeCelular(enVenta[p.CelularId], p.Precio ?? enVenta[p.CelularId].PrecioVenta!.Value)));

        var ahora = reloj.GetUtcNow();
        var usuarioId = usuarioActual.GetCurrentUser()?.UsuarioId;
        var numero = VentaDeMostrador.NumeroGenerado(await ventas.ReservarNumeroAsync(ct));
        var venta = VentaDeMostrador.Registrar(
            local.LocalId, numero, lineas, comando.MetodoPago!, comando.ClienteId, comando.Nota, usuarioId, ahora);
        ventas.Agregar(venta);

        var motivo = venta.MotivoDeMovimiento();
        foreach (var linea in venta.Accesorios)
        {
            var (variante, producto) = variantes[linea.VarianteId!.Value];
            var stockAntes = variante.StockActual;
            var registrado = variante.RegistrarMovimiento(
                TiposDeMovimientoDeStock.Venta, linea.Cantidad, motivo, null, usuarioId, ahora);
            ventas.AgregarMovimiento(registrado.Movimiento);
            auditoria.Agregar(RegistroAuditoria.Registrar(
                local.LocalId,
                EntidadesAuditadas.Producto,
                producto.Id,
                AccionesAuditadas.StockMovido,
                usuarioId,
                ahora,
                [
                    new CambioDeCampo("variante", null, variante.Id.ToString()),
                    new CambioDeCampo("movimiento", null, TiposDeMovimientoDeStock.Venta),
                    new CambioDeCampo("cantidad", null, Entero(linea.Cantidad)),
                    new CambioDeCampo("stock", Entero(stockAntes), Entero(variante.StockActual)),
                    new CambioDeCampo("venta", null, venta.Numero),
                ]));

            if (registrado.AvisarStockBajo)
            {
                await notificador.StockBajoAsync(producto, variante, ahora, ct);
            }
        }

        foreach (var pedido in pedidos)
        {
            await VenderCelularAsync(venta, enVenta[pedido.CelularId], pedido.Precio, pedido.Garantia, usuarioId, ahora, ct);
        }

        auditoria.Agregar(RegistroAuditoria.Registrar(
            local.LocalId,
            EntidadesAuditadas.VentaMostrador,
            venta.Id,
            AccionesAuditadas.Creado,
            usuarioId,
            ahora,
            [
                new CambioDeCampo("numero", null, venta.Numero),
                new CambioDeCampo("items", null, Entero(venta.Items.Count)),
                new CambioDeCampo("celulares", null, Entero(pedidos.Count)),
                new CambioDeCampo("unidades", null, Entero(venta.CantidadDeUnidades)),
                new CambioDeCampo("total", null, VarianteDeProducto.FormatearMonto(venta.Total)),
                new CambioDeCampo("metodo_pago", null, venta.MetodoPago),
                new CambioDeCampo("cliente", null, venta.ClienteId?.ToString()),
                new CambioDeCampo("descuento", null, venta.TieneDescuento ? "si" : "no"),
            ]));

        // El cobro entra al libro de dinero en la misma transacción (S31); total cero no mueve plata. Es el único ingreso:
        // incluye los celulares, cuyas ventas no escriben en el libro.
        var errorMovimiento = await movimientos.RegistrarIngresoPorMetodoPagoAsync(
            venta.MetodoPago,
            venta.Total,
            CategoriasDeMovimientoDeDinero.VentaMostrador,
            OrigenesDeMovimientoDeDinero.Mostrador,
            venta.Id,
            $"Venta mostrador {venta.Numero}",
            usuarioId,
            ahora,
            ct);
        if (errorMovimiento is not null)
        {
            return Resultado<VentaDeMostradorDto>.Falla(errorMovimiento);
        }

        await ventas.GuardarCambiosAsync(ct);

        return Resultado<VentaDeMostradorDto>.Ok(await FichaDeVenta.ArmarAsync(venta, ventas, directorio, clientes, ct));
    }

    /// <summary>La venta de un celular de esta venta (ya bloqueado y revisado). La auditoría no lleva costos.</summary>
    private async Task VenderCelularAsync(
        VentaDeMostrador venta,
        CelularEnVenta celular,
        decimal? precio,
        string garantia,
        Guid? usuarioId,
        DateTimeOffset ahora,
        CancellationToken ct)
    {
        var estadoAnterior = celular.Estado;
        var ventaDelCelular = VentaDeCelular.VenderEnMostrador(
            celular,
            venta.Id,
            venta.ClienteId,
            precio ?? celular.PrecioVenta!.Value,
            venta.MetodoPago,
            garantia,
            await CostoDeVenta.CalcularAsync(celulares, celular, ct),
            usuarioId,
            ahora);
        celulares.AgregarVenta(ventaDelCelular);
        auditoria.Agregar(AuditoriaDeReservas.Registrar(celular, AccionesAuditadas.Vendido, usuarioId, ahora,
        [
            new CambioDeCampo("venta", null, ventaDelCelular.Id.ToString()),
            new CambioDeCampo("venta_mostrador", null, venta.Numero),
            new CambioDeCampo("cliente", null, ventaDelCelular.ClienteId?.ToString()),
            new CambioDeCampo("precio_final", null, CelularEnVenta.FormatearMonto(ventaDelCelular.PrecioFinal)),
            new CambioDeCampo("garantia", null, ventaDelCelular.Garantia),
            new CambioDeCampo("estado", estadoAnterior, celular.Estado),
        ]));
    }

    private static Error? Validar(RegistrarVentaDeMostradorCommand comando)
    {
        var items = comando.Items ?? [];
        var celulares = comando.Celulares ?? [];
        if (items.Count + celulares.Count is < VentaDeMostrador.MinimoItems or > VentaDeMostrador.MaximoItems)
        {
            return ErroresDeMostrador.Invalido(
                "items_invalidos",
                $"Una venta lleva de {VentaDeMostrador.MinimoItems} a {VentaDeMostrador.MaximoItems} ítems.");
        }

        foreach (var item in items)
        {
            if (item is null || item.VarianteId is not { } varianteId || varianteId == Guid.Empty)
            {
                return ErroresDeMostrador.Invalido("variante_obligatoria", "Elegí el producto de cada ítem.");
            }

            if (item.Cantidad is not { } cantidad || !VentaDeMostrador.CantidadEsValida(cantidad))
            {
                return ErroresDeMostrador.Invalido(
                    "cantidad_invalida",
                    $"La cantidad de cada ítem va de {VentaDeMostrador.CantidadMinimaPorItem} a {VentaDeMostrador.CantidadMaximaPorItem}.");
            }
        }

        if (items.Select(i => i.VarianteId).Distinct().Count() != items.Count)
        {
            return ErroresDeMostrador.Invalido("variantes_repetidas", "Cada producto va una sola vez: sumá las cantidades.");
        }

        foreach (var celular in celulares)
        {
            if (celular?.CelularId is not { } celularId || celularId == Guid.Empty)
            {
                return ErroresDeMostrador.Invalido("celular_obligatorio", "Elegí el celular de cada renglón.");
            }

            if (!VentaDeCelular.GarantiaEsValida(celular.Garantia))
            {
                return ErroresDeMostrador.GarantiaInvalida(celularId);
            }

            if (celular.Precio is { } precio && !VentaDeCelular.PrecioFinalEsValido(precio))
            {
                return ErroresDeMostrador.PrecioDeCelularInvalido(celularId);
            }
        }

        if (celulares.Select(c => c.CelularId).Distinct().Count() != celulares.Count)
        {
            return ErroresDeMostrador.Invalido("celulares_repetidos", "Cada celular va una sola vez.");
        }

        if (!VentaDeMostrador.MetodoDePagoEsValido(comando.MetodoPago))
        {
            return ErroresDeMostrador.Invalido("metodo_pago_invalido", "Elegí el método de pago.");
        }

        if (!VentaDeMostrador.NotaEsValida(comando.Nota))
        {
            return ErroresDeMostrador.Invalido("nota_invalida", $"La nota admite hasta {VentaDeMostrador.LargoMaximoNota} caracteres.");
        }

        return null;
    }

    private static string Entero(int valor) => valor.ToString(CultureInfo.InvariantCulture);
}
