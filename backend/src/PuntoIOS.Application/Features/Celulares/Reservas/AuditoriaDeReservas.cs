using System.Globalization;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Celulares;

namespace PuntoIOS.Application.Features.Celulares.Reservas;

/// <summary>
/// Registros de auditoría de las reservas y ventas (Fase 9), todos en la entidad <c>celular</c> con los montos. Fechas en
/// ISO 8601 (formato "O") y montos con <see cref="CelularEnVenta.FormatearMonto"/>.
/// </summary>
internal static class AuditoriaDeReservas
{
    public static string Fecha(DateTimeOffset fecha) => fecha.ToString("O", CultureInfo.InvariantCulture);

    public static RegistroAuditoria Registrar(
        CelularEnVenta celular, string accion, Guid? usuarioId, DateTimeOffset ahora, IEnumerable<CambioDeCampo> cambios) =>
        RegistroAuditoria.Registrar(celular.LocalId, EntidadesAuditadas.Celular, celular.Id, accion, usuarioId, ahora, cambios);

    public static RegistroAuditoria Reservado(
        CelularEnVenta celular, ReservaDeCelular reserva, string estadoAnterior, Guid? usuarioId, DateTimeOffset ahora) =>
        Registrar(celular, AccionesAuditadas.Reservado, usuarioId, ahora,
        [
            new CambioDeCampo("reserva", null, reserva.Id.ToString()),
            new CambioDeCampo("cliente", null, reserva.ClienteId.ToString()),
            new CambioDeCampo("precio_acordado", null, CelularEnVenta.FormatearMonto(reserva.PrecioAcordado)),
            new CambioDeCampo("monto_sena", null, CelularEnVenta.FormatearMonto(reserva.MontoSena)),
            new CambioDeCampo("metodo_pago_sena", null, reserva.MetodoPagoSena),
            new CambioDeCampo("vence_en", null, Fecha(reserva.VenceEn)),
            new CambioDeCampo("estado", estadoAnterior, celular.Estado),
        ]);

    /// <summary>Cancelación o vencimiento: la seña pasa de pendiente a por decidir y el celular, si cambió, a disponible.</summary>
    public static RegistroAuditoria Finalizada(
        CelularEnVenta celular,
        ReservaDeCelular reserva,
        string accion,
        string estadoAnterior,
        Guid? usuarioId,
        DateTimeOffset ahora)
    {
        var cambios = new List<CambioDeCampo> { new("reserva", null, reserva.Id.ToString()) };
        if (reserva.MotivoCancelacion is { } motivo && accion == AccionesAuditadas.ReservaCancelada)
        {
            cambios.Add(new CambioDeCampo("motivo", null, motivo));
        }

        cambios.Add(new CambioDeCampo("monto_sena", null, CelularEnVenta.FormatearMonto(reserva.MontoSena)));
        cambios.Add(new CambioDeCampo("destino_sena", DestinosDeSena.Pendiente, reserva.DestinoSena));
        if (estadoAnterior != celular.Estado)
        {
            cambios.Add(new CambioDeCampo("estado", estadoAnterior, celular.Estado));
        }

        return Registrar(celular, accion, usuarioId, ahora, cambios);
    }
}
