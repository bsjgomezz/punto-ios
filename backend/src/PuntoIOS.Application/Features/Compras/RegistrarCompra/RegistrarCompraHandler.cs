using System.Globalization;
using PuntoIOS.Application.Common.Multilocal;
using PuntoIOS.Application.Common.Operaciones;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Auditoria.Puertos;
using PuntoIOS.Application.Features.Compras.Puertos;
using PuntoIOS.Application.Features.Finanzas;
using PuntoIOS.Application.Features.Finanzas.Puertos;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Application.Features.Proveedores;
using PuntoIOS.Application.Features.Proveedores.Puertos;
using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Compras;
using PuntoIOS.Domain.Finanzas;
using PuntoIOS.Domain.Operaciones;

namespace PuntoIOS.Application.Features.Compras.RegistrarCompra;

/// <param name="Fecha">Día de la compra (el del comprobante); null = hoy (día de Argentina). No puede ser futuro.</param>
/// <param name="CuentaPagoId">Cuenta de dinero con la que se pagó (opcional). Si se informa, registra un egreso "Mercadería".</param>
/// <param name="OperacionId">Id del envío que puso la pantalla (opcional): repetirlo no registra de nuevo (<see cref="OperacionesUnicas"/>).</param>
public sealed record RegistrarCompraCommand(
    Guid? ProveedorId,
    DateOnly? Fecha,
    string? Comprobante,
    string? Nota,
    IReadOnlyList<ItemDeCompraPedido>? Items,
    Guid? CuentaPagoId = null,
    Guid? OperacionId = null);

