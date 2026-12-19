using System.Globalization;
using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Clientes.Puertos;
using PuntoIOS.Application.Features.Finanzas;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Application.Features.Mostrador.Puertos;
using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Finanzas;
using PuntoIOS.Domain.Mostrador;

namespace PuntoIOS.Application.Features.Mostrador.AnularVenta;

public sealed record AnularVentaDeMostradorCommand(Guid VentaId, string? Motivo);

/// <summary>
/// Anula una venta de mostrador (S30b) con motivo (3 a 300; 400 <c>motivo_obligatorio</c> / <c>motivo_invalido</c>), en
/// una transacción con la venta y sus variantes bloqueadas (venta primero; variantes ordenadas por id). Por cada ítem
/// registra un movimiento <c>devolucion</c> (motivo "Anulación de venta V-000045") que devuelve lo vendido. Si una variante
/// ya no existe o devolver superaría el stock máximo, 409 <c>stock_maximo</c>. Ya anulada: 409 <c>venta_ya_anulada</c>.
/// Audita la venta (<c>anulada</c>) y el movimiento de cada producto.
/// </summary>
public sealed class AnularVentaDeMostradorHandler(
    IVentaDeMostradorRepositorio ventas,
    IClienteRepositorio clientes,
    IAuditoriaRepositorio auditoria,
    IDirectorioDeUsuarios directorio,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj,
    RegistradorDeMovimientosDeDinero movimientos)
{
    public async Task<Resultado<VentaDeMostradorDto>> HandleAsync(AnularVentaDeMostradorCommand comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.Motivo))
        {
            return Resultado<VentaDeMostradorDto>.Falla(
                ErroresDeMostrador.Invalido("motivo_obligatorio", "Escribí el motivo de la anulación."));
        }

        if (!VentaDeMostrador.MotivoEsValido(comando.Motivo))
        {
            return Resultado<VentaDeMostradorDto>.Falla(ErroresDeMostrador.Invalido(
                "motivo_invalido",
                $"El motivo tiene que tener entre {VentaDeMostrador.LargoMinimoMotivo} y {VentaDeMostrador.LargoMaximoMotivo} caracteres."));
        }

        return await ventas.EjecutarEnTransaccionAsync(token => AnularAsync(comando, token), ct);
    }

    private async Task<Resultado<VentaDeMostradorDto>> AnularAsync(AnularVentaDeMostradorCommand comando, CancellationToken ct)
    {
        await ventas.BloquearVentaAsync(comando.VentaId, ct);
        var venta = await ventas.ObtenerPorIdAsync(comando.VentaId, ct);
        if (venta is null)
        {
            return Resultado<VentaDeMostradorDto>.Falla(ErroresDeMostrador.Inexistente());
        }

        if (venta.EstaAnulada)
        {
            return Resultado<VentaDeMostradorDto>.Falla(ErroresDeMostrador.YaAnulada());
        }

        var ids = venta.Items.Select(i => i.VarianteId).ToList();
        await ventas.BloquearVariantesAsync(ids, ct);
        var variantes = await ventas.ObtenerVariantesAsync(ids, ct);
        foreach (var item in venta.Items)
        {
            if (!variantes.TryGetValue(item.VarianteId, out var enStock)
                || !enStock.Variante.AdmiteMovimiento(TiposDeMovimientoDeStock.Devolucion, item.Cantidad))
            {
                return Resultado<VentaDeMostradorDto>.Falla(new Error(
                    TipoError.Conflicto,
                    "stock_maximo",
                    "No se puede devolver el stock de uno de los productos.",
                    new Dictionary<string, object?> { ["varianteId"] = item.VarianteId }));
            }
        }

        var usuarioId = usuarioActual.GetCurrentUser()?.UsuarioId;
        var ahora = reloj.GetUtcNow();
        var motivo = venta.MotivoDeAnulacion();
        foreach (var item in venta.Items)
        {
            var (variante, producto) = variantes[item.VarianteId];
            var stockAntes = variante.StockActual;
            var registrado = variante.RegistrarMovimiento(
                TiposDeMovimientoDeStock.Devolucion, item.Cantidad, motivo, null, usuarioId, ahora);
            ventas.AgregarMovimiento(registrado.Movimiento);
            auditoria.Agregar(RegistroAuditoria.Registrar(
                local.LocalId,
                EntidadesAuditadas.Producto,
                producto.Id,
                AccionesAuditadas.StockMovido,
                usuarioId,
                ahora,
                [
                    new CambioDeCampo("variante", null, variante.Id.ToString()),
                    new CambioDeCampo("movimiento", null, TiposDeMovimientoDeStock.Devolucion),
                    new CambioDeCampo("cantidad", null, Entero(item.Cantidad)),
                    new CambioDeCampo("stock", Entero(stockAntes), Entero(variante.StockActual)),
                    new CambioDeCampo("venta", null, venta.Numero),
                ]));
        }

        venta.Anular(comando.Motivo, usuarioId, ahora);
        auditoria.Agregar(RegistroAuditoria.Registrar(
            local.LocalId,
            EntidadesAuditadas.VentaMostrador,
            venta.Id,
            AccionesAuditadas.Anulada,
            usuarioId,
            ahora,
            [
                new CambioDeCampo("estado", EstadosDeVentaDeMostrador.Registrada, EstadosDeVentaDeMostrador.Anulada),
                new CambioDeCampo("motivo", null, venta.MotivoAnulacion),
            ]));

        // Contraasiento del cobro (S31): egreso en la misma cuenta donde entró, en la misma transacción.
        var errorMovimiento = await movimientos.RevertirAsync(
            OrigenesDeMovimientoDeDinero.Mostrador,
            venta.Id,
            TiposDeMovimientoDeDinero.Ingreso,
            $"Anulación venta mostrador {venta.Numero}",
            usuarioId,
            ahora,
            ct,
            new ContrapartidaSinOriginal(venta.MetodoPago, venta.Total, CategoriasDeMovimientoDeDinero.VentaMostrador));
        if (errorMovimiento is not null)
        {
            return Resultado<VentaDeMostradorDto>.Falla(errorMovimiento);
        }

        await ventas.GuardarCambiosAsync(ct);

        return Resultado<VentaDeMostradorDto>.Ok(await FichaDeVenta.ArmarAsync(venta, directorio, clientes, ct));
    }

    private static string Entero(int valor) => valor.ToString(CultureInfo.InvariantCulture);
}
