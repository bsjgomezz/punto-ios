using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Celulares;
using PuntoIOS.Application.Features.Celulares.ActualizarCelular;
using PuntoIOS.Application.Features.Celulares.CambiarEstado;
using PuntoIOS.Application.Features.Celulares.ConsultarCelulares;
using PuntoIOS.Application.Features.Celulares.CrearCelular;
using PuntoIOS.Application.Features.Celulares.Fotos;
using PuntoIOS.Application.Features.Celulares.RevelarImei;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Celulares;
using PuntoIOS.UnitTests.Clientes;
using PuntoIOS.UnitTests.Identidad;
using PuntoIOS.UnitTests.Reparaciones;

namespace PuntoIOS.UnitTests.Celulares;

public class CelularesHandlersTests
{
    private const string Imei = CelularEnVentaTests.Imei;
    private const string OtroImei = CelularEnVentaTests.OtroImei;
    private static readonly DateTimeOffset Ahora = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid LocalId = Guid.NewGuid();
    private static readonly Guid UsuarioId = Guid.NewGuid();

    private readonly CelularRepoEnMemoria _celulares = new();
    private readonly AuditoriaRepoEnMemoria _auditoria = new();
    private readonly AlmacenEnMemoria _almacen = new();
    private readonly RelojFijo _reloj = new(Ahora);

    private static DatosCelularPedido Pedido(
        string? modelo = "iPhone 13",
        string? almacenamiento = "128 GB",
        string? estadoFisico = EstadosFisicos.MuyBueno,
        int? saludBateria = 86,
        IReadOnlyList<string>? accesorios = null,
        decimal? precioVenta = 450_000m) =>
        new("Apple", modelo, almacenamiento, "Negro", estadoFisico, saludBateria, "Rayón en el marco", accesorios, null, precioVenta);

    private CrearCelularHandler Crear() =>
        new(_celulares, _auditoria, new LocalFijo(LocalId), new UsuarioFijo(UsuarioId), _reloj);

    private CambiarEstadoCelularHandler CambiarEstado() =>
        new(_celulares, _auditoria, new LocalFijo(LocalId), new UsuarioFijo(UsuarioId), _reloj);

    private AgregarFotoCelularHandler AgregarFoto() =>
        new(_celulares, _almacen, _auditoria, new LocalFijo(LocalId), new UsuarioFijo(UsuarioId), _reloj);

    private EliminarFotoCelularHandler EliminarFoto() =>
        new(_celulares, _auditoria, new LocalFijo(LocalId), new UsuarioFijo(UsuarioId), _reloj);

    private ReordenarFotosCelularHandler ReordenarFotos() =>
        new(_celulares, _auditoria, new LocalFijo(LocalId), new UsuarioFijo(UsuarioId), _reloj);

    private ActualizarCelularHandler Actualizar() =>
        new(_celulares, _auditoria, new LocalFijo(LocalId), new UsuarioFijo(UsuarioId), _reloj);

    private async Task<CelularDto> CrearAsync(string imei = Imei) =>
        (await Crear().HandleAsync(new CrearCelularCommand(Pedido(), imei), default)).Valor!;

    private async Task<FotoCelularDto?> SubirAsync(Guid celularId)
    {
        using var contenido = new MemoryStream(ChecklistYFotosTests.Jpeg);
        return (await AgregarFoto().HandleAsync(celularId, contenido, contenido.Length, default)).Valor;
    }

    [Fact]
    public async Task Crear_guarda_en_borrador_audita_y_devuelve_el_imei_enmascarado()
    {
        var resultado = await Crear().HandleAsync(
            new CrearCelularCommand(Pedido(accesorios: [AccesoriosDeCelular.Cable, AccesoriosDeCelular.Caja]), "49 0154 2032 3751 8"),
            default);

        Assert.True(resultado.EsExitoso);
        var dto = resultado.Valor!;
        Assert.Equal(EstadosDeCelular.Borrador, dto.Estado);
        Assert.Equal("•••••••••••7518", dto.ImeiEnmascarado);
        Assert.Equal([AccesoriosDeCelular.Caja, AccesoriosDeCelular.Cable], dto.Accesorios);
        Assert.Equal([EstadosDeCelular.Disponible, EstadosDeCelular.Archivado], dto.EstadosDisponibles);
        Assert.True(dto.Editable);
        var registro = Assert.Single(_auditoria.Registros);
        Assert.Equal(EntidadesAuditadas.Celular, registro.Entidad);
        Assert.Equal(AccionesAuditadas.Creado, registro.Accion);
        Assert.Equal(UsuarioId, registro.UsuarioId);
    }

