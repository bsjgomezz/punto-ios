using PuntoIOS.Application.Common.Results;
using PuntoIOS.Domain.Celulares;
using PuntoIOS.Domain.Locales;

namespace PuntoIOS.Application.Features.Celulares;

/// <summary>Errores de las reservas y ventas de celulares (Fase 9). El código viaja en <c>codigo</c> del ProblemDetails.</summary>
public static class ReservasYVentasErrores
{
    public const string CelularNoDisponible = "celular_no_disponible";
    public const string SinPrecio = "sin_precio";
    public const string SenaInvalida = "sena_invalida";
    public const string VencimientoInvalido = "vencimiento_invalido";
    public const string ReservaInexistente = "reserva_inexistente";
    public const string ReservaNoActiva = "reserva_no_activa";
    public const string ReservaActiva = "reserva_activa";
    public const string SenaYaDecidida = "sena_ya_decidida";
    public const string DestinoInvalido = "destino_invalido";
    public const string PrecioMenorQueSena = "precio_menor_que_sena";
    public const string PrecioInvalido = "precio_invalido";
    public const string MetodoPagoRequerido = "metodo_pago_requerido";
    public const string GarantiaInvalida = "garantia_invalida";
    public const string ClienteRequerido = "cliente_requerido";
    public const string MotivoRequerido = "motivo_requerido";
    public const string MotivoInvalido = "motivo_invalido";
    public const string NotaInvalida = "nota_invalida";
    public const string UsarReserva = "usar_reserva";
    public const string UsarVenta = "usar_venta";
    public const string ReservadoPorPedido = "reservado_por_pedido";
    public const string PorcentajeSenaInvalido = "porcentaje_sena_invalido";
    public const string HorasDeReservaInvalidas = "horas_de_reserva_invalidas";
    public const string EstadoInvalido = "estado_invalido";
    public const string RangoInvalido = "rango_invalido";
    public const string SinVenta = "sin_venta";
    public const string GananciaYaCalculada = "ganancia_ya_calculada";
    public const string CostoSinCargar = "costo_sin_cargar";
    public const string CostoCambio = "costo_cambio";

    internal static Error NoDisponible(string estado) =>
        new(
            TipoError.Conflicto,
            CelularNoDisponible,
            $"El celular está \"{CelularValidacion.NombreDeEstado(estado)}\": no se puede reservar ni vender.");

    /// <summary>Lo reservó un pedido de la tienda: a mano no se toca. Lleva <c>pedidoId</c> y <c>pedidoNumero</c>.</summary>
    internal static Error DeUnPedido(PedidoDelCelularDto pedido) =>
        new(
            TipoError.Conflicto,
            ReservadoPorPedido,
            $"Está reservado por el pedido {pedido.Numero}: entregalo o cancelalo desde ese pedido.",
            new Dictionary<string, object?> { ["pedidoId"] = pedido.Id, ["pedidoNumero"] = pedido.Numero });

    internal static Error Precio() =>
        new(TipoError.Conflicto, SinPrecio, "Cargá el precio de venta del celular antes de reservarlo o venderlo.");

    internal static Error Sena() =>
        new(
            TipoError.Validacion,
            SenaInvalida,
            "La seña tiene que ser mayor a cero, admite hasta 2 decimales, no puede superar el precio y lleva un método de pago válido.");

    internal static Error Vencimiento() =>
        new(
            TipoError.Validacion,
            VencimientoInvalido,
            "El vencimiento tiene que ser una fecha futura y como mucho a 30 días de creada la reserva.");

    internal static Error Inexistente() => new(TipoError.NoEncontrado, ReservaInexistente, "La reserva no existe.");

    internal static Error NoActiva() =>
        new(TipoError.Conflicto, ReservaNoActiva, "El celular no tiene una reserva activa.");

    internal static Error SigueActiva() =>
        new(TipoError.Conflicto, ReservaActiva, "La reserva sigue activa: la seña se decide cuando vence o se cancela.");

    internal static Error YaDecidida(string destino) =>
        new(
            TipoError.Conflicto,
            SenaYaDecidida,
            $"La seña de esta reserva ya quedó \"{DestinosDeSena.Catalogo.GetValueOrDefault(destino, destino).ToLowerInvariant()}\".");

    internal static Error Destino() =>
        new(TipoError.Validacion, DestinoInvalido, "Elegí qué pasó con la seña: devuelta o retenida.");

    internal static Error MenorQueSena(decimal sena) =>
        new(
            TipoError.Validacion,
            PrecioMenorQueSena,
            "El precio final no puede ser menor que la seña ya cobrada.",
            new Dictionary<string, object?> { ["senaAplicada"] = sena });

    internal static Error PrecioFinal() =>
        new(
            TipoError.Validacion,
            PrecioInvalido,
            "El precio final tiene que ser mayor a cero, admite hasta 2 decimales y no puede superar 99.999.999,99.");

