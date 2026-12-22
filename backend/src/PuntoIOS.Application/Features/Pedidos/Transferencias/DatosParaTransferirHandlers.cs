using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Pedidos.Puertos;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Locales;

namespace PuntoIOS.Application.Features.Pedidos.Transferencias;

/// <summary>Datos para transferir del local actual (<c>GET /tienda/datos-para-transferir</c>); todo null si no hay.</summary>
public sealed class ObtenerDatosParaTransferirHandler(IPedidoRepositorio pedidos, ILocalActual local)
{
    public async Task<Resultado<DatosParaTransferirDto>> HandleAsync(CancellationToken ct)
    {
        var actual = await pedidos.ObtenerLocalAsync(local.LocalId, ct);
        return Resultado<DatosParaTransferirDto>.Ok(DatosParaTransferirDto.Desde(actual?.DatosParaTransferir));
    }
}

/// <summary>Los datos tal como se escribieron; los cinco vacíos = quitarlos.</summary>
public sealed record CambiarDatosParaTransferirCommand(string? Alias, string? Cbu, string? Titular, string? Banco, string? Cuit);

/// <summary>
/// Cambia o quita los datos para transferir (<c>PUT /tienda/datos-para-transferir</c>). 400
/// <c>datos_para_transferir_invalidos</c> con <c>campos</c>, sin guardar nada. Si algo cambió queda en la auditoría del
/// local (<c>editado</c>).
/// </summary>
public sealed class CambiarDatosParaTransferirHandler(
    IPedidoRepositorio pedidos,
    IAuditoriaRepositorio auditoria,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    public async Task<Resultado<DatosParaTransferirDto>> HandleAsync(CambiarDatosParaTransferirCommand comando, CancellationToken ct)
    {
        var (alias, cbu, titular, banco, cuit) = comando;
        DatosParaTransferir? datos = null;
        if (!new[] { alias, cbu, titular, banco, cuit }.All(string.IsNullOrWhiteSpace))
        {
            var invalidos = DatosParaTransferir.CamposInvalidos(alias, cbu, titular, banco, cuit);
            if (invalidos.Count > 0)
            {
                return Resultado<DatosParaTransferirDto>.Falla(PedidosErrores.DatosParaTransferir(invalidos));
            }

            datos = DatosParaTransferir.Normalizar(alias, cbu, titular, banco, cuit);
        }

        var actual = await pedidos.ObtenerLocalAsync(local.LocalId, ct)
            ?? throw new InvalidOperationException("El local actual no existe.");
        var cambios = actual.CambiarDatosParaTransferir(datos);
        if (cambios.Count > 0)
        {
            auditoria.Agregar(RegistroAuditoria.Registrar(
                actual.Id,
                EntidadesAuditadas.Local,
                actual.Id,
                AccionesAuditadas.Editado,
                usuarioActual.GetCurrentUser()?.UsuarioId,
                reloj.GetUtcNow(),
                cambios));
            await pedidos.GuardarCambiosAsync(ct);
        }

        return Resultado<DatosParaTransferirDto>.Ok(DatosParaTransferirDto.Desde(actual.DatosParaTransferir));
    }
}

/// <summary>
/// Cómo puede pagar el cliente (<c>GET /mi-cuenta/opciones-de-pago</c>): la transferencia solo se ofrece si el local cargó
/// sus datos bancarios (que acá no viajan).
/// </summary>
public sealed class ObtenerOpcionesDePagoHandler(IPedidoRepositorio pedidos, ILocalActual local, PedidosOptions opciones)
{
    public async Task<Resultado<OpcionesDePagoDto>> HandleAsync(CancellationToken ct)
    {
        var actual = await pedidos.ObtenerLocalAsync(local.LocalId, ct);
        return Resultado<OpcionesDePagoDto>.Ok(new OpcionesDePagoDto(
            actual?.DatosParaTransferir is not null, Math.Max(1, opciones.HorasDeReserva)));
    }
}
