using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Reparaciones;
using PuntoIOS.Application.Features.Reparaciones.CrearVersionPresupuesto;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Clientes;
using PuntoIOS.Domain.Proveedores;
using PuntoIOS.Domain.Reparaciones;
using PuntoIOS.UnitTests.Accesorios;
using PuntoIOS.UnitTests.Clientes;
using PuntoIOS.UnitTests.Identidad;
using PuntoIOS.UnitTests.Notificaciones;
using PuntoIOS.UnitTests.Proveedores;

namespace PuntoIOS.UnitTests.Reparaciones;

public class VersionDePresupuestoTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 8, 12, 0, 0, TimeSpan.Zero);

    private static VersionDePresupuesto Crear(List<ItemDePresupuesto> items, int numero = 1) =>
        VersionDePresupuesto.Crear(Guid.NewGuid(), Guid.NewGuid(), numero, items, Guid.NewGuid(), Ahora);

    public static TheoryData<string, string, decimal> ItemsInvalidos => new()
    {
        { "Pantalla", "regalo", 100m },
        { "Pantalla", "", 100m },
        { "", TiposDeItemPresupuesto.Repuesto, 100m },
        { "   ", TiposDeItemPresupuesto.Repuesto, 100m },
        { new string('x', ItemDePresupuesto.LargoMaximoDescripcion + 1), TiposDeItemPresupuesto.Repuesto, 100m },
        { "Pantalla", TiposDeItemPresupuesto.Repuesto, 0m },
        { "Pantalla", TiposDeItemPresupuesto.Repuesto, -1m },
        { "Pantalla", TiposDeItemPresupuesto.Repuesto, 10.001m },
        { "Pantalla", TiposDeItemPresupuesto.Repuesto, ItemDePresupuesto.MontoMaximo + 0.01m },
    };

    [Fact]
    public void Sin_items_no_se_puede_crear()
    {
        Assert.Throws<ArgumentException>(() => Crear([]));
    }

    [Fact]
    public void Con_mas_items_que_el_maximo_no_se_puede_crear()
    {
        var items = Enumerable.Range(0, VersionDePresupuesto.MaximoItems + 1)
            .Select(i => new ItemDePresupuesto($"Ítem {i}", TiposDeItemPresupuesto.ManoDeObra, 10m))
            .ToList();

        Assert.Throws<ArgumentException>(() => Crear(items));
    }

    [Fact]
    public void Con_el_maximo_de_items_se_puede_crear()
    {
        var items = Enumerable.Range(0, VersionDePresupuesto.MaximoItems)
            .Select(i => new ItemDePresupuesto($"Ítem {i}", TiposDeItemPresupuesto.ManoDeObra, 10m))
            .ToList();

        Assert.Equal(VersionDePresupuesto.MaximoItems * 10m, Crear(items).Total);
    }

    [Theory]
    [MemberData(nameof(ItemsInvalidos))]
    public void Un_item_invalido_impide_crear_la_version(string descripcion, string tipo, decimal monto)
    {
        List<ItemDePresupuesto> items =
        [
            new("Mano de obra", TiposDeItemPresupuesto.ManoDeObra, 5000m),
            new(descripcion, tipo, monto),
        ];

        Assert.Throws<ArgumentException>(() => Crear(items));
    }

    [Fact]
    public void Una_version_valida_suma_el_total_y_guarda_las_descripciones_sin_espacios_de_mas()
    {
        var localId = Guid.NewGuid();
        var ordenId = Guid.NewGuid();
        var usuarioId = Guid.NewGuid();

        var version = VersionDePresupuesto.Crear(
            localId,
            ordenId,
            3,
            [
                new ItemDePresupuesto("  Pantalla OLED  ", TiposDeItemPresupuesto.Repuesto, 15000m),
                new ItemDePresupuesto("Cambio de pantalla", TiposDeItemPresupuesto.ManoDeObra, 2500.50m),
            ],
            usuarioId,
            Ahora);

        Assert.Equal(17500.50m, version.Total);
        Assert.Equal((localId, ordenId, 3, usuarioId, Ahora), (version.LocalId, version.OrdenId, version.Numero, version.CreadoPorUsuarioId, version.CreadoEn));
        Assert.NotEqual(Guid.Empty, version.Id);
        Assert.Equal(
            [
                new ItemDePresupuesto("Pantalla OLED", TiposDeItemPresupuesto.Repuesto, 15000m),
                new ItemDePresupuesto("Cambio de pantalla", TiposDeItemPresupuesto.ManoDeObra, 2500.50m),
            ],
            version.Items);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Una_mano_de_obra_sin_descripcion_queda_como_mano_de_obra(string descripcion)
    {
        var version = Crear([new ItemDePresupuesto(descripcion, TiposDeItemPresupuesto.ManoDeObra, 2500m)]);

        Assert.Equal(new ItemDePresupuesto("Mano de obra", TiposDeItemPresupuesto.ManoDeObra, 2500m), Assert.Single(version.Items));
    }

    public static TheoryData<string?, string?, bool, string?> ManoDeObraConDatosDeRepuesto => new()
    {
        { "Samsung", null, false, null },
        { null, "OLED", false, null },
        { null, null, true, "Repuestos Ñandú" },
        { null, null, false, "Repuestos Ñandú" },
    };

    [Theory]
    [MemberData(nameof(ManoDeObraConDatosDeRepuesto))]
    public void Una_mano_de_obra_con_marca_calidad_o_proveedor_no_se_puede_crear(
        string? marca, string? calidad, bool conProveedorId, string? proveedorNombre)
    {
        var item = new ItemDePresupuesto(
            "Colocación", TiposDeItemPresupuesto.ManoDeObra, 2500m, marca, calidad, conProveedorId ? Guid.NewGuid() : null, proveedorNombre);

        Assert.Throws<ArgumentException>(() => Crear([item]));
    }

    [Fact]
    public void Un_repuesto_guarda_marca_calidad_y_proveedor_sin_espacios_de_mas()
    {
        var proveedorId = Guid.NewGuid();

        var version = Crear(
        [
            new ItemDePresupuesto("Pantalla", TiposDeItemPresupuesto.Repuesto, 15000m, "  Samsung ", " OLED ", proveedorId, " Repuestos Ñandú "),
            new ItemDePresupuesto("Batería", TiposDeItemPresupuesto.Repuesto, 9000m, "Genérica", "   ", proveedorId, "Repuestos Ñandú"),
        ]);

        Assert.Equal(
            [
                new ItemDePresupuesto("Pantalla", TiposDeItemPresupuesto.Repuesto, 15000m, "Samsung", "OLED", proveedorId, "Repuestos Ñandú"),
                new ItemDePresupuesto("Batería", TiposDeItemPresupuesto.Repuesto, 9000m, "Genérica", null, proveedorId, "Repuestos Ñandú"),
            ],
            version.Items);
    }

    public static TheoryData<string?, string?, bool, string?> RepuestosInvalidos => new()
    {
        { new string('m', ItemDePresupuesto.LargoMaximoMarca + 1), null, true, "Repuestos Ñandú" },
        { "Samsung", new string('c', ItemDePresupuesto.LargoMaximoCalidad + 1), true, "Repuestos Ñandú" },
        { "Samsung", null, true, null },
        { "Samsung", null, false, "Repuestos Ñandú" },
    };

    [Theory]
    [MemberData(nameof(RepuestosInvalidos))]
    public void Un_repuesto_con_marca_o_calidad_demasiado_largas_o_proveedor_incompleto_no_se_puede_crear(
        string? marca, string? calidad, bool conProveedorId, string? proveedorNombre)
    {
        var item = new ItemDePresupuesto(
            "Pantalla", TiposDeItemPresupuesto.Repuesto, 15000m, marca, calidad, conProveedorId ? Guid.NewGuid() : null, proveedorNombre);

        Assert.Throws<ArgumentException>(() => Crear([item]));
    }

    [Fact]
    public void Toda_version_nace_borrador_y_se_envia_una_sola_vez()
    {
        var version = Crear([new ItemDePresupuesto("Mano de obra", TiposDeItemPresupuesto.ManoDeObra, 100m)]);
        var usuario = Guid.NewGuid();

        Assert.False(version.EstaEnviada);
        Assert.Null(version.EnviadaEn);

        version.Enviar(usuario, Ahora.AddMinutes(3));

        Assert.True(version.EstaEnviada);
        Assert.Equal((Ahora.AddMinutes(3), usuario), (version.EnviadaEn, version.EnviadaPorUsuarioId));
        Assert.Throws<InvalidOperationException>(() => version.Enviar(usuario, Ahora));
    }

    [Fact]
    public void Un_borrador_no_se_puede_aprobar_ni_rechazar()
    {
        var version = Crear([new ItemDePresupuesto("Mano de obra", TiposDeItemPresupuesto.ManoDeObra, 100m)]);

        Assert.Throws<InvalidOperationException>(() => version.RegistrarRespuesta(true, null, Ahora));
        Assert.Throws<InvalidOperationException>(() => version.RegistrarRespuesta(false, null, Ahora));
        Assert.Null(version.RespuestaAprobada);
    }

    [Fact]
    public void Una_version_eliminada_no_se_envia()
    {
        var version = Crear([new ItemDePresupuesto("Mano de obra", TiposDeItemPresupuesto.ManoDeObra, 100m)]);
        version.Eliminar(null, Ahora);

        Assert.Throws<InvalidOperationException>(() => version.Enviar(null, Ahora));
    }

    [Fact]
    public void La_enviada_vigente_ignora_borradores_y_eliminadas()
    {
        var item = new ItemDePresupuesto("Mano de obra", TiposDeItemPresupuesto.ManoDeObra, 100m);
        var ordenId = Guid.NewGuid();
        var v1 = VersionDePresupuesto.Crear(Guid.NewGuid(), ordenId, 1, [item], null, Ahora);
        var v2 = VersionDePresupuesto.Crear(Guid.NewGuid(), ordenId, 2, [item], null, Ahora);
        var v3 = VersionDePresupuesto.Crear(Guid.NewGuid(), ordenId, 3, [item], null, Ahora);
        v1.Enviar(null, Ahora);
        v2.Enviar(null, Ahora);
        v2.Eliminar(null, Ahora);

        Assert.Same(v3, VersionDePresupuesto.VigenteEntre([v1, v2, v3]));
        Assert.Same(v1, VersionDePresupuesto.EnviadaVigenteEntre([v1, v2, v3]));
        Assert.Null(VersionDePresupuesto.EnviadaVigenteEntre([v3]));
    }
}

public class CrearVersionPresupuestoHandlerTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid LocalId = Guid.NewGuid();
    private static readonly Guid UsuarioId = Guid.NewGuid();

    private readonly ClienteRepoEnMemoria _clientes = new();
    private readonly DispositivoRepoEnMemoria _dispositivos = new();
    private readonly AuditoriaRepoEnMemoria _auditoria = new();
    private readonly OrdenRepoEnMemoria _ordenes = new();
    private readonly ProveedorRepoEnMemoria _proveedores = new();
    private readonly Proveedor _nandu = Proveedor.Registrar(LocalId, "Repuestos Ñandú", null, Ahora);
    private readonly OrdenReparacion _orden;

    public CrearVersionPresupuestoHandlerTests()
    {
        var ana = Cliente.Registrar(LocalId, "Ana", "Pérez", "3498 111111", null, null, null, null, Ahora);
        _clientes.Clientes.Add(ana);
        var iphone = Dispositivo.Registrar(LocalId, ana.Id, "Apple", "iPhone 13", null, null, null, null, null, Ahora);
        _dispositivos.Dispositivos.Add(iphone);
        _orden = OrdenReparacion.Recibir(
            LocalId, ana.Id, iphone.Id, "Pantalla rota", [TiposDeReparacion.Pantalla], null, null, null,
            null, null, null, Ahora);
        _ordenes.Ordenes.Add(_orden);
        _proveedores.Proveedores.Add(_nandu);
    }

    private List<ItemPresupuestoInput> ItemsValidos() =>
    [
        new("Pantalla OLED", TiposDeItemPresupuesto.Repuesto, 15000m, "Samsung", "OLED", _nandu.Id),
        new("Cambio de pantalla", TiposDeItemPresupuesto.ManoDeObra, 2500.50m),
    ];

    private CrearVersionPresupuestoHandler Crear() =>
        new(_ordenes, _clientes, _dispositivos, _proveedores, new ProductoRepoEnMemoria(), _auditoria, new DirectorioFijo(new Dictionary<Guid, string> { [UsuarioId] = "Juan" }),
            new LocalFijo(LocalId), new UsuarioFijo(UsuarioId), new RelojFijo(Ahora),
            Notificadores.SinDestinatarios(_clientes, _dispositivos));

    private void Llevar(string estado) => OrdenesDePrueba.En(_orden, estado, Ahora.AddDays(-1));

    [Fact]
    public async Task Cada_solicitud_corre_una_vez_con_la_orden_bloqueada_aunque_se_rechace()
    {
        // Dos versiones simultáneas tomarían el mismo número: la lectura de la vigente va dentro del bloqueo.
        await Crear().HandleAsync(new CrearVersionPresupuestoCommand(Guid.NewGuid(), ItemsValidos()), default);
        Assert.Equal(1, _ordenes.EjecucionesBloqueadas);

        Llevar(EstadosDeReparacion.Diagnosticando);
        var resultado = await Crear().HandleAsync(new CrearVersionPresupuestoCommand(_orden.Id, ItemsValidos()), default);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(2, _ordenes.EjecucionesBloqueadas);
        Assert.Equal(1, _ordenes.Guardados);
    }

    [Fact]
    public async Task Una_orden_inexistente_devuelve_no_encontrado()
    {
        var resultado = await Crear().HandleAsync(new CrearVersionPresupuestoCommand(Guid.NewGuid(), ItemsValidos()), default);

        Assert.Equal(TipoError.NoEncontrado, resultado.Error!.Tipo);
        Assert.Equal("orden_inexistente", resultado.Error.Codigo);
        Assert.Empty(_auditoria.Registros);
        Assert.Empty(_ordenes.VersionesPresupuesto);
    }

    [Theory]
    [InlineData(EstadosDeReparacion.Recibido)]
    [InlineData(EstadosDeReparacion.ListoParaRetirar)]
    [InlineData(EstadosDeReparacion.DevolucionSinReparar)]
    [InlineData(EstadosDeReparacion.Entregado)]
    [InlineData(EstadosDeReparacion.Cancelado)]
    public async Task Fuera_de_diagnosticando_esperando_aprobacion_o_aprobado_no_se_presupuesta(string estado)
    {
        Llevar(estado);

        foreach (var enviar in new[] { false, true })
        {
            var resultado = await Crear().HandleAsync(new CrearVersionPresupuestoCommand(_orden.Id, ItemsValidos(), enviar), default);

            Assert.Equal(TipoError.Conflicto, resultado.Error!.Tipo);
            Assert.Equal(CrearVersionPresupuestoHandler.PresupuestoNoEditable, resultado.Error.Codigo);
        }

        Assert.Equal(estado, _orden.Estado);
        Assert.Empty(_auditoria.Registros);
        Assert.Empty(_ordenes.VersionesPresupuesto);
        Assert.Equal(0, _ordenes.Guardados);
    }

    [Fact]
    public async Task Items_invalidos_se_rechazan_sin_tocar_nada()
    {
        Llevar(EstadosDeReparacion.Diagnosticando);
        List<ItemPresupuestoInput>?[] casos =
        [
            null,
            [],
            [new("Pantalla", TiposDeItemPresupuesto.Repuesto, -100m)],
            [new(null, TiposDeItemPresupuesto.Repuesto, 100m)],
            [new("Pantalla", null, 100m)],
            Enumerable.Range(0, VersionDePresupuesto.MaximoItems + 1)
                .Select(i => new ItemPresupuestoInput($"Ítem {i}", TiposDeItemPresupuesto.ManoDeObra, 10m))
                .ToList(),
        ];

        foreach (var items in casos)
        {
            var resultado = await Crear().HandleAsync(new CrearVersionPresupuestoCommand(_orden.Id, items, Enviar: true), default);

            Assert.Equal(TipoError.Validacion, resultado.Error!.Tipo);
            Assert.Equal("presupuesto_invalido", resultado.Error.Codigo);
            Assert.DoesNotContain("(Parameter", resultado.Error.Mensaje);
        }

        Assert.Equal(EstadosDeReparacion.Diagnosticando, _orden.Estado);
        Assert.Empty(_auditoria.Registros);
        Assert.Empty(_ordenes.VersionesPresupuesto);
        Assert.Equal(0, _ordenes.Guardados);
    }

    [Theory]
    [InlineData(EstadosDeReparacion.Diagnosticando)]
    [InlineData(EstadosDeReparacion.EsperandoAprobacion)]
    [InlineData(EstadosDeReparacion.Aprobado)]
    public async Task Guardar_borrador_guarda_la_version_sin_enviarla_ni_cambiar_el_estado(string estado)
    {
        Llevar(estado);

        var resultado = await Crear().HandleAsync(new CrearVersionPresupuestoCommand(_orden.Id, ItemsValidos()), default);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(estado, resultado.Valor!.Estado);
        var version = Assert.Single(_ordenes.VersionesPresupuesto);
        Assert.False(version.EstaEnviada);
        Assert.Null(resultado.Valor.PresupuestoVigente!.EnviadaEn);
        Assert.Equal(AccionesAuditadas.PresupuestoCreado, Assert.Single(_auditoria.Registros).Accion);
        Assert.Equal(1, _ordenes.Guardados);
    }

    [Fact]
    public async Task Guardar_y_enviar_desde_diagnosticando_pasa_a_esperando_aprobacion()
    {
        Llevar(EstadosDeReparacion.Diagnosticando);

        var resultado = await Crear().HandleAsync(new CrearVersionPresupuestoCommand(_orden.Id, ItemsValidos(), Enviar: true), default);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(EstadosDeReparacion.EsperandoAprobacion, resultado.Valor!.Estado);
        Assert.Equal(1, _ordenes.Guardados);

        var version = Assert.Single(_ordenes.VersionesPresupuesto);
        Assert.Equal((1, 17500.50m, LocalId, _orden.Id), (version.Numero, version.Total, version.LocalId, version.OrdenId));
        Assert.Equal((Ahora, UsuarioId), (version.EnviadaEn, version.EnviadaPorUsuarioId));

        var vigente = resultado.Valor.PresupuestoVigente!;
        Assert.Equal((version.Id, 1, 17500.50m, "Juan", Ahora), (vigente.Id, vigente.Numero, vigente.Total, vigente.CreadoPor, vigente.CreadoEn));
        Assert.Equal((Ahora, "Juan"), (vigente.EnviadaEn, vigente.EnviadaPor));
        Assert.Equal(2, vigente.Items.Count);

        Assert.Equal(
            [AccionesAuditadas.PresupuestoCreado, AccionesAuditadas.PresupuestoEnviado, AccionesAuditadas.EstadoCambiado],
            _auditoria.Registros.Select(r => r.Accion));
        Assert.Equal(
            [new CambioDeCampo("version_presupuesto", null, "1"), new CambioDeCampo("total_presupuesto", null, "17500.50")],
            _auditoria.Registros[0].Cambios);
        Assert.Equal(new CambioDeCampo("version_presupuesto", null, "1"), Assert.Single(_auditoria.Registros[1].Cambios));
        Assert.Equal(
            new CambioDeCampo("estado", EstadosDeReparacion.Diagnosticando, EstadosDeReparacion.EsperandoAprobacion),
            Assert.Single(_auditoria.Registros[2].Cambios));
        Assert.All(_auditoria.Registros, r => Assert.Equal((_orden.Id, UsuarioId, Ahora), (r.EntidadId, r.UsuarioId, r.Fecha)));
    }

    [Fact]
    public async Task Guardar_y_enviar_desde_aprobado_vuelve_a_pedir_aprobacion()
    {
        Llevar(EstadosDeReparacion.Aprobado);

        var resultado = await Crear().HandleAsync(new CrearVersionPresupuestoCommand(_orden.Id, ItemsValidos(), Enviar: true), default);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(EstadosDeReparacion.EsperandoAprobacion, resultado.Valor!.Estado);
        Assert.Equal(
            new CambioDeCampo("estado", EstadosDeReparacion.Aprobado, EstadosDeReparacion.EsperandoAprobacion),
            Assert.Single(_auditoria.Registros[^1].Cambios));
    }

    [Fact]
    public async Task Guardar_y_enviar_con_la_orden_esperando_aprobacion_no_cambia_el_estado()
    {
        Llevar(EstadosDeReparacion.EsperandoAprobacion);

        var resultado = await Crear().HandleAsync(new CrearVersionPresupuestoCommand(_orden.Id, ItemsValidos(), Enviar: true), default);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(EstadosDeReparacion.EsperandoAprobacion, resultado.Valor!.Estado);
        Assert.True(Assert.Single(_ordenes.VersionesPresupuesto).EstaEnviada);
        Assert.Equal(
            [AccionesAuditadas.PresupuestoCreado, AccionesAuditadas.PresupuestoEnviado],
            _auditoria.Registros.Select(r => r.Accion));
    }

    [Fact]
    public async Task Una_segunda_version_toma_el_numero_siguiente_y_registra_la_version_y_el_total_anteriores()
    {
        Llevar(EstadosDeReparacion.Diagnosticando);
        await Crear().HandleAsync(new CrearVersionPresupuestoCommand(_orden.Id, ItemsValidos()), default);

        var resultado = await Crear().HandleAsync(
            new CrearVersionPresupuestoCommand(
                _orden.Id, [new("Pantalla original", TiposDeItemPresupuesto.Repuesto, 30000m, "Apple", null, _nandu.Id)]),
            default);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(2, resultado.Valor!.PresupuestoVigente!.Numero);
        Assert.Equal(30000m, resultado.Valor.PresupuestoVigente.Total);
        Assert.Equal([2, 1], (await _ordenes.ListarVersionesPresupuestoAsync(_orden.Id, default)).Select(v => v.Numero));

        var registro = _auditoria.Registros[^1];
        Assert.Equal(AccionesAuditadas.PresupuestoCreado, registro.Accion);
        Assert.Equal(
            [new CambioDeCampo("version_presupuesto", "1", "2"), new CambioDeCampo("total_presupuesto", "17500.50", "30000.00")],
            registro.Cambios);
    }

    [Fact]
    public async Task Enviar_avisa_a_recepcion_y_un_borrador_no_avisa_a_nadie()
    {
        var recepcionista = Guid.NewGuid();
        var notificaciones = new NotificacionRepoEnMemoria();
        var destinatarios = new DestinatariosEnMemoria().Con(recepcionista, true, PuntoIOS.Domain.Identidad.Permisos.ReparacionesRecepcion);
        CrearVersionPresupuestoHandler ConAvisos() =>
            new(_ordenes, _clientes, _dispositivos, _proveedores, new ProductoRepoEnMemoria(), _auditoria, new DirectorioFijo([]),
                new LocalFijo(LocalId), new UsuarioFijo(UsuarioId), new RelojFijo(Ahora),
                new PuntoIOS.Application.Features.Notificaciones.NotificadorDeReparaciones(notificaciones, destinatarios, _clientes, _dispositivos));
        Llevar(EstadosDeReparacion.Diagnosticando);

        await ConAvisos().HandleAsync(new CrearVersionPresupuestoCommand(_orden.Id, ItemsValidos()), default);
        Assert.Empty(notificaciones.Notificaciones);

        await ConAvisos().HandleAsync(new CrearVersionPresupuestoCommand(_orden.Id, ItemsValidos(), Enviar: true), default);

        var aviso = Assert.Single(notificaciones.Notificaciones);
        Assert.Equal(recepcionista, aviso.UsuarioId);
        Assert.Equal($"Orden {_orden.Numero}: presupuesto enviado al cliente", aviso.Titulo);
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("   ", true)]
    [InlineData("Samsung", false)]
    public async Task Un_repuesto_sin_marca_o_sin_proveedor_se_rechaza_sin_tocar_nada(string? marca, bool conProveedor)
    {
        Llevar(EstadosDeReparacion.Diagnosticando);

        var resultado = await Crear().HandleAsync(
            new CrearVersionPresupuestoCommand(
                _orden.Id, [new("Pantalla", TiposDeItemPresupuesto.Repuesto, 15000m, marca, null, conProveedor ? _nandu.Id : null)]),
            default);

        Assert.Equal(TipoError.Validacion, resultado.Error!.Tipo);
        Assert.Equal("presupuesto_invalido", resultado.Error.Codigo);
        Assert.Equal(EstadosDeReparacion.Diagnosticando, _orden.Estado);
        Assert.Empty(_ordenes.VersionesPresupuesto);
        Assert.Empty(_auditoria.Registros);
        Assert.Equal(0, _ordenes.Guardados);
    }

    [Fact]
    public async Task Un_proveedor_inexistente_se_rechaza_sin_tocar_nada()
    {
        Llevar(EstadosDeReparacion.Diagnosticando);

        var resultado = await Crear().HandleAsync(
            new CrearVersionPresupuestoCommand(
                _orden.Id, [new("Pantalla", TiposDeItemPresupuesto.Repuesto, 15000m, "Samsung", null, Guid.NewGuid())]),
            default);

        Assert.Equal(TipoError.Validacion, resultado.Error!.Tipo);
        Assert.Equal("proveedor_inexistente", resultado.Error.Codigo);
        Assert.Empty(_ordenes.VersionesPresupuesto);
        Assert.Equal(0, _ordenes.Guardados);
    }

    [Fact]
    public async Task Una_mano_de_obra_con_marca_o_proveedor_se_rechaza()
    {
        Llevar(EstadosDeReparacion.Diagnosticando);

        foreach (var item in new ItemPresupuestoInput[]
                 {
                     new(null, TiposDeItemPresupuesto.ManoDeObra, 2500m, "Samsung"),
                     new(null, TiposDeItemPresupuesto.ManoDeObra, 2500m, null, null, _nandu.Id),
                 })
        {
            var resultado = await Crear().HandleAsync(new CrearVersionPresupuestoCommand(_orden.Id, [item]), default);

            Assert.Equal(TipoError.Validacion, resultado.Error!.Tipo);
            Assert.Equal("presupuesto_invalido", resultado.Error.Codigo);
        }

        Assert.Empty(_ordenes.VersionesPresupuesto);
    }

    [Fact]
    public async Task Copia_el_nombre_del_proveedor_y_una_mano_de_obra_sin_descripcion_queda_como_mano_de_obra()
    {
        Llevar(EstadosDeReparacion.Diagnosticando);

        var resultado = await Crear().HandleAsync(
            new CrearVersionPresupuestoCommand(
                _orden.Id,
                [
                    new("Pantalla", TiposDeItemPresupuesto.Repuesto, 15000m, " Samsung ", "OLED", _nandu.Id),
                    new(null, TiposDeItemPresupuesto.ManoDeObra, 2500m),
                ]),
            default);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(
            [
                new ItemDePresupuesto("Pantalla", TiposDeItemPresupuesto.Repuesto, 15000m, "Samsung", "OLED", _nandu.Id, "Repuestos Ñandú"),
                new ItemDePresupuesto("Mano de obra", TiposDeItemPresupuesto.ManoDeObra, 2500m),
            ],
            Assert.Single(_ordenes.VersionesPresupuesto).Items);
        Assert.Equal(
            [
                new ItemPresupuestoDto("Pantalla", TiposDeItemPresupuesto.Repuesto, 15000m, "Samsung", "OLED", _nandu.Id, "Repuestos Ñandú"),
                new ItemPresupuestoDto("Mano de obra", TiposDeItemPresupuesto.ManoDeObra, 2500m, null, null, null, null),
            ],
            resultado.Valor!.PresupuestoVigente!.Items);
    }
}

public class EnviarPresupuestoHandlerTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid LocalId = Guid.NewGuid();
    private static readonly Guid UsuarioId = Guid.NewGuid();

    private readonly ClienteRepoEnMemoria _clientes = new();
    private readonly DispositivoRepoEnMemoria _dispositivos = new();
    private readonly AuditoriaRepoEnMemoria _auditoria = new();
    private readonly OrdenRepoEnMemoria _ordenes = new();
    private readonly OrdenReparacion _orden;

    public EnviarPresupuestoHandlerTests()
    {
        var ana = Cliente.Registrar(LocalId, "Ana", "Pérez", "3498 111111", null, null, null, null, Ahora);
        _clientes.Clientes.Add(ana);
        var iphone = Dispositivo.Registrar(LocalId, ana.Id, "Apple", "iPhone 13", null, null, null, null, null, Ahora);
        _dispositivos.Dispositivos.Add(iphone);
        _orden = OrdenReparacion.Recibir(
            LocalId, ana.Id, iphone.Id, "Pantalla rota", [TiposDeReparacion.Pantalla], null, null, null,
            null, null, null, Ahora);
        _ordenes.Ordenes.Add(_orden);
    }

    private PuntoIOS.Application.Features.Reparaciones.EnviarPresupuesto.EnviarPresupuestoHandler Crear() =>
        new(_ordenes, _clientes, _dispositivos, new ProductoRepoEnMemoria(), _auditoria, new DirectorioFijo([]),
            new LocalFijo(LocalId), new UsuarioFijo(UsuarioId), new RelojFijo(Ahora),
            Notificadores.SinDestinatarios(_clientes, _dispositivos));

    private VersionDePresupuesto Borrador(int numero = 1)
    {
        var version = VersionDePresupuesto.Crear(
            LocalId, _orden.Id, numero, [new ItemDePresupuesto("Mano de obra", TiposDeItemPresupuesto.ManoDeObra, 5000m)], null,
            Ahora.AddHours(-1));
        _ordenes.VersionesPresupuesto.Add(version);
        return version;
    }

    [Fact]
    public async Task Envia_el_borrador_vigente_y_pasa_de_diagnosticando_a_esperando_aprobacion()
    {
        OrdenesDePrueba.En(_orden, EstadosDeReparacion.Diagnosticando, Ahora);
        var borrador = Borrador();

        var resultado = await Crear().HandleAsync(_orden.Id, default);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(EstadosDeReparacion.EsperandoAprobacion, _orden.Estado);
        Assert.Equal((Ahora, UsuarioId), (borrador.EnviadaEn, borrador.EnviadaPorUsuarioId));
        Assert.Equal(
            [AccionesAuditadas.PresupuestoEnviado, AccionesAuditadas.EstadoCambiado],
            _auditoria.Registros.Select(r => r.Accion));
        Assert.Equal(1, _ordenes.Guardados);
        Assert.Equal(1, _ordenes.EjecucionesBloqueadas);
    }

    [Fact]
    public async Task Una_version_ya_enviada_responde_409_sin_registrar_nada()
    {
        OrdenesDePrueba.En(_orden, EstadosDeReparacion.Diagnosticando, Ahora);
        Borrador().Enviar(null, Ahora);

        var resultado = await Crear().HandleAsync(_orden.Id, default);

        Assert.Equal("presupuesto_ya_enviado", resultado.Error!.Codigo);
        Assert.Empty(_auditoria.Registros);
        Assert.Equal(0, _ordenes.Guardados);
    }

    [Fact]
    public async Task Sin_presupuesto_responde_409()
    {
        OrdenesDePrueba.En(_orden, EstadosDeReparacion.Diagnosticando, Ahora);

        var resultado = await Crear().HandleAsync(_orden.Id, default);

        Assert.Equal("sin_presupuesto_vigente", resultado.Error!.Codigo);
    }

    [Theory]
    [InlineData(EstadosDeReparacion.Recibido)]
    [InlineData(EstadosDeReparacion.ListoParaRetirar)]
    [InlineData(EstadosDeReparacion.Entregado)]
    public async Task Fuera_de_los_estados_de_presupuesto_responde_409(string estado)
    {
        OrdenesDePrueba.En(_orden, estado, Ahora);
        var borrador = Borrador();

        var resultado = await Crear().HandleAsync(_orden.Id, default);

        Assert.Equal(CrearVersionPresupuestoHandler.PresupuestoNoEditable, resultado.Error!.Codigo);
        Assert.False(borrador.EstaEnviada);
    }

    [Fact]
    public async Task Con_la_orden_esperando_aprobacion_envia_la_nueva_sin_cambiar_el_estado()
    {
        OrdenesDePrueba.En(_orden, EstadosDeReparacion.EsperandoAprobacion, Ahora);
        Borrador(1).Enviar(null, Ahora);
        var nueva = Borrador(2);

        var resultado = await Crear().HandleAsync(_orden.Id, default);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(EstadosDeReparacion.EsperandoAprobacion, _orden.Estado);
        Assert.True(nueva.EstaEnviada);
        Assert.Equal(AccionesAuditadas.PresupuestoEnviado, Assert.Single(_auditoria.Registros).Accion);
    }
}
