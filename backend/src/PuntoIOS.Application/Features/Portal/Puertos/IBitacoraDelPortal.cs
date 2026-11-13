namespace PuntoIOS.Application.Features.Portal.Puertos;

/// <summary>
/// Registro (logs) de las consultas al portal público. Por diseño ningún método recibe el código ni nada derivado del
/// texto que mandó el cliente: así es imposible que un código termine escrito en los logs. De una consulta válida solo
/// llega un prefijo corto de la huella, que alcanza para correlacionar consultas pero no para reconstruir el código.
/// </summary>
public interface IBitacoraDelPortal
{
    void ConsultaRechazada(string ip, MotivoDeRechazo motivo);

    void ConsultaValida(string ip, string prefijoDeHuella);
}
