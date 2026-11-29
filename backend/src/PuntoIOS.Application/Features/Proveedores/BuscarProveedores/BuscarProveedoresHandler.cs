using PuntoIOS.Application.Features.Proveedores.Puertos;
using PuntoIOS.Domain.Proveedores;

namespace PuntoIOS.Application.Features.Proveedores.BuscarProveedores;

/// <summary>
/// Sugerencias de proveedores mientras se escribe: hasta <see cref="Maximo"/> cuyo nombre contiene lo buscado, sin
/// importar mayúsculas, tildes ni espacios de más. Sin texto devuelve los primeros por orden alfabético.
/// </summary>
public sealed class BuscarProveedoresHandler(IProveedorRepositorio proveedores)
{
    public const int Maximo = 20;

    public async Task<IReadOnlyList<ProveedorDto>> HandleAsync(string? buscar, CancellationToken ct) =>
        (await proveedores.BuscarAsync(Proveedor.NormalizarNombre(buscar), Maximo, ct)).Select(ProveedorDto.Desde).ToList();
}
