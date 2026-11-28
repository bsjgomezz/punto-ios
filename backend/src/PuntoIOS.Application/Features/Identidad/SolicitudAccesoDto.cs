using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Application.Features.Identidad;

/// <summary>Cuenta pendiente de habilitar, para elegirla al registrar un usuario.</summary>
public sealed record SolicitudAccesoDto(
    Guid Id,
    string Email,
    bool EmailVerificado,
    string? Nombre,
    DateTimeOffset CreadaEn,
    DateTimeOffset UltimaVezEn)
{
    public static SolicitudAccesoDto Desde(SolicitudAcceso s) =>
        new(s.Id, s.Email, s.EmailVerificado, s.Nombre, s.CreadaEn, s.UltimaVezEn);
}