    [Theory]
    [InlineData(null, "128 GB", EstadosFisicos.Bueno, 80, "modelo_obligatorio")]
    [InlineData("iPhone 13", "", EstadosFisicos.Bueno, 80, "almacenamiento_obligatorio")]
    [InlineData("iPhone 13", "128 GB", null, 80, "estado_fisico_invalido")]
    [InlineData("iPhone 13", "128 GB", "impecable", 80, "estado_fisico_invalido")]
    [InlineData("iPhone 13", "128 GB", EstadosFisicos.Bueno, 120, "salud_bateria_invalida")]
    public async Task Crear_valida_los_datos(string? modelo, string? almacenamiento, string? estadoFisico, int? bateria, string codigo)
    {
        var resultado = await Crear().HandleAsync(
            new CrearCelularCommand(Pedido(modelo, almacenamiento, estadoFisico, bateria), Imei), default);

        Assert.Equal(codigo, resultado.Error!.Codigo);
        Assert.Empty(_celulares.Celulares);
    }

    [Theory]
    [InlineData(null, "imei_obligatorio")]
    [InlineData("490154203237519", "imei_invalido")]
    public async Task Crear_exige_un_imei_valido(string? imei, string codigo)
    {
        var resultado = await Crear().HandleAsync(new CrearCelularCommand(Pedido(), imei), default);

        Assert.Equal(codigo, resultado.Error!.Codigo);
    }

    [Fact]
    public async Task Crear_rechaza_un_accesorio_desconocido()
    {
        var resultado = await Crear().HandleAsync(new CrearCelularCommand(Pedido(accesorios: ["mochila"]), Imei), default);

        Assert.Equal("accesorio_invalido", resultado.Error!.Codigo);
    }

    [Fact]
    public async Task Un_imei_repetido_responde_409_con_el_celular_que_lo_tiene()
    {
        var primero = await CrearAsync();

        var resultado = await Crear().HandleAsync(new CrearCelularCommand(Pedido(modelo: "iPhone 14"), Imei), default);

        Assert.Equal("imei_duplicado", resultado.Error!.Codigo);
        var otro = Assert.IsType<CelularDuplicadoDto>(resultado.Error.Datos!["celular"]);
        Assert.Equal(primero.Id, otro.Id);
        Assert.Single(_celulares.Celulares);
    }

    [Fact]
    public async Task Un_imei_de_un_celular_archivado_se_puede_volver_a_cargar_pero_no_restaurar_el_archivado()
    {
        var archivado = await CrearAsync();
        await CambiarEstado().HandleAsync(new CambiarEstadoCelularCommand(archivado.Id, EstadosDeCelular.Archivado), default);

        var nuevo = await Crear().HandleAsync(new CrearCelularCommand(Pedido(), Imei), default);
        Assert.True(nuevo.EsExitoso);

        var restaurar = await CambiarEstado().HandleAsync(
            new CambiarEstadoCelularCommand(archivado.Id, EstadosDeCelular.Borrador), default);
        Assert.Equal("imei_duplicado", restaurar.Error!.Codigo);
        Assert.Equal(EstadosDeCelular.Archivado, _celulares.Celulares.Single(c => c.Id == archivado.Id).Estado);
    }

