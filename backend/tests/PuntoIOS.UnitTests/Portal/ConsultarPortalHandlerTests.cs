using System.Text.Json;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Portal;
using PuntoIOS.Application.Features.Portal.ConsultarPortal;
using PuntoIOS.Application.Features.Portal.Puertos;
using PuntoIOS.Domain.Clientes;
using PuntoIOS.Domain.Reparaciones;
using PuntoIOS.Infrastructure.Portal;
using PuntoIOS.UnitTests.Clientes;
using PuntoIOS.UnitTests.Identidad;
using PuntoIOS.UnitTests.Reparaciones;

namespace PuntoIOS.UnitTests.Portal;

/// <summary>Bitácora en memoria: guarda solo lo que el puerto recibe (IP, motivo, prefijo de huella).</summary>
internal sealed class BitacoraEnMemoria : IBitacoraDelPortal
{
    public List<(string Ip, MotivoDeRechazo Motivo)> Rechazos { get; } = [];

    public List<(string Ip, string PrefijoDeHuella)> Validas { get; } = [];

    public void ConsultaRechazada(string ip, MotivoDeRechazo motivo) => Rechazos.Add((ip, motivo));

    public void ConsultaValida(string ip, string prefijoDeHuella) => Validas.Add((ip, prefijoDeHuella));

    /// <summary>Respuestas al presupuesto: resultado ("aplicada", "repetida" o "rechazada") y todo lo que recibió el puerto.</summary>
    public List<(string Resultado, string Ip, MotivoDeRechazoDeRespuesta? Motivo, string? PrefijoDeHuella, long? NumeroOrden, int? Version, bool? Aprobado)>
        Respuestas { get; } = [];

    public void RespuestaAplicada(string ip, string prefijoDeHuella, long numeroOrden, int versionPresupuesto, bool aprobado) =>
        Respuestas.Add(("aplicada", ip, null, prefijoDeHuella, numeroOrden, versionPresupuesto, aprobado));

    public void RespuestaRepetida(string ip, string prefijoDeHuella, long numeroOrden, int versionPresupuesto, bool aprobado) =>
        Respuestas.Add(("repetida", ip, null, prefijoDeHuella, numeroOrden, versionPresupuesto, aprobado));

    public void RespuestaRechazada(
        string ip, MotivoDeRechazoDeRespuesta motivo, string? prefijoDeHuella, long? numeroOrden, int? versionPresupuesto) =>
        Respuestas.Add(("rechazada", ip, motivo, prefijoDeHuella, numeroOrden, versionPresupuesto, null));
}

public class ConsultarPortalHandlerTests
{
    private const string Ip = "203.0.113.7";
    private const string MensajeInvalido = "El código no es válido o ya no está vigente.";

    private static readonly DateTimeOffset Ahora = new(2026, 11, 12, 15, 30, 0, TimeSpan.Zero);
    private static readonly Guid LocalId = Guid.NewGuid();
    private static readonly JsonSerializerOptions OpcionesJson = new(JsonSerializerDefaults.Web);

    private readonly ClienteRepoEnMemoria _clientes = new();
    private readonly DispositivoRepoEnMemoria _dispositivos = new();
    private readonly OrdenRepoEnMemoria _ordenes = new();
    private readonly BitacoraEnMemoria _bitacora = new();
    private readonly RelojFijo _reloj = new(Ahora);
    private readonly ControlDeIntentosEnMemoria _control;
    private readonly Cliente _ana;
    private readonly string _codigo;

