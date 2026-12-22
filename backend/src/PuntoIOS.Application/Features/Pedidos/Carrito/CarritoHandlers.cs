using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Application.Features.MiCuenta;
using PuntoIOS.Application.Features.Pedidos.Puertos;
using PuntoIOS.Domain.Celulares;
using PuntoIOS.Domain.Pedidos;

namespace PuntoIOS.Application.Features.Pedidos.Carrito;

/// <summary>Una variante y su cantidad tal como llegan del pedido (sin validar).</summary>
public sealed record ItemDeCarritoPedido(Guid? VarianteId, int? Cantidad);

/// <summary>Cantidad deseada de una variante, ya normalizada.</summary>
internal readonly record struct LineaDeCarrito(Guid VarianteId, int Cantidad);

/// <summary>Arma el <see cref="CarritoDto"/> con los precios y la disponibilidad actuales, y normaliza lo que llega.</summary>
internal static class ArmadorDeCarrito
{
    /// <summary>
    /// Normaliza lo que llega del navegador sin fallar: descarta los ítems sin variante o sin cantidad y los de cantidad 0
    /// o menos (quitar), suma las variantes repetidas, recorta cada cantidad a 1–10 y se queda con las primeras 20.
    /// </summary>
    public static List<LineaDeCarrito> Normalizar(IReadOnlyList<ItemDeCarritoPedido>? items)
    {
        var orden = new List<Guid>();
        var cantidades = new Dictionary<Guid, int>();
        foreach (var item in items ?? [])
        {
            if (item?.VarianteId is not { } varianteId || varianteId == Guid.Empty || item.Cantidad is not { } cantidad
                || cantidad <= 0)
            {
                continue;
            }

            if (cantidades.TryGetValue(varianteId, out var anterior))
            {
                cantidades[varianteId] = ItemDeCarrito.Recortar((int)Math.Min((long)anterior + cantidad, int.MaxValue));
            }
            else
            {
                orden.Add(varianteId);
                cantidades[varianteId] = ItemDeCarrito.Recortar(cantidad);
            }
        }

        return orden.Take(ItemDeCarrito.MaximoItems).Select(id => new LineaDeCarrito(id, cantidades[id])).ToList();
    }

    /// <summary>Descarta los ids de celulares vacíos y los repetidos, y se queda con los primeros 20.</summary>
    public static List<Guid> NormalizarCelulares(IReadOnlyList<Guid>? celulares) =>
        (celulares ?? []).Where(id => id != Guid.Empty).Distinct().Take(ItemDeCarrito.MaximoItems).ToList();

    /// <summary><c>min(Disponible, 10)</c> si la variante se vende; 0 si no existe, no se vende o no queda nada.</summary>
    public static int CantidadMaxima(VarianteEnVenta? variante) =>
        variante is { SeVende: true }
            ? Math.Clamp(variante.Variante.Disponible, 0, ItemDeCarrito.CantidadMaxima)
            : 0;

    public static CarritoDto Armar(
        IEnumerable<LineaDeCarrito> lineas,
        IReadOnlyDictionary<Guid, VarianteEnVenta> variantes,
        IEnumerable<Guid> celularIds,
        IReadOnlyDictionary<Guid, CelularEnTienda> celulares)
    {
        var items = new List<ItemDeCarritoDto>();
        foreach (var linea in lineas)
        {
            var enVenta = variantes.GetValueOrDefault(linea.VarianteId);
            if (enVenta is null || !enVenta.EsDeTienda)
            {
                // Inexistente o repuesto (S29a): no_disponible sin datos del producto.
                items.Add(new ItemDeCarritoDto(
                    linea.VarianteId, Guid.Empty, string.Empty, string.Empty, null, 0m, linea.Cantidad, 0m, 0,
                    ProblemasDeCarrito.NoDisponible));
                continue;
            }

            var variante = enVenta.Variante;
            var producto = enVenta.Producto;
            if (!enVenta.SeVende)
            {
                items.Add(new ItemDeCarritoDto(
                    variante.Id, producto.Id, producto.Nombre, variante.Nombre, enVenta.PortadaFotoId, 0m, linea.Cantidad, 0m, 0,
                    ProblemasDeCarrito.NoDisponible));
                continue;
            }

            var maxima = CantidadMaxima(enVenta);
            if (maxima == 0)
            {
                items.Add(new ItemDeCarritoDto(
                    variante.Id, producto.Id, producto.Nombre, variante.Nombre, enVenta.PortadaFotoId, variante.Precio,
                    linea.Cantidad, 0m, 0, ProblemasDeCarrito.SinStock));
                continue;
            }

            var cantidad = Math.Min(linea.Cantidad, maxima);
            items.Add(new ItemDeCarritoDto(
                variante.Id,
                producto.Id,
                producto.Nombre,
                variante.Nombre,
                enVenta.PortadaFotoId,
                variante.Precio,
                cantidad,
                variante.Precio * cantidad,
                maxima,
                cantidad < linea.Cantidad ? ProblemasDeCarrito.CantidadReducida : null));
        }

        var iphones = celularIds.Select(id => ArmarCelular(id, celulares.GetValueOrDefault(id))).ToList();
        return new CarritoDto(
            items,
            items.Sum(i => i.Subtotal) + iphones.Sum(c => c.Precio),
            items.Any(i => i.Problema is not null) || iphones.Any(c => c.Problema is not null),
            iphones);
    }

