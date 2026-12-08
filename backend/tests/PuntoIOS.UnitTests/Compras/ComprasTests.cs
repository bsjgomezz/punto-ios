using PuntoIOS.Application.Features.Accesorios;
using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Compras;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Proveedores;

namespace PuntoIOS.UnitTests.Compras;

/// <summary>S29b: costo promedio ponderado, compra y anulación sobre la variante.</summary>
public class CostoPromedioTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid UsuarioId = Guid.NewGuid();

    private static VarianteDeProducto Nueva(decimal? costo = null, int stockMinimo = 2) =>
        VarianteDeProducto.Crear(Guid.NewGuid(), Guid.NewGuid(), "OLED", "rep-001", 90_000m, costo, stockMinimo, Ahora);

    [Fact]
    public void Sin_costo_anterior_el_costo_es_el_de_la_compra()
    {
        Assert.Equal(200m, VarianteDeProducto.CostoPromedio(10, null, 5, 200m));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void Sin_stock_el_costo_es_el_de_la_compra_aunque_hubiera_costo(int stockAntes)
    {
        Assert.Equal(200m, VarianteDeProducto.CostoPromedio(stockAntes, 100m, 5, 200m));
    }

    [Fact]
    public void Con_stock_y_costo_es_el_promedio_ponderado()
    {
        Assert.Equal(150m, VarianteDeProducto.CostoPromedio(10, 100m, 10, 200m));
        Assert.Equal(175m, VarianteDeProducto.CostoPromedio(10, 100m, 30, 200m));
        Assert.Equal(100m, VarianteDeProducto.CostoPromedio(10, 100m, 5, 100m));
        Assert.Equal(66.67m, VarianteDeProducto.CostoPromedio(2, 100m, 1, 0m)); // 200 / 3 = 66,666…
    }

    [Fact]
    public void Redondea_a_dos_decimales_y_el_medio_centavo_se_aleja_del_cero()
    {
        // (1 × 10,00 + 1 × 10,01) / 2 = 10,005 → 10,01 (el redondeo bancario daría 10,00).
        Assert.Equal(10.01m, VarianteDeProducto.CostoPromedio(1, 10.00m, 1, 10.01m));

        // (3 × 10,00 + 1 × 10,01) / 4 = 10,0025 → 10,00.
        Assert.Equal(10.00m, VarianteDeProducto.CostoPromedio(3, 10.00m, 1, 10.01m));

        // (2 × 0,01 + 1 × 0,02) / 3 = 0,01333… → 0,01.
        Assert.Equal(0.01m, VarianteDeProducto.CostoPromedio(2, 0.01m, 1, 0.02m));
    }

    [Fact]
    public void Nunca_sale_del_rango_entre_los_dos_costos_ni_desborda_con_los_topes()
    {
        var maximo = VarianteDeProducto.MontoMaximo;
        Assert.Equal(maximo, VarianteDeProducto.CostoPromedio(VarianteDeProducto.StockMaximo - 9999, maximo, 9999, maximo));
        var mezcla = VarianteDeProducto.CostoPromedio(VarianteDeProducto.StockMaximo - 9999, 0m, 9999, maximo);
        Assert.InRange(mezcla, 0m, maximo);
    }

    [Fact]
    public void Registrar_compra_suma_stock_guarda_el_costo_en_el_movimiento_y_promedia()
    {
        var variante = Nueva(costo: 100m);
        variante.RegistrarMovimiento(TiposDeMovimientoDeStock.Ingreso, 10, null, null, UsuarioId, Ahora);

        var registrado = variante.RegistrarCompra(10, 200m, "Compra C-000001", UsuarioId, Ahora);

        Assert.Equal(20, variante.StockActual);
        Assert.Equal(150m, variante.Costo);
        Assert.False(registrado.AvisarStockBajo);
        var movimiento = registrado.Movimiento;
        Assert.Equal(
            (TiposDeMovimientoDeStock.Compra, 10, 20, "Compra C-000001", (decimal?)200m, (Guid?)UsuarioId),
            (movimiento.Tipo, movimiento.Cantidad, movimiento.StockResultante, movimiento.Motivo, movimiento.CostoUnitario, movimiento.UsuarioId));
    }

    [Fact]
    public void Una_compra_sobre_una_variante_sin_costo_o_sin_stock_toma_el_costo_de_la_compra()
    {
        var sinCosto = Nueva();
        sinCosto.RegistrarMovimiento(TiposDeMovimientoDeStock.Ingreso, 4, null, null, UsuarioId, Ahora);
        sinCosto.RegistrarCompra(1, 80m, "Compra C-000002", UsuarioId, Ahora);
        Assert.Equal(80m, sinCosto.Costo);

        var sinStock = Nueva(costo: 500m);
        sinStock.RegistrarCompra(3, 80m, "Compra C-000003", UsuarioId, Ahora);
        Assert.Equal((3, (decimal?)80m), (sinStock.StockActual, sinStock.Costo));
    }

    [Fact]
    public void La_compra_rearma_el_aviso_de_stock_bajo_al_superar_el_minimo()
    {
        var variante = Nueva(stockMinimo: 2);
        variante.RegistrarMovimiento(TiposDeMovimientoDeStock.Ingreso, 5, null, null, UsuarioId, Ahora);
        Assert.True(variante.RegistrarMovimiento(TiposDeMovimientoDeStock.AjusteNegativo, 4, "Rotura", null, UsuarioId, Ahora).AvisarStockBajo);
        Assert.NotNull(variante.AvisoStockBajoEn);

        // 1 → 2: sigue en el mínimo, el aviso no se rearma (ni se repite).
        Assert.False(variante.RegistrarCompra(1, 10m, "Compra C-000004", UsuarioId, Ahora).AvisarStockBajo);
        Assert.NotNull(variante.AvisoStockBajoEn);

        // 2 → 5: supera el mínimo, el próximo cruce vuelve a avisar.
        variante.RegistrarCompra(3, 10m, "Compra C-000005", UsuarioId, Ahora);
        Assert.Null(variante.AvisoStockBajoEn);
        Assert.True(variante.RegistrarMovimiento(
            TiposDeMovimientoDeStock.AnulacionCompra, 3, "Anulación de compra C-000005", null, UsuarioId, Ahora).AvisarStockBajo);
    }

    [Fact]
    public void La_anulacion_resta_respeta_las_reservas_y_no_toca_el_costo()
    {
        var variante = Nueva();
        variante.RegistrarCompra(5, 100m, "Compra C-000006", UsuarioId, Ahora);
        variante.RegistrarCompra(5, 200m, "Compra C-000007", UsuarioId, Ahora);
        Assert.Equal(150m, variante.Costo);
        variante.Reservar(8);

        Assert.True(TiposDeMovimientoDeStock.Resta(TiposDeMovimientoDeStock.AnulacionCompra));
        Assert.False(variante.RespetaReservas(TiposDeMovimientoDeStock.AnulacionCompra, 5));
        Assert.Throws<InvalidOperationException>(() => variante.RegistrarMovimiento(
            TiposDeMovimientoDeStock.AnulacionCompra, 5, "Anulación de compra C-000007", null, UsuarioId, Ahora));

        variante.LiberarReserva(8);
        var registrado = variante.RegistrarMovimiento(
            TiposDeMovimientoDeStock.AnulacionCompra, 5, "Anulación de compra C-000007", null, UsuarioId, Ahora);
        Assert.Equal((5, (decimal?)150m), (variante.StockActual, variante.Costo));
        Assert.Null(registrado.Movimiento.CostoUnitario);
    }

    [Fact]
    public void Compra_y_anulacion_no_se_registran_a_mano_y_solo_la_compra_lleva_costo()
    {
        Assert.DoesNotContain(TiposDeMovimientoDeStock.Compra, TiposDeMovimientoDeStock.Manuales);
        Assert.DoesNotContain(TiposDeMovimientoDeStock.AnulacionCompra, TiposDeMovimientoDeStock.Manuales);
        Assert.Equal("Compra", TiposDeMovimientoDeStock.Catalogo[TiposDeMovimientoDeStock.Compra]);
        Assert.Equal("Anulación de compra", TiposDeMovimientoDeStock.Catalogo[TiposDeMovimientoDeStock.AnulacionCompra]);
        Assert.True(MovimientoDeStock.CostoUnitarioEsValido(TiposDeMovimientoDeStock.Compra, 10m));
        Assert.False(MovimientoDeStock.CostoUnitarioEsValido(TiposDeMovimientoDeStock.AnulacionCompra, 10m));
        Assert.True(TiposDeMovimientoDeStock.AnulacionCompra.Length <= 20); // columna tipo varchar(20)
    }
}

