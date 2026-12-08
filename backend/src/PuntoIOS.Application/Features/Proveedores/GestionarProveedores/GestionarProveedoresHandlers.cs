using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Proveedores.Puertos;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Proveedores;

namespace PuntoIOS.Application.Features.Proveedores.GestionarProveedores;

/// <param name="Buscar">Parte del nombre, sin importar mayúsculas, tildes ni espacios de más (null = todos).</param>
/// <param name="IncluirInactivos">Verdadero: también los dados de baja.</param>
public sealed record ListarProveedoresQuery(string? Buscar, bool IncluirInactivos, PageRequest Pagina);

/// <summary>Listado paginado de proveedores (S29b), por orden alfabético; los dados de baja solo si se piden.</summary>
public sealed class ListarProveedoresHandler(IProveedorRepositorio proveedores)
{
    public async Task<PagedResult<ProveedorDto>> HandleAsync(ListarProveedoresQuery consulta, CancellationToken ct)
    {
        var pagina = await proveedores.ListarAsync(
            Proveedor.NormalizarNombre(consulta.Buscar), consulta.IncluirInactivos, consulta.Pagina, ct);
        return new PagedResult<ProveedorDto>(
            pagina.Items.Select(ProveedorDto.Desde).ToList(), pagina.Page, pagina.PageSize, pagina.TotalCount);
    }
}

/// <summary>Ficha de un proveedor (activo o no). 404 <c>proveedor_inexistente</c>.</summary>
public sealed class ObtenerProveedorHandler(IProveedorRepositorio proveedores)
{
    public async Task<Resultado<ProveedorDto>> HandleAsync(Guid id, CancellationToken ct) =>
        await proveedores.ObtenerPorIdAsync(id, ct) is { } proveedor
            ? Resultado<ProveedorDto>.Ok(ProveedorDto.Desde(proveedor))
            : Resultado<ProveedorDto>.Falla(ErroresDeProveedores.NoEncontrado());
}

public sealed record ActualizarProveedorCommand(Guid Id, string? Nombre, string? Telefono, string? Nota);

/// <summary>
/// Edita nombre, teléfono y nota (reemplazo total) y registra qué cambió. El nombre sigue siendo único en el local sin
/// importar cómo se escriba (409 <c>proveedor_existente</c> con el otro proveedor). Lo ya cargado (presupuestos y compras)
/// referencia al proveedor por id, así que muestra el nombre nuevo.
/// </summary>
public sealed class ActualizarProveedorHandler(
    IProveedorRepositorio proveedores,
    IAuditoriaRepositorio auditoria,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    public async Task<Resultado<ProveedorDto>> HandleAsync(ActualizarProveedorCommand comando, CancellationToken ct)
    {
        var proveedor = await proveedores.ObtenerPorIdAsync(comando.Id, ct);
        if (proveedor is null)
        {
            return Resultado<ProveedorDto>.Falla(ErroresDeProveedores.NoEncontrado());
        }

        if (ErroresDeProveedores.Validar(comando.Nombre, comando.Telefono, comando.Nota) is { } error)
        {
            return Resultado<ProveedorDto>.Falla(error);
        }

        var normalizado = Proveedor.NormalizarNombre(comando.Nombre);
        if (await proveedores.ObtenerPorNombreNormalizadoAsync(normalizado, ct) is { } otro && otro.Id != proveedor.Id)
        {
            return Resultado<ProveedorDto>.Falla(ErroresDeProveedores.ProveedorExistente(otro));
        }

        var cambios = proveedor.Actualizar(comando.Nombre!, comando.Telefono, comando.Nota);
        if (cambios.Count == 0)
        {
            return Resultado<ProveedorDto>.Ok(ProveedorDto.Desde(proveedor));
        }

        auditoria.Agregar(RegistroAuditoria.Registrar(
            local.LocalId,
            EntidadesAuditadas.Proveedor,
            proveedor.Id,
            AccionesAuditadas.Editado,
            usuarioActual.GetCurrentUser()?.UsuarioId,
            reloj.GetUtcNow(),
            cambios));
        if (!await proveedores.IntentarGuardarAsync(ct))
        {
            // Otro proveedor tomó el mismo nombre al mismo tiempo.
            return Resultado<ProveedorDto>.Falla(
                ErroresDeProveedores.ProveedorExistente(await proveedores.ObtenerPorNombreNormalizadoAsync(normalizado, ct)));
        }

        return Resultado<ProveedorDto>.Ok(ProveedorDto.Desde(proveedor));
    }
}

/// <summary>
/// Da de baja (baja lógica) o vuelve a dar de alta un proveedor, y lo registra. Ya en ese estado: 409
/// <c>proveedor_ya_inactivo</c> / <c>proveedor_ya_activo</c>. Uno dado de baja no sale en la búsqueda del presupuesto ni
/// se le pueden registrar compras; lo ya cargado lo sigue mostrando.
/// </summary>
public sealed class CambiarActividadDeProveedorHandler(
    IProveedorRepositorio proveedores,
    IAuditoriaRepositorio auditoria,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    public async Task<Resultado<ProveedorDto>> HandleAsync(Guid id, bool activo, CancellationToken ct)
    {
        var proveedor = await proveedores.ObtenerPorIdAsync(id, ct);
        if (proveedor is null)
        {
            return Resultado<ProveedorDto>.Falla(ErroresDeProveedores.NoEncontrado());
        }

        if (proveedor.Activo == activo)
        {
            return Resultado<ProveedorDto>.Falla(activo ? ErroresDeProveedores.YaActivo() : ErroresDeProveedores.YaInactivo());
        }

        if (activo)
        {
            proveedor.DarDeAlta();
        }
        else
        {
            proveedor.DarDeBaja();
        }

        auditoria.Agregar(RegistroAuditoria.Registrar(
            local.LocalId,
            EntidadesAuditadas.Proveedor,
            proveedor.Id,
            activo ? AccionesAuditadas.DadoDeAlta : AccionesAuditadas.DadoDeBaja,
            usuarioActual.GetCurrentUser()?.UsuarioId,
            reloj.GetUtcNow(),
            [new CambioDeCampo("activo", activo ? "no" : "si", activo ? "si" : "no")]));
        await proveedores.IntentarGuardarAsync(ct);
        return Resultado<ProveedorDto>.Ok(ProveedorDto.Desde(proveedor));
    }
}
