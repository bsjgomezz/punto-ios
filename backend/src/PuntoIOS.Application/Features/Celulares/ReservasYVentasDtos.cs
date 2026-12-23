using PuntoIOS.Application.Features.Celulares.Puertos;
using PuntoIOS.Domain.Celulares;

namespace PuntoIOS.Application.Features.Celulares;

/// <summary>Ajustes de las reservas del local: porcentaje de seña sugerido (0 a 100) y horas por defecto (1 a 720).</summary>
public sealed record AjustesDeReservasDto(int PorcentajeSena, int HorasDeReserva);

/// <summary>Cliente de una reserva o una venta: nombre y apellido juntos y teléfono (para WhatsApp).</summary>
public sealed record ClienteDeCelularDto(Guid Id, string Nombre, string Telefono)
{
    /// <summary>Si la ficha ya no se encuentra (no debería pasar: FK restrict), devuelve el id con nombre y teléfono vacíos.</summary>
    public static ClienteDeCelularDto Desde(Guid id, IReadOnlyDictionary<Guid, ClienteDeCelular> clientes) =>
        clientes.TryGetValue(id, out var c) ? new(c.Id, c.Nombre, c.Telefono) : new(id, string.Empty, string.Empty);
}

/// <summary>Pedido de la tienda que tiene reservado o que vendió el celular: el id y el número ("PED-000012").</summary>
public sealed record PedidoDelCelularDto(Guid Id, string Numero)
{
    /// <summary>Null sin pedido. Si el pedido ya no se encuentra (no debería pasar: FK restrict), va sin número.</summary>
    public static PedidoDelCelularDto? Desde(Guid? pedidoId, IReadOnlyDictionary<Guid, string> numeros) =>
        pedidoId is { } id ? new(id, numeros.GetValueOrDefault(id, string.Empty)) : null;
}

/// <summary>
/// Reserva de un celular (Fase 9). Montos en pesos. <c>Estado</c>: activa, convertida, vencida o cancelada.
/// <c>DestinoSena</c>: pendiente, por_decidir, devuelta, retenida o aplicada. <c>MotivoCancelacion</c>: solo si la canceló
/// el personal.
/// </summary>
public sealed record ReservaDto(
    Guid Id,
    ClienteDeCelularDto Cliente,
    decimal PrecioAcordado,
    decimal MontoSena,
    string MetodoPagoSena,
    DateTimeOffset CreadaEn,
    DateTimeOffset VenceEn,
    string Estado,
    string DestinoSena,
    string? Nota,
    string? MotivoCancelacion)
{
    public static ReservaDto Desde(ReservaDeCelular r, IReadOnlyDictionary<Guid, ClienteDeCelular> clientes) =>
        new(
            r.Id,
            ClienteDeCelularDto.Desde(r.ClienteId, clientes),
            r.PrecioAcordado,
            r.MontoSena,
            r.MetodoPagoSena,
            r.CreadaEn,
            r.VenceEn,
            r.Estado,
            r.DestinoSena,
            r.Nota,
            r.MotivoCancelacion);
}

/// <summary>
/// Venta de un celular (Fase 9). Montos en pesos. <c>Cliente</c>: null = consumidor final. <c>Saldo</c> = precio final −
/// seña aplicada (lo cobrado al vender). <c>GarantiaVenceEn</c>: último día de garantía (null sin garantía).
/// <c>CostoTotal</c> y <c>Ganancia</c>: copia del momento de la venta o de cuando se recalculó, solo con celulares.ver_costos (si
/// no, null; también null mientras la venta no tenga costo). <c>Pedido</c>: el pedido de la tienda que lo vendió (se cobró en el
/// pedido), o null en una venta a mano. <c>VentaMostradorId</c>: la venta de mostrador que lo llevó (se cobró en ella), o null.
/// </summary>
public sealed record VentaDto(
    Guid Id,
    ClienteDeCelularDto? Cliente,
    decimal PrecioFinal,
    decimal SenaAplicada,
    decimal Saldo,
    string? MetodoPagoSaldo,
    string Garantia,
    DateOnly? GarantiaVenceEn,
    DateTimeOffset VendidaEn,
    decimal? CostoTotal,
    decimal? Ganancia,
    PedidoDelCelularDto? Pedido,
    Guid? VentaMostradorId)
{
    public static VentaDto Desde(
        VentaDeCelular v,
        IReadOnlyDictionary<Guid, ClienteDeCelular> clientes,
        IReadOnlyDictionary<Guid, string> numerosDePedido,
        bool verCostos) =>
        new(
            v.Id,
            v.ClienteId is { } clienteId ? ClienteDeCelularDto.Desde(clienteId, clientes) : null,
            v.PrecioFinal,
            v.SenaAplicada,
            v.Saldo,
            v.MetodoPagoSaldo,
            v.Garantia,
            v.GarantiaVenceEn,
            v.VendidaEn,
            verCostos ? v.CostoTotalSnapshot : null,
            verCostos ? v.GananciaSnapshot : null,
            PedidoDelCelularDto.Desde(v.PedidoId, numerosDePedido),
            v.VentaMostradorId);
}

