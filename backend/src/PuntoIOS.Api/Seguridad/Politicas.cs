namespace PuntoIOS.Api.Seguridad;

/// <summary>
/// Política de <c>GET /sesion</c>: exige solamente un Firebase ID Token válido. A diferencia de la política por
/// defecto, no pide el claim de usuario local: las cuentas de cliente no lo tienen y deben obtener su sesión.
/// </summary>
public static class Politicas
{
    public const string SesionValida = "sesion-valida";
}