/// <summary>S29b: reglas de la compra a un proveedor.</summary>
public class CompraAProveedorTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Hoy = new(2026, 12, 8);
    private static readonly Guid LocalId = Guid.NewGuid();
    private static readonly Guid ProveedorId = Guid.NewGuid();
    private static readonly Guid UsuarioId = Guid.NewGuid();

    private static ItemDeCompra Item(int cantidad = 2, decimal costo = 1_500.50m, Guid? varianteId = null) =>
        ItemDeCompra.Crear(varianteId ?? Guid.NewGuid(), Guid.NewGuid(), "Pantalla iPhone 13", "OLED", cantidad, costo);

    private static CompraAProveedor Registrar(
        IReadOnlyList<ItemDeCompra>? items = null, string? comprobante = null, string? nota = null) =>
        CompraAProveedor.Registrar(
            LocalId, "C-000001", ProveedorId, Hoy, comprobante, nota, items ?? [Item()], UsuarioId, Ahora);

    [Fact]
    public void Nace_registrada_con_el_total_y_los_textos_limpios()
    {
        var compra = Registrar([Item(2, 1_500.50m), Item(3, 10m)], comprobante: "  FC A  0001-00012345 ", nota: "  Llegó en dos cajas \n ");

        Assert.Equal(EstadosDeCompra.Registrada, compra.Estado);
        Assert.Equal(3_031m, compra.Total);
        Assert.Equal(5, compra.CantidadDeUnidades);
        Assert.Equal("FC A 0001-00012345", compra.Comprobante);
        Assert.Equal("Llegó en dos cajas", compra.Nota);
        Assert.Equal((ProveedorId, Hoy, (Guid?)UsuarioId, Ahora), (compra.ProveedorId, compra.Fecha, compra.UsuarioId, compra.RegistradaEn));
        Assert.Equal(3_001m, compra.Items[0].Subtotal);
        Assert.Null(Registrar(comprobante: "   ", nota: " ").Comprobante);
        Assert.Equal("Compra C-000001", compra.MotivoDeMovimiento());
        Assert.Equal("Anulación de compra C-000001", compra.MotivoDeAnulacion());
    }

    [Fact]
    public void El_numero_tiene_el_prefijo_y_6_digitos()
    {
        Assert.Equal("C-000123", CompraAProveedor.NumeroGenerado(123));
        Assert.Equal("C-1234567", CompraAProveedor.NumeroGenerado(1_234_567));
    }

    [Fact]
    public void Lleva_de_1_a_100_items_sin_repetir_variante()
    {
        Assert.Throws<ArgumentException>(() => Registrar([]));
        Assert.Throws<ArgumentException>(() => Registrar(Enumerable.Range(0, 101).Select(_ => Item()).ToList()));
        Assert.Equal(100, Registrar(Enumerable.Range(0, 100).Select(_ => Item()).ToList()).Items.Count);
        var repetida = Guid.NewGuid();
        Assert.Throws<ArgumentException>(() => Registrar([Item(varianteId: repetida), Item(varianteId: repetida)]));
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(10_000, 10)]
    [InlineData(1, -1)]
    [InlineData(1, 10.001)]
    [InlineData(1, 100_000_000)]
    public void Cantidad_de_1_a_9999_y_costo_de_0_al_tope_con_2_decimales(int cantidad, double costo)
    {
        Assert.Throws<ArgumentException>(() => Registrar([Item(cantidad, (decimal)costo)]));
    }

    [Fact]
    public void Los_limites_validos_se_aceptan()
    {
        var compra = Registrar([Item(9_999, 0m), Item(1, CompraAProveedor.CostoUnitarioMaximo)]);
        Assert.Equal(CompraAProveedor.CostoUnitarioMaximo, compra.Total);
        Assert.True(CompraAProveedor.CantidadEsValida(1));
        Assert.False(CompraAProveedor.CantidadEsValida(10_000));
    }

    [Fact]
    public void Comprobante_hasta_60_y_nota_hasta_500()
    {
        Assert.Throws<ArgumentException>(() => Registrar(comprobante: new string('x', 61)));
        Assert.Throws<ArgumentException>(() => Registrar(nota: new string('x', 501)));
        Assert.Equal(60, Registrar(comprobante: new string('x', 60)).Comprobante!.Length);
        Assert.Equal(500, Registrar(nota: new string('x', 500)).Nota!.Length);
    }

    [Fact]
    public void Un_subtotal_que_no_es_costo_por_cantidad_se_rechaza()
    {
        var trucho = new ItemDeCompra(Guid.NewGuid(), Guid.NewGuid(), "P", "V", 2, 10m, 5m);
        Assert.Throws<ArgumentException>(() => Registrar([trucho]));
    }

    [Fact]
    public void Anular_exige_motivo_de_3_a_300_y_es_terminal()
    {
        var compra = Registrar();
        Assert.Throws<ArgumentException>(() => compra.Anular("ab", UsuarioId, Ahora));
        Assert.Throws<ArgumentException>(() => compra.Anular(new string('m', 301), UsuarioId, Ahora));
        Assert.Throws<ArgumentException>(() => compra.Anular(null, UsuarioId, Ahora));
        Assert.Equal(EstadosDeCompra.Registrada, compra.Estado);

        compra.Anular("  Cargada   dos veces ", UsuarioId, Ahora.AddHours(1));

        Assert.True(compra.EstaAnulada);
        Assert.Equal(
            ("Cargada dos veces", (Guid?)UsuarioId, (DateTimeOffset?)Ahora.AddHours(1)),
            (compra.MotivoAnulacion, compra.AnuladaPorUsuarioId, compra.AnuladaEn));
        Assert.Throws<InvalidOperationException>(() => compra.Anular("Otra vez", UsuarioId, Ahora));
    }
}

