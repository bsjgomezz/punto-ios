using PuntoIOS.Domain.Canjes;

namespace PuntoIOS.Application.Features.Canjes.Modelos;

/// <summary>Modelos de iPhone que acepta el plan canje (del más nuevo al más viejo) con sus capacidades. Dato fijo y público.</summary>
public sealed class ListarModelosDeIphoneHandler
{
    private static readonly IReadOnlyList<ModeloDeIphoneDto> Modelos =
        ModelosDeIphone.Todos.Select(ModeloDeIphoneDto.Desde).ToList();

    public IReadOnlyList<ModeloDeIphoneDto> Handle() => Modelos;
}
