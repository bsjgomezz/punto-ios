using PuntoIOS.Application.Features.Reparaciones.Puertos;

namespace PuntoIOS.Api.PedidosWeb;

/// <summary>
/// Registra <c>pedido_web_descartado</c> con IP y motivo, nunca con los datos del formulario: el puerto no los recibe.
/// </summary>
public sealed class BitacoraDePedidosWebConLogger(ILogger<BitacoraDePedidosWebConLogger> logger) : IBitacoraDePedidosWeb
{
    public void PedidoDescartado(string ip, MotivoDeDescarteWeb motivo) =>
        logger.LogInformation("pedido_web_descartado desde {Ip}. Motivo: {Motivo}.", ip, Texto(motivo));

    private static string Texto(MotivoDeDescarteWeb motivo) =>
        motivo switch
        {
            MotivoDeDescarteWeb.SitioWeb => "sitio_web",
            MotivoDeDescarteWeb.MuyRapido => "muy_rapido",
            _ => "otro",
        };
}
