using PuntoIOS.Application.Common.Exceptions;
using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Clientes.Puertos;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Cuentas;

namespace PuntoIOS.Application.Features.Clientes.CuentasWeb;

/// <summary>
/// Cuenta web vista desde Clientes (S23.8b): los datos que cargó la persona en su perfil, para reconocerla y precargar
/// "Crear ficha". Nunca datos de Firebase ni la foto.
/// </summary>
public sealed record CuentaWebDto(
    Guid Id,
    string Email,
    string? Nombre,
    string? Apellido,
    string? Telefono,
    string? Localidad,
    string? ProvinciaNombre,
    DateTimeOffset CreadaEn)
{
    public static CuentaWebDto Desde(CuentaCliente c) =>
        new(c.Id, c.Email, c.Nombre, c.Apellido, c.Telefono, c.Localidad, Provincias.Nombre(c.Provincia), c.CreadaEn);
}

/// <summary>
/// <c>GET /clientes/cuentas-web</c>: cuentas web sin ficha que no son personal (misma exclusión que
/// <c>/usuarios/cuentas-cliente</c>), buscando por email, nombre, apellido o teléfono.
/// </summary>
public sealed class ListarCuentasWebHandler(ICuentaClienteRepositorio cuentas)
{
    public async Task<PagedResult<CuentaWebDto>> HandleAsync(string? buscar, PageRequest pagina, CancellationToken ct)
    {
        var resultado = await cuentas.ListarSinFichaAsync(buscar?.Trim(), pagina, ct);
        return new PagedResult<CuentaWebDto>(
            resultado.Items.Select(CuentaWebDto.Desde).ToList(),
            resultado.Page,
            resultado.PageSize,
            resultado.TotalCount);
    }
}

/// <summary><c>GET /clientes/cuentas-web/{id}</c>: una cuenta web (no personal), o 404 <c>cuenta_inexistente</c>.</summary>
public sealed class ObtenerCuentaWebHandler(ICuentaClienteRepositorio cuentas)
{
    public async Task<Resultado<CuentaWebDto>> HandleAsync(Guid id, CancellationToken ct)
    {
        var cuenta = await cuentas.ObtenerCuentaWebAsync(id, ct);
        return cuenta is null
            ? Resultado<CuentaWebDto>.Falla(CuentasWebDeClientes.ErrorCuentaInexistente)
            : Resultado<CuentaWebDto>.Ok(CuentaWebDto.Desde(cuenta));
    }
}

public sealed record VincularCuentaWebCommand(Guid ClienteId, Guid CuentaWebId);

/// <summary>
/// <c>POST /clientes/{id}/cuenta-web</c> ("tomar la ficha existente"): el personal vincula una ficha con una cuenta web,
/// sin código. 404 <c>cliente_inexistente</c> si la ficha no existe o está anulada; 404 <c>cuenta_inexistente</c> si la
/// cuenta no existe o es del personal; 409 <c>cuenta_ya_vinculada</c> si la cuenta ya tiene otra ficha y 409
/// <c>cliente_ya_vinculado</c> si la ficha ya tiene otra cuenta. Volver a vincular la misma pareja no cambia nada.
/// Auditado en la cuenta (<c>vinculada</c>) y en la ficha (<c>cuenta_web_vinculada</c>), con quién lo hizo.
/// </summary>
public sealed class VincularCuentaWebHandler(
    IClienteRepositorio clientes,
    ICuentaClienteRepositorio cuentas,
    IAuditoriaRepositorio auditoria,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    public async Task<Resultado<ClienteDto>> HandleAsync(VincularCuentaWebCommand comando, CancellationToken ct)
    {
        try
        {
            return await clientes.EjecutarConFichasBloqueadasAsync(
                [comando.ClienteId],
                [comando.CuentaWebId],
                token => VincularAsync(comando, token),
                ct);
        }
        catch (ConflictoDeClienteVinculadoException)
        {
            return Resultado<ClienteDto>.Falla(CuentasWebDeClientes.ErrorClienteYaVinculado);
        }
    }

    private async Task<Resultado<ClienteDto>> VincularAsync(VincularCuentaWebCommand comando, CancellationToken ct)
    {
        var cliente = await clientes.ObtenerPorIdAsync(comando.ClienteId, ct);
        if (cliente is null || cliente.EstaAnulada)
        {
            return Resultado<ClienteDto>.Falla(ClienteValidacion.ClienteInexistente);
        }

        var cuenta = await cuentas.ObtenerCuentaWebAsync(comando.CuentaWebId, ct);
        if (cuenta is null)
        {
            return Resultado<ClienteDto>.Falla(CuentasWebDeClientes.ErrorCuentaInexistente);
        }

        if (cuenta.ClienteId is { } actual)
        {
            return actual == cliente.Id
                ? Resultado<ClienteDto>.Ok(await FichasDeClientes.ArmarAsync(cliente, clientes, cuentas, ct))
                : Resultado<ClienteDto>.Falla(CuentasWebDeClientes.ErrorCuentaYaVinculada);
        }

        if (await cuentas.ObtenerPorClienteIdAsync(cliente.Id, ct) is not null)
        {
            return Resultado<ClienteDto>.Falla(CuentasWebDeClientes.ErrorClienteYaVinculado);
        }

        CuentasWebDeClientes.Vincular(
            cuenta, cliente, true, auditoria, local, usuarioActual.GetCurrentUser()?.UsuarioId, reloj.GetUtcNow());
        await cuentas.GuardarCambiosAsync(ct);

        return Resultado<ClienteDto>.Ok(await FichasDeClientes.ArmarAsync(cliente, clientes, cuentas, ct));
    }
}

