using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Finanzas.Puertos;
using PuntoIOS.Domain.Finanzas;

namespace PuntoIOS.Application.Features.Finanzas;

public static class FinanzasErrores
{
    /// <summary>409: el método de pago no tiene cuenta en el mapa del local (no debería pasar: la migración S31 lo siembra).</summary>
    public static Error CuentaNoConfigurada(string metodoPago) => new(
        TipoError.Conflicto,
        "cuenta_no_configurada",
        $"No hay una cuenta de dinero configurada para el método de pago \"{metodoPago}\".");

    /// <summary>400: la cuenta indicada (p. ej. "Pagada con" de una compra) no existe en el local.</summary>
    public static Error CuentaInexistente() => new(
        TipoError.Validacion,
        "cuenta_inexistente",
        "La cuenta de dinero no existe.");

    public static Error CuentaInactiva() => new(
        TipoError.Conflicto,
        "cuenta_inactiva",
        "La cuenta de dinero está inactiva.");

    public static Error MontoInvalido() => new(
        TipoError.Validacion,
        "monto_invalido",
        "El monto debe ser mayor a cero y tener hasta 2 decimales.");
}

/// <summary>Contrapartida a usar si el movimiento a revertir no existe (cobro anterior al libro, sin carga histórica).</summary>
public sealed record ContrapartidaSinOriginal(string MetodoPago, decimal Monto, string Categoria);

/// <summary>
/// Escribe en el libro único los movimientos de los cobros y devoluciones. Solo AGREGA a la unidad de trabajo del caso de
/// uso que cobra: el movimiento se guarda con el mismo <c>SaveChanges</c>, dentro de la misma transacción (y del mismo
/// bloqueo de la venta, orden, reserva, pedido o compra) que registra el cobro. Reglas:
/// <list type="bullet">
/// <item>Monto cero: no hay plata que mover, no escribe nada (p. ej. devolución sin reparar sin cobro).</item>
/// <item>Idempotente: si ya existe el movimiento con la misma clave (origen, id del origen, tipo), no escribe otro y no
/// falla (un reintento del mismo cobro no duplica ni rompe la transacción). El índice único de la base es la última
/// barrera; el bloqueo del origen que toman los casos de uso evita la carrera entre la consulta y el insert.</item>
/// <item>Caja diaria: si el movimiento es de la cuenta de una caja abierta (la de efectivo), guarda el id de esa caja.
/// La fila de la caja queda bloqueada en modo compartido hasta el fin de la transacción, así el cierre no se cruza con
/// un cobro en curso.</item>
/// </list>
/// </summary>
public sealed class RegistradorDeMovimientosDeDinero(IFinanzasRepositorio finanzas, ILocalActual local)
{
    public Task<Error?> RegistrarIngresoPorMetodoPagoAsync(
        string metodoPago,
        decimal monto,
        string categoria,
        string origen,
        Guid origenId,
        string? descripcion,
        Guid? usuarioId,
        DateTimeOffset fecha,
        CancellationToken ct) =>
        RegistrarPorMetodoPagoAsync(
            TiposDeMovimientoDeDinero.Ingreso, metodoPago, monto, categoria, origen, origenId, descripcion, usuarioId, fecha, ct);

    public Task<Error?> RegistrarEgresoPorMetodoPagoAsync(
        string metodoPago,
        decimal monto,
        string categoria,
        string origen,
        Guid origenId,
        string? descripcion,
        Guid? usuarioId,
        DateTimeOffset fecha,
        CancellationToken ct) =>
        RegistrarPorMetodoPagoAsync(
            TiposDeMovimientoDeDinero.Egreso, metodoPago, monto, categoria, origen, origenId, descripcion, usuarioId, fecha, ct);

    /// <summary>
    /// Egreso en una cuenta elegida (p. ej. "Pagada con" de una compra, un gasto, un retiro o la pata de salida de una
    /// transferencia). 400 si no existe; 409 si está inactiva. <paramref name="registradoEn"/>: cuándo se carga (por
    /// defecto, <paramref name="fecha"/>); sirve para un gasto con fecha anterior a hoy.
    /// </summary>
    public Task<Error?> RegistrarEgresoEnCuentaAsync(
        Guid cuentaId,
        decimal monto,
        string categoria,
        string origen,
        Guid origenId,
        string? descripcion,
        Guid? usuarioId,
        DateTimeOffset fecha,
        CancellationToken ct,
        DateTimeOffset? registradoEn = null) =>
        RegistrarEnCuentaAsync(
            TiposDeMovimientoDeDinero.Egreso, cuentaId, monto, categoria, origen, origenId, descripcion, usuarioId, fecha, registradoEn, ct);

    /// <summary>Ingreso en una cuenta elegida (la pata de entrada de una transferencia). 400 si no existe; 409 si está inactiva.</summary>
    public Task<Error?> RegistrarIngresoEnCuentaAsync(
        Guid cuentaId,
        decimal monto,
        string categoria,
        string origen,
        Guid origenId,
        string? descripcion,
        Guid? usuarioId,
        DateTimeOffset fecha,
        CancellationToken ct) =>
        RegistrarEnCuentaAsync(
            TiposDeMovimientoDeDinero.Ingreso, cuentaId, monto, categoria, origen, origenId, descripcion, usuarioId, fecha, null, ct);

