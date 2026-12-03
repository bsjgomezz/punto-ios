using PuntoIOS.Domain.Cuentas;

namespace PuntoIOS.Application.Features.MiCuenta.ListarProvincias;

/// <summary>Catálogo de provincias para el selector del perfil, en el orden del catálogo (<c>GET /mi-cuenta/provincias</c>).</summary>
public sealed class ListarProvinciasHandler
{
    private static readonly IReadOnlyList<ProvinciaDto> Lista =
        Provincias.Catalogo.Select(p => new ProvinciaDto(p.Codigo, p.Nombre)).ToList();

    public IReadOnlyList<ProvinciaDto> Handle() => Lista;
}
