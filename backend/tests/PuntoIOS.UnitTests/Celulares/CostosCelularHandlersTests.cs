using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Celulares;
using PuntoIOS.Application.Features.Celulares.ActualizarCelular;
using PuntoIOS.Application.Features.Celulares.CambiarEstado;
using PuntoIOS.Application.Features.Celulares.ConsultarCelulares;
using PuntoIOS.Application.Features.Celulares.Costos;
using PuntoIOS.Application.Features.Celulares.CrearCelular;
using PuntoIOS.Application.Features.Celulares.Fotos;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Celulares;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.UnitTests.Clientes;
using PuntoIOS.UnitTests.Identidad;
using PuntoIOS.UnitTests.Reparaciones;
using PuntoIOS.UnitTests.Operaciones;

namespace PuntoIOS.UnitTests.Celulares;

/// <summary>S22: precio, costo de compra, gastos, rentabilidad y quién ve los costos.</summary>
public class CostosCelularHandlersTests
{
    private const string Imei = CelularEnVentaTests.Imei;
    private static readonly DateTimeOffset Ahora = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid LocalId = Guid.NewGuid();
    private static readonly Guid UsuarioId = Guid.NewGuid();

    private readonly CelularRepoEnMemoria _celulares = new();
    private readonly AuditoriaRepoEnMemoria _auditoria = new();
    private readonly AlmacenEnMemoria _almacen = new();
    private readonly RelojFijo _reloj = new(Ahora);

    private static readonly UsuarioConPermisos ConCostos =
        new(UsuarioId, Permisos.CelularesVer, Permisos.CelularesGestionar, Permisos.CelularesVerCostos, Permisos.PreciosDefinir);

    private static readonly UsuarioConPermisos SinCostos = new(
        UsuarioId, Permisos.CelularesVer, Permisos.CelularesGestionar, Permisos.PreciosDefinir);

    private static DatosCelularPedido Pedido(decimal? precioVenta = 450_000m, string modelo = "iPhone 13") =>
        new("Apple", modelo, "128 GB", "Negro", EstadosFisicos.MuyBueno, 86, null, null, null, precioVenta);

    private CrearCelularHandler Crear(UsuarioConPermisos? usuario = null) =>
        new(_celulares, _auditoria, new LocalFijo(LocalId), usuario ?? ConCostos, _reloj);

    private ObtenerCelularHandler Obtener(UsuarioConPermisos usuario) => new(_celulares, usuario);

    private ActualizarCelularHandler Actualizar(UsuarioConPermisos usuario) =>
        new(_celulares, _auditoria, new LocalFijo(LocalId), usuario, _reloj);

    private CambiarEstadoCelularHandler CambiarEstado() =>
        new(_celulares, _auditoria, new LocalFijo(LocalId), ConCostos, _reloj);

    private CambiarCostoCompraHandler CambiarCosto() => new(
        _celulares, _auditoria, new LocalFijo(LocalId), ConCostos, _reloj, OperacionesEnMemoria.Nuevas(), PagosDePrueba.Nuevos());

    private AgregarGastoHandler AgregarGasto() => new(
        _celulares, _auditoria, new LocalFijo(LocalId), ConCostos, _reloj, OperacionesEnMemoria.Nuevas(), PagosDePrueba.Nuevos());

    private EliminarGastoHandler EliminarGasto() =>
        new(_celulares, _auditoria, new LocalFijo(LocalId), ConCostos, _reloj, PagosDePrueba.Nuevos());

    private async Task<CelularDto> CrearAsync(decimal? precioVenta = 450_000m) =>
        (await Crear().HandleAsync(new CrearCelularCommand(Pedido(precioVenta), Imei), default)).Valor!;

    private async Task SubirFotoAsync(Guid celularId)
    {
        var handler = new AgregarFotoCelularHandler(
            _celulares, _almacen, _auditoria, new LocalFijo(LocalId), ConCostos, _reloj);
        using var contenido = new MemoryStream(ChecklistYFotosTests.Jpeg);
        Assert.True((await handler.HandleAsync(celularId, contenido, contenido.Length, default)).EsExitoso);
    }

