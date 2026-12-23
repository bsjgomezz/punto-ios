using PuntoIOS.Application.Common.Exceptions;
using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Celulares.Puertos;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Celulares;
using PuntoIOS.Domain.Clientes;

namespace PuntoIOS.Application.Features.Celulares.CrearCelular;

public sealed record CrearCelularCommand(DatosCelularPedido Datos, string? Imei);

/// <summary>
/// Carga la ficha de un celular en venta (nace en borrador). El IMEI es obligatorio y no puede estar en otro celular en
/// stock (un archivado o un vendido no cuentan: el equipo pudo volver por una recompra o un canje; si ya se vendió, la ficha lo
/// dice en <c>ventaAnterior</c>). El precio de venta es opcional y
/// exige precios.definir (403 <c>precio_no_permitido</c>); el costo de compra y los gastos se cargan después, aparte.
/// </summary>
public sealed class CrearCelularHandler(
    ICelularRepositorio celulares,
    IAuditoriaRepositorio auditoria,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj)
{
    public async Task<Resultado<CelularDto>> HandleAsync(CrearCelularCommand comando, CancellationToken ct)
    {
        if (CelularValidacion.Validar(comando.Datos, validarImei: true, comando.Imei) is { } error)
        {
            return Resultado<CelularDto>.Falla(error);
        }

        if (ReglaDePrecios.Exigir(usuarioActual, comando.Datos.PrecioVenta, null) is { } sinPermiso)
        {
            return Resultado<CelularDto>.Falla(sinPermiso);
        }

        var imei = Dispositivo.NormalizarImei(comando.Imei)!;
        if (await celulares.ObtenerEnStockPorImeiAsync(imei, null, ct) is { } existente)
        {
            return Resultado<CelularDto>.Falla(CelularValidacion.ImeiDuplicado(existente));
        }

        var usuarioId = usuarioActual.GetCurrentUser()?.UsuarioId;
        var ahora = reloj.GetUtcNow();
        var celular = CelularEnVenta.Registrar(local.LocalId, comando.Datos.ADominio(), imei, usuarioId, ahora);

        celulares.Agregar(celular);
        auditoria.Agregar(RegistroAuditoria.Registrar(
            local.LocalId, EntidadesAuditadas.Celular, celular.Id, AccionesAuditadas.Creado, usuarioId, ahora));
        try
        {
            await celulares.GuardarCambiosAsync(ct);
        }
        catch (ConflictoDeImeiException) // Lo cargaron a la vez.
        {
            return Resultado<CelularDto>.Falla(
                CelularValidacion.ImeiDuplicado((await celulares.ObtenerEnStockPorImeiAsync(imei, celular.Id, ct))!));
        }

        var costos = FichaDeCelular.PuedeVerCostos(usuarioActual) ? CostosCelularDto.Desde(celular, []) : null;
        return Resultado<CelularDto>.Ok(CelularDto.Desde(
            celular, [], costos, ventaAnterior: VentaAnteriorDto.Desde(await celulares.ObtenerVentaAnteriorAsync(celular, ct))));
    }
}