    public ConsultarPortalHandlerTests()
    {
        // Cupos altos: acá se prueba el caso de uso; los cupos tienen sus propias pruebas (ControlDeIntentosTests).
        // El bloqueo queda con el umbral por defecto (3 inválidos).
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

    private ConsultarPortalHandler Crear(IControlDeIntentosDelPortal? control = null, TimeProvider? reloj = null) =>
        new(control ?? _control, _bitacora, _clientes, _dispositivos, _ordenes, reloj ?? _reloj);

    private Task<Resultado<PortalDto>> ConsultarAsync(
        string? codigo, string ip = Ip, IControlDeIntentosDelPortal? control = null, TimeProvider? reloj = null) =>
        Crear(control, reloj).HandleAsync(new ConsultarPortalCommand(codigo, ip), default);

    private Dispositivo Equipo(Cliente cliente, string marca = "Apple", string modelo = "iPhone 13", string? imei = null)
    {
        var equipo = Dispositivo.Registrar(LocalId, cliente.Id, marca, modelo, "128 GB", "Negro", imei, null, null, Ahora);
        _dispositivos.Dispositivos.Add(equipo);
        return equipo;
    }

    private OrdenReparacion Orden(
        Cliente cliente, Dispositivo equipo, string problema, DateTimeOffset ingreso, string estado = EstadosDeReparacion.Recibido)
    {
        var orden = OrdenReparacion.Recibir(
            LocalId, cliente.Id, equipo.Id, problema, [TiposDeReparacion.Pantalla], null, null, null, null, null, null, ingreso);
        OrdenesDePrueba.En(orden, estado, ingreso);
        _ordenes.Ordenes.Add(orden);
        return orden;
    }

    private VersionDePresupuesto Presupuesto(OrdenReparacion orden, int numero, string descripcion, decimal monto, bool enviada = true)
    {
        var version = VersionDePresupuesto.Crear(
            LocalId, orden.Id, numero, [new ItemDePresupuesto(descripcion, TiposDeItemPresupuesto.Repuesto, monto)], Guid.NewGuid(), Ahora);
        if (enviada)
        {
            version.Enviar(null, Ahora);
        }

        _ordenes.VersionesPresupuesto.Add(version);
        return version;
    }

    private static void AssertCodigoInvalido(Resultado<PortalDto> resultado)
    {
        Assert.False(resultado.EsExitoso);
        Assert.Equal(TipoError.NoEncontrado, resultado.Error!.Tipo);
        Assert.Equal(ConsultarPortalHandler.CodigoInvalido, resultado.Error.Codigo);
        Assert.Equal("codigo_invalido", resultado.Error.Codigo);
        Assert.Equal(MensajeInvalido, resultado.Error.Mensaje);
        Assert.Null(resultado.Error.Datos);
    }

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
    public async Task Formato_invalido_codigo_inexistente_y_codigo_viejo_devuelven_exactamente_el_mismo_error()
    {
        var viejo = _codigo;
        var nuevo = AsignarCodigo(_ana); // regenerado: el anterior deja de valer
        var inexistente = CodigoSeguimiento.Generar();

        var formato = await ConsultarAsync("esto-no-es-un-codigo");
        var noExiste = await ConsultarAsync(inexistente);
        var regenerado = await ConsultarAsync(viejo);

        AssertCodigoInvalido(formato);
        AssertCodigoInvalido(noExiste);
        AssertCodigoInvalido(regenerado);
        Assert.Equal(formato.Error, noExiste.Error);
        Assert.Equal(formato.Error, regenerado.Error);

        // El motivo real solo queda en la bitácora.
        Assert.Equal(
            new[] { MotivoDeRechazo.Formato, MotivoDeRechazo.Inexistente, MotivoDeRechazo.Inexistente },
            _bitacora.Rechazos.Select(r => r.Motivo));
        Assert.All(_bitacora.Rechazos, r => Assert.Equal(Ip, r.Ip));
        Assert.Empty(_bitacora.Validas);

        // El código nuevo sí funciona (desde otra IP: la primera quedó bloqueada por los 3 inválidos).
        Assert.True((await ConsultarAsync(nuevo, "198.51.100.1")).EsExitoso);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("ABCD")]
    [InlineData("ABCD-EFGH-JKMN-PQRS-TVWX-YZ01-2345-6789")]
    [InlineData("ÑÑÑÑ-ÑÑÑÑ-ÑÑÑÑ-ÑÑÑÑ-ÑÑÑÑ-ÑÑÑÑ-ÑÑÑÑ")]
    public async Task Textos_que_no_son_un_codigo_devuelven_codigo_invalido(string? texto)
    {
        AssertCodigoInvalido(await ConsultarAsync(texto));
        Assert.Equal(MotivoDeRechazo.Formato, Assert.Single(_bitacora.Rechazos).Motivo);
    }

    [Fact]
    public async Task Un_texto_enorme_es_formato_invalido()
    {
        AssertCodigoInvalido(await ConsultarAsync(new string('A', 10_000)));
        Assert.Equal(MotivoDeRechazo.Formato, Assert.Single(_bitacora.Rechazos).Motivo);
    }

    [Fact]
    public async Task Un_codigo_con_un_caracter_de_control_cambiado_es_formato_invalido()
    {
        var alterado = _codigo[..^1] + (_codigo[^1] == '0' ? '1' : '0');

        AssertCodigoInvalido(await ConsultarAsync(alterado));
        Assert.Equal(MotivoDeRechazo.Formato, Assert.Single(_bitacora.Rechazos).Motivo);
    }

    [Fact]
    public async Task Un_codigo_valido_en_minusculas_con_guiones_y_espacios_se_acepta()
    {
        var escrito = "  " + CodigoSeguimiento.Formatear(_codigo).ToLowerInvariant().Replace("-", " - ") + " ";

        var resultado = await ConsultarAsync(escrito);

        Assert.True(resultado.EsExitoso);
        Assert.Equal("Ana", resultado.Valor!.Nombre);
    }

    [Fact]
    public async Task Un_cliente_sin_ordenes_ni_equipos_recibe_listas_vacias()
    {
        var resultado = await ConsultarAsync(_codigo);

        Assert.True(resultado.EsExitoso);
        Assert.Equal("Ana", resultado.Valor!.Nombre);
        Assert.Empty(resultado.Valor.Equipos);
        Assert.Empty(resultado.Valor.Reparaciones);
    }

    [Fact]
    public async Task Una_consulta_valida_registra_la_ip_y_solo_8_caracteres_de_la_huella()
    {
        await ConsultarAsync(_codigo);

        var (ip, prefijo) = Assert.Single(_bitacora.Validas);
        Assert.Equal(Ip, ip);
        Assert.Equal(8, prefijo.Length);
        Assert.Equal(CodigoSeguimiento.Huella(_codigo)[..8], prefijo);
        Assert.DoesNotContain(prefijo, _codigo, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(_bitacora.Rechazos);
    }

    [Fact]
    public async Task Mapea_nombre_de_pila_equipos_ordenados_e_imei_con_sus_ultimos_4_caracteres()
    {
        Equipo(_ana, "Samsung", "Galaxy S21");
        Equipo(_ana, "Apple", "iPhone 13", imei: "490154203237518");
        Equipo(_ana, "Apple", "iPhone 11", imei: "F2LXK1ABCD99");

        var portal = (await ConsultarAsync(_codigo)).Valor!;

        Assert.Equal("Ana", portal.Nombre);
        Assert.Equal(
            new[]
            {
                new EquipoPortalDto("Apple", "iPhone 11", "128 GB", "Negro", "CD99"),
                new EquipoPortalDto("Apple", "iPhone 13", "128 GB", "Negro", "7518"),
                new EquipoPortalDto("Samsung", "Galaxy S21", "128 GB", "Negro", null),
            },
            portal.Equipos);
    }

    [Theory]
    [InlineData(null, "pendiente")]
    [InlineData(true, "aprobado")]
    [InlineData(false, "rechazado")]
    public async Task Solo_viaja_la_version_vigente_del_presupuesto_con_su_estado(bool? respuesta, string estado)
    {
        var equipo = Equipo(_ana);
        var orden = Orden(_ana, equipo, "Pantalla rota", Ahora);
        var vieja = Presupuesto(orden, 1, "Version vieja", 100m);
        vieja.RegistrarRespuesta(false, Guid.NewGuid(), Ahora);
        var vigente = Presupuesto(orden, 2, "Pantalla original", 85000.50m);
        if (respuesta is { } aprobado)
        {
            vigente.RegistrarRespuesta(aprobado, Guid.NewGuid(), Ahora.AddHours(1));
        }

        var portal = (await ConsultarAsync(_codigo)).Valor!;

        var presupuesto = Assert.Single(portal.Reparaciones).Presupuesto!;
        Assert.Equal(2, presupuesto.Numero);
        Assert.Equal(estado, presupuesto.Estado);
        Assert.Equal(85000.50m, presupuesto.Total);
        Assert.Equal(new[] { new ItemPresupuestoPortalDto("Pantalla original", "repuesto", 85000.50m) }, presupuesto.Items);
        Assert.Equal(respuesta is null ? (DateTimeOffset?)null : Ahora.AddHours(1), presupuesto.RespondidoEn);
        Assert.DoesNotContain("Version vieja", JsonSerializer.Serialize(portal, OpcionesJson));
    }

    [Fact]
    public async Task Un_borrador_nunca_llega_al_portal_viaja_la_ultima_enviada()
    {
        var equipo = Equipo(_ana);
        var orden = Orden(_ana, equipo, "Pantalla rota", Ahora);
        Presupuesto(orden, 1, "Pantalla enviada", 50000m);
        Presupuesto(orden, 2, "BorradorSecreto", 1m, enviada: false);

        var portal = (await ConsultarAsync(_codigo)).Valor!;

        var presupuesto = Assert.Single(portal.Reparaciones).Presupuesto!;
        Assert.Equal(1, presupuesto.Numero);
        Assert.DoesNotContain("BorradorSecreto", JsonSerializer.Serialize(portal, OpcionesJson));
    }

    [Fact]
    public async Task Con_solo_un_borrador_el_presupuesto_viaja_en_null()
    {
        var orden = Orden(_ana, Equipo(_ana), "Pantalla rota", Ahora);
        Presupuesto(orden, 1, "BorradorSecreto", 1m, enviada: false);

        var portal = (await ConsultarAsync(_codigo)).Valor!;

        Assert.Null(Assert.Single(portal.Reparaciones).Presupuesto);
    }

    [Fact]
    public async Task El_informe_de_no_realizado_viaja_para_el_cliente()
    {
        var orden = Orden(_ana, Equipo(_ana), "No enciende", Ahora, EstadosDeReparacion.Diagnosticando);
        orden.NoRealizar("La placa tiene un corto que no se puede reparar.", Ahora);

        var reparacion = Assert.Single((await ConsultarAsync(_codigo)).Valor!.Reparaciones);

        Assert.Equal(EstadosDeReparacion.DevolucionSinReparar, reparacion.Estado);
        Assert.True(reparacion.Activa);
        Assert.Equal("La placa tiene un corto que no se puede reparar.", reparacion.InformeNoRealizado);
    }

    [Fact]
    public async Task El_plazo_de_retiro_y_su_vencimiento_se_calculan_con_la_hora_del_servidor()
    {
        var equipo = Equipo(_ana);
        var listo = Orden(_ana, equipo, "Lista para retirar", Ahora, EstadosDeReparacion.ListoParaRetirar);
        var sinPlazo = Orden(_ana, equipo, "Recibida", Ahora, EstadosDeReparacion.Recibido);
        Assert.Equal(Ahora, listo.PlazoRetiroDesde);
        Assert.Null(sinPlazo.PlazoRetiroDesde);

        var antesDelVencimiento = (await ConsultarAsync(_codigo, reloj: new RelojFijo(Ahora.AddDays(30).AddSeconds(-1)))).Valor!;
        var listoAntes = antesDelVencimiento.Reparaciones.Single(r => r.ProblemaInformado == "Lista para retirar");
        var recibida = antesDelVencimiento.Reparaciones.Single(r => r.ProblemaInformado == "Recibida");
        Assert.Equal(Ahora.AddDays(PlazoDeRetiro.Dias), listoAntes.PlazoRetiroHasta);
        Assert.False(listoAntes.PlazoVencido);
        Assert.Null(recibida.PlazoRetiroHasta);
        Assert.False(recibida.PlazoVencido);

        var enElLimite = (await ConsultarAsync(_codigo, reloj: new RelojFijo(Ahora.AddDays(30)))).Valor!;
        var listoVencido = enElLimite.Reparaciones.Single(r => r.ProblemaInformado == "Lista para retirar");
        Assert.True(listoVencido.PlazoVencido);
        Assert.Equal(Ahora.AddDays(PlazoDeRetiro.Dias), listoVencido.PlazoRetiroHasta);
    }

    [Fact]
    public async Task El_motivo_de_devolucion_distingue_sin_solucion_de_rechazo_del_cliente()
    {
        const string informe = "La placa tiene un corto que no se puede reparar.";
        var equipo = Equipo(_ana);
        var sinSolucion = Orden(_ana, equipo, "Sin solución", Ahora, EstadosDeReparacion.Diagnosticando);
        sinSolucion.NoRealizar(informe, Ahora);
        var rechazada = Orden(_ana, equipo, "Rechazada", Ahora, EstadosDeReparacion.EsperandoAprobacion);
        var version = Presupuesto(rechazada, 1, "Conector", 8000m);
        version.RegistrarRespuesta(false, null, Ahora);
        OrdenesDePrueba.En(rechazada, EstadosDeReparacion.DevolucionSinReparar, Ahora);
        var aprobada = Orden(_ana, equipo, "Aprobada", Ahora, EstadosDeReparacion.Aprobado);

        var reparaciones = (await ConsultarAsync(_codigo)).Valor!.Reparaciones;
        var sin = reparaciones.Single(r => r.ProblemaInformado == "Sin solución");
        var rech = reparaciones.Single(r => r.ProblemaInformado == "Rechazada");
        var aprob = reparaciones.Single(r => r.ProblemaInformado == "Aprobada");

        Assert.Equal(MotivosDeDevolucionDelPortal.SinSolucion, sin.MotivoDevolucion);
        Assert.Equal(informe, sin.InformeNoRealizado);
        Assert.Equal(MotivosDeDevolucionDelPortal.RechazadoPorCliente, rech.MotivoDevolucion);
        Assert.Null(rech.InformeNoRealizado);
        Assert.DoesNotContain(informe, JsonSerializer.Serialize(rech, OpcionesJson));
        Assert.Null(aprob.MotivoDevolucion);
        Assert.Null(aprob.InformeNoRealizado);
        Assert.Null(aprob.PlazoRetiroHasta);
    }

    [Fact]
    public async Task Una_orden_sin_presupuesto_lo_devuelve_en_null()
    {
        Orden(_ana, Equipo(_ana), "No enciende", Ahora);

        var portal = (await ConsultarAsync(_codigo)).Valor!;

        Assert.Null(Assert.Single(portal.Reparaciones).Presupuesto);
    }

    [Fact]
    public async Task Primero_van_las_activas_y_en_cada_grupo_de_la_mas_nueva_a_la_mas_vieja()
    {
        var equipo = Equipo(_ana);
        Orden(_ana, equipo, "Cancelada", Ahora.AddDays(-20), EstadosDeReparacion.Cancelado);
        Orden(_ana, equipo, "Activa vieja", Ahora.AddDays(-10), EstadosDeReparacion.Diagnosticando);
        var entregada = Orden(_ana, equipo, "Entregada", Ahora.AddDays(-1), EstadosDeReparacion.DevolucionSinReparar);
        entregada.RegistrarEntrega(OpcionesDeGarantia.SinGarantia, 0m, MetodosDePago.Efectivo, Ahora);
        entregada.Ejecutar(AccionDeEstado.Entregar, Ahora);
        var activaNueva = Orden(_ana, equipo, "Activa nueva", Ahora.AddDays(-2));

        var reparaciones = (await ConsultarAsync(_codigo)).Valor!.Reparaciones;

        Assert.Equal(
            new[] { "Activa nueva", "Activa vieja", "Entregada", "Cancelada" },
            reparaciones.Select(r => r.ProblemaInformado));
        Assert.Equal(new[] { true, true, false, false }, reparaciones.Select(r => r.Activa));
        Assert.Equal(
            new[] { EstadosDeReparacion.Recibido, EstadosDeReparacion.Diagnosticando, EstadosDeReparacion.Entregado, EstadosDeReparacion.Cancelado },
            reparaciones.Select(r => r.Estado));
        Assert.Equal(activaNueva.CreadoEn, reparaciones[0].IngresoEn);
        Assert.Equal(Ahora, reparaciones[2].EntregadoEn);
        Assert.Null(reparaciones[0].EntregadoEn);
        Assert.Equal(new[] { TiposDeReparacion.Pantalla }, reparaciones[1].TiposReparacion);
        Assert.Equal(new EquipoPortalDto("Apple", "iPhone 13", "128 GB", "Negro", null), reparaciones[3].Equipo);
    }

    [Fact]
    public async Task Las_ordenes_y_equipos_de_otro_cliente_no_aparecen()
    {
        Orden(_ana, Equipo(_ana), "Problema de Ana", Ahora);
        var beto = Cliente.Registrar(LocalId, "Beto", "Gómez", "3498 222222", null, null, null, null, Ahora);
        _clientes.Clientes.Add(beto);
        AsignarCodigo(beto);
        Orden(beto, Equipo(beto, "Motorola", "Moto G"), "Problema de Beto", Ahora);

        var portal = (await ConsultarAsync(_codigo)).Valor!;

        Assert.Equal(new[] { "Problema de Ana" }, portal.Reparaciones.Select(r => r.ProblemaInformado));
        Assert.Equal(new[] { "iPhone 13" }, portal.Equipos.Select(e => e.Modelo));
        var json = JsonSerializer.Serialize(portal, OpcionesJson);
        Assert.DoesNotContain("Beto", json);
        Assert.DoesNotContain("Motorola", json);
    }

    [Fact]
    public async Task Muestra_como_maximo_las_200_ordenes_mas_recientes()
    {
        var equipo = Equipo(_ana);
        for (var i = 0; i < 205; i++)
        {
            Orden(_ana, equipo, $"Orden {i}", Ahora.AddMinutes(-i));
        }

        var reparaciones = (await ConsultarAsync(_codigo)).Valor!.Reparaciones;

        Assert.Equal(ConsultarPortalHandler.MaximoReparaciones, reparaciones.Count);
        Assert.Equal(200, reparaciones.Count);
        Assert.Equal("Orden 0", reparaciones[0].ProblemaInformado);
        Assert.Equal("Orden 199", reparaciones[^1].ProblemaInformado);
        Assert.Equal(1, _ordenes.ListadosPorCliente);
    }

    [Fact]
    public async Task El_json_no_expone_ningun_dato_privado()
    {
        var tecnicoId = Guid.NewGuid();
        var creadorId = Guid.NewGuid();
        var respondioId = Guid.NewGuid();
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
        orden.ActualizarDatosTecnicos(
            "PruebasMarcador", "DiagnosticoMarcador", "MedicionesMarcador", ["ComponenteMarcador"], "TrabajoMarcador",
            "NotasInternasMarcador");
        _ordenes.Ordenes.Add(orden);
        var version = VersionDePresupuesto.Crear(
            LocalId, orden.Id, 1, [new ItemDePresupuesto("Conector", TiposDeItemPresupuesto.Repuesto, 8000m)], creadorId, Ahora);
        version.Enviar(creadorId, Ahora);
        version.RegistrarRespuesta(true, respondioId, Ahora);
        _ordenes.VersionesPresupuesto.Add(version);
        OrdenesDePrueba.En(orden, EstadosDeReparacion.ListoParaRetirar, Ahora);

        orden.RegistrarEntrega(OpcionesDeGarantia.Dias45, 12345.67m, MetodosDePago.TarjetaCredito, Ahora);
        orden.Ejecutar(AccionDeEstado.Entregar, Ahora);

        var portal = (await ConsultarAsync(codigo)).Valor!;
        var json = JsonSerializer.Serialize(portal, OpcionesJson);

        // Valores marcador: ninguno puede aparecer.
        string[] marcadores =
        [
            "3498 778899", "3498778899", "778899", "correo.marcador", "DireccionMarcador",
            "ObservacionClienteMarcador", "ObservacionEquipoMarcador", "SERIEMARCA7Q9Z", "SERIEMARCA",
            "DesbloqueoCifradoMarcador", "NotasChecklistMarcador", "PruebasMarcador", "DiagnosticoMarcador", "MedicionesMarcador",
            "ComponenteMarcador", "TrabajoMarcador", "NotasInternasMarcador", "12345.67", "45_dias", "tarjeta_credito",
            codigo, CodigoSeguimiento.Huella(codigo),
            marta.Id.ToString(), orden.Id.ToString(), equipo.Id.ToString(), version.Id.ToString(),
            tecnicoId.ToString(), creadorId.ToString(), respondioId.ToString(),
        ];
        foreach (var marcador in marcadores)
        {
            Assert.DoesNotContain(marcador, json, StringComparison.OrdinalIgnoreCase);
        }

        // Nombres de campo: solo los del contrato público.
        var nombres = NombresDePropiedades(json);
        string[] prohibidos =
        [
            "id", "clienteId", "dispositivoId", "telefono", "email", "direccion", "observaciones", "imeiSerie",
            "imeiSerieEnmascarado", "tecnico", "creadoPor", "respondidoPor", "desbloqueoTipo", "checklist", "notasChecklist",
            "pruebas", "diagnostico", "mediciones", "componentesAfectados", "trabajoRealizado", "notasInternas",
            "garantiaCodigo", "garantiaDias", "garantiaVenceEn", "montoCobrado", "metodoPago", "fotos", "estadosDisponibles",
            "codigoSeguimientoHuella", "codigoSeguimientoCifrado", "respuestaAprobada",
        ];
        foreach (var prohibido in prohibidos)
        {
            Assert.DoesNotContain(prohibido, nombres, StringComparer.OrdinalIgnoreCase);
        }

        var permitidos = new HashSet<string>(StringComparer.Ordinal)
        {
            "nombre", "apellido", "equipos", "reparaciones", "marca", "modelo", "almacenamiento", "color", "imeiUltimosDigitos",
            "numero", "estado", "activa", "equipo", "problemaInformado", "tiposReparacion", "otroTipoDescripcion",
            "fechaEstimadaEntrega", "ingresoEn", "entregadoEn", "presupuesto", "items", "total", "respondidoEn",
            "descripcion", "tipo", "monto", "plazoRetiroHasta", "plazoVencido", "motivoDevolucion", "informeNoRealizado",
        };
        Assert.Subset(permitidos, nombres);

        // Lo que sí tiene que viajar.
        Assert.Equal("Marta", portal.Nombre);
        // El apellido del propio cliente es público en su portal: el mensaje de WhatsApp lo necesita (S23.3).
        Assert.Equal("ApellidoMarcador", portal.Apellido);
        Assert.Equal("7Q9Z", Assert.Single(portal.Equipos).ImeiUltimosDigitos);
        var reparacion = Assert.Single(portal.Reparaciones);
        Assert.Equal(EstadosDeReparacion.Entregado, reparacion.Estado);
        Assert.False(reparacion.Activa);
        Assert.Equal(EstadosDePresupuestoPortal.Aprobado, reparacion.Presupuesto!.Estado);
    }

    [Fact]
    public async Task Una_ip_bloqueada_recibe_429_aunque_traiga_un_codigo_valido()
    {
        for (var i = 0; i < 3; i++)
        {
            AssertCodigoInvalido(await ConsultarAsync(CodigoSeguimiento.Generar()));
        }

        var resultado = await ConsultarAsync(_codigo);

        Assert.False(resultado.EsExitoso);
        Assert.Equal(TipoError.DemasiadasSolicitudes, resultado.Error!.Tipo);
        Assert.Equal("demasiados_intentos", resultado.Error.Codigo);
        Assert.Equal(60, resultado.Error.Datos![Error.ClaveReintentarEnSegundos]);
        Assert.Equal(MotivoDeRechazo.Bloqueado, _bitacora.Rechazos[^1].Motivo);
        Assert.Empty(_bitacora.Validas);

        // Otra IP con el mismo código sí puede.
        Assert.True((await ConsultarAsync(_codigo, "198.51.100.1")).EsExitoso);
    }

    [Fact]
    public async Task Un_acierto_en_el_medio_no_reinicia_las_fallas()
    {
        AssertCodigoInvalido(await ConsultarAsync("mal"));
        AssertCodigoInvalido(await ConsultarAsync("mal"));
        Assert.True((await ConsultarAsync(_codigo)).EsExitoso);
        AssertCodigoInvalido(await ConsultarAsync("mal"));

        Assert.Equal(TipoError.DemasiadasSolicitudes, (await ConsultarAsync(_codigo)).Error!.Tipo);
    }

    [Fact]
    public async Task Superado_el_cupo_del_codigo_responde_429_aunque_cambie_la_ip()
    {
        var control = new ControlDeIntentosEnMemoria(
            new PortalOptions { ConsultasPorMinutoPorIp = 1000, ConsultasPorMinutoPorCodigo = 2 }, _reloj);

        Assert.True((await ConsultarAsync(_codigo, "10.0.0.1", control)).EsExitoso);
        Assert.True((await ConsultarAsync(_codigo, "10.0.0.2", control)).EsExitoso);
        var tercera = await ConsultarAsync(_codigo, "10.0.0.3", control);

        Assert.Equal(TipoError.DemasiadasSolicitudes, tercera.Error!.Tipo);
        Assert.Equal(MotivoDeRechazo.Cupo, _bitacora.Rechazos[^1].Motivo);
        Assert.Equal(60, tercera.Error.Datos![Error.ClaveReintentarEnSegundos]);
    }

    [Fact]
    public async Task Sin_ip_se_usa_desconocida_como_una_ip_mas()
    {
        await ConsultarAsync(_codigo, ip: "");

        Assert.Equal(ConsultarPortalHandler.IpDesconocida, Assert.Single(_bitacora.Validas).Ip);
    }

    [Fact]
    public void El_presupuesto_del_portal_no_lleva_marca_calidad_ni_proveedor_de_los_repuestos()
    {
        var version = VersionDePresupuesto.Crear(
            Guid.NewGuid(),
            Guid.NewGuid(),
            1,
            [
                new ItemDePresupuesto(
                    "Pantalla", TiposDeItemPresupuesto.Repuesto, 15000m, "MarcaSecreta", "CalidadSecreta", Guid.NewGuid(), "ProveedorSecreto"),
            ],
            null,
            new DateTimeOffset(2026, 11, 28, 12, 0, 0, TimeSpan.Zero));

        var json = JsonSerializer.Serialize(PresupuestoPortalDto.Desde(version), new JsonSerializerOptions(JsonSerializerDefaults.Web));

        Assert.Contains("\"descripcion\":\"Pantalla\"", json);
        foreach (var prohibido in new[]
                 {
                     "MarcaSecreta", "CalidadSecreta", "ProveedorSecreto", "\"marca\"", "\"calidad\"", "\"proveedorId\"",
                     "\"proveedorNombre\"",
                 })
        {
            Assert.DoesNotContain(prohibido, json, StringComparison.OrdinalIgnoreCase);
        }
    }
}