/// <summary>
/// Registra una compra a un proveedor (S29b) en UNA transacción: con las variantes bloqueadas <c>FOR NO KEY UPDATE</c>
/// (siempre ordenadas por id), por cada ítem registra un movimiento <c>compra</c> (motivo "Compra C-000123", con el costo unitario)
/// y lleva el costo de la variante al promedio ponderado (<see cref="VarianteDeProducto.RegistrarCompra"/>). Sirve para
/// accesorios y repuestos por igual (alcanza compras.gestionar). Validaciones: proveedor obligatorio y del local (400
/// <c>proveedor_inexistente</c>) y activo (409 <c>proveedor_inactivo</c>); de 1 a 100 ítems (400 <c>items_invalidos</c>)
/// sin repetir variante (400 <c>variantes_repetidas</c>); cantidad 1–9999 (400 <c>cantidad_invalida</c>); costo unitario
/// obligatorio, de 0 a 99.999.999,99 con 2 decimales (400 <c>costo_unitario_invalido</c>); variante del local (400
/// <c>variante_inexistente</c>); comprobante hasta 60, nota hasta 500 y fecha no futura (400 <c>comprobante_invalido</c>,
/// <c>nota_invalida</c>, <c>fecha_invalida</c>). Audita la compra (entidad <c>compra</c>) y el movimiento de cada producto.
/// "Pagada con" (<c>CuentaPagoId</c>, opcional, S31): egreso categoría "Mercadería" por el total en esa cuenta, en la misma
/// transacción; 400 <c>cuenta_inexistente</c> si no es una cuenta del local, 409 <c>cuenta_inactiva</c>.
/// </summary>
public sealed class RegistrarCompraHandler(
    OperacionesUnicas operaciones,
    ICompraRepositorio compras,
    IProveedorRepositorio proveedores,
    IAuditoriaRepositorio auditoria,
    IDirectorioDeUsuarios directorio,
    RegistradorDeMovimientosDeDinero finanzas,
    ILocalActual local,
    ICurrentUserAccessor usuarioActual,
    TimeProvider reloj,
    IFinanzasRepositorio libro)
{
    public async Task<Resultado<CompraDto>> HandleAsync(RegistrarCompraCommand comando, CancellationToken ct)
    {
        var ahora = reloj.GetUtcNow();
        if (Validar(comando, ahora) is { } error)
        {
            return Resultado<CompraDto>.Falla(error);
        }

        var items = comando.Items!
            .Select(i => (VarianteId: i.VarianteId!.Value, Cantidad: i.Cantidad!.Value, CostoUnitario: i.CostoUnitario!.Value))
            .ToList();
        var fecha = comando.Fecha ?? ComprasErrores.Hoy(ahora);
        return await compras.EjecutarEnTransaccionAsync(
            transaccion => operaciones.EjecutarAsync(
                comando.OperacionId,
                TiposDeOperacion.Compra,
                comando with { OperacionId = null },
                compra => compra.Id,
                RecuperarAsync,
                token => RegistrarAsync(comando.ProveedorId!.Value, fecha, comando, items, ahora, token),
                transaccion),
            ct);
    }

    /// <summary>La compra que ya se registró con ese id de operación.</summary>
    private async Task<Resultado<CompraDto>> RecuperarAsync(Guid id, CancellationToken ct) =>
        Resultado<CompraDto>.Ok(await FichaDeCompra.ArmarAsync(
            (await compras.ObtenerPorIdAsync(id, ct))!, proveedores, directorio, libro, ct));

    private async Task<Resultado<CompraDto>> RegistrarAsync(
        Guid proveedorId,
        DateOnly fecha,
        RegistrarCompraCommand comando,
        List<(Guid VarianteId, int Cantidad, decimal CostoUnitario)> items,
        DateTimeOffset ahora,
        CancellationToken ct)
    {
        var proveedor = await proveedores.ObtenerPorIdAsync(proveedorId, ct);
        if (proveedor is null)
        {
            return Resultado<CompraDto>.Falla(ErroresDeProveedores.ProveedorInexistente());
        }

        if (!proveedor.Activo)
        {
            return Resultado<CompraDto>.Falla(ErroresDeProveedores.ProveedorInactivo());
        }

        var ids = items.Select(i => i.VarianteId).ToList();
        await compras.BloquearVariantesAsync(ids, ct);
        var variantes = await compras.ObtenerVariantesAsync(ids, ct);
        foreach (var item in items)
        {
            if (!variantes.TryGetValue(item.VarianteId, out var enStock))
            {
                return Resultado<CompraDto>.Falla(ComprasErrores.VarianteInexistente(item.VarianteId));
            }

            if (!enStock.Variante.AdmiteMovimiento(TiposDeMovimientoDeStock.Compra, item.Cantidad))
            {
                return Resultado<CompraDto>.Falla(ComprasErrores.StockMaximo(item.VarianteId));
            }
        }

        var usuarioId = usuarioActual.GetCurrentUser()?.UsuarioId;
        var numero = CompraAProveedor.NumeroGenerado(await compras.ReservarNumeroAsync(ct));
        var compra = CompraAProveedor.Registrar(
            local.LocalId,
            numero,
            proveedor.Id,
            fecha,
            comando.Comprobante,
            comando.Nota,
            items.Select(i =>
            {
                var enStock = variantes[i.VarianteId];
                return ItemDeCompra.Crear(
                    i.VarianteId, enStock.Producto.Id, enStock.Producto.Nombre, enStock.Variante.Nombre, i.Cantidad, i.CostoUnitario);
            }).ToList(),
            usuarioId,
            ahora);
        compras.Agregar(compra);

        var motivo = compra.MotivoDeMovimiento();
        foreach (var item in items)
        {
            var (variante, producto) = variantes[item.VarianteId];
            var stockAntes = variante.StockActual;
            var costoAntes = variante.Costo;
            var registrado = variante.RegistrarCompra(item.Cantidad, item.CostoUnitario, motivo, usuarioId, ahora);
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
                    new CambioDeCampo("movimiento", null, TiposDeMovimientoDeStock.Compra),
                    new CambioDeCampo("cantidad", null, Entero(item.Cantidad)),
                    new CambioDeCampo("stock", Entero(stockAntes), Entero(variante.StockActual)),
                    new CambioDeCampo(
                        "costo", VarianteDeProducto.FormatearMonto(costoAntes), VarianteDeProducto.FormatearMonto(variante.Costo)),
                    new CambioDeCampo("compra", null, compra.Numero),
                ]));
        }

        auditoria.Agregar(RegistroAuditoria.Registrar(
            local.LocalId,
            EntidadesAuditadas.Compra,
            compra.Id,
            AccionesAuditadas.Creado,
            usuarioId,
            ahora,
            [
                new CambioDeCampo("numero", null, compra.Numero),
                new CambioDeCampo("proveedor", null, proveedor.Id.ToString()),
                new CambioDeCampo("fecha", null, compra.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
                new CambioDeCampo("comprobante", null, compra.Comprobante),
                new CambioDeCampo("items", null, Entero(compra.Items.Count)),
                new CambioDeCampo("unidades", null, Entero(compra.CantidadDeUnidades)),
                new CambioDeCampo("total", null, VarianteDeProducto.FormatearMonto(compra.Total)),
            ]));

        // "Pagada con" (S31, opcional): egreso "Mercadería" en esa cuenta, en la misma transacción. Sin cuenta, la compra
        // queda sin pago registrado (no mueve plata).
        if (comando.CuentaPagoId is { } cuentaPagoId && cuentaPagoId != Guid.Empty)
        {
            var errorPago = await finanzas.RegistrarEgresoEnCuentaAsync(
                cuentaPagoId,
                compra.Total,
                CategoriasDeMovimientoDeDinero.Mercaderia,
                OrigenesDeMovimientoDeDinero.Compra,
                compra.Id,
                $"Compra {compra.Numero}",
                usuarioId,
                ahora,
                ct);
            if (errorPago is not null)
            {
                return Resultado<CompraDto>.Falla(errorPago);
            }
        }

        await compras.GuardarCambiosAsync(ct);

        return Resultado<CompraDto>.Ok(await FichaDeCompra.ArmarAsync(compra, proveedores, directorio, libro, ct));
    }

    private static Error? Validar(RegistrarCompraCommand comando, DateTimeOffset ahora)
    {
        if (comando.ProveedorId is not { } proveedorId || proveedorId == Guid.Empty)
        {
            return ComprasErrores.Invalido("proveedor_obligatorio", "Elegí el proveedor.");
        }

        if (comando.Items is not { Count: >= CompraAProveedor.MinimoItems and <= CompraAProveedor.MaximoItems } items)
        {
            return ComprasErrores.Invalido(
                "items_invalidos",
                $"Una compra lleva de {CompraAProveedor.MinimoItems} a {CompraAProveedor.MaximoItems} ítems.");
        }

        foreach (var item in items)
        {
            if (item is null || item.VarianteId is not { } varianteId || varianteId == Guid.Empty)
            {
                return ComprasErrores.Invalido("variante_obligatoria", "Elegí la variante de cada ítem.");
            }

            if (item.Cantidad is not { } cantidad || !CompraAProveedor.CantidadEsValida(cantidad))
            {
                return ComprasErrores.Invalido(
                    "cantidad_invalida",
                    $"La cantidad de cada ítem va de {CompraAProveedor.CantidadMinimaPorItem} a {CompraAProveedor.CantidadMaximaPorItem}.");
            }

            if (item.CostoUnitario is not { } costo || !CompraAProveedor.CostoUnitarioEsValido(costo))
            {
                return ComprasErrores.Invalido(
                    "costo_unitario_invalido",
                    "El costo unitario es obligatorio, no puede ser negativo, admite hasta 2 decimales y no puede superar 99.999.999,99.");
            }
        }

        if (items.Select(i => i.VarianteId).Distinct().Count() != items.Count)
        {
            return ComprasErrores.Invalido("variantes_repetidas", "Cada variante va una sola vez en la compra: sumá las cantidades.");
        }

        if (!CompraAProveedor.ComprobanteEsValido(comando.Comprobante))
        {
            return ComprasErrores.Invalido(
                "comprobante_invalido", $"El comprobante admite hasta {CompraAProveedor.LargoMaximoComprobante} caracteres.");
        }

        if (!CompraAProveedor.NotaEsValida(comando.Nota))
        {
            return ComprasErrores.Invalido("nota_invalida", $"La nota admite hasta {CompraAProveedor.LargoMaximoNota} caracteres.");
        }

        if (comando.Fecha is { } fecha && fecha > ComprasErrores.Hoy(ahora))
        {
            return ComprasErrores.Invalido("fecha_invalida", "La fecha de la compra no puede ser posterior a hoy.");
        }

        return null;
    }

    private static string Entero(int valor) => valor.ToString(CultureInfo.InvariantCulture);
}