/// <summary>S29b: datos de contacto y baja lógica del proveedor.</summary>
public class ProveedorGestionTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Nace_activo_con_telefono_y_nota_limpios()
    {
        var proveedor = Proveedor.Registrar(Guid.NewGuid(), "Repuestos Ñandú", "  342  555-1234 ", " Paga a 30 días \n", null, Ahora);

        Assert.True(proveedor.Activo);
        Assert.Equal("342 555-1234", proveedor.Telefono);
        Assert.Equal("Paga a 30 días", proveedor.Nota);
        var sinDatos = Proveedor.Registrar(Guid.NewGuid(), "Otro", "  ", "", null, Ahora);
        Assert.Null(sinDatos.Telefono);
        Assert.Null(sinDatos.Nota);
    }

    [Fact]
    public void Telefono_hasta_30_y_nota_hasta_500()
    {
        Assert.Throws<ArgumentException>(() => Proveedor.Registrar(Guid.NewGuid(), "X", new string('1', 31), null, null, Ahora));
        Assert.Throws<ArgumentException>(() => Proveedor.Registrar(Guid.NewGuid(), "X", null, new string('n', 501), null, Ahora));
        Assert.Equal(30, Proveedor.Registrar(Guid.NewGuid(), "X", new string('1', 30), null, null, Ahora).Telefono!.Length);
        Assert.Equal(500, Proveedor.Registrar(Guid.NewGuid(), "X", null, new string('n', 500), null, Ahora).Nota!.Length);
    }

    [Fact]
    public void Actualizar_devuelve_lo_que_cambio_y_renormaliza_el_nombre()
    {
        var proveedor = Proveedor.Registrar(Guid.NewGuid(), "Repuestos Ñandú", "111", null, null, Ahora);

        var cambios = proveedor.Actualizar("  Repuestos  Güemes ", "111", "Nueva nota");

        Assert.Equal(
            [new CambioDeCampo("nombre", "Repuestos Ñandú", "Repuestos Güemes"), new CambioDeCampo("nota", null, "Nueva nota")],
            cambios);
        Assert.Equal("repuestos guemes", proveedor.NombreNormalizado);
        Assert.Empty(proveedor.Actualizar("Repuestos Güemes", "111", "Nueva nota"));
        Assert.Throws<ArgumentException>(() => proveedor.Actualizar(" ", null, null));
    }

    [Fact]
    public void Baja_y_alta_logicas_no_se_repiten()
    {
        var proveedor = Proveedor.Registrar(Guid.NewGuid(), "Repuestos Ñandú", null, null, null, Ahora);

        Assert.Throws<InvalidOperationException>(proveedor.DarDeAlta);
        proveedor.DarDeBaja();
        Assert.False(proveedor.Activo);
        Assert.Throws<InvalidOperationException>(proveedor.DarDeBaja);
        proveedor.DarDeAlta();
        Assert.True(proveedor.Activo);
    }
}