    [Fact]
    public async Task El_precio_lo_ve_todo_el_personal_pero_los_costos_solo_con_ver_costos()
    {
        var celular = await CrearAsync();
        await CambiarCosto().HandleAsync(new CambiarCostoCompraCommand(celular.Id, 300_000m), default);
        await AgregarGasto().HandleAsync(new AgregarGastoCommand(celular.Id, "Batería", 20_000m), default);

        var sinPermiso = (await Obtener(SinCostos).HandleAsync(celular.Id, default)).Valor!;
        var conPermiso = (await Obtener(ConCostos).HandleAsync(celular.Id, default)).Valor!;
        var fila = (await new ListarCelularesHandler(_celulares, SinCostos).HandleAsync(null, null, null, new PageRequest(), default)).Valor!.Items.Single();

        Assert.Equal(450_000m, sinPermiso.PrecioVenta);
        Assert.Null(sinPermiso.Costos);
        Assert.Equal(450_000m, fila.PrecioVenta);
        var costos = conPermiso.Costos!;
        Assert.Equal(300_000m, costos.CostoCompra);
        Assert.Equal("Batería", Assert.Single(costos.Gastos).Concepto);
        Assert.Equal((20_000m, 320_000m, 130_000m, 40.6m), (costos.TotalGastos, costos.CostoTotal, costos.GananciaEstimada!.Value, costos.MargenSobreCosto!.Value));
        Assert.True(costos.Editables);
    }

    [Fact]
    public async Task Crear_y_editar_devuelven_los_costos_segun_el_permiso()
    {
        var conPermiso = (await Crear(ConCostos).HandleAsync(new CrearCelularCommand(Pedido(), Imei), default)).Valor!;
        Assert.Equal((0m, 0m), (conPermiso.Costos!.TotalGastos, conPermiso.Costos.CostoTotal));
        Assert.Null(conPermiso.Costos.GananciaEstimada); // falta el costo de compra

        var editado = await Actualizar(SinCostos).HandleAsync(
            new ActualizarCelularCommand(conPermiso.Id, Pedido(500_000m), false, null), default);
        Assert.Null(editado.Valor!.Costos);
        Assert.Equal(500_000m, editado.Valor.PrecioVenta);
    }

    [Fact]
    public async Task Editar_la_ficha_sin_ver_costos_no_toca_el_costo_de_compra()
    {
        var celular = await CrearAsync();
        await CambiarCosto().HandleAsync(new CambiarCostoCompraCommand(celular.Id, 300_000m), default);

        var editado = await Actualizar(SinCostos).HandleAsync(
            new ActualizarCelularCommand(celular.Id, Pedido(modelo: "iPhone 13 Pro"), false, null), default);

        Assert.True(editado.EsExitoso);
        Assert.Equal(300_000m, _celulares.Celulares.Single().CostoCompra);
        Assert.DoesNotContain(_auditoria.Registros.Last().Cambios, c => c.Campo == "costo_compra");
    }

    [Fact]
    public async Task Cambiar_el_precio_queda_en_el_historial_y_valida_el_monto()
    {
        var celular = await CrearAsync();

        var cambio = await Actualizar(SinCostos).HandleAsync(
            new ActualizarCelularCommand(celular.Id, Pedido(480_000m), false, null), default);
        var invalido = await Actualizar(SinCostos).HandleAsync(
            new ActualizarCelularCommand(celular.Id, Pedido(10.555m), false, null), default);
        var alta = await Crear().HandleAsync(new CrearCelularCommand(Pedido(0m), CelularEnVentaTests.OtroImei), default);

        Assert.True(cambio.EsExitoso);
        Assert.Equal(new CambioDeCampo("precio_venta", "450000.00", "480000.00"), Assert.Single(_auditoria.Registros.Last().Cambios));
        Assert.Equal("precio_invalido", invalido.Error!.Codigo);
        Assert.Equal("precio_invalido", alta.Error!.Codigo);
    }