    [Fact]
    public async Task Publicar_sin_fotos_responde_faltan_fotos_y_con_una_foto_publica_y_audita()
    {
        var celular = await CrearAsync();

        var sinFotos = await CambiarEstado().HandleAsync(new CambiarEstadoCelularCommand(celular.Id, EstadosDeCelular.Disponible), default);
        Assert.Equal("faltan_fotos", sinFotos.Error!.Codigo);
        Assert.Equal("Cargá al menos una foto antes de publicarlo.", sinFotos.Error.Mensaje);

        await SubirAsync(celular.Id);
        var publicado = await CambiarEstado().HandleAsync(new CambiarEstadoCelularCommand(celular.Id, EstadosDeCelular.Disponible), default);

        Assert.Equal(EstadosDeCelular.Disponible, publicado.Valor!.Estado);
        Assert.Equal([EstadosDeCelular.Oculto, EstadosDeCelular.Borrador], publicado.Valor.EstadosDisponibles);
        var cambio = _auditoria.Registros.Last();
        Assert.Equal(AccionesAuditadas.EstadoCambiado, cambio.Accion);
        Assert.Equal(new CambioDeCampo("estado", EstadosDeCelular.Borrador, EstadosDeCelular.Disponible), Assert.Single(cambio.Cambios));
    }

    [Theory]
    [InlineData(EstadosDeCelular.Vendido, "usar_venta")]
    [InlineData(EstadosDeCelular.Reservado, "usar_reserva")]
    [InlineData(EstadosDeCelular.Oculto, "transicion_invalida")]
    [InlineData("perdido", "estado_invalido")]
    public async Task Rechaza_estados_y_transiciones_no_permitidas(string nuevo, string codigo)
    {
        var celular = await CrearAsync();

        var resultado = await CambiarEstado().HandleAsync(new CambiarEstadoCelularCommand(celular.Id, nuevo), default);

        Assert.Equal(codigo, resultado.Error!.Codigo);
        Assert.Single(_auditoria.Registros); // solo el alta
    }

    [Fact]
    public async Task Admite_hasta_seis_fotos()
    {
        var celular = await CrearAsync();
        for (var i = 0; i < CelularEnVenta.MaximoFotos; i++)
        {
            Assert.NotNull(await SubirAsync(celular.Id));
        }

        using var contenido = new MemoryStream(ChecklistYFotosTests.Png);
        var septima = await AgregarFoto().HandleAsync(celular.Id, contenido, contenido.Length, default);

        Assert.Equal("maximo_fotos", septima.Error!.Codigo);
        Assert.Equal(CelularEnVenta.MaximoFotos, _celulares.Fotos.Count);
        Assert.Equal(CelularEnVenta.MaximoFotos, _almacen.Archivos.Count);
        Assert.All(_almacen.Archivos.Keys, ruta => Assert.StartsWith($"celulares/{celular.Id}/", ruta));
    }

    [Fact]
    public async Task Rechaza_fotos_que_no_son_imagenes()
    {
        var celular = await CrearAsync();
        using var pdf = new MemoryStream("%PDF-1.7"u8.ToArray());

        var resultado = await AgregarFoto().HandleAsync(celular.Id, pdf, pdf.Length, default);

        Assert.Equal("formato_no_admitido", resultado.Error!.Codigo);
        Assert.Empty(_almacen.Archivos);
    }

    [Fact]
    public async Task Archivado_no_admite_editar_ni_tocar_fotos()
    {
        var celular = await CrearAsync();
        var foto = await SubirAsync(celular.Id);
        await CambiarEstado().HandleAsync(new CambiarEstadoCelularCommand(celular.Id, EstadosDeCelular.Archivado), default);

        var edicion = await Actualizar().HandleAsync(
            new ActualizarCelularCommand(celular.Id, Pedido(modelo: "iPhone 15"), false, null), default);
        using var contenido = new MemoryStream(ChecklistYFotosTests.Jpeg);
        var subida = await AgregarFoto().HandleAsync(celular.Id, contenido, contenido.Length, default);
        var quitar = await EliminarFoto().HandleAsync(celular.Id, foto!.Id, default);

        Assert.Equal("celular_no_editable", edicion.Error!.Codigo);
        Assert.Equal("Un celular en estado \"Archivado\" no se puede editar.", edicion.Error.Mensaje);
        Assert.Equal("celular_no_editable", subida.Error!.Codigo);
        Assert.Equal("celular_no_editable", quitar.Error!.Codigo);
        Assert.Equal("iPhone 13", _celulares.Celulares.Single().Modelo);
    }

