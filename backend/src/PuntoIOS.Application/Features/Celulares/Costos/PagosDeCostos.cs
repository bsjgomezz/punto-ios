using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Finanzas;
using PuntoIOS.Domain.Celulares;
using PuntoIOS.Domain.Finanzas;
using PuntoIOS.Domain.Reparaciones;

namespace PuntoIOS.Application.Features.Celulares.Costos;

/// <summary>Cómo se pagó un costo, tal como llega de la pantalla. <c>MontoPagado</c> null = todo el costo.</summary>
public sealed record PagoPedido(string? FormaDePago, decimal? MontoPagado)
{
    public bool SinDatos => string.IsNullOrWhiteSpace(FormaDePago) && MontoPagado is null;
}

/// <summary>
/// La plata de un equipo o de un arreglo. Con efectivo o transferencia sale del libro con su propio origen, que nunca es un
/// gasto operativo: la ganancia ya lo descuenta como costo al vender. Un cambio de monto o de medio no edita nada: vuelve lo
/// anterior (a la misma cuenta) y sale lo nuevo, los dos con la fecha del momento. Va con el celular ya bloqueado.
/// </summary>
public sealed class PagosDeCostos(RegistradorDeMovimientosDeDinero movimientos, TimeProvider reloj)
{
    public const string FormaInvalida = "forma_de_pago_invalida";
    public const string FormaRequerida = "forma_de_pago_requerida";
    public const string MontoPagadoInvalido = "monto_pagado_invalido";

    /// <summary>Qué costo es: su origen y su categoría en el libro, y cómo se lo nombra.</summary>
    public sealed record Costo(string Origen, string Categoria, string Descripcion)
    {
        public static Costo DeCompra(CelularEnVenta celular) => new(
            OrigenesDeMovimientoDeDinero.CompraCelular,
            CategoriasDeMovimientoDeDinero.CompraDeCelular,
            $"Compra {celular.NombreComercial}");

        public static Costo DeArreglo(CelularEnVenta celular, string concepto) => new(
            OrigenesDeMovimientoDeDinero.ArregloCelular,
            CategoriasDeMovimientoDeDinero.ArregloDeCelular,
            $"Arreglo {celular.NombreComercial}: {concepto}");
    }

    /// <summary>
    /// El pago pedido para un costo, todavía sin movimiento. Sin datos: null si <paramref name="actual"/> tampoco tiene (queda
    /// "sin dato") o el mismo si el costo no cambió; si cambió, hay que decir cómo se pagó (400).
    /// </summary>
    public static Resultado<PagoDeCosto?> Leer(PagoPedido pedido, decimal? costo, decimal? costoAnterior, PagoDeCosto? actual)
    {
        if (costo is not { } valor)
        {
            return pedido.SinDatos ? Resultado<PagoDeCosto?>.Ok(null) : Falla(FormaInvalida, "Sin costo no hay nada que pagar.");
        }

        if (string.IsNullOrWhiteSpace(pedido.FormaDePago))
        {
            return pedido.MontoPagado is null && (actual is null || costo == costoAnterior)
                ? Resultado<PagoDeCosto?>.Ok(actual)
                : Falla(FormaRequerida, "Elegí cómo lo pagaste.");
        }

        var forma = pedido.FormaDePago.Trim();
        if (!FormasDePagoDelCosto.Todas.Contains(forma))
        {
            return Falla(FormaInvalida, "Elegí cómo lo pagaste: efectivo, transferencia, todavía no o no puse plata.");
        }

        var monto = pedido.MontoPagado ?? (forma == FormasDePagoDelCosto.SinPlata ? 0m : valor);
        return PagoDeCosto.MontoEsValido(forma, monto, valor)
            ? Resultado<PagoDeCosto?>.Ok(new PagoDeCosto(forma, monto, null, null))
            : Resultado<PagoDeCosto?>.Falla(new Error(
                TipoError.Validacion,
                MontoPagadoInvalido,
                forma == FormasDePagoDelCosto.SinPlata
                    ? "Si no pusiste plata, el monto va en cero."
                    : "La plata que pusiste tiene que ser mayor a cero, sin superar el costo y con hasta 2 decimales.",
                new Dictionary<string, object?> { ["maximo"] = valor }));
    }

    /// <summary>
    /// Pasa la plata de <paramref name="actual"/> a <paramref name="nuevo"/> y devuelve el pago con su movimiento. Si mueve la
    /// misma plata por el mismo medio no registra nada. <paramref name="nuevo"/> null: solo vuelve lo anterior.
    /// </summary>
    public async Task<Resultado<PagoDeCosto?>> AplicarAsync(
        Costo costo, PagoDeCosto? actual, PagoDeCosto? nuevo, Guid? usuarioId, CancellationToken ct)
    {
        if (actual is not null && nuevo is not null && (actual.FormaDePago, actual.Monto) == (nuevo.FormaDePago, nuevo.Monto))
        {
            return Resultado<PagoDeCosto?>.Ok(actual);
        }

        var ahora = reloj.GetUtcNow();
        if (actual?.MovimientoId is { } anterior
            && await movimientos.RevertirAsync(
                costo.Origen, anterior, TiposDeMovimientoDeDinero.Egreso, Recortar($"Corrección: {costo.Descripcion}"), usuarioId, ahora, ct)
                is { } errorAlVolver)
        {
            return Resultado<PagoDeCosto?>.Falla(errorAlVolver);
        }

        if (nuevo is not { MuevePlata: true })
        {
            return Resultado<PagoDeCosto?>.Ok(nuevo);
        }

        // Un id nuevo por pago: cada uno es otro movimiento, y el que lo da vuelta lleva el mismo.
        var id = Guid.CreateVersion7();
        var error = await movimientos.RegistrarEgresoPorMetodoPagoAsync(
            nuevo.FormaDePago == FormasDePagoDelCosto.Efectivo ? MetodosDePago.Efectivo : MetodosDePago.TransferenciaBancaria,
            nuevo.Monto,
            costo.Categoria,
            costo.Origen,
            id,
            Recortar(costo.Descripcion),
            usuarioId,
            ahora,
            ct);
        return error is null
            ? Resultado<PagoDeCosto?>.Ok(nuevo with { MovimientoId = id, PagadoEn = ahora })
            : Resultado<PagoDeCosto?>.Falla(error);
    }

    private static string Recortar(string texto) => texto.Length <= 300 ? texto : texto[..300];

    private static Resultado<PagoDeCosto?> Falla(string codigo, string mensaje) =>
        Resultado<PagoDeCosto?>.Falla(TipoError.Validacion, codigo, mensaje);
}