/// <summary>
/// <c>DELETE /clientes/{id}/cuenta-web</c>: el personal desvincula la ficha de su cuenta web. Sin vínculo no hace nada
/// (idempotente). 404 si la ficha no existe; 409 <c>ficha_anulada</c> si está anulada. Auditado en la cuenta
/// (<c>desvinculada</c>) y en la ficha (<c>cuenta_web_desvinculada</c>), con quién lo hizo.
/// </summary>
public sealed class DesvincularCuentaWebHandler(
    IClienteRepositorio clientes,
    ICuentaClienteRepositorio cuentas,
    IAuditoriaRepositorio auditoria,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    public Task<Resultado<ClienteDto>> HandleAsync(Guid clienteId, CancellationToken ct) =>
        clientes.EjecutarConFichasBloqueadasAsync([clienteId], [], token => DesvincularAsync(clienteId, token), ct);

    private async Task<Resultado<ClienteDto>> DesvincularAsync(Guid clienteId, CancellationToken ct)
    {
        var cliente = await clientes.ObtenerPorIdAsync(clienteId, ct);
        if (cliente is null)
        {
            return Resultado<ClienteDto>.Falla(ClienteValidacion.ClienteInexistente);
        }

        if (cliente.EstaAnulada)
        {
            return Resultado<ClienteDto>.Falla(ClienteValidacion.FichaAnulada);
        }

        var cuenta = await cuentas.ObtenerPorClienteIdAsync(cliente.Id, ct);
        if (cuenta is not null)
        {
            var usuarioId = usuarioActual.GetCurrentUser()?.UsuarioId;
            var ahora = reloj.GetUtcNow();
            cuenta.Desvincular();
            auditoria.Agregar(RegistroAuditoria.Registrar(
                local.LocalId,
                EntidadesAuditadas.CuentaCliente,
                cuenta.Id,
                AccionesAuditadas.Desvinculada,
                usuarioId,
                ahora,
                [new CambioDeCampo("cliente", cliente.Id.ToString(), null)]));
            auditoria.Agregar(RegistroAuditoria.Registrar(
                local.LocalId,
                EntidadesAuditadas.Cliente,
                cliente.Id,
                AccionesAuditadas.CuentaWebDesvinculada,
                usuarioId,
                ahora,
                [new CambioDeCampo("cuenta_web", cuenta.Email, null)]));
            await cuentas.GuardarCambiosAsync(ct);
        }

        return Resultado<ClienteDto>.Ok(await FichasDeClientes.ArmarAsync(cliente, clientes, cuentas, ct));
    }
}