    /// <summary>
    /// El celular con su precio si se vende. Si no, <c>no_disponible</c> con precio 0: con sus datos si estuvo en la tienda,
    /// o en blanco si es un borrador, está archivado o no existe.
    /// </summary>
    private static CelularDeCarritoDto ArmarCelular(Guid celularId, CelularEnTienda? enTienda)
    {
        if (enTienda is not { SePuedeNombrar: true })
        {
            return new CelularDeCarritoDto(
                celularId, string.Empty, string.Empty, string.Empty, null, null, 0m, ProblemasDeCarrito.NoDisponible);
        }

        var celular = enTienda.Celular;
        return new CelularDeCarritoDto(
            celular.Id,
            celular.Marca,
            celular.Modelo,
            celular.Almacenamiento,
            celular.Color,
            EstadosDeCelular.EsVisibleEnCatalogo(celular.Estado) ? enTienda.PortadaFotoId : null,
            enTienda.SeVende ? celular.PrecioVenta!.Value : 0m,
            enTienda.SeVende ? null : ProblemasDeCarrito.NoDisponible);
    }

    /// <summary>El celular estuvo en la tienda: solo esos se agregan al carrito.</summary>
    public static bool SePuedeNombrar(IReadOnlyDictionary<Guid, CelularEnTienda> celulares, Guid celularId) =>
        celulares.TryGetValue(celularId, out var enTienda) && enTienda.SePuedeNombrar;

    /// <summary>La variante existe y su producto es de la tienda (no un repuesto): solo esas se guardan en el carrito.</summary>
    public static bool EsDeTienda(IReadOnlyDictionary<Guid, VarianteEnVenta> variantes, Guid varianteId) =>
        variantes.TryGetValue(varianteId, out var enVenta) && enVenta.EsDeTienda;

    public static IEnumerable<LineaDeCarrito> Lineas(IEnumerable<ItemDeCarrito> items) =>
        items.Select(i => new LineaDeCarrito(i.VarianteId, i.Cantidad));
}

/// <summary>
/// Carrito del navegador (sin sesión, <c>POST /publico/accesorios/carrito</c>): no guarda nada, solo devuelve los precios
/// y los problemas actuales. Las variantes y los celulares que no existen vuelven como <c>no_disponible</c> (para poder
/// quitarlos). Hasta 20 líneas en total, primero las variantes.
/// </summary>
public sealed class ConsultarCarritoPublicoHandler(IPedidoRepositorio pedidos)
{
    public async Task<CarritoDto> HandleAsync(
        IReadOnlyList<ItemDeCarritoPedido>? items, IReadOnlyList<Guid>? celulares, CancellationToken ct)
    {
        var lineas = ArmadorDeCarrito.Normalizar(items);
        var celularIds = ArmadorDeCarrito.NormalizarCelulares(celulares).Take(ItemDeCarrito.MaximoItems - lineas.Count).ToList();
        var variantes = await pedidos.ObtenerVariantesAsync(lineas.Select(l => l.VarianteId), ct);
        var enTienda = await pedidos.ObtenerCelularesAsync(celularIds, ct);
        return ArmadorDeCarrito.Armar(lineas, variantes, celularIds, enTienda);
    }
}

/// <summary>Carrito guardado de la cuenta de cliente (<c>GET /mi-cuenta/carrito</c>). 404 <c>cuenta_inexistente</c>.</summary>
public sealed class ObtenerCarritoHandler(ICuentaClienteRepositorio cuentas, IPedidoRepositorio pedidos)
{
    public async Task<Resultado<CarritoDto>> HandleAsync(string uid, CancellationToken ct)
    {
        var cuenta = await cuentas.ObtenerPorFirebaseUidAsync(uid, ct);
        if (cuenta is null)
        {
            return Resultado<CarritoDto>.Falla(CuentaDelCliente.ErrorCuentaInexistente);
        }

        var items = await pedidos.ListarCarritoAsync(cuenta.Id, ct);
        var variantes = await pedidos.ObtenerVariantesAsync(items.Select(i => i.VarianteId), ct);
        var celularIds = (await pedidos.ListarCelularesDelCarritoAsync(cuenta.Id, ct)).Select(c => c.CelularId).ToList();
        var celulares = await pedidos.ObtenerCelularesAsync(celularIds, ct);
        return Resultado<CarritoDto>.Ok(
            ArmadorDeCarrito.Armar(ArmadorDeCarrito.Lineas(items), variantes, celularIds, celulares));
    }
}