/// <summary>Fila del listado de reservas: la reserva más los datos del equipo (sin IMEI ni costos).</summary>
public sealed record ReservaResumenDto(
    Guid Id,
    Guid CelularId,
    string Marca,
    string Modelo,
    string Almacenamiento,
    string? Color,
    ClienteDeCelularDto Cliente,
    decimal PrecioAcordado,
    decimal MontoSena,
    string MetodoPagoSena,
    DateTimeOffset CreadaEn,
    DateTimeOffset VenceEn,
    string Estado,
    string DestinoSena,
    string? Nota,
    string? MotivoCancelacion)
{
    public static ReservaResumenDto Desde(ReservaConCelular fila, IReadOnlyDictionary<Guid, ClienteDeCelular> clientes)
    {
        var (r, c) = (fila.Reserva, fila.Celular);
        return new(
            r.Id,
            c.Id,
            c.Marca,
            c.Modelo,
            c.Almacenamiento,
            c.Color,
            ClienteDeCelularDto.Desde(r.ClienteId, clientes),
            r.PrecioAcordado,
            r.MontoSena,
            r.MetodoPagoSena,
            r.CreadaEn,
            r.VenceEn,
            r.Estado,
            r.DestinoSena,
            r.Nota,
            r.MotivoCancelacion);
    }
}

/// <summary>
/// Fila del listado de ventas: la venta más los datos del equipo. Costo y ganancia, solo con celulares.ver_costos.
/// <c>Pedido</c> y <c>VentaMostradorId</c>: igual que en <see cref="VentaDto"/>; con alguno de los dos, el importe ya está en
/// el pedido o en la venta de mostrador.
/// </summary>
public sealed record VentaResumenDto(
    Guid Id,
    Guid CelularId,
    string Marca,
    string Modelo,
    string Almacenamiento,
    string? Color,
    ClienteDeCelularDto? Cliente,
    decimal PrecioFinal,
    decimal SenaAplicada,
    decimal Saldo,
    string? MetodoPagoSaldo,
    string Garantia,
    DateOnly? GarantiaVenceEn,
    DateTimeOffset VendidaEn,
    decimal? CostoTotal,
    decimal? Ganancia,
    PedidoDelCelularDto? Pedido,
    Guid? VentaMostradorId)
{
    public static VentaResumenDto Desde(
        VentaConCelular fila,
        IReadOnlyDictionary<Guid, ClienteDeCelular> clientes,
        IReadOnlyDictionary<Guid, string> numerosDePedido,
        bool verCostos)
    {
        var (v, c) = (fila.Venta, fila.Celular);
        return new(
            v.Id,
            c.Id,
            c.Marca,
            c.Modelo,
            c.Almacenamiento,
            c.Color,
            v.ClienteId is { } clienteId ? ClienteDeCelularDto.Desde(clienteId, clientes) : null,
            v.PrecioFinal,
            v.SenaAplicada,
            v.Saldo,
            v.MetodoPagoSaldo,
            v.Garantia,
            v.GarantiaVenceEn,
            v.VendidaEn,
            verCostos ? v.CostoTotalSnapshot : null,
            verCostos ? v.GananciaSnapshot : null,
            PedidoDelCelularDto.Desde(v.PedidoId, numerosDePedido),
            v.VentaMostradorId);
    }
}
