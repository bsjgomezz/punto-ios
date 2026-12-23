using PuntoIOS.Application.Features.Reparaciones.CambiarEstado;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Clientes;
using PuntoIOS.Domain.Reparaciones;
using PuntoIOS.UnitTests.Accesorios;
using PuntoIOS.UnitTests.Clientes;
using PuntoIOS.UnitTests.Identidad;
using PuntoIOS.UnitTests.Notificaciones;

namespace PuntoIOS.UnitTests.Reparaciones;

/// <summary>Acciones de estado sin presupuesto ni cobro: recibir, diagnosticar, no realizar, terminar y cancelar.</summary>
public class CambiarEstadoOrdenHandlerTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid LocalId = Guid.NewGuid();
    private static readonly Guid UsuarioId = Guid.NewGuid();
    private const string InformeValido = "La placa tiene un corto en la línea principal: no tiene arreglo.";

    private readonly ClienteRepoEnMemoria _clientes = new();
    private readonly DispositivoRepoEnMemoria _dispositivos = new();
    private readonly AuditoriaRepoEnMemoria _auditoria = new();
    private readonly OrdenRepoEnMemoria _ordenes = new();
    private readonly OrdenReparacion _orden;
    private readonly Cliente _ana;
    private readonly Dispositivo _iphone;

    public CambiarEstadoOrdenHandlerTests()
    {
        _ana = Cliente.Registrar(LocalId, "Ana", "Pérez", "3498 111111", null, null, null, null, Ahora);
        _clientes.Clientes.Add(_ana);
        _iphone = Dispositivo.Registrar(LocalId, _ana.Id, "Apple", "iPhone 13", null, null, null, null, null, Ahora);
        _dispositivos.Dispositivos.Add(_iphone);
        _orden = OrdenReparacion.Recibir(
            LocalId, _ana.Id, _iphone.Id, "No carga", [TiposDeReparacion.ConectorDeCarga], null, null, null,
            TiposDeDesbloqueo.Pin, "cifrado", null, Ahora);
        _ordenes.Ordenes.Add(_orden);
    }

    private CambiarEstadoOrdenHandler Crear() =>
        new(_ordenes, _clientes, _dispositivos, new ProductoRepoEnMemoria(), _auditoria, new DirectorioFijo([]),
            new LocalFijo(LocalId), new UsuarioFijo(UsuarioId), new RelojFijo(Ahora),
            Notificadores.SinDestinatarios(_clientes, _dispositivos), Notificadores.DeStockSinDestinatarios());

    private void Llevar(string estado) => OrdenesDePrueba.En(_orden, estado, Ahora.AddDays(-1));

    [Fact]
    public async Task Cada_solicitud_corre_una_vez_con_la_orden_bloqueada_aunque_se_rechace()
    {
        // Dos acciones simultáneas validarían contra el mismo estado viejo: la lectura va dentro del bloqueo.
        await Crear().HandleAsync(new CambiarEstadoOrdenCommand(Guid.NewGuid(), AccionDeEstado.EmpezarDiagnostico), default);
        Assert.Equal(1, _ordenes.EjecucionesBloqueadas);

        var resultado = await Crear().HandleAsync(new CambiarEstadoOrdenCommand(_orden.Id, AccionDeEstado.EmpezarDiagnostico), default);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(2, _ordenes.EjecucionesBloqueadas);
        Assert.Equal(1, _ordenes.Guardados);
    }

    [Fact]
    public async Task Una_orden_inexistente_devuelve_no_encontrado()
    {
        var resultado = await Crear().HandleAsync(new CambiarEstadoOrdenCommand(Guid.NewGuid(), AccionDeEstado.EmpezarDiagnostico), default);

        Assert.Equal("orden_inexistente", resultado.Error!.Codigo);
        Assert.Empty(_auditoria.Registros);
    }

    [Theory]
    [InlineData(AccionDeEstado.EnviarPresupuesto)]
    [InlineData(AccionDeEstado.AprobarPresupuesto)]
    [InlineData(AccionDeEstado.RechazarPresupuesto)]
    [InlineData(AccionDeEstado.Entregar)]
    public async Task Las_acciones_con_datos_propios_no_se_hacen_aca(AccionDeEstado accion)
    {
        var resultado = await Crear().HandleAsync(new CambiarEstadoOrdenCommand(_orden.Id, accion), default);

        Assert.Equal(CambiarEstadoOrdenHandler.AccionNoSoportada, resultado.Error!.Codigo);
        Assert.Equal(0, _ordenes.EjecucionesBloqueadas);
        Assert.Empty(_auditoria.Registros);
    }

    [Fact]
    public async Task Empezar_a_diagnosticar_pasa_de_recibido_a_diagnosticando_y_deja_registro()
    {
        var resultado = await Crear().HandleAsync(new CambiarEstadoOrdenCommand(_orden.Id, AccionDeEstado.EmpezarDiagnostico), default);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(EstadosDeReparacion.Diagnosticando, resultado.Valor!.Estado);
        Assert.Null(resultado.Valor.PlazoRetiroDesde);
        Assert.Equal(1, _ordenes.Guardados);

        var registro = Assert.Single(_auditoria.Registros);
        Assert.Equal(AccionesAuditadas.EstadoCambiado, registro.Accion);
        Assert.Equal(EntidadesAuditadas.Reparacion, registro.Entidad);
        Assert.Equal((_orden.Id, UsuarioId, Ahora), (registro.EntidadId, registro.UsuarioId, registro.Fecha));
        var cambio = Assert.Single(registro.Cambios);
        Assert.Equal(new CambioDeCampo("estado", EstadosDeReparacion.Recibido, EstadosDeReparacion.Diagnosticando), cambio);
    }

    [Fact]
    public async Task Recibir_pasa_un_pedido_web_de_a_la_espera_de_recibir_a_recibido()
    {
        var pedido = OrdenReparacion.PendienteDeRecepcion(LocalId, _ana.Id, _iphone.Id, "No enciende", Ahora);
        _ordenes.Ordenes.Add(pedido);

        var resultado = await Crear().HandleAsync(new CambiarEstadoOrdenCommand(pedido.Id, AccionDeEstado.Recibir), default);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(EstadosDeReparacion.Recibido, pedido.Estado);
        Assert.Equal(
            new CambioDeCampo("estado", EstadosDeReparacion.EsperandoRecepcion, EstadosDeReparacion.Recibido),
            Assert.Single(Assert.Single(_auditoria.Registros).Cambios));
    }

    [Fact]
    public async Task Repetir_una_accion_responde_409_ya_en_estado_sin_registrar_nada()
    {
        Llevar(EstadosDeReparacion.Diagnosticando);

        var resultado = await Crear().HandleAsync(new CambiarEstadoOrdenCommand(_orden.Id, AccionDeEstado.EmpezarDiagnostico), default);

        Assert.Equal(CambiarEstadoOrdenHandler.YaEnEstado, resultado.Error!.Codigo);
        Assert.Contains("Diagnosticando", resultado.Error.Mensaje);
        Assert.Empty(_auditoria.Registros);
        Assert.Equal(0, _ordenes.Guardados);
    }

    [Theory]
    [InlineData(AccionDeEstado.Recibir, EstadosDeReparacion.Diagnosticando)]
    [InlineData(AccionDeEstado.EmpezarDiagnostico, EstadosDeReparacion.Aprobado)]
    [InlineData(AccionDeEstado.NoRealizar, EstadosDeReparacion.Recibido)]
    [InlineData(AccionDeEstado.NoRealizar, EstadosDeReparacion.EsperandoAprobacion)]
    [InlineData(AccionDeEstado.Terminar, EstadosDeReparacion.EsperandoAprobacion)]
    [InlineData(AccionDeEstado.Terminar, EstadosDeReparacion.Diagnosticando)]
    [InlineData(AccionDeEstado.Cancelar, EstadosDeReparacion.Diagnosticando)]
    [InlineData(AccionDeEstado.Cancelar, EstadosDeReparacion.Aprobado)]
    [InlineData(AccionDeEstado.Cancelar, EstadosDeReparacion.Entregado)]
    public async Task Una_accion_fuera_de_su_estado_se_rechaza_con_409(AccionDeEstado accion, string estado)
    {
        Llevar(estado);
        var guardadoAntes = _ordenes.Guardados;

        var resultado = await Crear().HandleAsync(
            new CambiarEstadoOrdenCommand(_orden.Id, accion, Informe: InformeValido, ConfirmaTesteo: true), default);

        Assert.Equal(CambiarEstadoOrdenHandler.TransicionInvalida, resultado.Error!.Codigo);
        Assert.Equal(estado, _orden.Estado);
        Assert.Empty(_auditoria.Registros);
        Assert.Equal(guardadoAntes, _ordenes.Guardados);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   corto   ")]
    public async Task No_realizar_exige_un_informe_de_al_menos_10_caracteres(string? informe)
    {
        Llevar(EstadosDeReparacion.Diagnosticando);

        var resultado = await Crear().HandleAsync(new CambiarEstadoOrdenCommand(_orden.Id, AccionDeEstado.NoRealizar, informe), default);

        Assert.Equal(CambiarEstadoOrdenHandler.InformeInvalido, resultado.Error!.Codigo);
        Assert.Equal(EstadosDeReparacion.Diagnosticando, _orden.Estado);
        Assert.Null(_orden.InformeNoRealizado);
        Assert.Empty(_auditoria.Registros);
    }

    [Fact]
    public async Task No_realizar_rechaza_un_informe_de_mas_de_2000_caracteres()
    {
        Llevar(EstadosDeReparacion.Diagnosticando);

        var resultado = await Crear().HandleAsync(
            new CambiarEstadoOrdenCommand(_orden.Id, AccionDeEstado.NoRealizar, new string('x', 2001)), default);

        Assert.Equal(CambiarEstadoOrdenHandler.InformeInvalido, resultado.Error!.Codigo);
        Assert.Empty(_auditoria.Registros);
    }

    [Fact]
    public async Task No_realizar_pasa_a_devolucion_sin_reparar_guarda_el_informe_y_arranca_el_plazo()
    {
        Llevar(EstadosDeReparacion.Diagnosticando);

        var resultado = await Crear().HandleAsync(
            new CambiarEstadoOrdenCommand(_orden.Id, AccionDeEstado.NoRealizar, $"  {InformeValido}  "), default);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(EstadosDeReparacion.DevolucionSinReparar, resultado.Valor!.Estado);
        Assert.Equal(InformeValido, resultado.Valor.InformeNoRealizado);
        Assert.Equal(Ahora, resultado.Valor.PlazoRetiroDesde);
        var registro = Assert.Single(_auditoria.Registros);
        Assert.Equal(
            [
                new CambioDeCampo("estado", EstadosDeReparacion.Diagnosticando, EstadosDeReparacion.DevolucionSinReparar),
                new CambioDeCampo(CambiarEstadoOrdenHandler.CampoInforme, null, InformeValido),
            ],
            registro.Cambios);
    }

    [Fact]
    public async Task Terminar_exige_confirmar_el_testeo()
    {
        Llevar(EstadosDeReparacion.Aprobado);

        var resultado = await Crear().HandleAsync(
            new CambiarEstadoOrdenCommand(_orden.Id, AccionDeEstado.Terminar, ConfirmaTesteo: false), default);

        Assert.Equal(CambiarEstadoOrdenHandler.ConfirmacionRequerida, resultado.Error!.Codigo);
        Assert.Equal(EstadosDeReparacion.Aprobado, _orden.Estado);
        Assert.Null(_orden.PlazoRetiroDesde);
        Assert.Empty(_auditoria.Registros);
    }

    [Fact]
    public async Task Terminar_pasa_a_listo_para_retirar_arranca_el_plazo_y_registra_el_testeo()
    {
        Llevar(EstadosDeReparacion.Aprobado);

        var resultado = await Crear().HandleAsync(
            new CambiarEstadoOrdenCommand(_orden.Id, AccionDeEstado.Terminar, ConfirmaTesteo: true), default);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(EstadosDeReparacion.ListoParaRetirar, resultado.Valor!.Estado);
        Assert.Equal(Ahora, resultado.Valor.PlazoRetiroDesde);
        Assert.Contains(
            new CambioDeCampo(CambiarEstadoOrdenHandler.CampoTesteo, null, "si"), Assert.Single(_auditoria.Registros).Cambios);
    }

    [Theory]
    [InlineData(EstadosDeReparacion.Recibido)]
    [InlineData(EstadosDeReparacion.EsperandoRecepcion)]
    public async Task Cancelar_se_puede_a_la_espera_de_recibir_o_recibido(string estado)
    {
        var orden = estado == EstadosDeReparacion.EsperandoRecepcion
            ? OrdenReparacion.PendienteDeRecepcion(LocalId, _ana.Id, _iphone.Id, "No enciende", Ahora)
            : _orden;
        if (orden != _orden)
        {
            _ordenes.Ordenes.Add(orden);
        }

        var resultado = await Crear().HandleAsync(new CambiarEstadoOrdenCommand(orden.Id, AccionDeEstado.Cancelar), default);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(EstadosDeReparacion.Cancelado, orden.Estado);
        Assert.False(EstadosDeReparacion.EstaActivo(orden.Estado));
    }

    [Fact]
    public async Task Avisa_al_tecnico_del_cambio_de_estado()
    {
        var tecnicoId = Guid.NewGuid();
        var orden = OrdenReparacion.Recibir(
            LocalId, _ana.Id, _iphone.Id, "No carga", [TiposDeReparacion.ConectorDeCarga], null, tecnicoId, null,
            null, null, null, Ahora);
        _ordenes.Ordenes.Add(orden);
        var notificaciones = new NotificacionRepoEnMemoria();
        var destinatarios = new DestinatariosEnMemoria().Con(tecnicoId);
        var handler = new CambiarEstadoOrdenHandler(
            _ordenes, _clientes, _dispositivos, new ProductoRepoEnMemoria(), _auditoria, new DirectorioFijo([]), new LocalFijo(LocalId),
            new UsuarioFijo(UsuarioId), new RelojFijo(Ahora),
            new PuntoIOS.Application.Features.Notificaciones.NotificadorDeReparaciones(notificaciones, destinatarios, _clientes, _dispositivos),
            Notificadores.DeStockSinDestinatarios());

        await handler.HandleAsync(new CambiarEstadoOrdenCommand(orden.Id, AccionDeEstado.EmpezarDiagnostico), default);

        var aviso = Assert.Single(notificaciones.Notificaciones);
        Assert.Equal(tecnicoId, aviso.UsuarioId);
        Assert.Equal($"Orden {orden.Numero}: empezó el diagnóstico", aviso.Titulo);
    }
}