/// <summary>
/// Reemplaza todo el carrito de la cuenta (<c>PUT /mi-cuenta/carrito</c>; cantidad 0 = quitar). Ignora las variantes que
/// no existen y las de repuestos, y recorta las cantidades a 1–10 y a 20 líneas, sin fallar. Corre con la cuenta bloqueada.
/// <para>
/// Celulares: null = no los toca (una página de antes no los conoce) y las variantes se reparten el lugar que dejan,
/// primero las que ya estaban; vacío = los quita. Solo se agregan los que se pueden nombrar, después de las variantes.
/// </para>
/// </summary>
public sealed class ReemplazarCarritoHandler(ICuentaClienteRepositorio cuentas, IPedidoRepositorio pedidos, TimeProvider reloj)
{
    public async Task<Resultado<CarritoDto>> HandleAsync(
        string uid, IReadOnlyList<ItemDeCarritoPedido>? items, IReadOnlyList<Guid>? celulares, CancellationToken ct)
    {
        var cuenta = await cuentas.ObtenerPorFirebaseUidAsync(uid, ct);
        if (cuenta is null)
        {
            return Resultado<CarritoDto>.Falla(CuentaDelCliente.ErrorCuentaInexistente);
        }

        var cuentaId = cuenta.Id;
        var deseadas = ArmadorDeCarrito.Normalizar(items);
        var celularesDeseados = ArmadorDeCarrito.NormalizarCelulares(celulares);
        return Resultado<CarritoDto>.Ok(await pedidos.EjecutarEnTransaccionAsync(async token =>
        {
            await pedidos.BloquearCuentaAsync(cuentaId, token);
            var variantes = await pedidos.ObtenerVariantesAsync(deseadas.Select(l => l.VarianteId), token);
            var actuales = await pedidos.ListarCarritoAsync(cuentaId, token);
            var celularesActuales = await pedidos.ListarCelularesDelCarritoAsync(cuentaId, token);

            var yaEstaban = actuales.Select(i => i.VarianteId).ToHashSet();
            var lugar = ItemDeCarrito.MaximoItems - (celulares is null ? celularesActuales.Count : 0);
            var validas = deseadas
                .Where(l => ArmadorDeCarrito.EsDeTienda(variantes, l.VarianteId))
                .OrderBy(l => yaEstaban.Contains(l.VarianteId) ? 0 : 1)
                .Take(lugar)
                .ToDictionary(l => l.VarianteId, l => l.Cantidad);

            var final = new List<LineaDeCarrito>();
            foreach (var item in actuales)
            {
                if (validas.Remove(item.VarianteId, out var cantidad))
                {
                    item.CambiarCantidad(cantidad);
                    final.Add(new LineaDeCarrito(item.VarianteId, cantidad));
                }
                else
                {
                    pedidos.QuitarDelCarrito(item);
                }
            }

            var ahora = reloj.GetUtcNow();
            foreach (var linea in deseadas.Where(l => validas.ContainsKey(l.VarianteId)))
            {
                // Un microsegundo más por línea: el carrito conserva el orden en que llegaron aunque entren juntas.
                pedidos.AgregarAlCarrito(ItemDeCarrito.Crear(cuentaId, linea.VarianteId, linea.Cantidad, ahora.AddTicks(10 * final.Count)));
                final.Add(linea);
            }

            var enTienda = await pedidos.ObtenerCelularesAsync(
                celularesActuales.Select(c => c.CelularId).Concat(celularesDeseados), token);
            var celularIds = celulares is null
                ? celularesActuales.Select(c => c.CelularId).ToList()
                : ReemplazarCelulares(
                    cuentaId, celularesActuales, celularesDeseados, enTienda, ItemDeCarrito.MaximoItems - final.Count, ahora);

            await pedidos.GuardarCambiosAsync(token);
            return ArmadorDeCarrito.Armar(final, variantes, celularIds, enTienda);
        }, ct));
    }

