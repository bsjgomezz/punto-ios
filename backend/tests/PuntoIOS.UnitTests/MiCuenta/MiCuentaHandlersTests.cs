using System.Text.Json;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.MiCuenta;
using PuntoIOS.Application.Features.MiCuenta.ActualizarPerfil;
using PuntoIOS.Application.Features.MiCuenta.ConsultarMisReparaciones;
using PuntoIOS.Application.Features.MiCuenta.DesvincularReparaciones;
using PuntoIOS.Application.Features.MiCuenta.FotoDePerfil;
using PuntoIOS.Application.Features.MiCuenta.ListarProvincias;
using PuntoIOS.Application.Features.MiCuenta.ObtenerPerfil;
using PuntoIOS.Application.Features.MiCuenta.ResponderPresupuesto;
using PuntoIOS.Application.Features.MiCuenta.VincularReparaciones;
using PuntoIOS.Application.Features.Portal;
using PuntoIOS.Application.Features.Portal.ConsultarPortal;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Clientes;
using PuntoIOS.Domain.Cuentas;
using PuntoIOS.Domain.Reparaciones;
using PuntoIOS.Infrastructure.Portal;
using PuntoIOS.UnitTests.Accesorios;
using PuntoIOS.UnitTests.Clientes;
using PuntoIOS.UnitTests.Identidad;
using PuntoIOS.UnitTests.Notificaciones;
using PuntoIOS.UnitTests.Portal;
using PuntoIOS.UnitTests.Reparaciones;

namespace PuntoIOS.UnitTests.MiCuenta;

/// <summary>S23.8: casos de uso de /mi-cuenta (perfil, foto, vínculo, reparaciones y respuesta al presupuesto).</summary>
public class MiCuentaHandlersTests
{
    private const string Uid = "uid-ana";
    private const string Ip = "203.0.113.7";

