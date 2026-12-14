using System.Text.Json;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Portal;
using PuntoIOS.Application.Features.Portal.ConsultarPortal;
using PuntoIOS.Application.Features.Portal.Puertos;
using PuntoIOS.Application.Features.Portal.ResponderPresupuesto;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Clientes;
using PuntoIOS.Domain.Reparaciones;
using PuntoIOS.Infrastructure.Portal;
using PuntoIOS.UnitTests.Accesorios;
using PuntoIOS.UnitTests.Clientes;
using PuntoIOS.UnitTests.Identidad;
using PuntoIOS.UnitTests.Notificaciones;
using PuntoIOS.UnitTests.Reparaciones;

namespace PuntoIOS.UnitTests.Portal;

public class ResponderPresupuestoPortalHandlerTests
{
    private const string Ip = "203.0.113.7";

    private static readonly DateTimeOffset Ahora = new(2026, 11, 13, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid LocalId = Guid.NewGuid();
    private static readonly JsonSerializerOptions OpcionesJson = new(JsonSerializerDefaults.Web);

    private readonly ClienteRepoEnMemoria _clientes = new();
    private readonly DispositivoRepoEnMemoria _dispositivos = new();
    private readonly OrdenRepoEnMemoria _ordenes = new();
    private readonly AuditoriaRepoEnMemoria _auditoria = new();
    private readonly BitacoraEnMemoria _bitacora = new();
    private readonly RelojFijo _reloj = new(Ahora);
    private readonly ControlDeIntentosEnMemoria _control;
    private readonly Cliente _ana;
    private readonly string _codigo;

    public ResponderPresupuestoPortalHandlerTests()
    {
        // Cupos altos (los cupos tienen sus propias pruebas); el bloqueo queda con el umbral por defecto (3 inválidos).
        _control = new ControlDeIntentosEnMemoria(
            new PortalOptions { ConsultasPorMinutoPorIp = 1000, ConsultasPorMinutoPorCodigo = 1000 }, _reloj);
        _ana = Cliente.Registrar(LocalId, "Ana", "Pérez", "3498 111111", "ana@x.com", "San Martín 123", null, null, Ahora);
        _clientes.Clientes.Add(_ana);
        _codigo = AsignarCodigo(_ana);
    }

    private static string AsignarCodigo(Cliente cliente)
    {
        var codigo = CodigoSeguimiento.Generar();
        cliente.AsignarCodigoSeguimiento(CodigoSeguimiento.Huella(codigo), "cifrado", Ahora);
        return codigo;
    }

    /// <summary>El número de orden lo asigna la base al guardar; en memoria se fija por reflexión (el setter es privado).</summary>
    private static void AsignarNumero(OrdenReparacion orden, long numero) =>
        typeof(OrdenReparacion).GetProperty(nameof(OrdenReparacion.Numero))!.SetValue(orden, numero);

    private ResponderPresupuestoPortalHandler Crear(IControlDeIntentosDelPortal? control = null) =>
        new(control ?? _control, _bitacora, _clientes, _dispositivos, _ordenes, new ProductoRepoEnMemoria(), _auditoria, _reloj,
            Notificadores.SinDestinatarios(_clientes, _dispositivos));

    private Task<Resultado<PortalDto>> ResponderAsync(
        string? codigo, long? numeroOrden, int? version, bool? aprobado, string ip = Ip, IControlDeIntentosDelPortal? control = null) =>
        Crear(control).HandleAsync(new ResponderPresupuestoPortalCommand(codigo, numeroOrden, version, aprobado, ip), default);

    private Task<Resultado<PortalDto>> ConsultarAsync(string? codigo, string ip = Ip, IControlDeIntentosDelPortal? control = null) =>
        new ConsultarPortalHandler(control ?? _control, _bitacora, _clientes, _dispositivos, _ordenes, _reloj)
            .HandleAsync(new ConsultarPortalCommand(codigo, ip), default);

    /// <summary>Orden del cliente con ese número, llevada por la máquina de estados hasta <paramref name="hasta"/>.</summary>
    private OrdenReparacion Orden(Cliente cliente, long numero, string hasta)
    {
        var equipo = Dispositivo.Registrar(LocalId, cliente.Id, "Apple", "iPhone 13", "128 GB", "Negro", null, null, null, Ahora);
        _dispositivos.Dispositivos.Add(equipo);
        var orden = OrdenReparacion.Recibir(
            LocalId, cliente.Id, equipo.Id, "Pantalla rota", [TiposDeReparacion.Pantalla], null, null, null, null, null, null,
            Ahora.AddDays(-1));
        AsignarNumero(orden, numero);
        OrdenesDePrueba.En(orden, hasta, Ahora.AddDays(-1));
        _ordenes.Ordenes.Add(orden);
        return orden;
    }

    private VersionDePresupuesto Presupuesto(OrdenReparacion orden, int numero, decimal monto = 15000m, bool enviada = true)
    {
        var version = VersionDePresupuesto.Crear(
            LocalId, orden.Id, numero, [new ItemDePresupuesto("Pantalla OLED", TiposDeItemPresupuesto.Repuesto, monto)],
            Guid.NewGuid(), Ahora.AddHours(-2));
        if (enviada)
        {
            version.Enviar(null, Ahora.AddHours(-2));
        }

        _ordenes.VersionesPresupuesto.Add(version);
        return version;
    }

    /// <summary>Orden 7 de Ana esperando aprobación, con la versión 1 de su presupuesto sin responder.</summary>
    private (OrdenReparacion Orden, VersionDePresupuesto Version) EsperandoAprobacion(long numero = 7)
    {
        var orden = Orden(_ana, numero, EstadosDeReparacion.EsperandoAprobacion);
        return (orden, Presupuesto(orden, 1));
    }

    private static void AssertError(Resultado<PortalDto> resultado, TipoError tipo, string codigo)
    {
        Assert.False(resultado.EsExitoso);
        Assert.Equal(tipo, resultado.Error!.Tipo);
        Assert.Equal(codigo, resultado.Error.Codigo);
    }

    private static string Json(PortalDto portal) => JsonSerializer.Serialize(portal, OpcionesJson);

    /// <summary>Todos los nombres de propiedad que aparecen en el JSON, a cualquier profundidad.</summary>
    private static HashSet<string> NombresDePropiedades(string json)
    {
        var nombres = new HashSet<string>(StringComparer.Ordinal);
        void Recorrer(JsonElement elemento)
        {
            switch (elemento.ValueKind)
            {
                case JsonValueKind.Object:
                    foreach (var propiedad in elemento.EnumerateObject())
                    {
                        nombres.Add(propiedad.Name);
                        Recorrer(propiedad.Value);
                    }

                    break;
                case JsonValueKind.Array:
                    foreach (var item in elemento.EnumerateArray())
                    {
                        Recorrer(item);
                    }

                    break;
            }
        }

        using var documento = JsonDocument.Parse(json);
        Recorrer(documento.RootElement);
        return nombres;
    }

    [Fact]
    public async Task Aprobar_registra_la_respuesta_con_la_hora_del_servidor_sin_usuario_y_dos_auditorias_del_canal_portal()
    {
        var (orden, version) = EsperandoAprobacion();

        var resultado = await ResponderAsync(_codigo, 7, 1, true);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(EstadosDeReparacion.Aprobado, orden.Estado);
        Assert.True(version.RespuestaAprobada);
        Assert.Equal(Ahora, version.RespondidoEn);
        Assert.Null(version.RespondidoPorUsuarioId);
        Assert.Equal(1, _ordenes.Guardados);
        Assert.Equal(1, _ordenes.EjecucionesBloqueadas);

        Assert.Equal(2, _auditoria.Registros.Count);
        Assert.All(_auditoria.Registros, r =>
        {
            Assert.Null(r.UsuarioId);
            Assert.Equal(Ahora, r.Fecha);
            Assert.Equal(LocalId, r.LocalId);
            Assert.Equal(EntidadesAuditadas.Reparacion, r.Entidad);
            Assert.Equal(orden.Id, r.EntidadId);
        });
        var respondido = Assert.Single(_auditoria.Registros, r => r.Accion == AccionesAuditadas.PresupuestoRespondido);
        Assert.Equal(
            new[]
            {
                new CambioDeCampo("version_presupuesto", null, "1"),
                new CambioDeCampo("respuesta", null, "aprobado"),
                new CambioDeCampo("canal", null, "portal"),
            },
            respondido.Cambios);
        var estado = Assert.Single(_auditoria.Registros, r => r.Accion == AccionesAuditadas.EstadoCambiado);
        Assert.Equal(new[] { new CambioDeCampo("estado", "esperando_aprobacion", "aprobado") }, estado.Cambios);

        // Devuelve el portal ya con la respuesta aplicada.
        var reparacion = Assert.Single(resultado.Valor!.Reparaciones);
        Assert.Equal(7, reparacion.Numero);
        Assert.Equal(EstadosDeReparacion.Aprobado, reparacion.Estado);
        Assert.Equal(EstadosDePresupuestoPortal.Aprobado, reparacion.Presupuesto!.Estado);
        Assert.Equal(Ahora, reparacion.Presupuesto.RespondidoEn);

        var registro = Assert.Single(_bitacora.Respuestas);
        Assert.Equal(("aplicada", Ip, (MotivoDeRechazoDeRespuesta?)null, 7L, 1, true),
            (registro.Resultado, registro.Ip, registro.Motivo, registro.NumeroOrden!.Value, registro.Version!.Value, registro.Aprobado!.Value));
    }

    [Fact]
    public async Task Rechazar_pasa_la_orden_a_devolucion_sin_reparar_con_plazo_de_retiro()
    {
        var (orden, version) = EsperandoAprobacion();

        var resultado = await ResponderAsync(_codigo, 7, 1, false);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(EstadosDeReparacion.DevolucionSinReparar, orden.Estado);
        Assert.Equal(Ahora, orden.PlazoRetiroDesde);
        Assert.False(version.RespuestaAprobada);
        Assert.Equal(Ahora, version.RespondidoEn);
        Assert.Null(version.RespondidoPorUsuarioId);
        Assert.Equal(2, _auditoria.Registros.Count);
        Assert.Contains(
            new CambioDeCampo("respuesta", null, "rechazado"),
            Assert.Single(_auditoria.Registros, r => r.Accion == AccionesAuditadas.PresupuestoRespondido).Cambios);
        Assert.Contains(
            new CambioDeCampo("estado", "esperando_aprobacion", "devolucion_sin_reparar"),
            Assert.Single(_auditoria.Registros, r => r.Accion == AccionesAuditadas.EstadoCambiado).Cambios);
        Assert.Equal(EstadosDePresupuestoPortal.Rechazado, Assert.Single(resultado.Valor!.Reparaciones).Presupuesto!.Estado);
    }

    [Fact]
    public async Task La_misma_respuesta_dos_veces_es_idempotente_sin_escribir_ni_auditar_ni_cambiar_la_hora()
    {
        var (orden, version) = EsperandoAprobacion();
        var primera = await ResponderAsync(_codigo, 7, 1, true);
        _reloj.Ahora = Ahora.AddMinutes(5);

        var segunda = await ResponderAsync(_codigo, 7, 1, true);

        Assert.True(segunda.EsExitoso);
        Assert.Equal(1, _ordenes.Guardados);
        Assert.Equal(2, _auditoria.Registros.Count);
        Assert.Equal(Ahora, version.RespondidoEn);
        Assert.Equal(EstadosDeReparacion.Aprobado, orden.Estado);
        Assert.Equal(Json(primera.Valor!), Json(segunda.Valor!));
        Assert.Equal(new[] { "aplicada", "repetida" }, _bitacora.Respuestas.Select(r => r.Resultado));
    }

    [Fact]
    public async Task La_respuesta_contraria_a_una_ya_registrada_da_conflicto_y_no_cambia_nada()
    {
        var (orden, version) = EsperandoAprobacion();
        Assert.True((await ResponderAsync(_codigo, 7, 1, true)).EsExitoso);

        var contraria = await ResponderAsync(_codigo, 7, 1, false);

        AssertError(contraria, TipoError.Conflicto, "presupuesto_ya_respondido");
        Assert.True(version.RespuestaAprobada);
        Assert.Equal(EstadosDeReparacion.Aprobado, orden.Estado);
        Assert.Equal(1, _ordenes.Guardados);
        Assert.Equal(2, _auditoria.Registros.Count);
        Assert.Equal(MotivoDeRechazoDeRespuesta.PresupuestoYaRespondido, _bitacora.Respuestas[^1].Motivo);
    }

    [Fact]
    public async Task Es_idempotente_aunque_la_respuesta_la_haya_cargado_el_personal_y_la_orden_ya_haya_avanzado()
    {
        var (orden, version) = EsperandoAprobacion();
        var personalId = Guid.NewGuid();
        var respondidoEn = Ahora.AddHours(-1);
        version.RegistrarRespuesta(true, personalId, respondidoEn);
        orden.Ejecutar(AccionDeEstado.AprobarPresupuesto, respondidoEn);
        orden.Ejecutar(AccionDeEstado.Terminar, respondidoEn);

        var misma = await ResponderAsync(_codigo, 7, 1, true);
        var contraria = await ResponderAsync(_codigo, 7, 1, false);

        Assert.True(misma.EsExitoso);
        Assert.Equal(EstadosDeReparacion.ListoParaRetirar, Assert.Single(misma.Valor!.Reparaciones).Estado);
        AssertError(contraria, TipoError.Conflicto, "presupuesto_ya_respondido");
        Assert.Equal(EstadosDeReparacion.ListoParaRetirar, orden.Estado);
        Assert.Equal(personalId, version.RespondidoPorUsuarioId);
        Assert.Equal(respondidoEn, version.RespondidoEn);
        Assert.Equal(0, _ordenes.Guardados);
        Assert.Empty(_auditoria.Registros);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public async Task Responder_una_version_que_no_es_la_vigente_da_presupuesto_desactualizado(int versionEnviada)
    {
        var (orden, vieja) = EsperandoAprobacion();
        var vigente = Presupuesto(orden, 2, 9000m);

        var resultado = await ResponderAsync(_codigo, 7, versionEnviada, true);

        AssertError(resultado, TipoError.Conflicto, "presupuesto_desactualizado");
        Assert.Equal("El presupuesto cambió. Actualizá la página para ver el nuevo antes de responder.", resultado.Error!.Mensaje);
        Assert.Null(vieja.RespuestaAprobada);
        Assert.Null(vigente.RespuestaAprobada);
        Assert.Equal(EstadosDeReparacion.EsperandoAprobacion, orden.Estado);
        Assert.Empty(_auditoria.Registros);
        Assert.Equal(0, _ordenes.Guardados);

        // La vigente sí se puede responder.
        Assert.True((await ResponderAsync(_codigo, 7, 2, true)).EsExitoso);
        Assert.True(vigente.RespuestaAprobada);
    }

    [Fact]
    public async Task Responder_una_version_eliminada_da_presupuesto_desactualizado_y_la_anterior_queda_como_vigente()
    {
        var (orden, v1) = EsperandoAprobacion();
        var v2 = Presupuesto(orden, 2, 9000m);
        v2.Eliminar(Guid.NewGuid(), Ahora);

        var eliminada = await ResponderAsync(_codigo, 7, 2, true);

        AssertError(eliminada, TipoError.Conflicto, "presupuesto_desactualizado");
        Assert.Null(v2.RespuestaAprobada);
        Assert.Equal(0, _ordenes.Guardados);

        // El portal muestra la anterior (la vigente) y nada de la eliminada; esa sí se puede responder.
        var consulta = await ConsultarAsync(_codigo);
        Assert.Equal(1, Assert.Single(consulta.Valor!.Reparaciones).Presupuesto!.Numero);
        Assert.True((await ResponderAsync(_codigo, 7, 1, true)).EsExitoso);
        Assert.True(v1.RespuestaAprobada);
    }

    [Fact]
    public async Task Con_todas_las_versiones_eliminadas_responder_una_da_desactualizado_y_otro_numero_sin_presupuesto()
    {
        var (_, v1) = EsperandoAprobacion();
        v1.Eliminar(Guid.NewGuid(), Ahora);

        AssertError(await ResponderAsync(_codigo, 7, 1, true), TipoError.Conflicto, "presupuesto_desactualizado");
        AssertError(await ResponderAsync(_codigo, 7, 5, true), TipoError.Conflicto, "sin_presupuesto_vigente");
        Assert.Null(Assert.Single((await ConsultarAsync(_codigo)).Valor!.Reparaciones).Presupuesto);
        Assert.Equal(0, _ordenes.Guardados);
    }

    [Fact]
    public async Task Una_orden_de_otro_cliente_responde_exactamente_lo_mismo_que_una_inexistente_y_no_se_toca()
    {
        var beto = Cliente.Registrar(LocalId, "Beto", "Gómez", "3498 222222", null, null, null, null, Ahora);
        _clientes.Clientes.Add(beto);
        AsignarCodigo(beto);
        var deBeto = Orden(beto, 8, EstadosDeReparacion.EsperandoAprobacion);
        var versionDeBeto = Presupuesto(deBeto, 1);

        var ajena = await ResponderAsync(_codigo, 8, 1, true);
        var inexistente = await ResponderAsync(_codigo, 999, 1, true);

        AssertError(ajena, TipoError.NoEncontrado, "orden_inexistente");
        Assert.Equal(ajena.Error, inexistente.Error);
        Assert.Null(versionDeBeto.RespuestaAprobada);
        Assert.Equal(EstadosDeReparacion.EsperandoAprobacion, deBeto.Estado);
        Assert.Empty(_auditoria.Registros);
        Assert.Equal(0, _ordenes.EjecucionesBloqueadas);
        Assert.All(_bitacora.Respuestas, r => Assert.Equal(MotivoDeRechazoDeRespuesta.OrdenInexistente, r.Motivo));
    }

    [Fact]
    public async Task Orden_inexistente_no_suma_al_bloqueo_de_la_ip()
    {
        EsperandoAprobacion();

        for (var i = 0; i < 5; i++)
        {
            AssertError(await ResponderAsync(_codigo, 999, 1, true), TipoError.NoEncontrado, "orden_inexistente");
        }

        Assert.True((await ResponderAsync(_codigo, 7, 1, true)).EsExitoso);
    }

    [Fact]
    public async Task Sin_respuesta_previa_y_fuera_de_esperando_aprobacion_da_conflicto()
    {
        var orden = Orden(_ana, 7, EstadosDeReparacion.Diagnosticando);
        var version = Presupuesto(orden, 1);

        var resultado = await ResponderAsync(_codigo, 7, 1, true);

        AssertError(resultado, TipoError.Conflicto, "fuera_de_esperando_aprobacion");
        Assert.Null(version.RespuestaAprobada);
        Assert.Equal(EstadosDeReparacion.Diagnosticando, orden.Estado);
        Assert.Empty(_auditoria.Registros);
    }

    [Fact]
    public async Task Una_orden_sin_presupuesto_da_sin_presupuesto_vigente()
    {
        var orden = Orden(_ana, 7, EstadosDeReparacion.Diagnosticando);

        var resultado = await ResponderAsync(_codigo, 7, 1, true);

        AssertError(resultado, TipoError.Conflicto, "sin_presupuesto_vigente");
        Assert.Equal(EstadosDeReparacion.Diagnosticando, orden.Estado);
        Assert.Empty(_auditoria.Registros);
    }

    [Fact]
    public async Task Un_borrador_no_se_puede_responder_desde_el_portal_ni_se_revela()
    {
        var orden = Orden(_ana, 7, EstadosDeReparacion.EsperandoAprobacion);
        var borrador = Presupuesto(orden, 1, enviada: false);

        var resultado = await ResponderAsync(_codigo, 7, 1, true);

        // Mismo error que si no hubiera ningún presupuesto: el número de un borrador no existe para el cliente.
        AssertError(resultado, TipoError.Conflicto, "sin_presupuesto_vigente");
        Assert.Null(borrador.RespuestaAprobada);
        Assert.Equal(EstadosDeReparacion.EsperandoAprobacion, orden.Estado);
        Assert.Empty(_auditoria.Registros);
    }

    [Fact]
    public async Task Con_un_borrador_encima_el_cliente_sigue_respondiendo_la_enviada()
    {
        var (orden, enviada) = EsperandoAprobacion();
        var borrador = Presupuesto(orden, 2, enviada: false);

        var aBorrador = await ResponderAsync(_codigo, 7, 2, true);
        var aEnviada = await ResponderAsync(_codigo, 7, 1, true);

        AssertError(aBorrador, TipoError.Conflicto, "presupuesto_desactualizado");
        Assert.True(aEnviada.EsExitoso);
        Assert.True(enviada.RespuestaAprobada);
        Assert.Null(borrador.RespuestaAprobada);
        Assert.Equal(EstadosDeReparacion.Aprobado, orden.Estado);
        Assert.Equal(1, Assert.Single(aEnviada.Valor!.Reparaciones).Presupuesto!.Numero);
    }

    [Fact]
    public async Task Un_codigo_invalido_da_el_mismo_error_uniforme_que_la_consulta_y_suma_al_bloqueo()
    {
        EsperandoAprobacion();
        var consulta = await ConsultarAsync(CodigoSeguimiento.Generar(), "198.51.100.9");

        var formato = await ResponderAsync("esto-no-es-un-codigo", 7, 1, true);
        var inexistente = await ResponderAsync(CodigoSeguimiento.Generar(), 7, 1, true);
        var enorme = await ResponderAsync(new string('A', 10_000), 7, 1, true);

        foreach (var resultado in new[] { formato, inexistente, enorme })
        {
            AssertError(resultado, TipoError.NoEncontrado, "codigo_invalido");
            Assert.Equal(consulta.Error, resultado.Error);
        }

        // Tres inválidos: la IP queda bloqueada aunque ahora traiga todo correcto.
        var bloqueada = await ResponderAsync(_codigo, 7, 1, true);
        AssertError(bloqueada, TipoError.DemasiadasSolicitudes, "demasiados_intentos");
        Assert.Empty(_auditoria.Registros);
        Assert.Equal(
            new MotivoDeRechazoDeRespuesta?[]
            {
                MotivoDeRechazoDeRespuesta.CodigoConFormatoInvalido, MotivoDeRechazoDeRespuesta.CodigoInexistente,
                MotivoDeRechazoDeRespuesta.CodigoConFormatoInvalido, MotivoDeRechazoDeRespuesta.Bloqueado,
            },
            _bitacora.Respuestas.Select(r => r.Motivo));
    }

    [Fact]
    public async Task Una_ip_bloqueada_recibe_429_aunque_todo_lo_demas_sea_correcto_y_no_se_escribe_nada()
    {
        var (orden, version) = EsperandoAprobacion();
        for (var i = 0; i < 3; i++)
        {
            await ConsultarAsync(CodigoSeguimiento.Generar());
        }

        var resultado = await ResponderAsync(_codigo, 7, 1, true);

        AssertError(resultado, TipoError.DemasiadasSolicitudes, "demasiados_intentos");
        Assert.Equal(60, resultado.Error!.Datos![Error.ClaveReintentarEnSegundos]);
        Assert.Null(version.RespuestaAprobada);
        Assert.Equal(EstadosDeReparacion.EsperandoAprobacion, orden.Estado);
        Assert.Equal(0, _ordenes.EjecucionesBloqueadas);
        Assert.Equal(MotivoDeRechazoDeRespuesta.Bloqueado, Assert.Single(_bitacora.Respuestas).Motivo);

        // Aun con datos inválidos, primero va el control de la IP.
        AssertError(await ResponderAsync(_codigo, 0, null, null), TipoError.DemasiadasSolicitudes, "demasiados_intentos");
    }

    [Fact]
    public async Task Las_respuestas_comparten_el_cupo_del_codigo_con_las_consultas()
    {
        EsperandoAprobacion();
        var control = new ControlDeIntentosEnMemoria(
            new PortalOptions { ConsultasPorMinutoPorIp = 1000, ConsultasPorMinutoPorCodigo = 1 }, _reloj);
        Assert.True((await ConsultarAsync(_codigo, "10.0.0.1", control)).EsExitoso);

        var resultado = await ResponderAsync(_codigo, 7, 1, true, "10.0.0.2", control);

        AssertError(resultado, TipoError.DemasiadasSolicitudes, "demasiados_intentos");
        Assert.Empty(_auditoria.Registros);
        Assert.Equal(MotivoDeRechazoDeRespuesta.Cupo, Assert.Single(_bitacora.Respuestas).Motivo);
    }

    [Theory]
    [InlineData(null, 1, true)]
    [InlineData(0L, 1, true)]
    [InlineData(-5L, 1, true)]
    [InlineData(7L, null, true)]
    [InlineData(7L, 0, true)]
    [InlineData(7L, 1, null)]
    public async Task Datos_faltantes_o_menores_a_1_dan_solicitud_invalida_y_no_suman_al_bloqueo(
        long? numeroOrden, int? version, bool? aprobado)
    {
        EsperandoAprobacion();

        for (var i = 0; i < 4; i++)
        {
            var resultado = await ResponderAsync(_codigo, numeroOrden, version, aprobado);
            AssertError(resultado, TipoError.Validacion, "solicitud_invalida");
        }

        // Ni siquiera con un código inválido: los datos se validan antes de mirar el código.
        AssertError(await ResponderAsync("mal", numeroOrden, version, aprobado), TipoError.Validacion, "solicitud_invalida");

        Assert.Empty(_auditoria.Registros);
        Assert.True((await ResponderAsync(_codigo, 7, 1, true)).EsExitoso);
    }

    [Fact]
    public async Task Devuelve_exactamente_lo_mismo_que_la_consulta_y_ningun_dato_privado()
    {
        var tecnicoId = Guid.NewGuid();
        var creadorId = Guid.NewGuid();
        var marta = Cliente.Registrar(
            LocalId, "Marta", "ApellidoMarcador", "3498 778899", "correo.marcador@x.com", "DireccionMarcador",
            "ObservacionClienteMarcador", creadorId, Ahora);
        _clientes.Clientes.Add(marta);
        var codigo = AsignarCodigo(marta);
        var equipo = Dispositivo.Registrar(
            LocalId, marta.Id, "Apple", "iPhone 15", null, null, "SERIEMARCA7Q9Z", "ObservacionEquipoMarcador", creadorId, Ahora);
        _dispositivos.Dispositivos.Add(equipo);
        var orden = OrdenReparacion.Recibir(
            LocalId, marta.Id, equipo.Id, "No carga", [TiposDeReparacion.ConectorDeCarga], null, tecnicoId, null,
            TiposDeDesbloqueo.Pin, "DesbloqueoCifradoMarcador", creadorId, Ahora,
            new ChecklistIngreso([new ItemChecklist(ItemsDeChecklist.Enciende, true)], 87, "NotasChecklistMarcador"));
        AsignarNumero(orden, 31);
        orden.ActualizarDatosTecnicos(
            "PruebasMarcador", "DiagnosticoMarcador", "MedicionesMarcador", ["ComponenteMarcador"], "TrabajoMarcador",
            "NotasInternasMarcador");
        OrdenesDePrueba.En(orden, EstadosDeReparacion.EsperandoAprobacion, Ahora);

        _ordenes.Ordenes.Add(orden);
        var version = VersionDePresupuesto.Crear(
            LocalId, orden.Id, 1, [new ItemDePresupuesto("Conector", TiposDeItemPresupuesto.Repuesto, 8000m)], creadorId, Ahora);
        version.Enviar(creadorId, Ahora);
        _ordenes.VersionesPresupuesto.Add(version);

        var respuesta = await ResponderAsync(codigo, 31, 1, true);
        var consulta = await ConsultarAsync(codigo);

        Assert.True(respuesta.EsExitoso);
        var json = Json(respuesta.Valor!);
        Assert.Equal(Json(consulta.Valor!), json);

        string[] marcadores =
        [
            "3498 778899", "778899", "correo.marcador", "DireccionMarcador", "ObservacionClienteMarcador",
            "ObservacionEquipoMarcador", "SERIEMARCA7Q9Z", "SERIEMARCA", "DesbloqueoCifradoMarcador", "NotasChecklistMarcador",
            "PruebasMarcador", "DiagnosticoMarcador", "MedicionesMarcador", "ComponenteMarcador", "TrabajoMarcador",
            "NotasInternasMarcador", "portal", codigo, CodigoSeguimiento.Huella(codigo),
            marta.Id.ToString(), orden.Id.ToString(), equipo.Id.ToString(), version.Id.ToString(),
            tecnicoId.ToString(), creadorId.ToString(),
        ];
        foreach (var marcador in marcadores)
        {
            Assert.DoesNotContain(marcador, json, StringComparison.OrdinalIgnoreCase);
        }

        var permitidos = new HashSet<string>(StringComparer.Ordinal)
        {
            "nombre", "apellido", "equipos", "reparaciones", "marca", "modelo", "almacenamiento", "color", "imeiUltimosDigitos",
            "numero", "estado", "activa", "equipo", "problemaInformado", "tiposReparacion", "otroTipoDescripcion",
            "fechaEstimadaEntrega", "ingresoEn", "entregadoEn", "presupuesto", "items", "total", "respondidoEn",
            "descripcion", "tipo", "monto", "plazoRetiroHasta", "plazoVencido", "motivoDevolucion", "informeNoRealizado",
        };
        Assert.Subset(permitidos, NombresDePropiedades(json));
        // El apellido del propio cliente es público en su portal: el mensaje de WhatsApp lo necesita (S23.3).
        Assert.Equal("ApellidoMarcador", respuesta.Valor!.Apellido);
        Assert.Equal(EstadosDePresupuestoPortal.Aprobado, Assert.Single(respuesta.Valor.Reparaciones).Presupuesto!.Estado);
    }

    [Fact]
    public async Task La_bitacora_nunca_recibe_el_codigo_ni_la_huella_completa()
    {
        EsperandoAprobacion();
        var huella = CodigoSeguimiento.Huella(_codigo);

        await ResponderAsync(_codigo, 7, 1, true);
        await ResponderAsync(_codigo, 7, 1, true);
        await ResponderAsync(_codigo, 7, 1, false);
        await ResponderAsync(_codigo, 999, 1, true);
        await ResponderAsync(CodigoSeguimiento.Formatear(_codigo).ToLowerInvariant(), 7, 1, true);

        Assert.Equal(5, _bitacora.Respuestas.Count);
        foreach (var registro in _bitacora.Respuestas)
        {
            var texto = registro.ToString();
            Assert.DoesNotContain(_codigo, texto, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(CodigoSeguimiento.Formatear(_codigo), texto, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(huella, texto, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(huella[..8], registro.PrefijoDeHuella);
        }

        Assert.Equal(new[] { "aplicada", "repetida", "rechazada", "rechazada", "repetida" }, _bitacora.Respuestas.Select(r => r.Resultado));
    }
}