    private async Task<Error?> RegistrarEnCuentaAsync(
        string tipo,
        Guid cuentaId,
        decimal monto,
        string categoria,
        string origen,
        Guid origenId,
        string? descripcion,
        Guid? usuarioId,
        DateTimeOffset fecha,
        DateTimeOffset? registradoEn,
        CancellationToken ct)
    {
        if (!MontoEsValido(monto))
        {
            return FinanzasErrores.MontoInvalido();
        }

        var cuenta = await finanzas.ObtenerCuentaPorIdAsync(cuentaId, ct);
        if (cuenta is null)
        {
            return FinanzasErrores.CuentaInexistente();
        }

        if (!cuenta.Activa)
        {
            return FinanzasErrores.CuentaInactiva();
        }

        return await RegistrarAsync(
            cuenta.Id, tipo, monto, categoria, origen, origenId, descripcion, usuarioId, fecha, ct, registradoEn);
    }

    /// <summary>
    /// Contraasiento de un movimiento ya registrado (anulación de una venta, devolución de una seña, anulación de una compra
    /// pagada): el tipo contrario, en la MISMA cuenta, por el mismo monto y con la misma categoría (aunque el mapa
    /// método → cuenta haya cambiado desde el cobro). Si el original no existe y se da <paramref name="sinOriginal"/>, se
    /// resuelve la cuenta por el método de pago; si no se da, no hay nada que revertir (p. ej. una compra sin pagar).
    /// </summary>
    public async Task<Error?> RevertirAsync(
        string origen,
        Guid origenId,
        string tipoOriginal,
        string? descripcion,
        Guid? usuarioId,
        DateTimeOffset fecha,
        CancellationToken ct,
        ContrapartidaSinOriginal? sinOriginal = null)
    {
        var contrario = tipoOriginal switch
        {
            TiposDeMovimientoDeDinero.Ingreso => TiposDeMovimientoDeDinero.Egreso,
            TiposDeMovimientoDeDinero.Egreso => TiposDeMovimientoDeDinero.Ingreso,
            _ => throw new ArgumentException("Solo se revierten ingresos y egresos.", nameof(tipoOriginal)),
        };

        var original = await finanzas.ObtenerMovimientoAsync(origen, origenId, tipoOriginal, ct);
        if (original is not null)
        {
            return await RegistrarAsync(
                original.CuentaId, contrario, original.Monto, original.Categoria, origen, origenId, descripcion, usuarioId, fecha, ct);
        }

        return sinOriginal is null
            ? null
            : await RegistrarPorMetodoPagoAsync(
                contrario, sinOriginal.MetodoPago, sinOriginal.Monto, sinOriginal.Categoria, origen, origenId, descripcion, usuarioId,
                fecha, ct);
    }

    private async Task<Error?> RegistrarPorMetodoPagoAsync(
        string tipo,
        string metodoPago,
        decimal monto,
        string categoria,
        string origen,
        Guid origenId,
        string? descripcion,
        Guid? usuarioId,
        DateTimeOffset fecha,
        CancellationToken ct)
    {
        if (!MontoEsValido(monto))
        {
            return FinanzasErrores.MontoInvalido();
        }

        if (monto == 0)
        {
            return null;
        }

        var cuenta = await finanzas.ObtenerCuentaPorMetodoPagoAsync(metodoPago, ct);
        if (cuenta is null)
        {
            return FinanzasErrores.CuentaNoConfigurada(metodoPago);
        }

        return await RegistrarAsync(cuenta.Id, tipo, monto, categoria, origen, origenId, descripcion, usuarioId, fecha, ct);
    }

    private async Task<Error?> RegistrarAsync(
        Guid cuentaId,
        string tipo,
        decimal monto,
        string categoria,
        string origen,
        Guid origenId,
        string? descripcion,
        Guid? usuarioId,
        DateTimeOffset fecha,
        CancellationToken ct,
        DateTimeOffset? registradoEn = null)
    {
        if (!MontoEsValido(monto))
        {
            return FinanzasErrores.MontoInvalido();
        }

        if (monto == 0 || await finanzas.ObtenerMovimientoAsync(origen, origenId, tipo, ct) is not null)
        {
            return null;
        }

        // Caja diaria (F11): un movimiento en la cuenta de efectivo hecho con la caja abierta queda asociado a ella.
        var cajaId = await finanzas.ObtenerCajaAbiertaDeCuentaAsync(cuentaId, ct);
        finanzas.AgregarMovimiento(MovimientoDeDinero.Crear(
            local.LocalId, cuentaId, fecha, tipo, categoria, monto, origen, origenId, descripcion, usuarioId, registradoEn ?? fecha,
            cajaId));
        return null;
    }

    /// <summary>Cero o más, con hasta 2 decimales (cero = no hay nada que registrar).</summary>
    private static bool MontoEsValido(decimal monto) => monto >= 0 && monto == decimal.Round(monto, 2);
}