/// <summary>S29b: permisos nuevos y autorización por tipo de producto.</summary>
public class PermisosDeRepuestosYComprasTests
{
    [Fact]
    public void Los_seis_permisos_nuevos_estan_en_el_catalogo_con_descripcion_y_grupo()
    {
        string[] nuevos =
        [
            Permisos.RepuestosVer, Permisos.RepuestosVerCostos, Permisos.RepuestosGestionar,
            Permisos.ComprasVer, Permisos.ComprasGestionar, Permisos.ControlVer,
        ];
        Assert.Equal(
            ["repuestos.ver", "repuestos.ver_costos", "repuestos.gestionar", "compras.ver", "compras.gestionar", "control.ver"],
            nuevos);
        Assert.All(nuevos, p =>
        {
            Assert.False(string.IsNullOrWhiteSpace(Permisos.Catalogo[p]));
            Assert.Contains(Permisos.Grupos[p], Permisos.OrdenDeGrupos);
        });
        Assert.Equal(Permisos.GrupoRepuestos, Permisos.Grupos[Permisos.RepuestosVerCostos]);
        Assert.Equal(Permisos.GrupoCompras, Permisos.Grupos[Permisos.ComprasGestionar]);
        Assert.Equal(Permisos.GrupoControl, Permisos.Grupos[Permisos.ControlVer]);
    }