    [Fact]
    public async Task Publicar_sin_precio_responde_celular_sin_precio_y_publicado_no_se_puede_borrar()
    {
        var celular = await CrearAsync(precioVenta: null);
        await SubirFotoAsync(celular.Id);

        var sinPrecio = await CambiarEstado().HandleAsync(
            new CambiarEstadoCelularCommand(celular.Id, EstadosDeCelular.Disponible), default);
        Assert.Equal("celular_sin_precio", sinPrecio.Error!.Codigo);
        Assert.Equal("Cargá el precio de venta antes de publicarlo.", sinPrecio.Error.Mensaje);
        Assert.Equal(EstadosDeCelular.Borrador, _celulares.Celulares.Single().Estado);

        await Actualizar(ConCostos).HandleAsync(new ActualizarCelularCommand(celular.Id, Pedido(450_000m), false, null), default);
        var publicado = await CambiarEstado().HandleAsync(
            new CambiarEstadoCelularCommand(celular.Id, EstadosDeCelular.Disponible), default);
        Assert.True(publicado.EsExitoso);

        var borrarPrecio = await Actualizar(ConCostos).HandleAsync(
            new ActualizarCelularCommand(celular.Id, Pedido(null), false, null), default);
        Assert.Equal("precio_obligatorio", borrarPrecio.Error!.Codigo);
        Assert.Equal(450_000m, _celulares.Celulares.Single().PrecioVenta);
    }

    [Fact]
    public async Task Agregar_y_quitar_gastos_recalcula_y_queda_en_el_historial()
    {
        var celular = await CrearAsync();
        await CambiarCosto().HandleAsync(new CambiarCostoCompraCommand(celular.Id, 400_000m), default);

        var primero = await AgregarGasto().HandleAsync(new AgregarGastoCommand(celular.Id, "  Batería ", 25_000m), default);
        var segundo = await AgregarGasto().HandleAsync(new AgregarGastoCommand(celular.Id, "Pantalla", 60_000m), default);

        Assert.Equal(["Batería", "Pantalla"], segundo.Valor!.Gastos.Select(g => g.Concepto));
        Assert.Equal((85_000m, 485_000m, -35_000m, -7.2m), (segundo.Valor.TotalGastos, segundo.Valor.CostoTotal, segundo.Valor.GananciaEstimada!.Value, segundo.Valor.MargenSobreCosto!.Value));
        var agregado = _auditoria.Registros.Last();
        Assert.Equal(AccionesAuditadas.GastoAgregado, agregado.Accion);
        Assert.Equal([new CambioDeCampo("concepto", null, "Pantalla"), new CambioDeCampo("monto", null, "60000.00")], agregado.Cambios);

        var gastoId = primero.Valor!.Gastos.Single().Id;
        var quitar = await EliminarGasto().HandleAsync(celular.Id, gastoId, default);

        Assert.True(quitar.EsExitoso);
        Assert.Equal("Pantalla", Assert.Single(_celulares.Gastos).Concepto);
        var eliminado = _auditoria.Registros.Last();
        Assert.Equal(AccionesAuditadas.GastoEliminado, eliminado.Accion);
        Assert.Equal(EntidadesAuditadas.Celular, eliminado.Entidad);
        Assert.Equal([new CambioDeCampo("concepto", "Batería", null), new CambioDeCampo("monto", "25000.00", null)], eliminado.Cambios);
        Assert.Equal("gasto_inexistente", (await EliminarGasto().HandleAsync(celular.Id, gastoId, default)).Error!.Codigo);
    }

