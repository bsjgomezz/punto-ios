using System.Globalization;
using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Accesorios.Stock;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Compras.Puertos;
using PuntoIOS.Application.Features.Finanzas;
using PuntoIOS.Application.Features.Finanzas.Puertos;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Application.Features.Proveedores.Puertos;
using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Compras;
using PuntoIOS.Domain.Finanzas;

namespace PuntoIOS.Application.Features.Compras.AnularCompra;

public sealed record AnularCompraCommand(Guid CompraId, string? Motivo);

/// <summary>
/// Anula una compra (S29b) con motivo (3 a 300; 400 <c>motivo_obligatorio</c> / <c>motivo_invalido</c>), en una
/// transacción con la compra y sus variantes bloqueadas (compra primero; variantes ordenadas por id). Por cada ítem
/// registra un movimiento <c>anulacion_compra</c> (motivo "Anulación de compra C-000123") que resta lo que la compra sumó.
/// Si alguna variante no tiene sin reservar (<c>StockActual − StockReservado</c>) lo que hay que restar, no anula nada:
/// 409 <c>stock_insuficiente</c> con la lista en <c>items</c>. NO recalcula el costo (el promedio no se "des-promedia").
/// Ya anulada: 409 <c>compra_ya_anulada</c>. Si una variante cruza hacia abajo su mínimo, avisa como cualquier
/// movimiento. Audita la compra (<c>anulada</c>) y el movimiento de cada producto. Si la compra se registró pagada (S31,
/// egreso "Mercadería"), registra el contraasiento: ingreso en la misma cuenta, en la misma transacción.
/// </summary>
public sealed class AnularCompraHandler(
    ICompraRepositorio compras,
    IProveedorRepositorio proveedores,
    IAuditoriaRepositorio auditoria,
    NotificadorDeStockBajo notificador,
    IDirectorioDeUsuarios directorio,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj,
    RegistradorDeMovimientosDeDinero finanzas,
    IFinanzasRepositorio libro)
{
    public async Task<Resultado<CompraDto>> HandleAsync(AnularCompraCommand comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.Motivo))
        {
            return Resultado<CompraDto>.Falla(ComprasErrores.Invalido("motivo_obligatorio", "Escribí el motivo de la anulación."));
        }

        if (!CompraAProveedor.MotivoEsValido(comando.Motivo))
        {
            return Resultado<CompraDto>.Falla(ComprasErrores.Invalido(
                "motivo_invalido",
                $"El motivo tiene que tener entre {CompraAProveedor.LargoMinimoMotivo} y {CompraAProveedor.LargoMaximoMotivo} caracteres."));
        }

        return await compras.EjecutarEnTransaccionAsync(token => AnularAsync(comando, token), ct);
    }

    private async Task<Resultado<CompraDto>> AnularAsync(AnularCompraCommand comando, CancellationToken ct)
    {
        await compras.BloquearCompraAsync(comando.CompraId, ct);
        var compra = await compras.ObtenerPorIdAsync(comando.CompraId, ct);
        if (compra is null)
        {
            return Resultado<CompraDto>.Falla(ComprasErrores.Inexistente());
        }

        if (compra.EstaAnulada)
        {
            return Resultado<CompraDto>.Falla(ComprasErrores.YaAnulada());
        }

        var ids = compra.Items.Select(i => i.VarianteId).ToList();
        await compras.BloquearVariantesAsync(ids, ct);
        var variantes = await compras.ObtenerVariantesAsync(ids, ct);

        var faltantes = new List<ItemSinStockParaAnularDto>();
        foreach (var item in compra.Items)
        {
            var variante = variantes.GetValueOrDefault(item.VarianteId)?.Variante;
            if (variante is null
                || !variante.AdmiteMovimiento(TiposDeMovimientoDeStock.AnulacionCompra, item.Cantidad)
                || !variante.RespetaReservas(TiposDeMovimientoDeStock.AnulacionCompra, item.Cantidad))
            {
                faltantes.Add(new ItemSinStockParaAnularDto(
                    item.VarianteId, item.ProductoNombre, item.VarianteNombre, item.Cantidad, Math.Max(variante?.Disponible ?? 0, 0)));
            }
        }

        if (faltantes.Count > 0)
        {
            return Resultado<CompraDto>.Falla(ComprasErrores.StockInsuficiente(faltantes));
        }

        var usuarioId = usuarioActual.GetCurrentUser()?.UsuarioId;
        var ahora = reloj.GetUtcNow();
        var motivoMovimiento = compra.MotivoDeAnulacion();
        foreach (var item in compra.Items)
        {
            var (variante, producto) = variantes[item.VarianteId];
            var stockAntes = variante.StockActual;
            var registrado = variante.RegistrarMovimiento(
                TiposDeMovimientoDeStock.AnulacionCompra, item.Cantidad, motivoMovimiento, null, usuarioId, ahora);
            compras.AgregarMovimiento(registrado.Movimiento);
            auditoria.Agregar(RegistroAuditoria.Registrar(
                local.LocalId,
                EntidadesAuditadas.Producto,
                producto.Id,
                AccionesAuditadas.StockMovido,
                usuarioId,
                ahora,
                [
                    new CambioDeCampo("variante", null, variante.Id.ToString()),
                    new CambioDeCampo("movimiento", null, TiposDeMovimientoDeStock.AnulacionCompra),
                    new CambioDeCampo("cantidad", null, Entero(item.Cantidad)),
                    new CambioDeCampo("stock", Entero(stockAntes), Entero(variante.StockActual)),
                    new CambioDeCampo("compra", null, compra.Numero),
                ]));

            if (registrado.AvisarStockBajo)
            {
                await notificador.StockBajoAsync(producto, variante, ahora, ct);
            }
        }

        compra.Anular(comando.Motivo, usuarioId, ahora);
        auditoria.Agregar(RegistroAuditoria.Registrar(
            local.LocalId,
            EntidadesAuditadas.Compra,
            compra.Id,
            AccionesAuditadas.Anulada,
            usuarioId,
            ahora,
            [
                new CambioDeCampo("estado", EstadosDeCompra.Registrada, EstadosDeCompra.Anulada),
                new CambioDeCampo("motivo", null, compra.MotivoAnulacion),
            ]));

        // Compra pagada: vuelve la plata a la cuenta con la que se pagó. Sin pago registrado, no hay nada que revertir.
        var errorPago = await finanzas.RevertirAsync(
            OrigenesDeMovimientoDeDinero.Compra,
            compra.Id,
            TiposDeMovimientoDeDinero.Egreso,
            $"Anulación compra {compra.Numero}",
            usuarioId,
            ahora,
            ct);
        if (errorPago is not null)
        {
            return Resultado<CompraDto>.Falla(errorPago);
        }

        await compras.GuardarCambiosAsync(ct);

        return Resultado<CompraDto>.Ok(await FichaDeCompra.ArmarAsync(compra, proveedores, directorio, libro, ct));
    }

    private static string Entero(int valor) => valor.ToString(CultureInfo.InvariantCulture);
}