    [Theory]
    [InlineData(TiposDeAccesorio.Repuesto, AccionSobreProducto.Ver, Permisos.RepuestosVer)]
    [InlineData(TiposDeAccesorio.Repuesto, AccionSobreProducto.Gestionar, Permisos.RepuestosGestionar)]
    [InlineData(TiposDeAccesorio.Repuesto, AccionSobreProducto.MoverStock, Permisos.RepuestosGestionar)]
    [InlineData(TiposDeAccesorio.Funda, AccionSobreProducto.Ver, Permisos.AccesoriosVer)]
    [InlineData(TiposDeAccesorio.Cable, AccionSobreProducto.Gestionar, Permisos.AccesoriosGestionar)]
    [InlineData(TiposDeAccesorio.Otro, AccionSobreProducto.MoverStock, Permisos.AccesoriosStock)]
    public void Cada_tipo_pide_el_permiso_de_su_seccion(string tipo, AccionSobreProducto accion, string permiso)
    {
        Assert.Equal(permiso, AccesoPorTipo.Permiso(tipo, accion));
    }

    [Fact]
    public void Costos_por_tipo_y_cambio_de_seccion()
    {
        Assert.Equal(Permisos.RepuestosVerCostos, AccesoPorTipo.PermisoDeCostos(TiposDeAccesorio.Repuesto));
        Assert.Equal(Permisos.AccesoriosVerCostos, AccesoPorTipo.PermisoDeCostos(TiposDeAccesorio.Funda));
        Assert.True(AccesoPorTipo.CambiaDeSeccion(TiposDeAccesorio.Repuesto, TiposDeAccesorio.Funda));
        Assert.True(AccesoPorTipo.CambiaDeSeccion(TiposDeAccesorio.Cable, TiposDeAccesorio.Repuesto));
        Assert.False(AccesoPorTipo.CambiaDeSeccion(TiposDeAccesorio.Cable, TiposDeAccesorio.Funda));
        Assert.False(AccesoPorTipo.EsDeLaSeccion(TiposDeAccesorio.Funda, SeccionDeProductos.Repuestos));
        Assert.True(AccesoPorTipo.EsDeLaSeccion(TiposDeAccesorio.Repuesto, SeccionDeProductos.Accesorios));
    }
}
