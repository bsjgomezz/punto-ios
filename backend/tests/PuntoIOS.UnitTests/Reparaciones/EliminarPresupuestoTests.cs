using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Notificaciones;
using PuntoIOS.Application.Features.Reparaciones.CrearVersionPresupuesto;
using PuntoIOS.Application.Features.Reparaciones.EliminarPresupuesto;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Clientes;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Notificaciones;
using PuntoIOS.Domain.Reparaciones;
using PuntoIOS.UnitTests.Accesorios;
using PuntoIOS.UnitTests.Clientes;
using PuntoIOS.UnitTests.Identidad;
using PuntoIOS.UnitTests.Notificaciones;
using PuntoIOS.UnitTests.Proveedores;

namespace PuntoIOS.UnitTests.Reparaciones;

public class EliminarVersionDePresupuestoTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid OrdenId = Guid.NewGuid();

    private static VersionDePresupuesto Version(int numero, bool? respuesta = null, bool eliminada = false, bool enviada = true)
    {
        var version = VersionDePresupuesto.Crear(
            Guid.NewGuid(), OrdenId, numero, [new("Mano de obra", TiposDeItemPresupuesto.ManoDeObra, 1000m)], null, Ahora);
        if (enviada)
        {
            version.Enviar(null, Ahora);
        }

        if (respuesta is { } aprobado)
        {
            version.RegistrarRespuesta(aprobado, null, Ahora);
        }

        if (eliminada)
        {
            version.Eliminar(null, Ahora);
        }

        return version;
    }

    [Fact]
    public void Eliminar_guarda_quien_y_cuando_sin_tocar_el_resto()
    {
        var usuario = Guid.NewGuid();
        var version = Version(1, respuesta: false);

        version.Eliminar(usuario, Ahora);

        Assert.True(version.EstaEliminada);
        Assert.Equal(Ahora, version.EliminadaEn);
        Assert.Equal(usuario, version.EliminadaPorUsuarioId);
        Assert.False(version.RespuestaAprobada);
        Assert.Equal(1000m, version.Total);
    }

    [Fact]
    public void Una_version_aprobada_o_ya_eliminada_no_se_puede_eliminar_y_un_borrador_si()
    {
        Assert.Throws<InvalidOperationException>(() => Version(1, respuesta: true).Eliminar(null, Ahora));
        Assert.Throws<InvalidOperationException>(() => Version(1, eliminada: true).Eliminar(null, Ahora));

        var borrador = Version(1, enviada: false);
        borrador.Eliminar(null, Ahora);
        Assert.True(borrador.EstaEliminada);
    }

    [Fact]
    public void La_vigente_es_la_de_numero_mas_alto_sin_contar_las_eliminadas()
    {
        var v1 = Version(1);
        var v2 = Version(2);
        var v3 = Version(3, eliminada: true);

        Assert.Same(v2, VersionDePresupuesto.VigenteEntre([v1, v3, v2]));
        Assert.Null(VersionDePresupuesto.VigenteEntre([Version(1, eliminada: true)]));
        Assert.Null(VersionDePresupuesto.VigenteEntre([]));
    }

    /// <summary>
    /// nuevaEnviada: la enviada que queda vigente ("ninguna", "aprobada", "rechazada" o "pendiente"). Esperado null = el
    /// estado no cambia.
    /// </summary>
    [Theory]
    [InlineData(EstadosDeReparacion.EsperandoAprobacion, "ninguna", EstadosDeReparacion.Diagnosticando)]
    [InlineData(EstadosDeReparacion.EsperandoAprobacion, "aprobada", EstadosDeReparacion.Aprobado)]
    [InlineData(EstadosDeReparacion.EsperandoAprobacion, "rechazada", EstadosDeReparacion.Diagnosticando)]
    [InlineData(EstadosDeReparacion.EsperandoAprobacion, "pendiente", null)]
    [InlineData(EstadosDeReparacion.Diagnosticando, "ninguna", null)]
    [InlineData(EstadosDeReparacion.Diagnosticando, "rechazada", null)]
    [InlineData(EstadosDeReparacion.Aprobado, "aprobada", null)]
    public void Eliminar_una_enviada_solo_mueve_la_orden_si_esperaba_aprobacion(string estado, string nuevaEnviada, string? esperado)
    {
        var orden = EliminarPresupuestoHandlerTests.OrdenEn(estado);
        var eliminada = Version(2, eliminada: true);
        var vigente = nuevaEnviada switch
        {
            "ninguna" => null,
            "aprobada" => Version(1, respuesta: true),
            "rechazada" => Version(1, respuesta: false),
            _ => Version(1),
        };

        Assert.Equal(esperado, orden.EstadoTrasEliminarPresupuesto(eliminada, vigente));
        Assert.Equal(esperado is not null, orden.AjustarEstadoTrasEliminarPresupuesto(eliminada, vigente, Ahora));
        Assert.Equal(esperado ?? estado, orden.Estado);
    }

    [Fact]
    public void Eliminar_un_borrador_nunca_cambia_el_estado()
    {
        var orden = EliminarPresupuestoHandlerTests.OrdenEn(EstadosDeReparacion.EsperandoAprobacion);
        var borrador = Version(2, enviada: false, eliminada: true);

        Assert.Null(orden.EstadoTrasEliminarPresupuesto(borrador, null));
        Assert.False(orden.AjustarEstadoTrasEliminarPresupuesto(borrador, null, Ahora));
        Assert.Equal(EstadosDeReparacion.EsperandoAprobacion, orden.Estado);
    }

    [Fact]
    public void Las_vueltas_atras_por_eliminar_no_estan_en_la_tabla_de_transiciones()
    {
        // Se aplican como transición del sistema: no son acciones que alguien pueda elegir.
        Assert.False(MaquinaDeEstados.PuedeTransicionar(EstadosDeReparacion.EsperandoAprobacion, EstadosDeReparacion.Diagnosticando));
        Assert.True(MaquinaDeEstados.PuedeTransicionar(EstadosDeReparacion.EsperandoAprobacion, EstadosDeReparacion.Aprobado));
        Assert.DoesNotContain(
            MaquinaDeEstados.Acciones.Values,
            a => a.Hacia == EstadosDeReparacion.Diagnosticando && a.Desde.Contains(EstadosDeReparacion.EsperandoAprobacion));
    }
}

public class EliminarPresupuestoHandlerTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid LocalId = Guid.NewGuid();
    private static readonly Guid UsuarioId = Guid.NewGuid();
    private static readonly Guid TecnicoId = Guid.NewGuid();

    private readonly ClienteRepoEnMemoria _clientes = new();
    private readonly DispositivoRepoEnMemoria _dispositivos = new();
    private readonly AuditoriaRepoEnMemoria _auditoria = new();
    private readonly OrdenRepoEnMemoria _ordenes = new();
    private readonly NotificacionRepoEnMemoria _notificaciones = new();
    private readonly OrdenReparacion _orden;

    public EliminarPresupuestoHandlerTests()
    {
        var ana = Cliente.Registrar(LocalId, "Ana", "Pérez", "3498 111111", null, null, null, null, Ahora);
        _clientes.Clientes.Add(ana);
        var iphone = Dispositivo.Registrar(LocalId, ana.Id, "Apple", "iPhone 13", null, null, null, null, null, Ahora);
        _dispositivos.Dispositivos.Add(iphone);
        _orden = OrdenReparacion.Recibir(
            LocalId, ana.Id, iphone.Id, "Pantalla rota", [TiposDeReparacion.Pantalla], null, TecnicoId, null,
            null, null, null, Ahora);
        _ordenes.Ordenes.Add(_orden);
    }

    /// <summary>Una orden (sin guardar en ningún repositorio) llevada por un camino válido hasta <paramref name="estado"/>.</summary>
    internal static OrdenReparacion OrdenEn(string estado) =>
        OrdenesDePrueba.En(
            OrdenReparacion.Recibir(
                LocalId, Guid.NewGuid(), Guid.NewGuid(), "Pantalla rota", [TiposDeReparacion.Pantalla], null, null, null,
                null, null, null, Ahora),
            estado,
            Ahora);

    private EliminarPresupuestoHandler Crear() =>
        new(_ordenes, _clientes, _dispositivos, new ProductoRepoEnMemoria(), _auditoria,
            new DirectorioFijo(new Dictionary<Guid, string> { [UsuarioId] = "Juan" }),
            new LocalFijo(LocalId), new UsuarioFijo(UsuarioId), new RelojFijo(Ahora),
            new NotificadorDeReparaciones(
                _notificaciones,
                new DestinatariosEnMemoria().Con(TecnicoId, true, Permisos.ReparacionesReparar),
                _clientes,
                _dispositivos));

    private void Llevar(string estado) => OrdenesDePrueba.En(_orden, estado, Ahora);

    private VersionDePresupuesto AgregarVersion(int numero, bool? respuesta = null, bool enviada = true)
    {
        var version = VersionDePresupuesto.Crear(
            LocalId, _orden.Id, numero, [new("Mano de obra", TiposDeItemPresupuesto.ManoDeObra, 1000m * numero)], UsuarioId, Ahora);
        if (enviada)
        {
            version.Enviar(UsuarioId, Ahora);
        }

        if (respuesta is { } aprobado)
        {
            version.RegistrarRespuesta(aprobado, UsuarioId, Ahora);
        }

        _ordenes.VersionesPresupuesto.Add(version);
        return version;
    }

    [Fact]
    public async Task Una_orden_inexistente_devuelve_no_encontrado()
    {
        var resultado = await Crear().HandleAsync(Guid.NewGuid(), default);

        Assert.Equal(TipoError.NoEncontrado, resultado.Error!.Tipo);
        Assert.Equal("orden_inexistente", resultado.Error.Codigo);
        Assert.Equal(1, _ordenes.EjecucionesBloqueadas);
        Assert.Equal(0, _ordenes.Guardados);
    }

    [Theory]
    [InlineData(EstadosDeReparacion.Entregado)]
    [InlineData(EstadosDeReparacion.Cancelado)]
    [InlineData(EstadosDeReparacion.ListoParaRetirar)]
    [InlineData(EstadosDeReparacion.DevolucionSinReparar)]
    public async Task Fuera_de_los_estados_de_presupuesto_no_se_elimina(string estado)
    {
        var version = AgregarVersion(1, respuesta: false);
        Llevar(estado);

        var resultado = await Crear().HandleAsync(_orden.Id, default);

        Assert.Equal(TipoError.Conflicto, resultado.Error!.Tipo);
        Assert.Equal(EliminarPresupuestoHandler.PresupuestoNoEditable, resultado.Error.Codigo);
        Assert.False(version.EstaEliminada);
        Assert.Empty(_auditoria.Registros);
        Assert.Equal(0, _ordenes.Guardados);
    }

    [Fact]
    public async Task Sin_presupuesto_vigente_devuelve_conflicto_aunque_haya_versiones_eliminadas()
    {
        Llevar(EstadosDeReparacion.Diagnosticando);
        var resultado = await Crear().HandleAsync(_orden.Id, default);
        Assert.Equal(EliminarPresupuestoHandler.SinPresupuestoVigente, resultado.Error!.Codigo);

        AgregarVersion(1).Eliminar(UsuarioId, Ahora);
        resultado = await Crear().HandleAsync(_orden.Id, default);

        Assert.Equal(TipoError.Conflicto, resultado.Error!.Tipo);
        Assert.Equal(EliminarPresupuestoHandler.SinPresupuestoVigente, resultado.Error.Codigo);
        Assert.Empty(_auditoria.Registros);
        Assert.Equal(0, _ordenes.Guardados);
    }

    [Fact]
    public async Task Un_presupuesto_aprobado_no_se_elimina()
    {
        Llevar(EstadosDeReparacion.Aprobado);
        var version = AgregarVersion(1, respuesta: true);

        var resultado = await Crear().HandleAsync(_orden.Id, default);

        Assert.Equal(TipoError.Conflicto, resultado.Error!.Tipo);
        Assert.Equal(EliminarPresupuestoHandler.PresupuestoAprobado, resultado.Error.Codigo);
        Assert.Equal(
            "No se puede eliminar un presupuesto aprobado. Editalo para crear una versión nueva.", resultado.Error.Mensaje);
        Assert.False(version.EstaEliminada);
        Assert.Equal(EstadosDeReparacion.Aprobado, _orden.Estado);
        Assert.Empty(_auditoria.Registros);
        Assert.Equal(0, _ordenes.Guardados);
    }

    [Fact]
    public async Task La_unica_version_enviada_se_elimina_y_la_orden_vuelve_a_diagnosticando()
    {
        Llevar(EstadosDeReparacion.EsperandoAprobacion);
        var version = AgregarVersion(1);

        var resultado = await Crear().HandleAsync(_orden.Id, default);

        Assert.True(resultado.EsExitoso);
        Assert.Null(resultado.Valor!.PresupuestoVigente);
        Assert.Equal(EstadosDeReparacion.Diagnosticando, resultado.Valor.Estado);
        Assert.True(version.EstaEliminada);
        Assert.Equal(UsuarioId, version.EliminadaPorUsuarioId);
        Assert.Equal(Ahora, version.EliminadaEn);
        Assert.Single(_ordenes.VersionesPresupuesto); // No se borra: queda marcada.
        Assert.Equal(1, _ordenes.EjecucionesBloqueadas);
        Assert.Equal(1, _ordenes.Guardados);

        Assert.Collection(
            _auditoria.Registros,
            r =>
            {
                Assert.Equal(AccionesAuditadas.PresupuestoEliminado, r.Accion);
                Assert.Equal(UsuarioId, r.UsuarioId);
                Assert.Equal([new CambioDeCampo("version_presupuesto", "1", null)], r.Cambios);
            },
            r =>
            {
                Assert.Equal(AccionesAuditadas.EstadoCambiado, r.Accion);
                Assert.Equal(
                    [new CambioDeCampo("estado", EstadosDeReparacion.EsperandoAprobacion, EstadosDeReparacion.Diagnosticando)],
                    r.Cambios);
            });

        // El técnico recibe el aviso de cambio de estado, como en cualquier cambio de estado.
        Assert.Equal([TecnicoId], _notificaciones.Para(TiposDeNotificacion.EstadoCambiado));
    }

    [Fact]
    public async Task Eliminar_un_borrador_no_cambia_el_estado_ni_avisa()
    {
        Llevar(EstadosDeReparacion.EsperandoAprobacion);
        AgregarVersion(1);
        var borrador = AgregarVersion(2, enviada: false);

        var resultado = await Crear().HandleAsync(_orden.Id, default);

        Assert.True(resultado.EsExitoso);
        Assert.True(borrador.EstaEliminada);
        Assert.Equal(1, resultado.Valor!.PresupuestoVigente!.Numero);
        Assert.Equal(EstadosDeReparacion.EsperandoAprobacion, resultado.Valor.Estado);
        Assert.Equal(AccionesAuditadas.PresupuestoEliminado, Assert.Single(_auditoria.Registros).Accion);
        Assert.Empty(_notificaciones.Notificaciones);
    }

    [Fact]
    public async Task Si_la_anterior_enviada_estaba_aprobada_vuelve_a_ser_la_vigente_y_la_orden_vuelve_a_aprobado()
    {
        Llevar(EstadosDeReparacion.EsperandoAprobacion);
        var v1 = AgregarVersion(1, respuesta: true);
        var v2 = AgregarVersion(2);

        var resultado = await Crear().HandleAsync(_orden.Id, default);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(1, resultado.Valor!.PresupuestoVigente!.Numero);
        Assert.Equal(v1.Id, resultado.Valor.PresupuestoVigente.Id);
        Assert.Null(resultado.Valor.PresupuestoVigente.EliminadaEn);
        Assert.Equal(EstadosDeReparacion.Aprobado, resultado.Valor.Estado);
        Assert.True(v2.EstaEliminada);
        Assert.False(v1.EstaEliminada);
        Assert.Equal([new CambioDeCampo("version_presupuesto", "2", "1")], _auditoria.Registros[0].Cambios);
        Assert.Equal(
            [new CambioDeCampo("estado", EstadosDeReparacion.EsperandoAprobacion, EstadosDeReparacion.Aprobado)],
            _auditoria.Registros[1].Cambios);
    }

    [Fact]
    public async Task Si_la_anterior_enviada_esta_pendiente_el_estado_no_cambia()
    {
        Llevar(EstadosDeReparacion.EsperandoAprobacion);
        AgregarVersion(1);
        AgregarVersion(2);

        var resultado = await Crear().HandleAsync(_orden.Id, default);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(1, resultado.Valor!.PresupuestoVigente!.Numero);
        Assert.Equal(EstadosDeReparacion.EsperandoAprobacion, resultado.Valor.Estado);
        Assert.Equal(AccionesAuditadas.PresupuestoEliminado, Assert.Single(_auditoria.Registros).Accion);
        Assert.Empty(_notificaciones.Notificaciones);
    }

    [Fact]
    public async Task Despues_de_eliminar_la_version_nueva_no_reutiliza_el_numero_de_la_eliminada()
    {
        Llevar(EstadosDeReparacion.EsperandoAprobacion);
        AgregarVersion(1);
        AgregarVersion(2);
        await Crear().HandleAsync(_orden.Id, default);

        var crear = new CrearVersionPresupuestoHandler(
            _ordenes, _clientes, _dispositivos, new ProveedorRepoEnMemoria(), new ProductoRepoEnMemoria(), _auditoria,
            new DirectorioFijo(new Dictionary<Guid, string> { [UsuarioId] = "Juan" }),
            new LocalFijo(LocalId), new UsuarioFijo(UsuarioId), new RelojFijo(Ahora),
            Notificadores.SinDestinatarios(_clientes, _dispositivos));
        var resultado = await crear.HandleAsync(
            new CrearVersionPresupuestoCommand(_orden.Id, [new(null, TiposDeItemPresupuesto.ManoDeObra, 500m)]), default);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(3, resultado.Valor!.PresupuestoVigente!.Numero);

        // La anterior que registra es la vigente (la 1), no la eliminada.
        Assert.Equal(
            [new CambioDeCampo("version_presupuesto", "1", "3"), new CambioDeCampo("total_presupuesto", "1000.00", "500.00")],
            _auditoria.Registros[^1].Cambios);
    }
}
