using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Accesorios;
using PuntoIOS.Application.Features.Accesorios.ActualizarProducto;
using PuntoIOS.Application.Features.Accesorios.CambiarEstado;
using PuntoIOS.Application.Features.Accesorios.ConsultarProductos;
using PuntoIOS.Application.Features.Accesorios.CrearProducto;
using PuntoIOS.Application.Features.Accesorios.Fotos;
using PuntoIOS.Application.Features.Accesorios.Stock;
using PuntoIOS.Application.Features.Accesorios.Variantes;
using PuntoIOS.Application.Features.TiendaPublica;
using PuntoIOS.Domain.Accesorios;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Notificaciones;
using PuntoIOS.UnitTests.Celulares;
using PuntoIOS.UnitTests.Clientes;
using PuntoIOS.UnitTests.Identidad;
using PuntoIOS.UnitTests.Notificaciones;
using PuntoIOS.UnitTests.Reparaciones;

namespace PuntoIOS.UnitTests.Accesorios;

/// <summary>S23.9: casos de uso de accesorios (alta, estados, variantes, costos por permiso, stock y aviso de stock bajo).</summary>
public class AccesoriosHandlersTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid LocalId = Guid.NewGuid();
    private static readonly Guid UsuarioId = Guid.NewGuid();
    private static readonly Guid Gestor = Guid.NewGuid();
    private static readonly Guid Tecnico = Guid.NewGuid();

    private static readonly UsuarioConPermisos ConCostos = new(
        UsuarioId,
        Permisos.AccesoriosVer, Permisos.AccesoriosGestionar, Permisos.AccesoriosStock, Permisos.AccesoriosVerCostos,
        Permisos.AccesoriosStockMinimo, Permisos.PreciosDefinir);

    private static readonly UsuarioConPermisos SinCostos = new(
        UsuarioId, Permisos.AccesoriosVer, Permisos.AccesoriosGestionar, Permisos.AccesoriosStock, Permisos.PreciosDefinir);

    private readonly ProductoRepoEnMemoria _productos = new();
    private readonly AuditoriaRepoEnMemoria _auditoria = new();
    private readonly AlmacenEnMemoria _almacen = new();
    private readonly NotificacionRepoEnMemoria _notificaciones = new();
    private readonly RelojFijo _reloj = new(Ahora);

    private readonly DestinatariosEnMemoria _destinatarios = new DestinatariosEnMemoria()
        .Con(UsuarioId, true, Permisos.AccesoriosGestionar)
        .Con(Gestor, true, Permisos.AccesoriosGestionar)
        .Con(Tecnico, true, Permisos.AccesoriosVer)
        .Con(Guid.NewGuid(), false, Permisos.AccesoriosGestionar);

    private static DatosProductoPedido Pedido(string? tipo = TiposDeAccesorio.Funda, string? nombre = "Funda de silicona MagSafe") =>
        new(tipo, nombre, "Apple", "Silicona suave al tacto.", ["iPhone 15", "iPhone 15 Pro"]);

    private CrearProductoHandler Crear(UsuarioConPermisos? usuario = null) =>
        new(_productos, _auditoria, new LocalFijo(LocalId), usuario ?? ConCostos, _reloj);

    private CambiarEstadoProductoHandler CambiarEstado() =>
        new(_productos, _auditoria, new LocalFijo(LocalId), ConCostos, _reloj);

    private AgregarVarianteHandler AgregarVariante(UsuarioConPermisos? usuario = null) =>
        new(_productos, _auditoria, new LocalFijo(LocalId), usuario ?? ConCostos, _reloj);

    private ActualizarVarianteHandler ActualizarVariante(UsuarioConPermisos? usuario = null) =>
        new(_productos, _auditoria, new LocalFijo(LocalId), usuario ?? ConCostos, _reloj);

    private RegistrarMovimientoHandler Mover(UsuarioConPermisos? usuario = null) =>
        new(
            _productos,
            _auditoria,
            new NotificadorDeStockBajo(_notificaciones, _destinatarios),
            new LocalFijo(LocalId),
            usuario ?? ConCostos,
            _reloj);

    private async Task<ProductoDto> CrearAsync() => (await Crear().HandleAsync(Pedido(), default)).Valor!;

    private async Task<ProductoDto> ConVarianteAsync(
        Guid productoId, string nombre = "Negro", string? sku = null, int stockMinimo = 2, int stockInicial = 0, decimal? costo = null)
    {
        var resultado = await AgregarVariante().HandleAsync(
            new AgregarVarianteCommand(productoId, nombre, sku, 15_000m, costo, stockMinimo, stockInicial), default);
        Assert.True(resultado.EsExitoso, resultado.Error?.Codigo);
        return resultado.Valor!;
    }

    private async Task SubirFotoAsync(Guid productoId)
    {
        var handler = new AgregarFotoProductoHandler(
            _productos, _almacen, _auditoria, new LocalFijo(LocalId), ConCostos, _reloj);
        using var contenido = new MemoryStream(ChecklistYFotosTests.Jpeg);
        Assert.True((await handler.HandleAsync(productoId, contenido, contenido.Length, default)).EsExitoso);
    }

    private Task<Resultado<ProductoDto>> MoverAsync(
        Guid productoId, Guid varianteId, string tipo, int cantidad, string? motivo = null, decimal? costoUnitario = null,
        UsuarioConPermisos? usuario = null) =>
        Mover(usuario).HandleAsync(new RegistrarMovimientoCommand(productoId, varianteId, tipo, cantidad, motivo, costoUnitario), default);

    [Fact]
    public async Task Alta_en_borrador_con_auditoria_y_validaciones_por_campo()
    {
        var creado = await CrearAsync();

        Assert.Equal(EstadosDeProducto.Borrador, creado.Estado);
        Assert.Equal("Funda", creado.TipoNombre);
        Assert.Equal(["iPhone 15", "iPhone 15 Pro"], creado.ModelosCompatibles);
        Assert.Empty(creado.Variantes);
        var registro = Assert.Single(_auditoria.Registros);
        Assert.Equal((EntidadesAuditadas.Producto, AccionesAuditadas.Creado), (registro.Entidad, registro.Accion));

        Assert.Equal("tipo_invalido", (await Crear().HandleAsync(Pedido(tipo: "parlante"), default)).Error!.Codigo);
        Assert.Equal("nombre_invalido", (await Crear().HandleAsync(Pedido(nombre: "F"), default)).Error!.Codigo);
        var muchos = new DatosProductoPedido(
            TiposDeAccesorio.Cable, "Cable USB-C", null, null, Enumerable.Range(1, 31).Select(i => $"Modelo {i}").ToList());
        Assert.Equal("modelos_invalidos", (await Crear().HandleAsync(muchos, default)).Error!.Codigo);
        Assert.Single(_productos.Productos);
    }

    [Fact]
    public async Task Publicar_exige_foto_y_variante_activa_y_respeta_las_transiciones()
    {
        var producto = await CrearAsync();

        var sinFoto = await CambiarEstado().HandleAsync(new CambiarEstadoProductoCommand(producto.Id, EstadosDeProducto.Publicado), default);
        Assert.Equal("faltan_fotos", sinFoto.Error!.Codigo);

        await SubirFotoAsync(producto.Id);
        var sinVariante = await CambiarEstado().HandleAsync(new CambiarEstadoProductoCommand(producto.Id, EstadosDeProducto.Publicado), default);
        Assert.Equal("faltan_variantes", sinVariante.Error!.Codigo);

        await ConVarianteAsync(producto.Id);
        var publicado = await CambiarEstado().HandleAsync(new CambiarEstadoProductoCommand(producto.Id, EstadosDeProducto.Publicado), default);
        Assert.Equal(EstadosDeProducto.Publicado, publicado.Valor!.Estado);

        var invalida = await CambiarEstado().HandleAsync(new CambiarEstadoProductoCommand(producto.Id, EstadosDeProducto.Borrador), default);
        Assert.Equal((TipoError.Conflicto, "transicion_invalida"), (invalida.Error!.Tipo, invalida.Error.Codigo));
        var inexistente = await CambiarEstado().HandleAsync(new CambiarEstadoProductoCommand(producto.Id, "vendido"), default);
        Assert.Equal("estado_invalido", inexistente.Error!.Codigo);

        Assert.True((await CambiarEstado().HandleAsync(
            new CambiarEstadoProductoCommand(producto.Id, EstadosDeProducto.Archivado), default)).EsExitoso);
        var editar = await new ActualizarProductoHandler(_productos, _auditoria, new LocalFijo(LocalId), ConCostos, _reloj)
            .HandleAsync(new ActualizarProductoCommand(producto.Id, Pedido()), default);
        Assert.Equal("producto_no_editable", editar.Error!.Codigo);
        Assert.Equal("producto_no_editable", (await AgregarVariante().HandleAsync(
            new AgregarVarianteCommand(producto.Id, "Lila", null, 1m, null, null, null), default)).Error!.Codigo);
    }

    [Fact]
    public async Task El_sku_se_genera_si_falta_y_es_unico_y_el_nombre_unico_en_el_producto()
    {
        var producto = await CrearAsync();
        var otro = await CrearAsync();

        var conGenerado = await ConVarianteAsync(producto.Id);
        Assert.Equal("ACC-000001", Assert.Single(conGenerado.Variantes).Sku);

        var conManual = await ConVarianteAsync(producto.Id, "Lila", sku: " fun-lila ");
        Assert.Equal("FUN-LILA", conManual.Variantes[1].Sku);

        var skuRepetido = await AgregarVariante().HandleAsync(
            new AgregarVarianteCommand(otro.Id, "Azul", "FUN-LILA", 1m, null, null, null), default);
        Assert.Equal((TipoError.Conflicto, "sku_duplicado"), (skuRepetido.Error!.Tipo, skuRepetido.Error.Codigo));

        var nombreRepetido = await AgregarVariante().HandleAsync(
            new AgregarVarianteCommand(producto.Id, "  LILA ", null, 1m, null, null, null), default);
        Assert.Equal("variante_duplicada", nombreRepetido.Error!.Codigo);

        // En otro producto el mismo nombre sí se puede; si el próximo SKU generado ya fue cargado a mano, se salta.
        await ConVarianteAsync(otro.Id, "Lila", sku: "ACC-000002");
        var saltado = await ConVarianteAsync(otro.Id, "Negro");
        Assert.Equal("ACC-000003", saltado.Variantes[1].Sku);

        Assert.Equal("sku_invalido", (await AgregarVariante().HandleAsync(
            new AgregarVarianteCommand(producto.Id, "Rojo", "con espacio", 1m, null, null, null), default)).Error!.Codigo);
        Assert.Equal("precio_invalido", (await AgregarVariante().HandleAsync(
            new AgregarVarianteCommand(producto.Id, "Rojo", null, 0m, null, null, null), default)).Error!.Codigo);
        Assert.Equal("stock_minimo_invalido", (await AgregarVariante().HandleAsync(
            new AgregarVarianteCommand(producto.Id, "Rojo", null, 1m, null, 10_000, null), default)).Error!.Codigo);
    }

    [Fact]
    public async Task Si_otra_variante_toma_el_sku_al_mismo_tiempo_responde_sku_duplicado()
    {
        var producto = await CrearAsync();
        _productos.FallaPorSkuDuplicado = true;

        var resultado = await AgregarVariante().HandleAsync(
            new AgregarVarianteCommand(producto.Id, "Negro", "FUN-1", 1m, null, null, null), default);

        Assert.Equal((TipoError.Conflicto, "sku_duplicado"), (resultado.Error!.Tipo, resultado.Error.Codigo));
    }

    [Fact]
    public async Task El_stock_inicial_entra_como_ingreso_y_nunca_se_escribe_a_mano()
    {
        var producto = await CrearAsync();

        var ficha = await ConVarianteAsync(producto.Id, stockInicial: 7);

        var variante = Assert.Single(ficha.Variantes);
        Assert.Equal(7, variante.StockActual);
        var movimiento = Assert.Single(_productos.Movimientos);
        Assert.Equal(
            (TiposDeMovimientoDeStock.Ingreso, 7, 7, MovimientoDeStock.MotivoStockInicial),
            (movimiento.Tipo, movimiento.Cantidad, movimiento.StockResultante, movimiento.Motivo));
        Assert.Equal("stock_inicial_invalido", (await AgregarVariante().HandleAsync(
            new AgregarVarianteCommand(producto.Id, "Lila", null, 1m, null, null, -1), default)).Error!.Codigo);
    }

    [Fact]
    public async Task El_costo_solo_lo_ve_y_lo_carga_quien_tiene_ver_costos()
    {
        var producto = await CrearAsync();
        var ficha = await ConVarianteAsync(producto.Id, costo: 9_000m);
        var varianteId = ficha.Variantes.Single().Id;
        Assert.Equal(9_000m, ficha.Variantes.Single().Costo);

        var sinPermiso = (await new ObtenerProductoHandler(_productos, SinCostos).HandleAsync(producto.Id, default)).Valor!;
        Assert.Null(sinPermiso.Variantes.Single().Costo);
        Assert.Equal(15_000m, sinPermiso.Variantes.Single().Precio);

        var cargarSinPermiso = await AgregarVariante(SinCostos).HandleAsync(
            new AgregarVarianteCommand(producto.Id, "Lila", null, 1m, 500m, null, null), default);
        Assert.Equal((TipoError.Prohibido, "sin_permiso_costos"), (cargarSinPermiso.Error!.Tipo, cargarSinPermiso.Error.Codigo));

        // Editar sin el permiso (sin mandar costo) no lo pisa; mandarlo da 403.
        var editada = await ActualizarVariante(SinCostos).HandleAsync(
            new ActualizarVarianteCommand(producto.Id, varianteId, "Negro", null, 16_000m, null, null, null), default);
        Assert.True(editada.EsExitoso);
        Assert.Null(editada.Valor!.Variantes.Single().Costo);
        Assert.Equal(9_000m, _productos.Variantes.Single().Costo);
        Assert.Equal(16_000m, _productos.Variantes.Single().Precio);
        var conCosto = await ActualizarVariante(SinCostos).HandleAsync(
            new ActualizarVarianteCommand(producto.Id, varianteId, "Negro", null, 16_000m, 1m, null, null), default);
        Assert.Equal("sin_permiso_costos", conCosto.Error!.Codigo);

        // El costo unitario de un ingreso tampoco se ve ni se carga sin el permiso.
        Assert.True((await MoverAsync(producto.Id, varianteId, TiposDeMovimientoDeStock.Ingreso, 5, costoUnitario: 8_500m)).EsExitoso);
        Assert.Equal("sin_permiso_costos", (await MoverAsync(
            producto.Id, varianteId, TiposDeMovimientoDeStock.Ingreso, 5, costoUnitario: 8_500m, usuario: SinCostos)).Error!.Codigo);
        var directorio = new DirectorioFijo(new Dictionary<Guid, string> { [UsuarioId] = "Ana" });
        var conVista = await new ListarMovimientosHandler(_productos, directorio, ConCostos)
            .HandleAsync(producto.Id, varianteId, new PageRequest(), default);
        var sinVista = await new ListarMovimientosHandler(_productos, directorio, SinCostos)
            .HandleAsync(producto.Id, varianteId, new PageRequest(), default);
        Assert.Equal(8_500m, conVista.Valor!.Items.Single().CostoUnitario);
        Assert.Null(sinVista.Valor!.Items.Single().CostoUnitario);
        Assert.Equal("Ana", sinVista.Valor.Items.Single().Usuario);
    }

    [Fact]
    public async Task El_stock_minimo_solo_lo_ve_y_lo_cambia_quien_tiene_el_permiso_y_el_resto_ve_si_hay_stock_bajo()
    {
        var producto = await CrearAsync();
        var ficha = (await AgregarVariante().HandleAsync(
            new AgregarVarianteCommand(producto.Id, "Negro", null, 15_000m, null, 3, 2), default)).Valor!;
        var varianteId = ficha.Variantes.Single().Id;
        Assert.Equal(3, ficha.Variantes.Single().StockMinimo);
        Assert.True(ficha.Variantes.Single().StockBajo);

        // Sin el permiso: no ve el número, pero sí que el stock está bajo.
        var sinPermiso = (await new ObtenerProductoHandler(_productos, SinCostos).HandleAsync(producto.Id, default)).Valor!;
        Assert.Null(sinPermiso.Variantes.Single().StockMinimo);
        Assert.True(sinPermiso.Variantes.Single().StockBajo);

        // Mandarlo sin el permiso da 403, al agregar y al editar; sin mandarlo, editar no lo pisa.
        var agregar = await AgregarVariante(SinCostos).HandleAsync(
            new AgregarVarianteCommand(producto.Id, "Lila", null, 1m, null, 1, null), default);
        Assert.Equal((TipoError.Prohibido, "sin_permiso_stock_minimo"), (agregar.Error!.Tipo, agregar.Error.Codigo));
        var editar = await ActualizarVariante(SinCostos).HandleAsync(
            new ActualizarVarianteCommand(producto.Id, varianteId, "Negro", null, 15_000m, null, 0, null), default);
        Assert.Equal("sin_permiso_stock_minimo", editar.Error!.Codigo);
        var sinMandarlo = await ActualizarVariante(SinCostos).HandleAsync(
            new ActualizarVarianteCommand(producto.Id, varianteId, "Negro", null, 16_000m, null, null, null), default);
        Assert.True(sinMandarlo.EsExitoso);
        Assert.Null(sinMandarlo.Valor!.Variantes.Single().StockMinimo);
        Assert.Equal(3, _productos.Variantes.Single().StockMinimo);

        // Una variante nueva sin el campo arranca con mínimo 0.
        var nueva = await AgregarVariante(SinCostos).HandleAsync(
            new AgregarVarianteCommand(producto.Id, "Lila", null, 1m, null, null, null), default);
        Assert.True(nueva.EsExitoso);
        Assert.Equal(0, _productos.Variantes.Single(v => v.Nombre == "Lila").StockMinimo);
    }

    [Fact]
    public async Task Un_movimiento_nunca_deja_el_stock_negativo_y_los_ajustes_piden_motivo()
    {
        var producto = await CrearAsync();
        var varianteId = (await ConVarianteAsync(producto.Id, stockInicial: 2)).Variantes.Single().Id;

        var insuficiente = await MoverAsync(producto.Id, varianteId, TiposDeMovimientoDeStock.AjusteNegativo, 3, "Rotura");
        Assert.Equal((TipoError.Conflicto, "stock_insuficiente"), (insuficiente.Error!.Tipo, insuficiente.Error.Codigo));
        Assert.Equal(2, _productos.Variantes.Single().StockActual);

        Assert.Equal("motivo_obligatorio", (await MoverAsync(
            producto.Id, varianteId, TiposDeMovimientoDeStock.AjusteNegativo, 1)).Error!.Codigo);
        Assert.Equal("motivo_invalido", (await MoverAsync(
            producto.Id, varianteId, TiposDeMovimientoDeStock.AjustePositivo, 1, "ok")).Error!.Codigo);
        Assert.Equal("tipo_invalido", (await MoverAsync(
            producto.Id, varianteId, TiposDeMovimientoDeStock.Venta, 1)).Error!.Codigo);
        Assert.Equal("cantidad_invalida", (await MoverAsync(
            producto.Id, varianteId, TiposDeMovimientoDeStock.Ingreso, 0)).Error!.Codigo);
        Assert.Equal("costo_unitario_invalido", (await MoverAsync(
            producto.Id, varianteId, TiposDeMovimientoDeStock.Devolucion, 1, costoUnitario: 10m)).Error!.Codigo);
        Assert.Equal("variante_inexistente", (await MoverAsync(
            producto.Id, Guid.NewGuid(), TiposDeMovimientoDeStock.Ingreso, 1)).Error!.Codigo);

        var bien = await MoverAsync(producto.Id, varianteId, TiposDeMovimientoDeStock.AjusteNegativo, 2, "Rotura en vidriera");
        Assert.Equal(0, bien.Valor!.Variantes.Single().StockActual);
        Assert.Equal(2, _productos.Movimientos.Count); // stock inicial + ajuste
        Assert.True(_productos.BloqueosDeVariante > 0);
        var registro = _auditoria.Registros.Last();
        Assert.Equal(AccionesAuditadas.StockMovido, registro.Accion);
        Assert.Contains(new CambioDeCampo("stock", "2", "0"), registro.Cambios);
    }

    [Fact]
    public async Task Cruzar_el_minimo_avisa_una_vez_a_quienes_gestionan_accesorios()
    {
        var producto = await CrearAsync();
        var varianteId = (await ConVarianteAsync(producto.Id, stockMinimo: 2, stockInicial: 4)).Variantes.Single().Id;

        await MoverAsync(producto.Id, varianteId, TiposDeMovimientoDeStock.AjusteNegativo, 1, "Rotura"); // 3
        Assert.Empty(_notificaciones.Notificaciones);

        var cruce = await MoverAsync(producto.Id, varianteId, TiposDeMovimientoDeStock.AjusteNegativo, 1, "Rotura"); // 2
        Assert.True(cruce.Valor!.Variantes.Single().StockBajo);
        Assert.Equal(new[] { UsuarioId, Gestor }.Order(), _notificaciones.Para(TiposDeNotificacion.StockBajo).Order());
        var aviso = _notificaciones.Notificaciones.First();
        Assert.Equal($"/accesorios/{producto.Id}", aviso.Enlace);
        Assert.Equal(producto.Id, aviso.EntidadId);
        Assert.Contains("Funda de silicona MagSafe (Negro)", aviso.Titulo);

        await MoverAsync(producto.Id, varianteId, TiposDeMovimientoDeStock.AjusteNegativo, 1, "Rotura"); // 1
        Assert.Equal(2, _notificaciones.Notificaciones.Count);

        await MoverAsync(producto.Id, varianteId, TiposDeMovimientoDeStock.Ingreso, 5); // 6: se rearma
        await MoverAsync(producto.Id, varianteId, TiposDeMovimientoDeStock.AjusteNegativo, 4, "Rotura"); // 2: avisa de nuevo
        Assert.Equal(4, _notificaciones.Notificaciones.Count);
    }

    [Fact]
    public async Task Un_publicado_no_se_queda_sin_variantes_activas()
    {
        var producto = await CrearAsync();
        await SubirFotoAsync(producto.Id);
        var varianteId = (await ConVarianteAsync(producto.Id)).Variantes.Single().Id;
        await CambiarEstado().HandleAsync(new CambiarEstadoProductoCommand(producto.Id, EstadosDeProducto.Publicado), default);

        var desactivar = await ActualizarVariante().HandleAsync(
            new ActualizarVarianteCommand(producto.Id, varianteId, "Negro", null, 15_000m, null, null, Activa: false), default);
        Assert.Equal("faltan_variantes", desactivar.Error!.Codigo);

        await ConVarianteAsync(producto.Id, "Lila");
        var conOtra = await ActualizarVariante().HandleAsync(
            new ActualizarVarianteCommand(producto.Id, varianteId, "Negro", null, 15_000m, null, null, Activa: false), default);
        Assert.False(conOtra.Valor!.Variantes.Single(v => v.Id == varianteId).Activa);
        Assert.Equal(AccionesAuditadas.VarianteEditada, _auditoria.Registros.Last().Accion);
    }

    [Fact]
    public async Task El_listado_resume_las_variantes_activas_y_filtra_por_stock_bajo()
    {
        var conStock = await CrearAsync();
        _reloj.Ahora = Ahora.AddMinutes(1);
        await ConVarianteAsync(conStock.Id, "Negro", stockMinimo: 1, stockInicial: 5);
        await ConVarianteAsync(conStock.Id, "Lila", stockMinimo: 1, stockInicial: 3);
        var bajo = (await Crear().HandleAsync(Pedido(nombre: "Vidrio templado 9H"), default)).Valor!;
        await ConVarianteAsync(bajo.Id, "Único", stockMinimo: 2, stockInicial: 1);
        await SubirFotoAsync(bajo.Id);

        var listar = new ListarProductosHandler(_productos);
        var todos = (await listar.HandleAsync(new ListarProductosQuery(null, null, null, false, new PageRequest()), default)).Valor!;
        var fila = todos.Items.Single(p => p.Id == conStock.Id);
        Assert.Equal((2, 8, 15_000m, 15_000m, false), (fila.CantidadVariantes, fila.StockTotal, fila.PrecioDesde!.Value, fila.PrecioHasta!.Value, fila.StockBajo));
        Assert.Null(fila.PortadaFotoId);

        var soloBajo = (await listar.HandleAsync(new ListarProductosQuery(null, null, null, true, new PageRequest()), default)).Valor!;
        var filaBaja = Assert.Single(soloBajo.Items);
        Assert.Equal(bajo.Id, filaBaja.Id);
        Assert.True(filaBaja.StockBajo);
        Assert.NotNull(filaBaja.PortadaFotoId);

        Assert.Equal("estado_invalido", (await listar.HandleAsync(
            new ListarProductosQuery(null, null, "vendido", false, new PageRequest()), default)).Error!.Codigo);
        Assert.Equal("tipo_invalido", (await listar.HandleAsync(
            new ListarProductosQuery(null, "parlante", null, false, new PageRequest()), default)).Error!.Codigo);
        Assert.Equal(9, new ListarTiposDeAccesorioHandler().Handle().Count);
    }

    [Fact]
    public void Los_modelos_de_la_tienda_se_ordenan_en_orden_natural()
    {
        string[] modelos = ["iPhone 15", "iPhone 8", "iPhone 13 Pro", "iPhone 13", "iPhone SE", "iPhone 11"];

        Assert.Equal(
            ["iPhone 8", "iPhone 11", "iPhone 13", "iPhone 13 Pro", "iPhone 15", "iPhone SE"],
            modelos.Order(OrdenNatural.Instancia));
    }
}
