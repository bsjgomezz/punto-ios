using PuntoIOS.Domain.Notificaciones;

namespace PuntoIOS.Application.Features.Notificaciones;

public sealed record NotificacionDto(
    Guid Id,
    string Tipo,
    string Titulo,
    string Texto,
    string Enlace,
    DateTimeOffset CreadaEn,
    DateTimeOffset? LeidaEn)
{
    public static NotificacionDto Desde(Notificacion n) =>
        new(n.Id, n.Tipo, n.Titulo, n.Texto, n.Enlace, n.CreadaEn, n.LeidaEn);
}

/// <summary>Cantidad de notificaciones no leídas del usuario: <c>{ "cantidad": n }</c>.</summary>
public sealed record NotificacionesNoLeidasDto(int Cantidad);

/// <summary>Cuántas notificaciones se marcaron como leídas: <c>{ "marcadas": n }</c>.</summary>
public sealed record NotificacionesMarcadasDto(int Marcadas);