    /// <summary>Deja los pedidos que entran en <paramref name="lugar"/>: primero los que ya estaban y después los nuevos.</summary>
    private List<Guid> ReemplazarCelulares(
        Guid cuentaId,
        IReadOnlyList<CelularDeCarrito> actuales,
        List<Guid> deseados,
        IReadOnlyDictionary<Guid, CelularEnTienda> enTienda,
        int lugar,
        DateTimeOffset ahora)
    {
        var final = new List<Guid>();
        foreach (var celular in actuales)
        {
            if (final.Count < lugar && deseados.Contains(celular.CelularId))
            {
                final.Add(celular.CelularId);
            }
            else
            {
                pedidos.QuitarDelCarrito(celular);
            }
        }

        var yaEstaban = actuales.Select(c => c.CelularId).ToHashSet();
        var nuevos = deseados
            .Where(id => !yaEstaban.Contains(id) && ArmadorDeCarrito.SePuedeNombrar(enTienda, id))
            .Take(lugar - final.Count)
            .ToList();
        foreach (var id in nuevos)
        {
            pedidos.AgregarAlCarrito(CelularDeCarrito.Crear(cuentaId, id, ahora.AddTicks(10 * final.Count)));
            final.Add(id);
        }

        return final;
    }
}

/// <summary>
/// Suma el carrito del navegador al de la cuenta (<c>POST /mi-cuenta/carrito/fusionar</c>, al iniciar sesión): las
/// cantidades de una misma variante se suman con el tope de 10 y las variantes nuevas se agregan al final mientras no pase
/// de 20 líneas. Ignora las variantes que no existen y las de repuestos. Los celulares se unen: los guardados quedan y los
/// nuevos que se pueden nombrar entran después de las variantes, si hay lugar. Corre con la cuenta bloqueada.
/// </summary>
public sealed class FusionarCarritoHandler(ICuentaClienteRepositorio cuentas, IPedidoRepositorio pedidos, TimeProvider reloj)
{
    public async Task<Resultado<CarritoDto>> HandleAsync(
        string uid, IReadOnlyList<ItemDeCarritoPedido>? items, IReadOnlyList<Guid>? celulares, CancellationToken ct)
    {
        var cuenta = await cuentas.ObtenerPorFirebaseUidAsync(uid, ct);
        if (cuenta is null)
        {
            return Resultado<CarritoDto>.Falla(CuentaDelCliente.ErrorCuentaInexistente);
        }

        var cuentaId = cuenta.Id;
        var entrantes = ArmadorDeCarrito.Normalizar(items);
        var celularesEntrantes = ArmadorDeCarrito.NormalizarCelulares(celulares);
        return Resultado<CarritoDto>.Ok(await pedidos.EjecutarEnTransaccionAsync(async token =>
        {
            await pedidos.BloquearCuentaAsync(cuentaId, token);
            var actuales = await pedidos.ListarCarritoAsync(cuentaId, token);
            var variantes = await pedidos.ObtenerVariantesAsync(
                actuales.Select(i => i.VarianteId).Concat(entrantes.Select(l => l.VarianteId)), token);

            var celularIds = (await pedidos.ListarCelularesDelCarritoAsync(cuentaId, token)).Select(c => c.CelularId).ToList();
            var enTienda = await pedidos.ObtenerCelularesAsync(celularIds.Concat(celularesEntrantes), token);

            var porVariante = actuales.ToDictionary(i => i.VarianteId);
            var cantidadDeLineas = actuales.Count + celularIds.Count;
            var ahora = reloj.GetUtcNow();
            var nuevos = new List<LineaDeCarrito>();
            foreach (var linea in entrantes.Where(l => ArmadorDeCarrito.EsDeTienda(variantes, l.VarianteId)))
            {
                if (porVariante.TryGetValue(linea.VarianteId, out var existente))
                {
                    existente.CambiarCantidad(ItemDeCarrito.Recortar(existente.Cantidad + linea.Cantidad));
                }
                else if (cantidadDeLineas < ItemDeCarrito.MaximoItems)
                {
                    pedidos.AgregarAlCarrito(ItemDeCarrito.Crear(cuentaId, linea.VarianteId, linea.Cantidad, ahora.AddTicks(10 * nuevos.Count)));
                    nuevos.Add(linea);
                    cantidadDeLineas++;
                }
            }

            var celularesNuevos = celularesEntrantes
                .Where(id => !celularIds.Contains(id) && ArmadorDeCarrito.SePuedeNombrar(enTienda, id))
                .Take(ItemDeCarrito.MaximoItems - cantidadDeLineas)
                .ToList();
            foreach (var id in celularesNuevos)
            {
                pedidos.AgregarAlCarrito(CelularDeCarrito.Crear(cuentaId, id, ahora.AddTicks(10 * celularIds.Count)));
                celularIds.Add(id);
            }

            await pedidos.GuardarCambiosAsync(token);
            return ArmadorDeCarrito.Armar(ArmadorDeCarrito.Lineas(actuales).Concat(nuevos), variantes, celularIds, enTienda);
        }, ct));
    }
}