    [Fact]
    public async Task Un_publicado_no_puede_quitar_su_unica_foto_pero_si_una_de_varias()
    {
        var celular = await CrearAsync();
        var primera = await SubirAsync(celular.Id);
        await CambiarEstado().HandleAsync(new CambiarEstadoCelularCommand(celular.Id, EstadosDeCelular.Disponible), default);

        var unica = await EliminarFoto().HandleAsync(celular.Id, primera!.Id, default);
        Assert.Equal("faltan_fotos", unica.Error!.Codigo);

        await SubirAsync(celular.Id);
        var conOtra = await EliminarFoto().HandleAsync(celular.Id, primera.Id, default);
        Assert.True(conOtra.EsExitoso);
        Assert.True(_celulares.Fotos.Single(f => f.Id == primera.Id).EstaEliminada);
        Assert.Equal(AccionesAuditadas.FotoEliminada, _auditoria.Registros.Last().Accion);
        Assert.Equal("foto_inexistente", (await EliminarFoto().HandleAsync(celular.Id, primera.Id, default)).Error!.Codigo);
    }

    [Fact]
    public async Task Editar_cambia_el_imei_solo_si_se_pide_y_controla_repetidos()
    {
        var celular = await CrearAsync();
        await CrearAsync(OtroImei);

        var repetido = await Actualizar().HandleAsync(
            new ActualizarCelularCommand(celular.Id, Pedido(), true, OtroImei), default);
        Assert.Equal("imei_duplicado", repetido.Error!.Codigo);

        var sinImei = await Actualizar().HandleAsync(
            new ActualizarCelularCommand(celular.Id, Pedido(modelo: "iPhone 13 Pro"), false, null), default);
        Assert.Equal("iPhone 13 Pro", sinImei.Valor!.Modelo);
        Assert.Equal("•••••••••••7518", sinImei.Valor.ImeiEnmascarado);

        var vacio = await Actualizar().HandleAsync(
            new ActualizarCelularCommand(celular.Id, Pedido(), true, " "), default);
        Assert.Equal("imei_obligatorio", vacio.Error!.Codigo);
    }

    [Fact]
    public async Task Revelar_el_imei_lo_devuelve_completo_y_queda_registrado()
    {
        var celular = await CrearAsync();
        var handler = new RevelarImeiCelularHandler(_celulares, _auditoria, new LocalFijo(LocalId), new UsuarioFijo(UsuarioId), _reloj);

        var resultado = await handler.HandleAsync(celular.Id, default);

        Assert.Equal(Imei, resultado.Valor!.Imei);
        var registro = _auditoria.Registros.Last();
        Assert.Equal(AccionesAuditadas.ImeiConsultado, registro.Accion);
        Assert.Equal(UsuarioId, registro.UsuarioId);
        Assert.Equal("celular_inexistente", (await handler.HandleAsync(Guid.NewGuid(), default)).Error!.Codigo);
    }

    [Fact]
    public async Task El_listado_trae_la_portada_y_rechaza_un_estado_desconocido()
    {
        var conFoto = await CrearAsync();
        var portada = await SubirAsync(conFoto.Id);
        await SubirAsync(conFoto.Id);
        await CrearAsync(OtroImei);
        var handler = new ListarCelularesHandler(_celulares, new UsuarioFijo(Guid.NewGuid()));

        var pagina = (await handler.HandleAsync(null, null, null, new PageRequest(), default)).Valor!;
        var filtrado = (await handler.HandleAsync(null, "perdido", null, new PageRequest(), default)).Error;

        Assert.Equal(2, pagina.TotalCount);
        var fila = pagina.Items.Single(c => c.Id == conFoto.Id);
        Assert.Equal(portada!.Id, fila.PortadaFotoId);
        Assert.Equal(2, fila.CantidadFotos);
        Assert.Null(pagina.Items.Single(c => c.Id != conFoto.Id).PortadaFotoId);
        Assert.Equal("estado_invalido", filtrado!.Codigo);
    }

    [Fact]
    public async Task Las_fotos_nuevas_van_al_final_aunque_se_haya_quitado_una_del_medio()
    {
        var celular = await CrearAsync();
        var primera = await SubirAsync(celular.Id);
        var segunda = await SubirAsync(celular.Id);
        await EliminarFoto().HandleAsync(celular.Id, primera!.Id, default);
        var tercera = await SubirAsync(celular.Id);

        Assert.Equal(1, _celulares.Fotos.Single(f => f.Id == segunda!.Id).Orden);
        Assert.Equal(2, _celulares.Fotos.Single(f => f.Id == tercera!.Id).Orden);
    }

