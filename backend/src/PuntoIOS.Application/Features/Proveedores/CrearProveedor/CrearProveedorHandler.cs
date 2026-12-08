using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Proveedores.Puertos;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Proveedores;

namespace PuntoIOS.Application.Features.Proveedores.CrearProveedor;

/// <param name="Telefono">Opcional, hasta 30 (S29b).</param>
/// <param name="Nota">Opcional, hasta 500 (S29b).</param>
public sealed record CrearProveedorCommand(string? Nombre, string? Telefono = null, string? Nota = null);

/// <summary>
/// Registra un proveedor en el local. Si ya hay uno con el mismo nombre normalizado ("Repuestos Ñandú" y "repuestos
/// nandu" son el mismo) responde conflicto con el existente, para elegirlo en vez de duplicarlo. Si dos altas del mismo
/// nombre llegan a la vez, el índice único frena la segunda y se responde el mismo conflicto. Con teléfono y nota
/// opcionales (S29b: 400 <c>telefono_invalido</c> / <c>nota_invalida</c>); queda registrado (entidad <c>proveedor</c>).
/// </summary>
public sealed class CrearProveedorHandler(
    IProveedorRepositorio proveedores,
    IAuditoriaRepositorio auditoria,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    public async Task<Resultado<ProveedorDto>> HandleAsync(CrearProveedorCommand comando, CancellationToken ct)
    {
        if (ErroresDeProveedores.Validar(comando.Nombre, comando.Telefono, comando.Nota) is { } error)
        {
            return Resultado<ProveedorDto>.Falla(error);
        }

        var nombre = Proveedor.LimpiarNombre(comando.Nombre);
        var normalizado = Proveedor.NormalizarNombre(nombre);
        if (await proveedores.ObtenerPorNombreNormalizadoAsync(normalizado, ct) is { } existente)
        {
            return Resultado<ProveedorDto>.Falla(ErroresDeProveedores.ProveedorExistente(existente));
        }

        var usuarioId = usuarioActual.GetCurrentUser()?.UsuarioId;
        var ahora = reloj.GetUtcNow();
        var proveedor = Proveedor.Registrar(local.LocalId, nombre, comando.Telefono, comando.Nota, usuarioId, ahora);
        proveedores.Agregar(proveedor);
        auditoria.Agregar(RegistroAuditoria.Registrar(
            local.LocalId, EntidadesAuditadas.Proveedor, proveedor.Id, AccionesAuditadas.Creado, usuarioId, ahora));
        if (!await proveedores.IntentarGuardarAsync(ct))
        {
            // Otra alta en paralelo con el mismo nombre ganó: se responde como si ya existiera (porque ya existe).
            return Resultado<ProveedorDto>.Falla(
                ErroresDeProveedores.ProveedorExistente(await proveedores.ObtenerPorNombreNormalizadoAsync(normalizado, ct)));
        }

        return Resultado<ProveedorDto>.Ok(ProveedorDto.Desde(proveedor));
    }
}
