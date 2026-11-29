using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Proveedores.Puertos;
using PuntoIOS.Domain.Proveedores;

namespace PuntoIOS.Application.Features.Proveedores.CrearProveedor;

public sealed record CrearProveedorCommand(string? Nombre);

/// <summary>
/// Registra un proveedor en el local. Si ya hay uno con el mismo nombre normalizado ("Repuestos Ñandú" y "repuestos
/// nandu" son el mismo) responde conflicto con el existente, para elegirlo en vez de duplicarlo. Si dos altas del mismo
/// nombre llegan a la vez, el índice único frena la segunda y se responde el mismo conflicto.
/// </summary>
public sealed class CrearProveedorHandler(
    IProveedorRepositorio proveedores,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    public async Task<Resultado<ProveedorDto>> HandleAsync(CrearProveedorCommand comando, CancellationToken ct)
    {
        var nombre = Proveedor.LimpiarNombre(comando.Nombre);
        if (nombre.Length == 0)
        {
            return Resultado<ProveedorDto>.Falla(TipoError.Validacion, "proveedor_invalido", "Escribí el nombre del proveedor.");
        }

        if (nombre.Length > Proveedor.LargoMaximoNombre)
        {
            return Resultado<ProveedorDto>.Falla(
                TipoError.Validacion,
                "proveedor_invalido",
                $"El nombre del proveedor admite hasta {Proveedor.LargoMaximoNombre} caracteres.");
        }

        var normalizado = Proveedor.NormalizarNombre(nombre);
        if (await proveedores.ObtenerPorNombreNormalizadoAsync(normalizado, ct) is { } existente)
        {
            return Resultado<ProveedorDto>.Falla(ErroresDeProveedores.ProveedorExistente(existente));
        }

        var proveedor = Proveedor.Registrar(local.LocalId, nombre, usuarioActual.GetCurrentUser()?.UsuarioId, reloj.GetUtcNow());
        proveedores.Agregar(proveedor);
        if (!await proveedores.IntentarGuardarAsync(ct))
        {
            // Otra alta en paralelo con el mismo nombre ganó: se responde como si ya existiera (porque ya existe).
            return Resultado<ProveedorDto>.Falla(
                ErroresDeProveedores.ProveedorExistente(await proveedores.ObtenerPorNombreNormalizadoAsync(normalizado, ct)));
        }

        return Resultado<ProveedorDto>.Ok(ProveedorDto.Desde(proveedor));
    }
}