    [Fact]
    public async Task Reordenar_cambia_la_foto_principal_y_queda_registrado()
    {
        var celular = await CrearAsync();
        var a = (await SubirAsync(celular.Id))!.Id;
        var b = (await SubirAsync(celular.Id))!.Id;
        var c = (await SubirAsync(celular.Id))!.Id;

        var resultado = await ReordenarFotos().HandleAsync(celular.Id, [c, a, b], default);

        Assert.True(resultado.EsExitoso);
        Assert.Equal([c, a, b], resultado.Valor!.Select(f => f.Id));
        Assert.Equal([c, a, b], (await _celulares.ListarFotosAsync(celular.Id, default)).Select(f => f.Id));
        var registro = _auditoria.Registros.Last();
        Assert.Equal(AccionesAuditadas.FotosReordenadas, registro.Accion);
        var cambio = Assert.Single(registro.Cambios);
        Assert.Equal("orden", cambio.Campo);
        Assert.Equal($"{a},{b},{c}", cambio.Anterior);
        Assert.Equal($"{c},{a},{b}", cambio.Nuevo);
        Assert.True(_celulares.Bloqueos > 0);

        var fila = (await new ListarCelularesHandler(_celulares, new UsuarioFijo(Guid.NewGuid())).HandleAsync(null, null, null, new PageRequest(), default)).Valor!.Items.Single();
        Assert.Equal(c, fila.PortadaFotoId);
    }

    [Fact]
    public async Task Reordenar_con_el_mismo_orden_no_deja_registro()
    {
        var celular = await CrearAsync();
        var a = (await SubirAsync(celular.Id))!.Id;
        var b = (await SubirAsync(celular.Id))!.Id;
        var registrosAntes = _auditoria.Registros.Count;

        var resultado = await ReordenarFotos().HandleAsync(celular.Id, [a, b], default);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(registrosAntes, _auditoria.Registros.Count);
    }

    [Fact]
    public async Task Reordenar_rechaza_un_conjunto_de_fotos_que_no_coincide()
    {
        var celular = await CrearAsync();
        var a = (await SubirAsync(celular.Id))!.Id;
        var b = (await SubirAsync(celular.Id))!.Id;
        var quitada = (await SubirAsync(celular.Id))!.Id;
        await EliminarFoto().HandleAsync(celular.Id, quitada, default);
        var registrosAntes = _auditoria.Registros.Count;

        var falta = await ReordenarFotos().HandleAsync(celular.Id, [b], default);
        var sobra = await ReordenarFotos().HandleAsync(celular.Id, [b, a, quitada], default);
        var repetida = await ReordenarFotos().HandleAsync(celular.Id, [b, b], default);
        var ajena = await ReordenarFotos().HandleAsync(celular.Id, [b, Guid.NewGuid()], default);
        var nula = await ReordenarFotos().HandleAsync(celular.Id, null, default);

        Assert.All(new[] { falta, sobra, repetida, ajena, nula }, r => Assert.Equal("orden_de_fotos_invalido", r.Error!.Codigo));
        Assert.Equal([a, b], (await _celulares.ListarFotosAsync(celular.Id, default)).Select(f => f.Id));
        Assert.Equal(registrosAntes, _auditoria.Registros.Count);
    }

    [Fact]
    public async Task Reordenar_un_archivado_o_inexistente_no_se_puede()
    {
        var celular = await CrearAsync();
        var a = (await SubirAsync(celular.Id))!.Id;
        var b = (await SubirAsync(celular.Id))!.Id;
        await CambiarEstado().HandleAsync(new CambiarEstadoCelularCommand(celular.Id, EstadosDeCelular.Archivado), default);

        var archivado = await ReordenarFotos().HandleAsync(celular.Id, [b, a], default);
        var inexistente = await ReordenarFotos().HandleAsync(Guid.NewGuid(), [], default);

        Assert.Equal("celular_no_editable", archivado.Error!.Codigo);
        Assert.Equal("celular_inexistente", inexistente.Error!.Codigo);
        Assert.Equal([a, b], (await _celulares.ListarFotosAsync(celular.Id, default)).Select(f => f.Id));
    }
}
