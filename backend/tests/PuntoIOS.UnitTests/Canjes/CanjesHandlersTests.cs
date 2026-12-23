using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Canjes;
using PuntoIOS.Application.Features.Canjes.CrearSolicitud;
using PuntoIOS.Application.Features.Canjes.MisCanjes;
using PuntoIOS.Application.Features.Canjes.Modelos;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Canjes;
using PuntoIOS.Domain.Celulares;
using PuntoIOS.Domain.Cuentas;
using PuntoIOS.Domain.Reparaciones;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Notificaciones;
using PuntoIOS.UnitTests.Celulares;
using PuntoIOS.UnitTests.Clientes;
using PuntoIOS.UnitTests.Identidad;
using PuntoIOS.UnitTests.Notificaciones;

namespace PuntoIOS.UnitTests.Canjes;

/// <summary>
/// Plan canje: pedir la cotización (cada código de validación, el tope de abiertas con la cuenta bloqueada, las imágenes
/// en el almacén, la auditoría y el aviso a quienes gestionan canjes) y la lista pública de modelos.
/// </summary>
public class CanjesHandlersTests
{
    private const string Uid = "uid-ana";
    private const string ImeiValido = "35 693803-5643809";

    private static readonly DateTimeOffset Ahora = new(2026, 12, 20, 15, 0, 0, TimeSpan.Zero);
    private static readonly Guid LocalId = Guid.NewGuid();
    private static readonly Guid Gestor = Guid.NewGuid();
    private static readonly Guid Tecnico = Guid.NewGuid();
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10, (byte)'J', (byte)'F', (byte)'I', (byte)'F', 0, 1, 1, 2, 3];
    private static readonly byte[] Heic = [0, 0, 0, 0x18, (byte)'f', (byte)'t', (byte)'y', (byte)'p', (byte)'h', (byte)'e', (byte)'i', (byte)'c', 0, 0];

    private readonly CancellationToken ct = CancellationToken.None;
    private readonly CanjeRepoEnMemoria _canjes = new();
    private readonly CuentaClienteRepositorioEnMemoria _cuentas = new();
    private readonly CelularRepoEnMemoria _celulares = new();
    private readonly AlmacenEnMemoria _almacen = new();
    private readonly AuditoriaRepoEnMemoria _auditoria = new();
    private readonly NotificacionRepoEnMemoria _notificaciones = new();
    private readonly CuentaCliente _cuenta;

    private readonly DestinatariosEnMemoria _destinatarios = new DestinatariosEnMemoria()
        .Con(Gestor, true, Permisos.CanjesVer, Permisos.CanjesGestionar)
        .Con(Tecnico, true, Permisos.CelularesVer)
        .Con(Guid.NewGuid(), false, Permisos.CanjesGestionar);

    public CanjesHandlersTests()
    {
        _cuenta = NuevaCuenta(Uid, "3498 12-3456");
    }

    private CuentaCliente NuevaCuenta(string uid, string? telefono)
    {
        var cuenta = CuentaCliente.Crear(uid, $"{uid}@x.com", true, "Firebase", Ahora.AddDays(-1));
        cuenta.ActualizarPerfil("Ana", "Pérez", telefono, "San Justo", "santa_fe", Ahora.AddDays(-1));
        _cuentas.Cuentas.Add(cuenta);
        return cuenta;
    }

    private CrearSolicitudDeCanjeHandler Handler() =>
        new(
            _cuentas,
            _canjes,
            _celulares,
            _almacen,
            _auditoria,
            new NotificadorDeCanjes(_notificaciones, _destinatarios),
            new LocalFijo(LocalId),
            new RelojFijo(Ahora));

    private static ArchivoEntrante Archivo(byte[] bytes) => new(new MemoryStream(bytes), bytes.Length);

    private static CrearSolicitudDeCanjeCommand Comando(
        string? modelo = "iphone_13",
        string? almacenamiento = "128 GB",
        string? bateria = "87",
        string? imei = ImeiValido,
        int fotos = 1,
        bool conCaptura = true,
        bool sinHistorial = false,
        string? comentario = null,
        string? celularInteresId = null,
        string uid = Uid,
        ArchivoEntrante? captura = null,
        IReadOnlyList<ArchivoEntrante>? archivosDeFotos = null) =>
        new(
            uid,
            celularInteresId,
            modelo,
            almacenamiento,
            bateria,
            imei,
            sinHistorial,
            comentario,
            captura ?? (conCaptura ? Archivo(Jpeg) : null),
            archivosDeFotos ?? Enumerable.Range(0, fotos).Select(_ => Archivo(Jpeg)).ToList());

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
            new DatosDeCanje("iphone_13", "128 GB", 80, ImeiValido, true, null),
            [],
            null,
            Ahora.AddDays(-1));
        switch (estado)
        {
            case EstadosDeCanje.Cotizada:
                solicitud.Ofertar(100m, null, new DateOnly(2026, 12, 25), Gestor, Ahora);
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

    private CelularEnVenta Celular(string estado, string modelo = "iPhone 15 Pro", string almacenamiento = "256 GB", string color = "Natural")
    {
        var celular = CelularEnVenta.Registrar(
            LocalId,
            new DatosDeCelular("Apple", modelo, almacenamiento, color, EstadosFisicos.Excelente, 90, null, [], null, 900_000m),
            "490154203237518",
            null,
            Ahora);
        if (estado is EstadosDeCelular.Disponible or EstadosDeCelular.Vendido)
        {
            celular.CambiarEstado(EstadosDeCelular.Disponible, 1);
        }

        if (estado == EstadosDeCelular.Vendido)
        {
            VentaDeCelular.Vender(celular, null, null, 900_000m, MetodosDePago.Efectivo, OpcionesDeGarantia.Dias30, null, null, Ahora);
        }

        _celulares.Celulares.Add(celular);
        return celular;
    }

    [Fact]
    public async Task Crear_guarda_las_imagenes_audita_y_avisa_a_quienes_gestionan_canjes()
    {
        var r = await Handler().HandleAsync(Comando(fotos: 2), ct);

        Assert.True(r.EsExitoso, r.Error?.Codigo);
        Assert.Equal("CAN-000001", r.Valor!.Numero);
        Assert.Equal("356938035643809", r.Valor.Imei);
        Assert.Equal((EstadosDeCanje.Nueva, "iphone_13", "iPhone 13", "128 GB", 87), (r.Valor.Estado, r.Valor.Modelo, r.Valor.ModeloNombre, r.Valor.Almacenamiento, r.Valor.PorcentajeBateria));
        Assert.Equal(
            [TiposDeImagenDeCanje.Historial, TiposDeImagenDeCanje.Foto, TiposDeImagenDeCanje.Foto],
            r.Valor.Imagenes.Select(i => i.Tipo));
        Assert.Equal(3, _almacen.Archivos.Keys.Count(k => k.StartsWith($"canjes/{r.Valor.Id}/", StringComparison.Ordinal)));
        Assert.All(_almacen.Archivos.Values, bytes => Assert.Equal(Jpeg, bytes));
        Assert.Equal((1, 1, 1), (_canjes.Transacciones, _canjes.Guardados, _canjes.Solicitudes.Count));
        Assert.Equal([_cuenta.Id], _canjes.CuentasBloqueadas);

        var registro = Assert.Single(_auditoria.Registros);
        Assert.Equal((EntidadesAuditadas.Canje, AccionesAuditadas.Creado, r.Valor.Id), (registro.Entidad, registro.Accion, registro.EntidadId));
        Assert.DoesNotContain(registro.Cambios, c => c.Nuevo == "356938035643809");
        Assert.Contains(registro.Cambios, c => c.Campo == "imei" && c.Nuevo == "•••••••••••3809");

        var aviso = Assert.Single(_notificaciones.Notificaciones);
        Assert.Equal(
            (Gestor, TiposDeNotificacion.CanjeNuevo, "Canje nuevo CAN-000001", "/canjes/" + r.Valor.Id),
            (aviso.UsuarioId, aviso.Tipo, aviso.Titulo, aviso.Enlace));
        Assert.Equal("Ana Pérez ofrece su iPhone 13 128 GB (batería 87 %).", aviso.Texto);
    }

    [Theory]
    [InlineData("iphone_7", "128 GB", "87", "356938035643809", "modelo_invalido")]
    [InlineData("iphone_15", "64 GB", "87", "356938035643809", "almacenamiento_invalido")]
    [InlineData("iphone_13", "128 GB", "101", "356938035643809", "bateria_invalida")]
    [InlineData("iphone_13", "128 GB", "ochenta", "356938035643809", "bateria_invalida")]
    [InlineData("iphone_13", "128 GB", "-1", "356938035643809", "bateria_invalida")]
    [InlineData("iphone_13", "128 GB", "87", "356938035643808", "imei_invalido")]
    [InlineData("iphone_13", "128 GB", "87", "35693803564380", "imei_invalido")]
    [InlineData(null, "128 GB", "87", "356938035643809", "modelo_invalido")]
    [InlineData("iphone_13", null, "87", "356938035643809", "almacenamiento_invalido")]
    [InlineData("iphone_13", "128 GB", null, "356938035643809", "bateria_invalida")]
    [InlineData("iphone_13", "128 GB", "87", null, "imei_invalido")]
    public async Task Crear_valida_cada_campo_con_su_codigo(
        string? modelo, string? almacenamiento, string? bateria, string? imei, string codigo)
    {
        var r = await Handler().HandleAsync(Comando(modelo, almacenamiento, bateria, imei), ct);

        AssertError(r, TipoError.Validacion, codigo);
        Assert.Empty(_almacen.Archivos);
        Assert.Empty(_canjes.Solicitudes);
    }

    [Fact]
    public async Task El_imei_invalido_explica_como_encontrarlo()
    {
        var r = await Handler().HandleAsync(Comando(imei: "123"), ct);

        AssertError(r, TipoError.Validacion, CanjesErrores.ImeiInvalido);
        Assert.Equal(
            "El IMEI tiene 15 números. Marcá *#06# o andá a Ajustes > General > Información > IMEI.", r.Error!.Mensaje);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("100")]
    [InlineData(" 55 ")]
    public async Task La_bateria_va_de_0_a_100(string bateria)
    {
        var r = await Handler().HandleAsync(Comando(bateria: bateria), ct);

        Assert.True(r.EsExitoso, r.Error?.Codigo);
    }

    [Fact]
    public async Task Sin_captura_responde_captura_requerida_salvo_sin_historial()
    {
        var sinCaptura = await Handler().HandleAsync(Comando(conCaptura: false), ct);
        AssertError(sinCaptura, TipoError.Validacion, CanjesErrores.CapturaRequerida);
        Assert.Equal(
            "Subí la captura del historial de piezas y servicios, o marcá \"No me aparece esa sección\".",
            sinCaptura.Error!.Mensaje);
        Assert.Empty(_almacen.Archivos);

        var sinHistorial = await Handler().HandleAsync(Comando(conCaptura: false, sinHistorial: true, fotos: 0), ct);
        Assert.True(sinHistorial.EsExitoso, sinHistorial.Error?.Codigo);
        Assert.True(sinHistorial.Valor!.SinHistorialDePiezas);
        Assert.Empty(sinHistorial.Valor.Imagenes);
    }

    [Fact]
    public async Task Siete_fotos_responde_demasiadas_fotos()
    {
        var r = await Handler().HandleAsync(Comando(fotos: 7), ct);

        AssertError(r, TipoError.Validacion, CanjesErrores.DemasiadasFotos);
        Assert.Equal("fotos", r.Error!.Datos!["campo"]);
        Assert.Empty(_almacen.Archivos);

        Assert.True((await Handler().HandleAsync(Comando(fotos: 6), ct)).EsExitoso);
    }

    [Fact]
    public async Task Una_imagen_heic_o_de_mas_de_10_MB_responde_con_el_campo()
    {
        var heic = await Handler().HandleAsync(Comando(archivosDeFotos: [Archivo(Jpeg), Archivo(Heic)]), ct);
        AssertError(heic, TipoError.Validacion, CanjesErrores.FormatoNoAdmitido);
        Assert.Equal("fotos", heic.Error!.Datos!["campo"]);
        Assert.Equal("Las imágenes tienen que ser JPG, PNG o WebP.", heic.Error.Mensaje);

        var grande = new byte[SolicitudDeCanje.TamanoMaximoImagenBytes + 1];
        Jpeg.CopyTo(grande, 0);
        var muyGrande = await Handler().HandleAsync(Comando(captura: Archivo(grande)), ct);
        AssertError(muyGrande, TipoError.Validacion, CanjesErrores.ImagenMuyGrande);
        Assert.Equal("captura", muyGrande.Error!.Datos!["campo"]);
        Assert.Equal("Cada imagen puede pesar hasta 10 MB.", muyGrande.Error.Mensaje);

        // El tamaño declarado no alcanza: se cuenta lo que llega.
        var mentiroso = await Handler().HandleAsync(Comando(captura: new ArchivoEntrante(new MemoryStream(grande), 1_000)), ct);
        AssertError(mentiroso, TipoError.Validacion, CanjesErrores.ImagenMuyGrande);

        var vacia = await Handler().HandleAsync(Comando(captura: Archivo([])), ct);
        AssertError(vacia, TipoError.Validacion, CanjesErrores.FormatoNoAdmitido);
        Assert.Equal("captura", vacia.Error!.Datos!["campo"]);

        Assert.Empty(_almacen.Archivos);
        Assert.Empty(_canjes.Solicitudes);
    }

    [Fact]
    public async Task Acepta_png_y_webp()
    {
        byte[] png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0x0D];
        byte[] webp = [.. "RIFF"u8.ToArray(), 0, 0, 0, 0, .. "WEBP"u8.ToArray()];

        var r = await Handler().HandleAsync(Comando(captura: Archivo(png), archivosDeFotos: [Archivo(webp)]), ct);

        Assert.True(r.EsExitoso, r.Error?.Codigo);
        var solicitud = Assert.Single(_canjes.Solicitudes);
        Assert.Equal(["png", "webp"], solicitud.Imagenes.Select(i => i.Ruta[(i.Ruta.LastIndexOf('.') + 1)..]));
        Assert.Equal(["image/png", "image/webp"], solicitud.Imagenes.Select(i => i.TipoContenido));
    }

    [Fact]
    public async Task Comentario_de_501_responde_comentario_invalido()
    {
        var r = await Handler().HandleAsync(Comando(comentario: new string('a', 501)), ct);
        AssertError(r, TipoError.Validacion, CanjesErrores.ComentarioInvalido);

        var ok = await Handler().HandleAsync(Comando(comentario: "  " + new string('a', 500) + "  "), ct);
        Assert.True(ok.EsExitoso, ok.Error?.Codigo);
    }

    [Fact]
    public async Task Sin_telefono_responde_perfil_incompleto_con_los_campos()
    {
        NuevaCuenta("uid-sin-tel", null);

        var r = await Handler().HandleAsync(Comando(uid: "uid-sin-tel"), ct);

        AssertError(r, TipoError.Conflicto, CanjesErrores.PerfilIncompleto);
        Assert.Equal(["telefono"], Assert.IsAssignableFrom<IEnumerable<string>>(r.Error!.Datos!["campos"]));
        Assert.Empty(_almacen.Archivos);
    }

    [Fact]
    public async Task Sin_cuenta_responde_cuenta_inexistente()
    {
        var r = await Handler().HandleAsync(Comando(uid: "uid-del-personal"), ct);

        AssertError(r, TipoError.NoEncontrado, "cuenta_inexistente");
    }

    [Fact]
    public async Task Con_3_abiertas_responde_demasiadas_solicitudes_y_bloquea_la_cuenta()
    {
        Existente(EstadosDeCanje.Nueva);
        Existente(EstadosDeCanje.Cotizada);
        Existente(EstadosDeCanje.Rechazada);
        Existente(EstadosDeCanje.Cancelada);

        var tercera = await Handler().HandleAsync(Comando(), ct);
        Assert.True(tercera.EsExitoso, tercera.Error?.Codigo);

        var cuarta = await Handler().HandleAsync(Comando(), ct);
        AssertError(cuarta, TipoError.Conflicto, CanjesErrores.DemasiadasSolicitudes);
        Assert.Equal(
            "Ya tenés 3 solicitudes de canje abiertas. Esperá nuestra oferta o cancelá alguna.", cuarta.Error!.Mensaje);
        Assert.Equal([_cuenta.Id, _cuenta.Id], _canjes.CuentasBloqueadas);
        Assert.Equal(2, _almacen.Archivos.Count); // solo las de la tercera
    }

    [Fact]
    public async Task Un_celular_que_no_esta_a_la_venta_responde_celular_no_disponible()
    {
        var borrador = Celular(EstadosDeCelular.Borrador);
        var vendido = Celular(EstadosDeCelular.Vendido);
        Assert.Equal(EstadosDeCelular.Vendido, vendido.Estado);

        foreach (var id in new[] { borrador.Id.ToString(), vendido.Id.ToString(), Guid.NewGuid().ToString(), "no-es-guid" })
        {
            var r = await Handler().HandleAsync(Comando(celularInteresId: id), ct);
            AssertError(r, TipoError.Validacion, CanjesErrores.CelularNoDisponible);
        }

        Assert.Empty(_almacen.Archivos);
        Assert.Empty(_canjes.Solicitudes);
    }

    [Fact]
    public async Task El_celular_de_interes_queda_con_su_nombre()
    {
        var celular = Celular(EstadosDeCelular.Disponible);

        var r = await Handler().HandleAsync(Comando(celularInteresId: celular.Id.ToString()), ct);

        Assert.True(r.EsExitoso, r.Error?.Codigo);
        Assert.Equal((celular.Id, "iPhone 15 Pro 256 GB Natural"), (r.Valor!.CelularInteresId, r.Valor.CelularInteresNombre));
    }

    [Fact]
    public async Task Un_celular_de_interes_vacio_se_ignora()
    {
        var r = await Handler().HandleAsync(Comando(celularInteresId: "  "), ct);

        Assert.True(r.EsExitoso, r.Error?.Codigo);
        Assert.Null(r.Valor!.CelularInteresId);
    }

    [Fact]
    public void El_dto_lleva_la_oferta_vigente_y_si_el_plazo_finalizo()
    {
        var solicitud = Existente(EstadosDeCanje.Cotizada);

        var antes = SolicitudDeCanjeResumenDto.Desde(solicitud, Ahora);
        var despues = SolicitudDeCanjeDto.Desde(solicitud, new DateTimeOffset(2026, 12, 26, 3, 0, 0, TimeSpan.Zero));

        Assert.Equal((1, 100m, new DateOnly(2026, 12, 25)), (antes.OfertaVigente!.Numero, antes.OfertaVigente.Monto, antes.OfertaVigente.PlazoHasta));
        Assert.False(antes.PlazoFinalizado);
        Assert.True(despues.PlazoFinalizado);
        Assert.Single(despues.Ofertas);
        Assert.DoesNotContain(typeof(OfertaDeCanjeDto).GetProperties(), p => p.Name == "CreadaPorUsuarioId");
    }

    [Fact]
    public async Task Respondida_avisa_con_el_titulo_segun_el_estado()
    {
        var notificador = new NotificadorDeCanjes(_notificaciones, _destinatarios);
        var aceptada = Existente(EstadosDeCanje.Cotizada);
        aceptada.Aceptar(1, Ahora);
        var rechazada = Existente(EstadosDeCanje.Rechazada);
        var cancelada = Existente(EstadosDeCanje.Cancelada);

        Assert.Equal(1, await notificador.RespondidaAsync(aceptada, Ahora, ct));
        await notificador.RespondidaAsync(rechazada, Ahora, ct);
        await notificador.RespondidaAsync(cancelada, Ahora, ct);

        Assert.Equal(
            [
                $"Aceptaron la oferta del canje {aceptada.Numero}",
                $"Rechazaron la oferta del canje {rechazada.Numero}",
                $"Cancelaron el canje {cancelada.Numero}",
            ],
            _notificaciones.Notificaciones.Select(n => n.Titulo));
        Assert.All(_notificaciones.Notificaciones, n => Assert.Equal(TiposDeNotificacion.CanjeRespondido, n.Tipo));
        Assert.Equal("Ana Pérez · iPhone 13 128 GB", _notificaciones.Notificaciones[0].Texto);
    }

    [Fact]
    public void Los_modelos_son_los_40_del_catalogo_en_orden()
    {
        var modelos = new ListarModelosDeIphoneHandler().Handle();

        Assert.Equal(40, modelos.Count);
        Assert.Equal(("iphone_duo", "iPhone Duo"), (modelos[0].Codigo, modelos[0].Nombre));
        Assert.Equal(["64 GB", "128 GB", "256 GB"], modelos[^1].Capacidades);
    }

    // ---- Mis canjes: ver, imágenes, aceptar, rechazar, cancelar (Tarea 4) ----

    private ResponderOfertaDeCanjeHandler Responder(DateTimeOffset? ahora = null) =>
        new(_cuentas, _canjes, _auditoria, new NotificadorDeCanjes(_notificaciones, _destinatarios), new RelojFijo(ahora ?? Ahora));

    private CancelarMiCanjeHandler Cancelar() =>
        new(_cuentas, _canjes, _almacen, _auditoria, new NotificadorDeCanjes(_notificaciones, _destinatarios), new RelojFijo(Ahora));

    private SolicitudDeCanje SolicitudCotizada(DateOnly? plazo = null)
    {
        var solicitud = Existente(EstadosDeCanje.Nueva);
        solicitud.Ofertar(450_000m, "Con la pantalla original", plazo ?? new DateOnly(2026, 12, 22), Gestor, Ahora);
        return solicitud;
    }

    [Fact]
    public async Task Aceptar_la_oferta_vigente_avisa_y_audita()
    {
        var s = SolicitudCotizada(plazo: new DateOnly(2026, 12, 22));

        var r = await Responder().HandleAsync(new ResponderOfertaCommand(Uid, s.Id, 1, Acepta: true), ct);

        Assert.True(r.EsExitoso);
        Assert.Equal(EstadosDeCanje.Aceptada, r.Valor!.Estado);
        Assert.Equal("aceptada", r.Valor.OfertaVigente!.Respuesta);
        var registro = _auditoria.Registros.Last();
        Assert.Equal((AccionesAuditadas.OfertaAceptada, EntidadesAuditadas.Canje, s.Id), (registro.Accion, registro.Entidad, registro.EntidadId));
        Assert.Contains(registro.Cambios, c => c.Campo == "estado" && c.Anterior == "cotizada" && c.Nuevo == "aceptada");
        var aviso = Assert.Single(_notificaciones.Notificaciones);
        Assert.Equal(("Aceptaron la oferta del canje " + s.Numero, Gestor), (aviso.Titulo, aviso.UsuarioId));
        Assert.Contains(s.Id, _canjes.SolicitudesBloqueadas);
        Assert.Equal((1, 1), (_canjes.Transacciones, _canjes.Guardados));
    }

    [Fact]
    public async Task Aceptar_con_otra_oferta_responde_oferta_desactualizada_y_no_cambia_nada()
    {
        var s = SolicitudCotizada();
        s.Rechazar(1, Ahora);
        s.Ofertar(500_000m, null, new DateOnly(2026, 12, 22), null, Ahora);

        var r = await Responder().HandleAsync(new ResponderOfertaCommand(Uid, s.Id, 1, true), ct);

        AssertError(r, TipoError.Conflicto, CanjesErrores.OfertaDesactualizada);
        Assert.Equal(EstadosDeCanje.Cotizada, s.Estado);
        Assert.Empty(_auditoria.Registros);
        Assert.Empty(_notificaciones.Notificaciones);
        Assert.Equal(0, _canjes.Guardados);
    }

    [Fact]
    public async Task Aceptar_con_el_plazo_finalizado_responde_plazo_finalizado()
    {
        var s = SolicitudCotizada(plazo: new DateOnly(2026, 12, 22));

        var r = await Responder(new DateTimeOffset(2026, 12, 23, 12, 0, 0, TimeSpan.Zero))
            .HandleAsync(new ResponderOfertaCommand(Uid, s.Id, 1, true), ct);

        AssertError(r, TipoError.Conflicto, CanjesErrores.PlazoFinalizado);
        Assert.Equal(EstadosDeCanje.Cotizada, s.Estado);
    }

    [Fact]
    public async Task Aceptar_el_ultimo_dia_del_plazo_antes_de_la_medianoche_de_Argentina_se_permite()
    {
        var s = SolicitudCotizada(plazo: new DateOnly(2026, 12, 22));

        // 02:59 UTC del 23 = 23:59 del 22 en Argentina.
        var r = await Responder(new DateTimeOffset(2026, 12, 23, 2, 59, 0, TimeSpan.Zero))
            .HandleAsync(new ResponderOfertaCommand(Uid, s.Id, 1, true), ct);

        Assert.True(r.EsExitoso);
        Assert.Equal(EstadosDeCanje.Aceptada, s.Estado);
    }

    [Fact]
    public async Task Rechazar_con_el_plazo_finalizado_se_permite()
    {
        var s = SolicitudCotizada(plazo: new DateOnly(2026, 12, 22));

        var r = await Responder(new DateTimeOffset(2026, 12, 23, 12, 0, 0, TimeSpan.Zero))
            .HandleAsync(new ResponderOfertaCommand(Uid, s.Id, 1, false), ct);

        Assert.True(r.EsExitoso);
        Assert.Equal(EstadosDeCanje.Rechazada, r.Valor!.Estado);
        Assert.Equal(AccionesAuditadas.OfertaRechazada, _auditoria.Registros.Single().Accion);
        Assert.Equal("Rechazaron la oferta del canje " + s.Numero, _notificaciones.Notificaciones.Single().Titulo);
    }

    [Fact]
    public async Task Responder_sin_oferta_numero_responde_oferta_desactualizada()
    {
        var s = SolicitudCotizada();

        var r = await Responder().HandleAsync(new ResponderOfertaCommand(Uid, s.Id, null, true), ct);

        AssertError(r, TipoError.Conflicto, CanjesErrores.OfertaDesactualizada);
    }

    [Fact]
    public async Task Responder_una_nueva_responde_transicion_invalida()
    {
        var s = Existente(EstadosDeCanje.Nueva);

        var r = await Responder().HandleAsync(new ResponderOfertaCommand(Uid, s.Id, 1, false), ct);

        AssertError(r, TipoError.Conflicto, CanjesErrores.TransicionInvalida);
    }

    [Fact]
    public async Task Cancelar_una_aceptada_responde_transicion_invalida()
    {
        var s = SolicitudCotizada();
        s.Aceptar(1, Ahora);

        var r = await Cancelar().HandleAsync(Uid, s.Id, ct);

        AssertError(r, TipoError.Conflicto, CanjesErrores.TransicionInvalida);
        Assert.Equal(EstadosDeCanje.Aceptada, s.Estado);
        Assert.Empty(_auditoria.Registros);
    }

    [Fact]
    public async Task Cancelar_una_nueva_avisa_canje_respondido()
    {
        var s = Existente(EstadosDeCanje.Nueva);

        var r = await Cancelar().HandleAsync(Uid, s.Id, ct);

        Assert.True(r.EsExitoso);
        Assert.Equal((EstadosDeCanje.Cancelada, Ahora), (r.Valor!.Estado, r.Valor.CanceladaEn));
        Assert.Equal(AccionesAuditadas.Cancelado, _auditoria.Registros.Single().Accion);
        var aviso = Assert.Single(_notificaciones.Notificaciones);
        Assert.Equal((TiposDeNotificacion.CanjeRespondido, "Cancelaron el canje " + s.Numero), (aviso.Tipo, aviso.Titulo));
        Assert.Contains(s.Id, _canjes.SolicitudesBloqueadas);
    }

    [Fact]
    public async Task Un_canje_ajeno_es_canje_inexistente()
    {
        var propia = await Handler().HandleAsync(Comando(fotos: 1), ct);
        var s = _canjes.Solicitudes.Single(x => x.Id == propia.Valor!.Id);
        var imagen = s.Imagenes[0];
        NuevaCuenta("uid-otro", "3498 99-9999");

        AssertError(await new ObtenerMiCanjeHandler(_cuentas, _canjes, new RelojFijo(Ahora)).HandleAsync("uid-otro", s.Id, ct),
            TipoError.NoEncontrado, CanjesErrores.CanjeInexistente);
        AssertError(await Responder().HandleAsync(new ResponderOfertaCommand("uid-otro", s.Id, 1, true), ct),
            TipoError.NoEncontrado, CanjesErrores.CanjeInexistente);
        AssertError(await Cancelar().HandleAsync("uid-otro", s.Id, ct),
            TipoError.NoEncontrado, CanjesErrores.CanjeInexistente);
        AssertError(await new ObtenerImagenDeMiCanjeHandler(_cuentas, _canjes, _almacen).HandleAsync("uid-otro", s.Id, imagen.Id, ct),
            TipoError.NoEncontrado, CanjesErrores.ImagenInexistente);
        Assert.Equal(EstadosDeCanje.Nueva, s.Estado);
    }

    [Fact]
    public async Task El_dueno_ve_su_canje_y_sus_imagenes()
    {
        var creada = await Handler().HandleAsync(Comando(fotos: 1), ct);
        var s = _canjes.Solicitudes.Single(x => x.Id == creada.Valor!.Id);

        var ficha = await new ObtenerMiCanjeHandler(_cuentas, _canjes, new RelojFijo(Ahora)).HandleAsync(Uid, s.Id, ct);
        var imagenes = new ObtenerImagenDeMiCanjeHandler(_cuentas, _canjes, _almacen);
        var archivo = await imagenes.HandleAsync(Uid, s.Id, s.Imagenes[1].Id, ct);

        Assert.Equal(("356938035643809", 2), (ficha.Valor!.Imei, ficha.Valor.Imagenes.Count));
        Assert.True(archivo.EsExitoso);
        Assert.Equal("image/jpeg", archivo.Valor!.TipoContenido);
        using var copia = new MemoryStream();
        await archivo.Valor.Contenido.CopyToAsync(copia, ct);
        Assert.Equal(Jpeg, copia.ToArray());
        AssertError(await imagenes.HandleAsync(Uid, s.Id, Guid.NewGuid(), ct), TipoError.NoEncontrado, CanjesErrores.ImagenInexistente);
        AssertError(await imagenes.HandleAsync(Uid, Guid.NewGuid(), s.Imagenes[0].Id, ct), TipoError.NoEncontrado, CanjesErrores.ImagenInexistente);
    }

    [Fact]
    public async Task Sin_cuenta_de_cliente_responde_cuenta_inexistente()
    {
        var s = Existente(EstadosDeCanje.Nueva);

        var lista = await new ListarMisCanjesHandler(_cuentas, _canjes, new RelojFijo(Ahora)).HandleAsync("uid-nadie", new PageRequest(), ct);
        var cancelar = await Cancelar().HandleAsync("uid-nadie", s.Id, ct);

        Assert.Equal("cuenta_inexistente", lista.Error!.Codigo);
        Assert.Equal("cuenta_inexistente", cancelar.Error!.Codigo);
    }

    [Fact]
    public async Task Mis_canjes_lista_solo_los_de_la_cuenta_del_mas_nuevo_al_mas_viejo()
    {
        var otra = NuevaCuenta("uid-otro", "3498 99-9999");
        SolicitudDeCanje Crear(CuentaCliente cuenta, int horas)
        {
            var s = SolicitudDeCanje.Crear(
                LocalId,
                _canjes.Solicitudes.Count + 1,
                cuenta,
                new DatosDeCanje("iphone_13", "128 GB", 80, ImeiValido, true, null),
                [],
                null,
                Ahora.AddHours(-horas));
            _canjes.Solicitudes.Add(s);
            return s;
        }

        var vieja = Crear(_cuenta, 30);
        var nueva = Crear(_cuenta, 1);
        Crear(otra, 2);
        var cotizada = Crear(_cuenta, 10);
        cotizada.Ofertar(300_000m, null, new DateOnly(2026, 12, 19).AddDays(1), Gestor, Ahora.AddDays(-1));

        var r = await new ListarMisCanjesHandler(_cuentas, _canjes, new RelojFijo(Ahora.AddDays(2)))
            .HandleAsync(Uid, new PageRequest(1, 20), ct);

        Assert.True(r.EsExitoso);
        Assert.Equal([nueva.Id, cotizada.Id, vieja.Id], r.Valor!.Items.Select(i => i.Id));
        Assert.Equal(3, r.Valor.TotalCount);
        Assert.True(r.Valor.Items[1].PlazoFinalizado);
        Assert.Equal(300_000m, r.Valor.Items[1].OfertaVigente!.Monto);
    }
}
