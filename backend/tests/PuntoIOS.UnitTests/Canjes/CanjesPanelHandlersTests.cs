using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Canjes;
using PuntoIOS.Application.Features.Canjes.Panel;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Canjes;
using PuntoIOS.Domain.Cuentas;
using PuntoIOS.UnitTests.Clientes;
using PuntoIOS.UnitTests.Identidad;

namespace PuntoIOS.UnitTests.Canjes;

/// <summary>
/// Panel de canjes: el filtro del listado, la ficha, mandar una oferta (validaciones, transiciones y auditoría), cerrar la
/// solicitud y sus imágenes.
/// </summary>
public class CanjesPanelHandlersTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 20, 15, 0, 0, TimeSpan.Zero);
    private static readonly Guid LocalId = Guid.NewGuid();
    private static readonly Guid Gestor = Guid.NewGuid();

    private readonly CancellationToken ct = CancellationToken.None;
    private readonly CanjeRepoEnMemoria _canjes = new();
    private readonly AuditoriaRepoEnMemoria _auditoria = new();
    private readonly AlmacenEnMemoria _almacen = new();
    private readonly CuentaCliente _cuenta;

    public CanjesPanelHandlersTests()
    {
        _cuenta = CuentaCliente.Crear("uid-ana", "ana@x.com", true, "Firebase", Ahora.AddDays(-1));
        _cuenta.ActualizarPerfil("Ana", "Pérez", "3498 12-3456", "San Justo", "santa_fe", Ahora.AddDays(-1));
    }

    private ListarCanjesHandler Listar() => new(_canjes, new RelojFijo(Ahora));

    private ObtenerCanjeHandler Obtener() => new(_canjes, new RelojFijo(Ahora));

    private OfertarCanjeHandler Ofertar() => new(_canjes, _auditoria, new UsuarioFijo(Gestor), new RelojFijo(Ahora));

    private CerrarCanjeHandler Cerrar() => new(_canjes, _auditoria, new UsuarioFijo(Gestor), new RelojFijo(Ahora));

    private static void AssertError<T>(Resultado<T> resultado, TipoError tipo, string codigo)
    {
        Assert.False(resultado.EsExitoso);
        Assert.Equal((tipo, codigo), (resultado.Error!.Tipo, resultado.Error.Codigo));
    }

    private SolicitudDeCanje Existente(string estado)
    {
        var solicitud = SolicitudDeCanje.Crear(
            LocalId,
            100 + _canjes.Solicitudes.Count,
            _cuenta,
            new DatosDeCanje("iphone_13", "128 GB", 80, "35 693803-5643809", true, null),
            [],
            null,
            Ahora.AddDays(-1));
        switch (estado)
        {
            case EstadosDeCanje.Cotizada:
                solicitud.Ofertar(100m, null, new DateOnly(2026, 12, 25), Gestor, Ahora);
                break;
            case EstadosDeCanje.Aceptada:
                solicitud.Ofertar(100m, null, new DateOnly(2026, 12, 25), Gestor, Ahora);
                solicitud.Aceptar(1, Ahora);
                break;
            case EstadosDeCanje.Rechazada:
                solicitud.Ofertar(100m, null, new DateOnly(2026, 12, 25), Gestor, Ahora);
                solicitud.Rechazar(1, Ahora);
                break;
            case EstadosDeCanje.Cancelada:
                solicitud.Cancelar(Ahora);
                break;
        }

        _canjes.Solicitudes.Add(solicitud);
        return solicitud;
    }

    [Theory]
    [InlineData(null, null, false)]
    [InlineData("activas", new[] { "nueva", "cotizada", "aceptada", "rechazada" }, false)]
    [InlineData("plazo_finalizado", new[] { "cotizada" }, true)]
    [InlineData("cerrada", new[] { "cerrada" }, false)]
    public async Task Listar_arma_el_filtro(string? estado, string[]? estados, bool soloVencidas)
    {
        var r = await Listar().HandleAsync(new ListarCanjesQuery(estado, " 5643809 ", new PageRequest(1, 20)), ct);

        Assert.True(r.EsExitoso);
        Assert.Equal(estados, _canjes.UltimoFiltro!.Estados?.ToArray());
        Assert.Equal(
            (soloVencidas, new DateOnly(2026, 12, 20), "5643809"),
            (_canjes.UltimoFiltro.SoloPlazoFinalizado, _canjes.UltimoFiltro.Hoy, _canjes.UltimoFiltro.Texto));
    }

    [Fact]
    public async Task Listar_con_un_estado_desconocido_responde_estado_invalido()
    {
        var r = await Listar().HandleAsync(new ListarCanjesQuery("vencidas", null, new PageRequest(1, 20)), ct);

        AssertError(r, TipoError.Validacion, CanjesErrores.EstadoInvalido);
        Assert.Null(_canjes.UltimoFiltro);
    }

    [Fact]
    public async Task Listar_devuelve_el_cliente_y_el_plazo_finalizado()
    {
        var solicitud = Existente(EstadosDeCanje.Cotizada);

        var r = await new ListarCanjesHandler(_canjes, new RelojFijo(new DateTimeOffset(2026, 12, 27, 12, 0, 0, TimeSpan.Zero)))
            .HandleAsync(new ListarCanjesQuery(null, null, new PageRequest(1, 20)), ct);

        var fila = Assert.Single(r.Valor!.Items);
        Assert.Equal(
            (solicitud.Id, "iPhone 13", 80, true, 1, "Ana Pérez", "3498 12-3456", _cuenta.Id),
            (fila.Id, fila.ModeloNombre, fila.PorcentajeBateria, fila.PlazoFinalizado, fila.OfertaVigente!.Numero,
             fila.Cliente.Nombre, fila.Cliente.Telefono, fila.Cliente.CuentaClienteId));
    }

    [Fact]
    public async Task Obtener_devuelve_la_ficha_con_el_imei_o_canje_inexistente()
    {
        var solicitud = Existente(EstadosDeCanje.Nueva);

        var ficha = await Obtener().HandleAsync(solicitud.Id, ct);
        var inexistente = await Obtener().HandleAsync(Guid.NewGuid(), ct);

        Assert.Equal(("356938035643809", "Ana Pérez"), (ficha.Valor!.Imei, ficha.Valor.Cliente.Nombre));
        AssertError(inexistente, TipoError.NoEncontrado, CanjesErrores.CanjeInexistente);
    }

    [Theory]
    [InlineData(0, "2026-12-22", "monto_invalido")]
    [InlineData(1.234, "2026-12-22", "monto_invalido")]
    [InlineData(100, "22/12/2026", "plazo_invalido")]
    [InlineData(100, "2026-12-19", "plazo_invalido")]
    [InlineData(100, "2027-01-20", "plazo_invalido")]
    public async Task Ofertar_valida_monto_y_plazo(double monto, string plazo, string codigo)
    {
        var solicitud = Existente(EstadosDeCanje.Nueva);

        var r = await Ofertar().HandleAsync(new OfertarCanjeCommand(solicitud.Id, (decimal)monto, null, plazo), ct);

        AssertError(r, TipoError.Validacion, codigo);
        Assert.Equal(EstadosDeCanje.Nueva, solicitud.Estado);
        Assert.Equal(0, _canjes.Guardados);
    }

    [Fact]
    public async Task Ofertar_sin_monto_ni_plazo_responde_su_codigo()
    {
        var solicitud = Existente(EstadosDeCanje.Nueva);

        AssertError(
            await Ofertar().HandleAsync(new OfertarCanjeCommand(solicitud.Id, null, null, "2026-12-22"), ct),
            TipoError.Validacion,
            CanjesErrores.MontoInvalido);
        AssertError(
            await Ofertar().HandleAsync(new OfertarCanjeCommand(solicitud.Id, 100m, null, null), ct),
            TipoError.Validacion,
            CanjesErrores.PlazoInvalido);
    }

    [Fact]
    public async Task Ofertar_con_nota_de_501_responde_nota_invalida()
    {
        var solicitud = Existente(EstadosDeCanje.Nueva);

        var r = await Ofertar().HandleAsync(
            new OfertarCanjeCommand(solicitud.Id, 100m, new string('a', 501), "2026-12-22"), ct);

        AssertError(r, TipoError.Validacion, CanjesErrores.NotaInvalida);
    }

    [Fact]
    public async Task Ofertar_pasa_a_cotizada_y_audita_oferta_enviada()
    {
        var solicitud = Existente(EstadosDeCanje.Nueva);

        var r = await Ofertar().HandleAsync(
            new OfertarCanjeCommand(solicitud.Id, 450_000m, " Con la caja ", "2026-12-22"), ct);

        Assert.True(r.EsExitoso);
        Assert.Equal(
            ("cotizada", 1, 450_000m, "Con la caja", new DateOnly(2026, 12, 22)),
            (r.Valor!.Estado, r.Valor.OfertaVigente!.Numero, r.Valor.OfertaVigente.Monto, r.Valor.OfertaVigente.Nota,
             r.Valor.OfertaVigente.PlazoHasta));
        Assert.Equal(Gestor, solicitud.OfertaVigente!.CreadaPorUsuarioId);
        Assert.Equal([solicitud.Id], _canjes.SolicitudesBloqueadas);
        Assert.Equal((1, 1), (_canjes.Transacciones, _canjes.Guardados));

        var registro = Assert.Single(_auditoria.Registros);
        Assert.Equal(
            (EntidadesAuditadas.Canje, solicitud.Id, AccionesAuditadas.OfertaEnviada, (Guid?)Gestor),
            (registro.Entidad, registro.EntidadId, registro.Accion, registro.UsuarioId));
        var cambios = registro.Cambios.ToDictionary(c => c.Campo);
        Assert.Equal("1", cambios["oferta"].Nuevo);
        Assert.Equal("450000.00", cambios["monto"].Nuevo);
        Assert.Equal("2026-12-22", cambios["plazo"].Nuevo);
        Assert.Equal(("nueva", "cotizada"), (cambios["estado"].Anterior, cambios["estado"].Nuevo));
    }

    [Fact]
    public async Task Ofertar_desde_rechazada_vuelve_a_cotizada_con_el_historial()
    {
        var solicitud = Existente(EstadosDeCanje.Rechazada);

        var r = await Ofertar().HandleAsync(new OfertarCanjeCommand(solicitud.Id, 120m, null, "2026-12-20"), ct);

        Assert.True(r.EsExitoso);
        Assert.Equal("cotizada", r.Valor!.Estado);
        Assert.Equal([1, 2], r.Valor.Ofertas.Select(o => o.Numero));
        Assert.Equal("rechazada", r.Valor.Ofertas[0].Respuesta);
        Assert.Equal(2, r.Valor.OfertaVigente!.Numero);
    }

    [Theory]
    [InlineData(EstadosDeCanje.Aceptada)]
    [InlineData(EstadosDeCanje.Cancelada)]
    public async Task Ofertar_una_aceptada_responde_transicion_invalida(string estado)
    {
        var solicitud = Existente(estado);

        var r = await Ofertar().HandleAsync(new OfertarCanjeCommand(solicitud.Id, 100m, null, "2026-12-22"), ct);

        AssertError(r, TipoError.Conflicto, CanjesErrores.TransicionInvalida);
        Assert.Equal(estado, solicitud.Estado);
        Assert.Empty(_auditoria.Registros);
    }

    [Fact]
    public async Task Ofertar_una_inexistente_responde_canje_inexistente()
    {
        var r = await Ofertar().HandleAsync(new OfertarCanjeCommand(Guid.NewGuid(), 100m, null, "2026-12-22"), ct);

        AssertError(r, TipoError.NoEncontrado, CanjesErrores.CanjeInexistente);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("vendida")]
    public async Task Cerrar_con_motivo_desconocido_responde_motivo_invalido(string? motivo)
    {
        var solicitud = Existente(EstadosDeCanje.Nueva);

        var r = await Cerrar().HandleAsync(new CerrarCanjeCommand(solicitud.Id, motivo, null), ct);

        AssertError(r, TipoError.Validacion, CanjesErrores.MotivoInvalido);
        Assert.Equal(EstadosDeCanje.Nueva, solicitud.Estado);
    }

    [Fact]
    public async Task Cerrar_con_nota_de_501_responde_nota_invalida()
    {
        var solicitud = Existente(EstadosDeCanje.Nueva);

        var r = await Cerrar().HandleAsync(
            new CerrarCanjeCommand(solicitud.Id, MotivosDeCierre.SinAcuerdo, new string('a', 501)), ct);

        AssertError(r, TipoError.Validacion, CanjesErrores.NotaInvalida);
    }

    [Theory]
    [InlineData(EstadosDeCanje.Cancelada)]
    [InlineData(EstadosDeCanje.Cerrada)]
    public async Task Cerrar_una_cancelada_responde_transicion_invalida(string estado)
    {
        var solicitud = Existente(estado == EstadosDeCanje.Cerrada ? EstadosDeCanje.Nueva : estado);
        if (estado == EstadosDeCanje.Cerrada)
        {
            solicitud.Cerrar(MotivosDeCierre.SinAcuerdo, null, Gestor, Ahora);
        }

        var r = await Cerrar().HandleAsync(new CerrarCanjeCommand(solicitud.Id, MotivosDeCierre.Concretada, null), ct);

        AssertError(r, TipoError.Conflicto, CanjesErrores.TransicionInvalida);
        Assert.Empty(_auditoria.Registros);
    }

    [Fact]
    public async Task Cerrar_concretada_audita_cerrado_con_el_motivo()
    {
        var solicitud = Existente(EstadosDeCanje.Aceptada);

        var r = await Cerrar().HandleAsync(
            new CerrarCanjeCommand(solicitud.Id, " concretada ", " Se llevó el 15 Pro "), ct);

        Assert.True(r.EsExitoso);
        Assert.Equal(
            ("cerrada", "concretada", "Se llevó el 15 Pro"),
            (r.Valor!.Estado, r.Valor.MotivoCierre, r.Valor.NotaCierre));
        Assert.Equal(Gestor, solicitud.CerradaPorUsuarioId);
        Assert.Equal([solicitud.Id], _canjes.SolicitudesBloqueadas);
        Assert.Equal(1, _canjes.Guardados);

        var registro = Assert.Single(_auditoria.Registros);
        Assert.Equal(
            (AccionesAuditadas.Cerrado, (Guid?)Gestor), (registro.Accion, registro.UsuarioId));
        var cambios = registro.Cambios.ToDictionary(c => c.Campo);
        Assert.Equal("concretada", cambios["motivo"].Nuevo);
        Assert.Equal(("aceptada", "cerrada"), (cambios["estado"].Anterior, cambios["estado"].Nuevo));
    }

    [Fact]
    public async Task Cerrar_una_inexistente_responde_canje_inexistente()
    {
        var r = await Cerrar().HandleAsync(new CerrarCanjeCommand(Guid.NewGuid(), MotivosDeCierre.Concretada, null), ct);

        AssertError(r, TipoError.NoEncontrado, CanjesErrores.CanjeInexistente);
    }

    [Fact]
    public async Task La_imagen_se_abre_y_una_ajena_o_sin_archivo_es_imagen_inexistente()
    {
        var conImagen = SolicitudDeCanje.Crear(
            LocalId,
            200,
            _cuenta,
            new DatosDeCanje("iphone_13", "128 GB", 80, "356938035643809", false, null),
            [new ImagenNuevaDeCanje(TiposDeImagenDeCanje.Historial, "jpg", "image/jpeg", 3)],
            null,
            Ahora);
        _canjes.Solicitudes.Add(conImagen);
        var otra = Existente(EstadosDeCanje.Nueva);
        var imagen = conImagen.Imagenes.Single();
        var handler = new ObtenerImagenDeCanjeHandler(_canjes, _almacen);

        var sinArchivo = await handler.HandleAsync(conImagen.Id, imagen.Id, ct);
        _almacen.Archivos[imagen.Ruta] = [1, 2, 3];
        var ok = await handler.HandleAsync(conImagen.Id, imagen.Id, ct);
        var cruzada = await handler.HandleAsync(otra.Id, imagen.Id, ct);

        AssertError(sinArchivo, TipoError.NoEncontrado, CanjesErrores.ImagenInexistente);
        Assert.Equal("image/jpeg", ok.Valor!.TipoContenido);
        await using (ok.Valor.Contenido)
        {
            Assert.Equal(3, ok.Valor.Contenido.Length);
        }

        AssertError(cruzada, TipoError.NoEncontrado, CanjesErrores.ImagenInexistente);
    }
}