    private static readonly DateTimeOffset Ahora = new(2026, 12, 3, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid LocalId = Guid.NewGuid();
    private static readonly JsonSerializerOptions OpcionesJson = new(JsonSerializerDefaults.Web);

    /// <summary>PNG válido de 1x1 píxel (70 bytes).</summary>
    private static readonly byte[] Png =
    [
        0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52,
        0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01, 0x08, 0x06, 0x00, 0x00, 0x00, 0x1F, 0x15, 0xC4,
        0x89, 0x00, 0x00, 0x00, 0x0D, 0x49, 0x44, 0x41, 0x54, 0x78, 0xDA, 0x63, 0x64, 0x60, 0xF8, 0x5F,
        0x0F, 0x00, 0x02, 0x87, 0x01, 0x80, 0xEB, 0x47, 0xBA, 0x92, 0x00, 0x00, 0x00, 0x00, 0x49, 0x45,
        0x4E, 0x44, 0xAE, 0x42, 0x60, 0x82,
    ];

    private readonly CuentaClienteRepositorioEnMemoria _cuentas = new();
    private readonly ClienteRepoEnMemoria _clientes = new();
    private readonly DispositivoRepoEnMemoria _dispositivos = new();
    private readonly OrdenRepoEnMemoria _ordenes = new();
    private readonly AuditoriaRepoEnMemoria _auditoria = new();
    private readonly AlmacenEnMemoria _almacen = new();
    private readonly BitacoraEnMemoria _bitacora = new();
    private readonly LocalFijo _local = new(LocalId);
    private readonly RelojFijo _reloj = new(Ahora);
    private readonly ControlDeIntentosEnMemoria _control;
    private readonly CuentaCliente _cuenta;
    private readonly Cliente _ana;
    private readonly string _codigo;

    public MiCuentaHandlersTests()
    {
        // Cupos altos; el bloqueo queda con el umbral por defecto (3 inválidos), igual que en las pruebas del portal.
        _control = new ControlDeIntentosEnMemoria(
            new PortalOptions { ConsultasPorMinutoPorIp = 1000, ConsultasPorMinutoPorCodigo = 1000 }, _reloj);
        _cuenta = CuentaCliente.Crear(Uid, "ana@x.com", true, "Ana Firebase", Ahora.AddDays(-1));
        _cuentas.Cuentas.Add(_cuenta);
        _ana = Cliente.Registrar(LocalId, "Ana", "Pérez", "3498 111111", "ana@x.com", "San Martín 123", "nota interna", null, Ahora);
        _clientes.Clientes.Add(_ana);
        _codigo = AsignarCodigo(_ana);
    }

    private static string AsignarCodigo(Cliente cliente)
    {
        var codigo = CodigoSeguimiento.Generar();
        cliente.AsignarCodigoSeguimiento(CodigoSeguimiento.Huella(codigo), "cifrado", Ahora);
        return codigo;
    }

    private static void AssertError<T>(Resultado<T> resultado, TipoError tipo, string codigo)
    {
        Assert.False(resultado.EsExitoso);
        Assert.Equal(tipo, resultado.Error!.Tipo);
        Assert.Equal(codigo, resultado.Error.Codigo);
    }

    private ActualizarPerfilHandler Actualizar() => new(_cuentas, _clientes, _auditoria, _local, _reloj);

    private CambiarFotoDePerfilHandler CambiarFoto() => new(_cuentas, _clientes, _almacen, _auditoria, _local, _reloj);

    private VincularReparacionesHandler Vincular() =>
        new(_cuentas, _clientes, _control, _bitacora, _auditoria, _local, _reloj);

    private ResponderPresupuestoDesdeCuentaHandler Responder() =>
        new(_cuentas, _clientes, _dispositivos, _ordenes, new ProductoRepoEnMemoria(), _auditoria, _reloj, Notificadores.SinDestinatarios(_clientes, _dispositivos));

    private Task<Resultado<PerfilDto>> VincularAsync(string? codigo, string uid = Uid) =>
        Vincular().HandleAsync(new VincularReparacionesCommand(uid, codigo, Ip), default);

    private Task<Resultado<PortalDto>> ResponderAsync(long? numero, int? version, bool? aprobado, string uid = Uid) =>
        Responder().HandleAsync(new ResponderPresupuestoDesdeCuentaCommand(uid, numero, version, aprobado), default);

    private Task<Resultado<PerfilDto>> SubirAsync(byte[] contenido, long? tamano = null) =>
        CambiarFoto().HandleAsync(Uid, new MemoryStream(contenido), tamano ?? contenido.Length, default);

    /// <summary>Orden de la ficha esperando aprobación con la versión 1 del presupuesto enviada y sin responder.</summary>
    private (OrdenReparacion Orden, VersionDePresupuesto Version) EsperandoAprobacion(Cliente cliente, long numero = 7)
    {
        var equipo = Dispositivo.Registrar(LocalId, cliente.Id, "Apple", "iPhone 13", "128 GB", "Negro", null, null, null, Ahora);
        _dispositivos.Dispositivos.Add(equipo);
        var orden = OrdenReparacion.Recibir(
            LocalId, cliente.Id, equipo.Id, "Pantalla rota", [TiposDeReparacion.Pantalla], null, null, null, null, null, null,
            Ahora.AddDays(-1));
        typeof(OrdenReparacion).GetProperty(nameof(OrdenReparacion.Numero))!.SetValue(orden, numero);
        OrdenesDePrueba.En(orden, EstadosDeReparacion.EsperandoAprobacion, Ahora.AddDays(-1));
        _ordenes.Ordenes.Add(orden);
        var version = VersionDePresupuesto.Crear(
            LocalId, orden.Id, 1, [new ItemDePresupuesto("Pantalla OLED", TiposDeItemPresupuesto.Repuesto, 15000m)],
            Guid.NewGuid(), Ahora.AddHours(-2));
        version.Enviar(null, Ahora.AddHours(-2));
        _ordenes.VersionesPresupuesto.Add(version);
        return (orden, version);
    }

    [Fact]
    public async Task Sin_cuenta_de_cliente_para_el_uid_todos_responden_cuenta_inexistente()
    {
        const string personal = "uid-personal";

        AssertError(await new ObtenerPerfilHandler(_cuentas, _clientes).HandleAsync(personal, default), TipoError.NoEncontrado, "cuenta_inexistente");
        AssertError(
            await Actualizar().HandleAsync(new ActualizarPerfilCommand(personal, "Ana", "Pérez", null, null, null), default),
            TipoError.NoEncontrado,
            "cuenta_inexistente");
        AssertError(
            await CambiarFoto().HandleAsync(personal, new MemoryStream(Png), Png.Length, default), TipoError.NoEncontrado, "cuenta_inexistente");
        AssertError(
            await new QuitarFotoDePerfilHandler(_cuentas, _clientes, _almacen, _auditoria, _local, _reloj).HandleAsync(personal, default),
            TipoError.NoEncontrado,
            "cuenta_inexistente");
        AssertError(
            await new ObtenerFotoDePerfilHandler(_cuentas, _almacen).HandleAsync(personal, default), TipoError.NoEncontrado, "cuenta_inexistente");
        AssertError(await VincularAsync(_codigo, personal), TipoError.NoEncontrado, "cuenta_inexistente");
        AssertError(
            await new DesvincularReparacionesHandler(_cuentas, _clientes, _auditoria, _local, _reloj).HandleAsync(personal, default),
            TipoError.NoEncontrado,
            "cuenta_inexistente");
        AssertError(
            await new ConsultarMisReparacionesHandler(_cuentas, _clientes, _dispositivos, _ordenes, _reloj).HandleAsync(personal, default),
            TipoError.NoEncontrado,
            "cuenta_inexistente");
        AssertError(await ResponderAsync(7, 1, true, personal), TipoError.NoEncontrado, "cuenta_inexistente");

        Assert.Empty(_auditoria.Registros);
        Assert.Equal(0, _cuentas.Guardados);
        // Una cuenta inexistente no consume intentos del portal.
        Assert.Empty(_bitacora.Rechazos);
        Assert.Empty(_bitacora.Validas);
    }

    [Fact]
    public async Task ObtenerPerfil_devuelve_los_datos_de_la_cuenta_sin_vincular()
    {
        var resultado = await new ObtenerPerfilHandler(_cuentas, _clientes).HandleAsync(Uid, default);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(
            new PerfilDto("ana@x.com", "Ana Firebase", null, null, null, null, null, false, null, false, null),
            resultado.Valor);
    }

    [Fact]
    public async Task ActualizarPerfil_guarda_audita_los_cambios_y_devuelve_el_perfil_con_el_nombre_de_la_provincia()
    {
        var resultado = await Actualizar().HandleAsync(
            new ActualizarPerfilCommand(Uid, " Ana ", "Pérez", "3498 12-3456", "San Justo", "santa_fe"), default);

        Assert.True(resultado.EsExitoso);
        var perfil = resultado.Valor!;
        Assert.Equal("Ana", perfil.Nombre);
        Assert.Equal("Pérez", perfil.Apellido);
        Assert.Equal("3498 12-3456", perfil.Telefono);
        Assert.Equal("San Justo", perfil.Localidad);
        Assert.Equal("santa_fe", perfil.Provincia);
        Assert.Equal("Santa Fe", perfil.ProvinciaNombre);
        Assert.Equal(Ahora, _cuenta.PerfilEditadoEn);
        Assert.Equal(1, _cuentas.Guardados);

        var registro = Assert.Single(_auditoria.Registros);
        Assert.Equal(EntidadesAuditadas.CuentaCliente, registro.Entidad);
        Assert.Equal("cuenta_cliente", registro.Entidad);
        Assert.Equal("perfil_editado", registro.Accion);
        Assert.Equal(_cuenta.Id, registro.EntidadId);
        Assert.Equal(LocalId, registro.LocalId);
        Assert.Null(registro.UsuarioId);
        Assert.Equal(
            new[] { "nombre", "apellido", "telefono", "localidad", "provincia" }, registro.Cambios.Select(c => c.Campo));

        // Guardar lo mismo otra vez no deja auditoría nueva.
        await Actualizar().HandleAsync(
            new ActualizarPerfilCommand(Uid, "Ana", "Pérez", "3498 12-3456", "San Justo", "santa_fe"), default);
        Assert.Single(_auditoria.Registros);
    }

    [Theory]
    [InlineData("", "Pérez", null, null, null, "nombre_invalido")]
    [InlineData("Ana", " ", null, null, null, "apellido_invalido")]
    [InlineData("Ana", "Pérez", "1234567", null, null, "telefono_invalido")]
    [InlineData("Ana", "Pérez", null, "una localidad con un nombre larguísimo que supera los ochenta caracteres permitidos", null, "localidad_invalida")]
    [InlineData("Ana", "Pérez", null, null, "narnia", "provincia_invalida")]
    public async Task ActualizarPerfil_responde_un_codigo_por_campo_y_no_guarda_nada(
        string? nombre, string? apellido, string? telefono, string? localidad, string? provincia, string codigo)
    {
        var resultado = await Actualizar().HandleAsync(
            new ActualizarPerfilCommand(Uid, nombre, apellido, telefono, localidad, provincia), default);

        AssertError(resultado, TipoError.Validacion, codigo);
        Assert.Null(_cuenta.PerfilEditadoEn);
        Assert.Equal("Ana Firebase", _cuenta.Nombre);
        Assert.Empty(_auditoria.Registros);
        Assert.Equal(0, _cuentas.Guardados);
    }

    [Fact]
    public void ListarProvincias_devuelve_el_catalogo_en_orden()
    {
        var provincias = new ListarProvinciasHandler().Handle();

        Assert.Equal(24, provincias.Count);
        Assert.Equal(new ProvinciaDto("buenos_aires", "Buenos Aires"), provincias[0]);
        Assert.Equal(Provincias.Catalogo.Select(p => p.Codigo), provincias.Select(p => p.Codigo));
    }

    [Fact]
    public async Task CambiarFoto_guarda_el_archivo_audita_y_al_reemplazar_borra_el_anterior()
    {
        var primera = await SubirAsync(Png);

        Assert.True(primera.EsExitoso);
        Assert.True(primera.Valor!.TieneFoto);
        Assert.Equal(Ahora.UtcTicks, primera.Valor.FotoVersion);
        var claveAnterior = _cuenta.FotoClave!;
        Assert.StartsWith($"cuentas/{_cuenta.Id}/", claveAnterior);
        Assert.EndsWith(".png", claveAnterior);
        Assert.Equal(Png, _almacen.Archivos[claveAnterior]);
        var registro = Assert.Single(_auditoria.Registros);
        Assert.Equal("foto_cambiada", registro.Accion);
        Assert.Equal(EntidadesAuditadas.CuentaCliente, registro.Entidad);

        _reloj.Ahora = Ahora.AddMinutes(1);
        var segunda = await SubirAsync(Png);

        Assert.True(segunda.EsExitoso);
        Assert.Equal(Ahora.AddMinutes(1).UtcTicks, segunda.Valor!.FotoVersion);
        Assert.NotEqual(claveAnterior, _cuenta.FotoClave);
        Assert.Equal(new[] { claveAnterior }, _almacen.Eliminados);
        Assert.False(_almacen.Archivos.ContainsKey(claveAnterior));
        Assert.Single(_almacen.Archivos);
        Assert.Equal(2, _auditoria.Registros.Count);

        var foto = await new ObtenerFotoDePerfilHandler(_cuentas, _almacen).HandleAsync(Uid, default);
        Assert.True(foto.EsExitoso);
        Assert.Equal("image/png", foto.Valor!.TipoContenido);
    }

    [Fact]
    public async Task CambiarFoto_rechaza_formatos_no_admitidos_y_fotos_de_mas_de_5_MB()
    {
        AssertError(await SubirAsync("GIF89a no es admitido"u8.ToArray()), TipoError.Validacion, "foto_invalida");
        AssertError(await SubirAsync([]), TipoError.Validacion, "foto_invalida");
        AssertError(await SubirAsync(Png, ReglasDeFotoDePerfil.TamanoMaximoBytes + 1), TipoError.Validacion, "foto_muy_grande");

        var grande = new byte[ReglasDeFotoDePerfil.TamanoMaximoBytes + 1];
        Png.CopyTo(grande, 0);
        AssertError(await SubirAsync(grande, 1), TipoError.Validacion, "foto_muy_grande");

        Assert.False(_cuenta.TieneFoto);
        Assert.Empty(_almacen.Archivos);
        Assert.Empty(_auditoria.Registros);
    }

    [Fact]
    public async Task QuitarFoto_borra_el_archivo_y_audita_y_sin_foto_no_hace_nada()
    {
        await SubirAsync(Png);
        var clave = _cuenta.FotoClave!;
        var quitar = new QuitarFotoDePerfilHandler(_cuentas, _clientes, _almacen, _auditoria, _local, _reloj);

        var resultado = await quitar.HandleAsync(Uid, default);

        Assert.True(resultado.EsExitoso);
        Assert.False(resultado.Valor!.TieneFoto);
        Assert.Null(resultado.Valor.FotoVersion);
        Assert.Equal(new[] { clave }, _almacen.Eliminados);
        Assert.Equal("foto_quitada", _auditoria.Registros[^1].Accion);

        var otraVez = await quitar.HandleAsync(Uid, default);
        Assert.True(otraVez.EsExitoso);
        Assert.Equal(2, _auditoria.Registros.Count);
        AssertError(
            await new ObtenerFotoDePerfilHandler(_cuentas, _almacen).HandleAsync(Uid, default), TipoError.NoEncontrado, "sin_foto");
    }

    [Fact]
    public async Task Vincular_con_un_codigo_valido_vincula_la_ficha_audita_y_devuelve_solo_el_nombre_de_pila()
    {
        var resultado = await VincularAsync(_codigo);

        Assert.True(resultado.EsExitoso);
        Assert.True(resultado.Valor!.Vinculada);
        Assert.Equal("Ana", resultado.Valor.ClienteNombre);
        Assert.Equal(_ana.Id, _cuenta.ClienteId);
        Assert.Equal(Ahora, _cuenta.VinculadaEn);
        Assert.Equal(1, _cuentas.Guardados);
        var registro = Assert.Single(_auditoria.Registros);
        Assert.Equal("vinculada", registro.Accion);
        Assert.Equal(new[] { new CambioDeCampo("cliente", null, _ana.Id.ToString()) }, registro.Cambios);
        Assert.Single(_bitacora.Validas);

        // El perfil nunca expone teléfono, notas ni ids de la ficha.
        var json = JsonSerializer.Serialize(resultado.Valor, OpcionesJson);
        Assert.DoesNotContain(_ana.Id.ToString(), json);
        Assert.DoesNotContain("3498", json);
        Assert.DoesNotContain("nota interna", json);
        Assert.Null(resultado.Valor.Apellido);

        // Repetir con el mismo código es idempotente.
        var repetido = await VincularAsync(_codigo);
        Assert.True(repetido.EsExitoso);
        Assert.Single(_auditoria.Registros);
        Assert.Equal(1, _cuentas.Guardados);
    }

    [Fact]
    public async Task Vincular_con_un_codigo_invalido_da_el_error_uniforme_del_portal_y_suma_al_bloqueo()
    {
        var portal = await new ConsultarPortalHandler(_control, _bitacora, _clientes, _dispositivos, _ordenes, _reloj)
            .HandleAsync(new ConsultarPortalCommand(CodigoSeguimiento.Generar(), "198.51.100.9"), default);

        var formato = await VincularAsync("esto-no-es-un-codigo");
        var inexistente = await VincularAsync(CodigoSeguimiento.Generar());
        var enorme = await VincularAsync(new string('A', 10_000));

        foreach (var resultado in new[] { formato, inexistente, enorme })
        {
            AssertError(resultado, TipoError.NoEncontrado, "codigo_invalido");
            Assert.Equal(portal.Error, resultado.Error);
        }

        // Tres inválidos desde la IP: queda bloqueada aunque ahora traiga el código correcto (también para el portal).
        var bloqueada = await VincularAsync(_codigo);
        AssertError(bloqueada, TipoError.DemasiadasSolicitudes, "demasiados_intentos");
        Assert.Equal(60, bloqueada.Error!.Datos![Error.ClaveReintentarEnSegundos]);
        var consulta = await new ConsultarPortalHandler(_control, _bitacora, _clientes, _dispositivos, _ordenes, _reloj)
            .HandleAsync(new ConsultarPortalCommand(_codigo, Ip), default);
        AssertError(consulta, TipoError.DemasiadasSolicitudes, "demasiados_intentos");

        Assert.Null(_cuenta.ClienteId);
        Assert.Empty(_auditoria.Registros);
        Assert.Equal(0, _cuentas.Guardados);
    }

    [Fact]
    public async Task Vincular_respeta_el_cupo_del_codigo_del_portal()
    {
        var control = new ControlDeIntentosEnMemoria(
            new PortalOptions { ConsultasPorMinutoPorIp = 1000, ConsultasPorMinutoPorCodigo = 1 }, _reloj);
        var portal = new ConsultarPortalHandler(control, _bitacora, _clientes, _dispositivos, _ordenes, _reloj);
        Assert.True((await portal.HandleAsync(new ConsultarPortalCommand(_codigo, Ip), default)).EsExitoso);

        var resultado = await new VincularReparacionesHandler(_cuentas, _clientes, control, _bitacora, _auditoria, _local, _reloj)
            .HandleAsync(new VincularReparacionesCommand(Uid, _codigo, Ip), default);

        AssertError(resultado, TipoError.DemasiadasSolicitudes, "demasiados_intentos");
        Assert.Null(_cuenta.ClienteId);
    }

    [Fact]
    public async Task Vincular_una_ficha_ya_vinculada_a_otra_cuenta_da_cliente_ya_vinculado()
    {
        var otra = CuentaCliente.Crear("uid-otra", "otra@x.com", true, null, Ahora);
        otra.Vincular(_ana.Id, Ahora);
        _cuentas.Cuentas.Add(otra);

        var resultado = await VincularAsync(_codigo);

        AssertError(resultado, TipoError.Conflicto, "cliente_ya_vinculado");
        Assert.Equal("Ese código ya está vinculado a otra cuenta. Pedí ayuda en el local.", resultado.Error!.Mensaje);
        Assert.Null(_cuenta.ClienteId);
        Assert.Empty(_auditoria.Registros);
    }

    [Fact]
    public async Task Si_otra_cuenta_gana_la_carrera_al_guardar_tambien_da_cliente_ya_vinculado()
    {
        _cuentas.FallaPorClienteVinculado = true;

        var resultado = await VincularAsync(_codigo);

        AssertError(resultado, TipoError.Conflicto, "cliente_ya_vinculado");
    }

    [Fact]
    public async Task Vincular_otra_ficha_con_la_cuenta_ya_vinculada_da_cuenta_ya_vinculada()
    {
        var beto = Cliente.Registrar(LocalId, "Beto", "Gómez", "3498 222222", null, null, null, null, Ahora);
        _clientes.Clientes.Add(beto);
        _cuenta.Vincular(beto.Id, Ahora);

        var resultado = await VincularAsync(_codigo);

        AssertError(resultado, TipoError.Conflicto, "cuenta_ya_vinculada");
        Assert.Equal(beto.Id, _cuenta.ClienteId);
        Assert.Empty(_auditoria.Registros);
    }

    [Fact]
    public async Task Desvincular_quita_el_vinculo_audita_y_sin_vinculo_no_hace_nada()
    {
        await VincularAsync(_codigo);
        var desvincular = new DesvincularReparacionesHandler(_cuentas, _clientes, _auditoria, _local, _reloj);

        var resultado = await desvincular.HandleAsync(Uid, default);

        Assert.True(resultado.EsExitoso);
        Assert.False(resultado.Valor!.Vinculada);
        Assert.Null(resultado.Valor.ClienteNombre);
        Assert.Null(_cuenta.ClienteId);
        var registro = _auditoria.Registros[^1];
        Assert.Equal("desvinculada", registro.Accion);
        Assert.Equal(new[] { new CambioDeCampo("cliente", _ana.Id.ToString(), null) }, registro.Cambios);

        Assert.True((await desvincular.HandleAsync(Uid, default)).EsExitoso);
        Assert.Equal(2, _auditoria.Registros.Count);
    }

    [Fact]
    public async Task Reparaciones_sin_vincular_da_sin_vincular_y_vinculada_devuelve_lo_mismo_que_el_portal()
    {
        EsperandoAprobacion(_ana);
        var consultar = new ConsultarMisReparacionesHandler(_cuentas, _clientes, _dispositivos, _ordenes, _reloj);

        AssertError(await consultar.HandleAsync(Uid, default), TipoError.NoEncontrado, "sin_vincular");

        await VincularAsync(_codigo);
        var resultado = await consultar.HandleAsync(Uid, default);
        var portal = await new ConsultarPortalHandler(_control, _bitacora, _clientes, _dispositivos, _ordenes, _reloj)
            .HandleAsync(new ConsultarPortalCommand(_codigo, Ip), default);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(
            JsonSerializer.Serialize(portal.Valor, OpcionesJson), JsonSerializer.Serialize(resultado.Valor, OpcionesJson));
        Assert.Equal(7, Assert.Single(resultado.Valor!.Reparaciones).Numero);
    }

    [Fact]
    public async Task Responder_presupuesto_desde_la_cuenta_aplica_la_respuesta_con_canal_cuenta()
    {
        var (orden, version) = EsperandoAprobacion(_ana);
        await VincularAsync(_codigo);
        _auditoria.Registros.Clear();

        var resultado = await ResponderAsync(7, 1, true);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(EstadosDeReparacion.Aprobado, orden.Estado);
        Assert.True(version.RespuestaAprobada);
        Assert.Null(version.RespondidoPorUsuarioId);
        Assert.Equal(Ahora, version.RespondidoEn);
        Assert.Equal(1, _ordenes.Guardados);
        Assert.Equal(1, _ordenes.EjecucionesBloqueadas);
        Assert.Equal(EstadosDePresupuestoPortal.Aprobado, Assert.Single(resultado.Valor!.Reparaciones).Presupuesto!.Estado);

        Assert.Equal(2, _auditoria.Registros.Count);
        Assert.All(_auditoria.Registros, r => Assert.Null(r.UsuarioId));
        var respondido = Assert.Single(_auditoria.Registros, r => r.Accion == AccionesAuditadas.PresupuestoRespondido);
        Assert.Equal(
            new[]
            {
                new CambioDeCampo("version_presupuesto", null, "1"),
                new CambioDeCampo("respuesta", null, "aprobado"),
                new CambioDeCampo("canal", null, "cuenta"),
            },
            respondido.Cambios);
        Assert.Equal(CuentaDelCliente.CanalCuenta, respondido.Cambios[^1].Nuevo);

        // La cuenta no usa la bitácora de respuestas del portal.
        Assert.Empty(_bitacora.Respuestas);
    }

    [Fact]
    public async Task Responder_lo_mismo_dos_veces_es_idempotente_y_la_contraria_da_conflicto()
    {
        var (orden, version) = EsperandoAprobacion(_ana);
        await VincularAsync(_codigo);
        _auditoria.Registros.Clear();
        await ResponderAsync(7, 1, false);
        _reloj.Ahora = Ahora.AddMinutes(5);

        var repetida = await ResponderAsync(7, 1, false);
        var contraria = await ResponderAsync(7, 1, true);

        Assert.True(repetida.EsExitoso);
        AssertError(contraria, TipoError.Conflicto, "presupuesto_ya_respondido");
        Assert.Equal(EstadosDeReparacion.DevolucionSinReparar, orden.Estado);
        Assert.False(version.RespuestaAprobada);
        Assert.Equal(Ahora, version.RespondidoEn);
        Assert.Equal(2, _auditoria.Registros.Count);
        Assert.Equal(1, _ordenes.Guardados);
    }

    [Fact]
    public async Task Responder_una_orden_de_otro_cliente_da_orden_inexistente_y_no_la_toca()
    {
        var beto = Cliente.Registrar(LocalId, "Beto", "Gómez", "3498 222222", null, null, null, null, Ahora);
        _clientes.Clientes.Add(beto);
        var (ordenDeBeto, versionDeBeto) = EsperandoAprobacion(beto, 9);
        await VincularAsync(_codigo);
        _auditoria.Registros.Clear();

        var deOtro = await ResponderAsync(9, 1, true);
        var inexistente = await ResponderAsync(999, 1, true);

        AssertError(deOtro, TipoError.NoEncontrado, "orden_inexistente");
        Assert.Equal(inexistente.Error, deOtro.Error);
        Assert.Equal(EstadosDeReparacion.EsperandoAprobacion, ordenDeBeto.Estado);
        Assert.Null(versionDeBeto.RespuestaAprobada);
        Assert.Empty(_auditoria.Registros);
        Assert.Equal(0, _ordenes.EjecucionesBloqueadas);
    }

    [Fact]
    public async Task Responder_sin_vincular_o_con_datos_faltantes_no_toca_nada()
    {
        var (orden, _) = EsperandoAprobacion(_ana);

        AssertError(await ResponderAsync(7, 1, true), TipoError.NoEncontrado, "sin_vincular");

        await VincularAsync(_codigo);
        AssertError(await ResponderAsync(null, 1, true), TipoError.Validacion, "solicitud_invalida");
        AssertError(await ResponderAsync(7, 0, true), TipoError.Validacion, "solicitud_invalida");
        AssertError(await ResponderAsync(7, 1, null), TipoError.Validacion, "solicitud_invalida");
        Assert.Equal(EstadosDeReparacion.EsperandoAprobacion, orden.Estado);
        Assert.Equal(0, _ordenes.EjecucionesBloqueadas);
    }
}
