namespace PuntoIOS.Application.Features.Reparaciones.Puertos;

/// <summary>Por qué se descartó un pedido web sin crear nada (solo para la bitácora).</summary>
public enum MotivoDeDescarteWeb
{
    /// <summary>El campo trampa invisible tenía contenido.</summary>
    SitioWeb,

    /// <summary>El formulario se completó demasiado rápido para una persona.</summary>
    MuyRapido,
}

/// <summary>
/// Bitácora de pedidos web. Por diseño no recibe ningún dato personal: solo la IP y el motivo del descarte.
/// </summary>
public interface IBitacoraDePedidosWeb
{
    void PedidoDescartado(string ip, MotivoDeDescarteWeb motivo);
}