    internal static Error MetodoDePago() =>
        new(TipoError.Validacion, MetodoPagoRequerido, "Elegí un método de pago válido para cobrar el saldo.");

    internal static Error Garantia() =>
        new(TipoError.Validacion, GarantiaInvalida, "Elegí la garantía: sin garantía, 15, 30, 45 o 60 días.");

    internal static Error Cliente() => new(TipoError.Validacion, ClienteRequerido, "Elegí el cliente que reserva.");

    internal static Error FaltaMotivo() =>
        new(TipoError.Validacion, MotivoRequerido, "Escribí el motivo de la cancelación.");

    internal static Error Motivo() =>
        new(
            TipoError.Validacion,
            MotivoInvalido,
            $"El motivo tiene que tener entre {ReservaDeCelular.LargoMinimoMotivo} y {ReservaDeCelular.LargoMaximoMotivo} caracteres.");

    internal static Error Nota() =>
        new(TipoError.Validacion, NotaInvalida, $"La nota admite hasta {ReservaDeCelular.LargoMaximoNota} caracteres.");

    internal static Error FaltaLaVenta() =>
        new(TipoError.Conflicto, SinVenta, "El celular no está vendido: no hay una ganancia para recalcular.");

    /// <summary>La venta ya tiene costo: queda fija.</summary>
    internal static Error YaCalculada() =>
        new(TipoError.Conflicto, GananciaYaCalculada, "La ganancia de esta venta ya está calculada: no se puede cambiar.");

    internal static Error FaltaElCosto() =>
        new(TipoError.Conflicto, CostoSinCargar, "Cargá el costo de compra antes de recalcular la ganancia.");

    internal static Error FaltaElCostoPorPagar() =>
        new(TipoError.Conflicto, CostoSinCargar, "Cargá primero cuánto costó el equipo.");

    /// <summary>El costo ya no es el que vio la persona al confirmar.</summary>
    internal static Error CostoDistinto() =>
        new(TipoError.Conflicto, CostoCambio, "El costo cambió mientras tanto: revisá la cuenta y volvé a confirmar.");

    /// <summary>El cambio de estado manual no lleva a reservado ni saca de reservado: eso es con la reserva.</summary>
    internal static Error UsarLaReserva() =>
        new(
            TipoError.Conflicto,
            UsarReserva,
            "El estado \"Reservado\" se maneja con la reserva: reservá, cancelá la reserva o vendé el celular.");

    /// <summary>El cambio de estado manual no lleva a vendido ni saca de vendido: eso es con la venta.</summary>
    internal static Error UsarLaVenta() =>
        new(TipoError.Conflicto, UsarVenta, "El estado \"Vendido\" se maneja con la venta del celular.");

    /// <summary>Clave de <c>errors</c> (estilo ValidationProblem) para el porcentaje de seña de los ajustes.</summary>
    public const string CampoPorcentajeSena = "porcentajeSena";

    /// <summary>Clave de <c>errors</c> (estilo ValidationProblem) para las horas de reserva de los ajustes.</summary>
    public const string CampoHorasDeReserva = "horasDeReserva";

    public static readonly string MensajePorcentaje =
        $"El porcentaje de seña va de {Local.PorcentajeSenaMinimo} a {Local.PorcentajeSenaMaximo}.";

    public static readonly string MensajeHoras =
        $"La reserva dura de {Local.HorasDeReservaMinimas} a {Local.HorasDeReservaMaximas} horas.";

    /// <summary>
    /// 400 de los ajustes "por campo": <c>codigo</c> es el del primer campo inválido (<c>porcentaje_sena_invalido</c> o
    /// <c>horas_de_reserva_invalidas</c>) y <c>errors</c> lleva cada campo inválido con su mensaje, como un
    /// ValidationProblem (<c>{ "porcentajeSena": ["…"], "horasDeReserva": ["…"] }</c>).
    /// </summary>
    internal static Error Ajustes(bool porcentajeInvalido, bool horasInvalidas)
    {
        var errores = new Dictionary<string, string[]>();
        if (porcentajeInvalido)
        {
            errores[CampoPorcentajeSena] = [MensajePorcentaje];
        }

        if (horasInvalidas)
        {
            errores[CampoHorasDeReserva] = [MensajeHoras];
        }

        return new(
            TipoError.Validacion,
            porcentajeInvalido ? PorcentajeSenaInvalido : HorasDeReservaInvalidas,
            porcentajeInvalido ? MensajePorcentaje : MensajeHoras,
            new Dictionary<string, object?> { ["errors"] = errores });
    }

    internal static Error Estado() =>
        new(TipoError.Validacion, EstadoInvalido, "El filtro no existe: activas, por_decidir o todas.");

    internal static Error Rango() =>
        new(TipoError.Validacion, RangoInvalido, "La fecha \"desde\" no puede ser posterior a \"hasta\".");
}