    [Fact]
    public async Task Valida_el_gasto_y_el_costo()
    {
        var celular = await CrearAsync();

        Assert.Equal("concepto_obligatorio", (await AgregarGasto().HandleAsync(new AgregarGastoCommand(celular.Id, " ", 10m), default)).Error!.Codigo);
        Assert.Equal(
            "concepto_demasiado_largo",
            (await AgregarGasto().HandleAsync(new AgregarGastoCommand(celular.Id, new string('x', 121), 10m), default)).Error!.Codigo);
        Assert.Equal("monto_invalido", (await AgregarGasto().HandleAsync(new AgregarGastoCommand(celular.Id, "Batería", 0m), default)).Error!.Codigo);
        Assert.Equal("monto_invalido", (await AgregarGasto().HandleAsync(new AgregarGastoCommand(celular.Id, "Batería", null), default)).Error!.Codigo);
        Assert.Equal("costo_invalido", (await CambiarCosto().HandleAsync(new CambiarCostoCompraCommand(celular.Id, -1m), default)).Error!.Codigo);
        Assert.Equal(
            "celular_inexistente",
            (await AgregarGasto().HandleAsync(new AgregarGastoCommand(Guid.NewGuid(), "Batería", 10m), default)).Error!.Codigo);
        Assert.Empty(_celulares.Gastos);
        Assert.Null(_celulares.Celulares.Single().CostoCompra);
        Assert.Single(_auditoria.Registros); // solo el alta
    }

    [Fact]
    public async Task Un_archivado_no_admite_cambios_de_costo_ni_de_gastos()
    {
        var celular = await CrearAsync();
        var gasto = (await AgregarGasto().HandleAsync(new AgregarGastoCommand(celular.Id, "Batería", 10_000m), default)).Valor!.Gastos.Single();
        await CambiarEstado().HandleAsync(new CambiarEstadoCelularCommand(celular.Id, EstadosDeCelular.Archivado), default);

        var costo = await CambiarCosto().HandleAsync(new CambiarCostoCompraCommand(celular.Id, 1_000m), default);
        var agregar = await AgregarGasto().HandleAsync(new AgregarGastoCommand(celular.Id, "Pantalla", 1_000m), default);
        var quitar = await EliminarGasto().HandleAsync(celular.Id, gasto.Id, default);

        Assert.Equal("costos_no_editables", costo.Error!.Codigo);
        Assert.Equal("Un celular en estado \"Archivado\" no admite cambios de costo ni de gastos.", costo.Error.Mensaje);
        Assert.Equal("costos_no_editables", agregar.Error!.Codigo);
        Assert.Equal("costos_no_editables", quitar.Error!.Codigo);
        Assert.Single(_celulares.Gastos);
        Assert.False((await Obtener(ConCostos).HandleAsync(celular.Id, default)).Valor!.Costos!.Editables);
    }

    [Fact]
    public async Task El_historial_oculta_los_valores_de_costos_sin_ver_costos()
    {
        var celular = await CrearAsync();
        await CambiarCosto().HandleAsync(new CambiarCostoCompraCommand(celular.Id, 300_000m), default);
        await AgregarGasto().HandleAsync(new AgregarGastoCommand(celular.Id, "Batería", 20_000m), default);
        var directorio = new DirectorioFijo(new Dictionary<Guid, string>());

        var sinPermiso = (await new HistorialCelularHandler(_celulares, _auditoria, directorio, SinCostos)
            .HandleAsync(celular.Id, new PageRequest(), default)).Valor!;
        var conPermiso = (await new HistorialCelularHandler(_celulares, _auditoria, directorio, ConCostos)
            .HandleAsync(celular.Id, new PageRequest(), default)).Valor!;

        Assert.Equal(3, sinPermiso.TotalCount);
        Assert.All(
            sinPermiso.Items.Where(r => r.Accion is AccionesAuditadas.CostoCompraCambiado or AccionesAuditadas.GastoAgregado),
            r => Assert.Empty(r.Cambios));
        Assert.Equal("300000.00", conPermiso.Items.Single(r => r.Accion == AccionesAuditadas.CostoCompraCambiado).Cambios.Single().Nuevo);
        Assert.Equal(2, conPermiso.Items.Single(r => r.Accion == AccionesAuditadas.GastoAgregado).Cambios.Count);
    }
}
