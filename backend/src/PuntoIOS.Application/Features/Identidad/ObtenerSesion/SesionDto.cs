namespace PuntoIOS.Application.Features.Identidad.ObtenerSesion;

/// <summary>
/// Respuesta de <c>GET /sesion</c>: el tipo discriminador dice al cliente si entra al panel o a su cuenta.
/// Los DTOs son propios de este caso de uso; nunca se devuelven entidades de persistencia.
/// </summary>
public abstract record SesionDto(string Tipo)
{
    public sealed record Personal(string Nombre, string Rol, IReadOnlyList<string> Permisos)
        : SesionDto("personal");

    public sealed record Cliente(string Email, string? Nombre)
        : SesionDto("cliente");
}
