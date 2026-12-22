using PuntoIOS.Application.Features.Pedidos;
using PuntoIOS.Application.Features.Pedidos.Carrito;
using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Celulares;
using PuntoIOS.Domain.Cuentas;
using PuntoIOS.Domain.Pedidos;
using PuntoIOS.UnitTests.Celulares;
using PuntoIOS.UnitTests.Clientes;
using PuntoIOS.UnitTests.Finanzas;
using PuntoIOS.UnitTests.Identidad;

namespace PuntoIOS.UnitTests.Pedidos;

/// <summary>
/// Compra de iPhones: el carrito mezcla celulares y accesorios. Una página vieja (que no manda <c>celulares</c>) no borra
/// los iPhones guardados, y lo que no se puede nombrar no se guarda ni revela datos.
/// </summary>
public class CarritoConCelularesTests
{
    private const string Uid = "uid-ana";

    private static readonly DateTimeOffset Ahora = new(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid LocalId = Guid.NewGuid();
    private static readonly CancellationToken Ct = CancellationToken.None;

    private readonly CelularRepoEnMemoria _celulares = new();
    private readonly CuentaClienteRepositorioEnMemoria _cuentas = new();
    private readonly PedidoRepoEnMemoria _pedidos;
    private readonly RelojFijo _reloj = new(Ahora);
    private readonly CuentaCliente _cuenta;

    public CarritoConCelularesTests()
    {
        _pedidos = new PedidoRepoEnMemoria(_celulares);
        _cuenta = CuentaCliente.Crear(Uid, "ana@x.com", true, "Firebase", Ahora.AddDays(-1));
        _cuentas.Cuentas.Add(_cuenta);
    }

    private ConsultarCarritoPublicoHandler Consultar() => new(_pedidos);

    private ObtenerCarritoHandler Obtener() => new(_cuentas, _pedidos);

    private ReemplazarCarritoHandler Reemplazar() => new(_cuentas, _pedidos, _reloj);

    private FusionarCarritoHandler Fusionar() => new(_cuentas, _pedidos, _reloj);

    /// <summary>iPhone 13 a $ 850.000 con una foto; publicado salvo que se pida en borrador.</summary>
    private CelularEnVenta Iphone(bool publicado = true, string modelo = "iPhone 13")
    {
        var celular = CelularEnVenta.Registrar(
            LocalId,
            new DatosDeCelular("Apple", modelo, "128 GB", "Azul", "muy_bueno", 90, null, [], null, 850_000m),
            "355260181590838",
            null,
            Ahora);
        if (publicado)
        {
            celular.CambiarEstado(EstadosDeCelular.Disponible, 1);
        }

        _celulares.Celulares.Add(celular);
        _celulares.Fotos.Add(FotoCelular.Registrar(LocalId, celular.Id, "jpg", "image/jpeg", 10, null, Ahora, 0));
        return celular;
    }

    private VarianteDeProducto Funda(string nombre = "Negra")
    {
        var producto = Producto.Registrar(
            LocalId, new DatosDeProducto(TiposDeAccesorio.Funda, $"Funda {nombre}", "Apple", null, []), null, Ahora);
        producto.CambiarEstado(EstadosDeProducto.Publicado, 1, 1);
        var variante = VarianteDeProducto.Crear(
            LocalId, producto.Id, nombre, $"SKU-{Guid.NewGuid():N}"[..20], 25_000m, null, 0, Ahora);
        variante.RegistrarMovimiento(TiposDeMovimientoDeStock.Ingreso, 5, null, null, null, Ahora);
        _pedidos.Productos.Add(producto);
        _pedidos.Variantes.Add(variante);
        return variante;
    }

    private List<VarianteDeProducto> Fundas(int cantidad) =>
        Enumerable.Range(0, cantidad).Select(i => Funda($"F{i}")).ToList();

    private static List<ItemDeCarritoPedido> Lineas(IEnumerable<VarianteDeProducto> variantes) =>
        variantes.Select(v => new ItemDeCarritoPedido(v.Id, 1)).ToList();

    private Guid[] Guardados() => _pedidos.CelularesDelCarrito.OrderBy(c => c.AgregadoEn).Select(c => c.CelularId).ToArray();

    [Fact]
    public async Task Un_put_sin_celulares_de_una_pagina_vieja_no_borra_los_iphones()
    {
        var iphone = Iphone();
        var funda = Funda();
        await Fusionar().HandleAsync(Uid, null, [iphone.Id], Ct);

        var viejo = await Reemplazar().HandleAsync(Uid, [new(funda.Id, 1)], celulares: null, Ct);

        Assert.Equal(iphone.Id, Assert.Single(viejo.Valor!.Celulares).CelularId);
        Assert.Equal(875_000m, viejo.Valor.Total);
        Assert.Equal([iphone.Id], Guardados());

        // Vaciar los accesorios o fusionar desde una página vieja tampoco los toca.
        await Reemplazar().HandleAsync(Uid, [], null, Ct);
        await Fusionar().HandleAsync(Uid, [new(funda.Id, 1)], null, Ct);
        Assert.Equal([iphone.Id], Guardados());

        Assert.Empty((await Reemplazar().HandleAsync(Uid, [new(funda.Id, 1)], [], Ct)).Valor!.Celulares);
        Assert.Empty(Guardados());
        Assert.All(_pedidos.CuentasBloqueadas, id => Assert.Equal(_cuenta.Id, id));
        Assert.Equal(5, _pedidos.CuentasBloqueadas.Count);
    }

    [Fact]
    public async Task El_carrito_mezcla_y_un_iphone_reservado_queda_no_disponible_sin_sumar()
    {
        var iphone = Iphone();
        var funda = Funda();

        var antes = (await Reemplazar().HandleAsync(Uid, [new(funda.Id, 1)], [iphone.Id], Ct)).Valor!;
        iphone.ReservarParaPedido(Guid.NewGuid());
        var despues = (await Obtener().HandleAsync(Uid, Ct)).Valor!;

        Assert.Equal((875_000m, false), (antes.Total, antes.HayProblemas));
        var portada = _celulares.Fotos.Single().Id;
        Assert.Equal(
            new CelularDeCarritoDto(iphone.Id, "Apple", "iPhone 13", "128 GB", "Azul", portada, 850_000m, null),
            Assert.Single(antes.Celulares));
        Assert.Equal((25_000m, true), (despues.Total, despues.HayProblemas));
        Assert.Equal(
            ("iPhone 13", 0m, "no_disponible"),
            (despues.Celulares[0].Modelo, despues.Celulares[0].Precio, despues.Celulares[0].Problema));
        Assert.Equal(portada, despues.Celulares[0].FotoId);
        Assert.Single(despues.Items);
    }

    [Fact]
    public async Task Un_iphone_oculto_se_nombra_sin_la_foto_que_ya_no_es_publica()
    {
        var iphone = Iphone();
        iphone.CambiarEstado(EstadosDeCelular.Oculto, 1);

        var celular = Assert.Single((await Consultar().HandleAsync(null, [iphone.Id], Ct)).Celulares);

        Assert.Equal(("iPhone 13", (Guid?)null, 0m, "no_disponible"), (celular.Modelo, celular.FotoId, celular.Precio, celular.Problema));
    }

    [Fact]
    public async Task Un_borrador_o_un_id_inventado_no_revela_datos_ni_se_guarda()
    {
        var borrador = Iphone(publicado: false);
        var inventado = Guid.NewGuid();
        List<Guid> ids = [borrador.Id, inventado, Guid.Empty, inventado];

        var publico = await Consultar().HandleAsync(null, ids, Ct);

        Assert.Equal(
            new[] { borrador.Id, inventado }.Select(id => new CelularDeCarritoDto(
                id, string.Empty, string.Empty, string.Empty, null, null, 0m, ProblemasDeCarrito.NoDisponible)),
            publico.Celulares);
        Assert.Equal((0m, true), (publico.Total, publico.HayProblemas));
        Assert.Empty(_pedidos.CelularesDelCarrito);

        Assert.Empty((await Reemplazar().HandleAsync(Uid, null, ids, Ct)).Valor!.Celulares);
        Assert.Empty((await Fusionar().HandleAsync(Uid, null, ids, Ct)).Valor!.Celulares);
        Assert.Empty(_pedidos.CelularesDelCarrito);
    }

    [Fact]
    public async Task Uno_guardado_que_despues_se_archiva_queda_en_blanco_y_se_puede_quitar()
    {
        var iphone = Iphone();
        await Fusionar().HandleAsync(Uid, null, [iphone.Id], Ct);
        iphone.CambiarEstado(EstadosDeCelular.Oculto, 1);
        iphone.CambiarEstado(EstadosDeCelular.Archivado, 1);

        var celular = Assert.Single((await Obtener().HandleAsync(Uid, Ct)).Valor!.Celulares);

        Assert.Equal((iphone.Id, string.Empty, string.Empty, (string?)null), (celular.CelularId, celular.Marca, celular.Modelo, celular.Color));
        Assert.Empty((await Reemplazar().HandleAsync(Uid, null, [], Ct)).Valor!.Celulares);
    }

    [Fact]
    public async Task Fusionar_dos_veces_el_mismo_iphone_lo_deja_una_vez()
    {
        var iphone = Iphone();
        var otro = Iphone(modelo: "iPhone 14");
        await Fusionar().HandleAsync(Uid, null, [iphone.Id, iphone.Id], Ct);

        var resultado = await Fusionar().HandleAsync(Uid, null, [otro.Id, iphone.Id], Ct);

        Assert.Equal([iphone.Id, otro.Id], resultado.Valor!.Celulares.Select(c => c.CelularId));
        Assert.Equal(2, _pedidos.CelularesDelCarrito.Count);
        Assert.Equal(1_700_000m, resultado.Valor.Total);
    }

    [Fact]
    public async Task Con_20_lineas_no_entra_otro_iphone()
    {
        var fundas = Fundas(19);
        var primero = Iphone();
        var segundo = Iphone(modelo: "iPhone 14");
        List<Guid> ids = [primero.Id, segundo.Id];

        var publico = await Consultar().HandleAsync(Lineas(fundas), ids, Ct);
        Assert.Equal((19, primero.Id), (publico.Items.Count, Assert.Single(publico.Celulares).CelularId));

        var guardado = await Reemplazar().HandleAsync(Uid, Lineas(fundas), ids, Ct);
        Assert.Equal((19, primero.Id), (guardado.Valor!.Items.Count, Assert.Single(guardado.Valor.Celulares).CelularId));

        var fusionado = await Fusionar().HandleAsync(Uid, Lineas([Funda("Extra")]), [segundo.Id], Ct);
        Assert.Equal((19, 1), (fusionado.Valor!.Items.Count, fusionado.Valor.Celulares.Count));
        Assert.Equal([primero.Id], Guardados());
    }

    [Fact]
    public async Task Un_put_viejo_con_el_carrito_lleno_conserva_los_iphones_y_las_variantes_que_ya_estaban()
    {
        var fundas = Fundas(19);
        var iphone = Iphone();
        await Reemplazar().HandleAsync(Uid, Lineas(fundas), [iphone.Id], Ct);
        var nueva = Funda("Nueva");

        // La variante nueva llega primera: igual entran antes las guardadas y no se pasa de 20 líneas.
        var resultado = await Reemplazar().HandleAsync(Uid, Lineas([nueva, .. fundas]), null, Ct);

        Assert.Equal((19, 1), (resultado.Valor!.Items.Count, resultado.Valor.Celulares.Count));
        Assert.DoesNotContain(resultado.Valor.Items, i => i.VarianteId == nueva.Id);
        Assert.Equal([iphone.Id], Guardados());
    }

    [Fact]
    public void El_dto_del_celular_no_tiene_imei_ni_costos() =>
        Assert.Equal(
            ["CelularId", "Marca", "Modelo", "Almacenamiento", "Color", "FotoId", "Precio", "Problema"],
            typeof(CelularDeCarritoDto).GetProperties().Select(p => p.Name));
}
