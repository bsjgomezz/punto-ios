using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Auditoria;

namespace PuntoIOS.UnitTests.Accesorios;

/// <summary>S23.9: variantes (SKU, montos, límites) y su stock, que solo cambia con movimientos.</summary>
public class VarianteDeProductoTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid UsuarioId = Guid.NewGuid();

    private static VarianteDeProducto Nueva(int stockMinimo = 2, decimal precio = 15_000m, decimal? costo = null) =>
        VarianteDeProducto.Crear(Guid.NewGuid(), Guid.NewGuid(), "Negro", "fun-001", precio, costo, stockMinimo, Ahora);

    private static MovimientoRegistrado Mover(VarianteDeProducto variante, string tipo, int cantidad, string? motivo = null) =>
        variante.RegistrarMovimiento(tipo, cantidad, motivo, null, UsuarioId, Ahora);

    [Fact]
    public void Nace_activa_sin_stock_y_con_el_sku_en_mayusculas()
    {
        var variante = Nueva();

        Assert.Equal("FUN-001", variante.Sku);
        Assert.Equal(0, variante.StockActual);
        Assert.True(variante.Activa);
        Assert.True(variante.StockBajo); // 0 ≤ 2
        Assert.Null(variante.AvisoStockBajoEn);
    }

    [Fact]
    public void El_sku_generado_tiene_el_prefijo_y_6_digitos()
    {
        Assert.Equal("ACC-000001", VarianteDeProducto.SkuGenerado(1));
        Assert.Equal("ACC-123456", VarianteDeProducto.SkuGenerado(123456));
        Assert.Equal("ACC-000042", VarianteDeProducto.NormalizarSku(" acc-000042 "));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("CON ESPACIO")]
    [InlineData("ÑANDÚ")]
    [InlineData("A/B")]
    public void Un_sku_invalido_no_se_normaliza(string sku)
    {
        Assert.Null(VarianteDeProducto.NormalizarSku(sku));
        Assert.Null(VarianteDeProducto.NormalizarSku(new string('A', VarianteDeProducto.LargoMaximoSku + 1)));
    }

    [Fact]
    public void Precio_mayor_a_cero_costo_cero_o_mas_y_ambos_con_tope()
    {
        Assert.Throws<ArgumentException>(() => Nueva(precio: 0m));
        Assert.Throws<ArgumentException>(() => Nueva(precio: 10.555m));
        Assert.Throws<ArgumentException>(() => Nueva(precio: VarianteDeProducto.MontoMaximo + 1));
        Assert.Throws<ArgumentException>(() => Nueva(costo: -1m));
        Assert.Equal(0m, Nueva(costo: 0m).Costo);
        Assert.Equal(VarianteDeProducto.MontoMaximo, Nueva(precio: VarianteDeProducto.MontoMaximo).Precio);
    }

    [Fact]
    public void Nombre_de_1_a_60_y_stock_minimo_de_0_a_9999()
    {
        Assert.Throws<ArgumentException>(() =>
            VarianteDeProducto.Crear(Guid.NewGuid(), Guid.NewGuid(), " ", "SKU", 1m, null, 0, Ahora));
        Assert.Throws<ArgumentException>(() =>
            VarianteDeProducto.Crear(Guid.NewGuid(), Guid.NewGuid(), new string('n', 61), "SKU", 1m, null, 0, Ahora));
        Assert.Throws<ArgumentException>(() => Nueva(stockMinimo: -1));
        Assert.Throws<ArgumentException>(() => Nueva(stockMinimo: VarianteDeProducto.StockMinimoMaximo + 1));
        Assert.Equal("A", VarianteDeProducto.Crear(Guid.NewGuid(), Guid.NewGuid(), "A", "SKU", 1m, null, 0, Ahora).Nombre);
    }

    [Fact]
    public void Cada_movimiento_suma_o_resta_segun_su_tipo_y_guarda_el_stock_resultante()
    {
        var variante = Nueva();

        var ingreso = Mover(variante, TiposDeMovimientoDeStock.Ingreso, 10).Movimiento;
        Mover(variante, TiposDeMovimientoDeStock.AjusteNegativo, 3, "Rotura en vidriera");
        Mover(variante, TiposDeMovimientoDeStock.Devolucion, 1);
        var ultimo = Mover(variante, TiposDeMovimientoDeStock.AjustePositivo, 2, "Recuento").Movimiento;

        Assert.Equal(10, ingreso.StockResultante);
        Assert.Equal(10, ingreso.Cantidad);
        Assert.Equal(10, ultimo.StockResultante);
        Assert.Equal(10, variante.StockActual);
        Assert.Equal(2, ultimo.Cantidad); // siempre positiva
        Assert.Equal("Recuento", ultimo.Motivo);
        Assert.Equal(UsuarioId, ultimo.UsuarioId);
        Assert.Equal(variante.Id, ultimo.VarianteId);
        Assert.Equal(variante.ProductoId, ultimo.ProductoId);
    }

    [Fact]
    public void El_stock_nunca_queda_negativo()
    {
        var variante = Nueva();
        Mover(variante, TiposDeMovimientoDeStock.Ingreso, 2);

        Assert.False(variante.AdmiteMovimiento(TiposDeMovimientoDeStock.AjusteNegativo, 3));
        Assert.True(variante.AdmiteMovimiento(TiposDeMovimientoDeStock.AjusteNegativo, 2));
        Assert.Throws<InvalidOperationException>(() => Mover(variante, TiposDeMovimientoDeStock.AjusteNegativo, 3, "Error de carga"));
        Assert.Equal(2, variante.StockActual);

        Mover(variante, TiposDeMovimientoDeStock.AjusteNegativo, 2, "Error de carga");
        Assert.Equal(0, variante.StockActual);
        Assert.False(variante.AdmiteMovimiento(TiposDeMovimientoDeStock.Venta, 1));
    }

    [Fact]
    public void Los_ajustes_exigen_motivo_y_el_costo_unitario_solo_va_en_un_ingreso()
    {
        var variante = Nueva();

        Assert.Throws<ArgumentException>(() => Mover(variante, TiposDeMovimientoDeStock.AjustePositivo, 1));
        Assert.Throws<ArgumentException>(() => Mover(variante, TiposDeMovimientoDeStock.AjustePositivo, 1, "ok"));
        Assert.Throws<ArgumentException>(() => Mover(variante, TiposDeMovimientoDeStock.Ingreso, 1, new string('m', 201)));
        Assert.Throws<ArgumentException>(() => Mover(variante, TiposDeMovimientoDeStock.Ingreso, 0));
        Assert.Throws<ArgumentException>(() => Mover(variante, TiposDeMovimientoDeStock.Ingreso, MovimientoDeStock.CantidadMaxima + 1));
        Assert.Throws<ArgumentException>(() => Mover(variante, "regalo", 1));
        Assert.Throws<ArgumentException>(() =>
            variante.RegistrarMovimiento(TiposDeMovimientoDeStock.Devolucion, 1, null, 100m, UsuarioId, Ahora));
        Assert.Throws<ArgumentException>(() =>
            variante.RegistrarMovimiento(TiposDeMovimientoDeStock.Ingreso, 1, null, -1m, UsuarioId, Ahora));

        var ingreso = variante.RegistrarMovimiento(TiposDeMovimientoDeStock.Ingreso, 1, "  ", 8_000m, UsuarioId, Ahora).Movimiento;
        Assert.Equal(8_000m, ingreso.CostoUnitario);
        Assert.Null(ingreso.Motivo);
        Assert.Equal(1, variante.StockActual);
        Assert.False(TiposDeMovimientoDeStock.Manuales.Contains(TiposDeMovimientoDeStock.Venta));
    }

    [Fact]
    public void El_stock_bajo_avisa_una_sola_vez_por_cruce_hacia_abajo()
    {
        var variante = Nueva(stockMinimo: 2);

        Assert.False(Mover(variante, TiposDeMovimientoDeStock.Ingreso, 5).AvisarStockBajo);
        Assert.False(Mover(variante, TiposDeMovimientoDeStock.AjusteNegativo, 2, "Rotura").AvisarStockBajo); // 3 > 2

        Assert.True(Mover(variante, TiposDeMovimientoDeStock.AjusteNegativo, 1, "Rotura").AvisarStockBajo); // 3 → 2
        Assert.Equal(Ahora, variante.AvisoStockBajoEn);
        Assert.True(variante.StockBajo);

        // Sigue bajando o sube sin pasar el mínimo: no vuelve a avisar.
        Assert.False(Mover(variante, TiposDeMovimientoDeStock.AjusteNegativo, 1, "Rotura").AvisarStockBajo);
        Assert.False(Mover(variante, TiposDeMovimientoDeStock.Devolucion, 1).AvisarStockBajo);
        Assert.NotNull(variante.AvisoStockBajoEn);

        // Sube por encima del mínimo (se rearma) y vuelve a cruzar: avisa de nuevo.
        Assert.False(Mover(variante, TiposDeMovimientoDeStock.Ingreso, 4).AvisarStockBajo);
        Assert.Null(variante.AvisoStockBajoEn);
        Assert.True(Mover(variante, TiposDeMovimientoDeStock.AjusteNegativo, 4, "Rotura").AvisarStockBajo);
    }

    [Fact]
    public void Una_variante_inactiva_no_avisa_stock_bajo()
    {
        var variante = Nueva(stockMinimo: 1);
        Mover(variante, TiposDeMovimientoDeStock.Ingreso, 3);
        variante.Actualizar("Negro", "FUN-001", 15_000m, actualizarCosto: false, null, 1, activa: false);

        Assert.False(Mover(variante, TiposDeMovimientoDeStock.AjusteNegativo, 3, "Baja del modelo").AvisarStockBajo);
        Assert.False(variante.StockBajo);
    }

    [Fact]
    public void Editar_no_toca_el_stock_y_sin_permiso_de_costos_conserva_el_costo()
    {
        var variante = Nueva(costo: 9_000m);
        Mover(variante, TiposDeMovimientoDeStock.Ingreso, 4);

        var cambios = variante.Actualizar("Negro mate", "fun-002", 16_000m, actualizarCosto: false, null, 3, activa: true);

        Assert.Equal(9_000m, variante.Costo);
        Assert.Equal(4, variante.StockActual);
        Assert.Equal(
            [
                new CambioDeCampo("nombre", "Negro", "Negro mate"),
                new CambioDeCampo("sku", "FUN-001", "FUN-002"),
                new CambioDeCampo("precio", "15000.00", "16000.00"),
                new CambioDeCampo("stock_minimo", "2", "3"),
            ],
            cambios);

        var conCosto = variante.Actualizar("Negro mate", "FUN-002", 16_000m, actualizarCosto: true, null, 3, activa: true);
        Assert.Equal([new CambioDeCampo("costo", "9000.00", null)], conCosto);
        Assert.Null(variante.Costo);
    }

    [Fact]
    public void Bajar_el_minimo_por_debajo_del_stock_rearma_el_aviso()
    {
        var variante = Nueva(stockMinimo: 3);
        Mover(variante, TiposDeMovimientoDeStock.Ingreso, 4);
        Assert.True(Mover(variante, TiposDeMovimientoDeStock.AjusteNegativo, 1, "Rotura").AvisarStockBajo); // 4 → 3

        variante.Actualizar("Negro", "FUN-001", 15_000m, actualizarCosto: false, null, 1, activa: true);

        Assert.Null(variante.AvisoStockBajoEn);
        Assert.True(Mover(variante, TiposDeMovimientoDeStock.AjusteNegativo, 2, "Rotura").AvisarStockBajo); // 3 → 1
    }

    [Fact]
    public void Reservar_y_liberar_mueven_lo_reservado_y_lo_disponible_sin_tocar_el_stock()
    {
        var variante = Nueva(stockMinimo: 0);
        Mover(variante, TiposDeMovimientoDeStock.Ingreso, 5);

        variante.Reservar(3);
        Assert.Equal((5, 3, 2), (variante.StockActual, variante.StockReservado, variante.Disponible));
        Assert.Throws<InvalidOperationException>(() => variante.Reservar(3));
        Assert.Throws<ArgumentException>(() => variante.Reservar(0));

        variante.LiberarReserva(2);
        Assert.Equal((5, 1, 4), (variante.StockActual, variante.StockReservado, variante.Disponible));
        Assert.Throws<InvalidOperationException>(() => variante.LiberarReserva(2));
        Assert.Throws<ArgumentException>(() => variante.LiberarReserva(-1));
    }

    [Fact]
    public void Un_movimiento_que_resta_no_puede_dejar_el_stock_por_debajo_de_lo_reservado()
    {
        var variante = Nueva(stockMinimo: 0);
        Mover(variante, TiposDeMovimientoDeStock.Ingreso, 5);
        variante.Reservar(3);

        Assert.True(variante.AdmiteMovimiento(TiposDeMovimientoDeStock.AjusteNegativo, 3)); // no queda negativo…
        Assert.False(variante.RespetaReservas(TiposDeMovimientoDeStock.AjusteNegativo, 3)); // …pero pisa la reserva
        Assert.True(variante.RespetaReservas(TiposDeMovimientoDeStock.AjusteNegativo, 2));
        Assert.True(variante.RespetaReservas(TiposDeMovimientoDeStock.Ingreso, 1));
        var error = Assert.Throws<InvalidOperationException>(
            () => Mover(variante, TiposDeMovimientoDeStock.AjusteNegativo, 3, "Rotura en vidriera"));
        Assert.Contains("3 unidades reservadas", error.Message);
        Assert.Equal(5, variante.StockActual);

        Mover(variante, TiposDeMovimientoDeStock.AjusteNegativo, 2, "Rotura en vidriera");
        Assert.Equal((3, 3, 0), (variante.StockActual, variante.StockReservado, variante.Disponible));

        // La venta de un pedido entregado se registra después de liberar su reserva.
        variante.LiberarReserva(3);
        Mover(variante, TiposDeMovimientoDeStock.Venta, 3, "Pedido PED-000001");
        Assert.Equal((0, 0, 0), (variante.StockActual, variante.StockReservado, variante.Disponible));
    }

    [Fact]
    public void El_stock_bajo_sigue_mirando_el_stock_actual_y_no_lo_disponible()
    {
        var variante = Nueva(stockMinimo: 2);
        Mover(variante, TiposDeMovimientoDeStock.Ingreso, 5);

        variante.Reservar(5);

        Assert.Equal(0, variante.Disponible);
        Assert.False(variante.StockBajo);
        Assert.Null(variante.AvisoStockBajoEn);
    }
}
