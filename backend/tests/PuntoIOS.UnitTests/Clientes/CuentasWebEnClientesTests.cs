using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Clientes;
using PuntoIOS.Application.Features.Clientes.ActualizarCliente;
using PuntoIOS.Application.Features.Clientes.BuscarClientes;
using PuntoIOS.Application.Features.Clientes.CrearCliente;
using PuntoIOS.Application.Features.Clientes.CuentasWeb;
using PuntoIOS.Application.Features.Clientes.ObtenerCliente;
using PuntoIOS.Application.Features.Clientes.SeguimientoCliente;
using PuntoIOS.Application.Features.Dispositivos.CrearDispositivo;
using PuntoIOS.Application.Features.Reparaciones.RecibirEquipo;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Clientes;
using PuntoIOS.Domain.Cuentas;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Reparaciones;
using PuntoIOS.UnitTests.Identidad;
using PuntoIOS.UnitTests.Notificaciones;

namespace PuntoIOS.UnitTests.Clientes;

/// <summary>Usuario del personal con una lista explícita de permisos (para probar el 403 de <c>clientes.anular</c>).</summary>
internal sealed class PersonalConPermisos(Guid usuarioId, params string[] permisos) : ICurrentUserAccessor
{
    public CurrentUser? GetCurrentUser() => new("uid", "a@b.com", true, null, usuarioId, null, permisos);
}

/// <summary>
/// S23.8b: cuentas web en Clientes. Anular una ficha duplicada al crear la nueva, crear la ficha desde una cuenta web,
/// vincular y desvincular por el personal, listados sin anuladas y mutaciones rechazadas sobre una ficha anulada.
/// </summary>
public class CuentasWebEnClientesTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 3, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid LocalId = Guid.NewGuid();
    private static readonly Guid UsuarioId = Guid.NewGuid();
    private const string Telefono = "3498 111111";

    private readonly ClienteRepoEnMemoria _clientes = new();
    private readonly DispositivoRepoEnMemoria _dispositivos = new();
    private readonly OrdenRepoEnMemoria _ordenes = new();
    private readonly CuentaClienteRepositorioEnMemoria _cuentas = new();
    private readonly AuditoriaRepoEnMemoria _auditoria = new();

    private CrearClienteHandler Crear(params string[] permisos) =>
        new(
            _clientes,
            _dispositivos,
            _ordenes,
            _cuentas,
            _auditoria,
            new LocalFijo(LocalId),
            new PersonalConPermisos(UsuarioId, permisos),
            new RelojFijo(Ahora));

    private VincularCuentaWebHandler Vincular() =>
        new(_clientes, _cuentas, _auditoria, new LocalFijo(LocalId), new UsuarioFijo(UsuarioId), new RelojFijo(Ahora));

    private DesvincularCuentaWebHandler Desvincular() =>
        new(_clientes, _cuentas, _auditoria, new LocalFijo(LocalId), new UsuarioFijo(UsuarioId), new RelojFijo(Ahora));

    private static CrearClienteCommand Alta(
        Guid? cuentaWebId = null, Guid? anular = null, bool permitirDuplicado = false, string telefono = Telefono) =>
        new("Ana", "Pérez", telefono, null, null, null, permitirDuplicado, null, cuentaWebId, anular);

    private Cliente Ficha(string nombre = "Ana", string apellido = "Pérez", string telefono = Telefono)
    {
        var cliente = Cliente.Registrar(LocalId, nombre, apellido, telefono, null, null, null, null, Ahora.AddDays(-10));
        _clientes.Clientes.Add(cliente);
        return cliente;
    }

    private Cliente FichaAnulada()
    {
        var reemplazo = Ficha("Luis", "Gómez", "3498 999999");
        var anulada = Ficha();
        anulada.Anular(reemplazo.Id, UsuarioId, Ahora.AddDays(-1));
        return anulada;
    }

    private CuentaCliente Cuenta(string email, Guid? vinculadaCon = null, string apellido = "Pérez", string? telefono = Telefono)
    {
        var cuenta = CuentaCliente.Crear($"uid-{email}", email, true, "Ana", Ahora.AddDays(-5));
        cuenta.ActualizarPerfil("Ana", apellido, telefono, "San Justo", "santa_fe", Ahora.AddDays(-5));
        if (vinculadaCon is { } clienteId)
        {
            cuenta.Vincular(clienteId, Ahora.AddDays(-4));
        }

        _cuentas.Cuentas.Add(cuenta);
        return cuenta;
    }

    private RegistroAuditoria Registro(string entidad, Guid entidadId, string accion) =>
        Assert.Single(_auditoria.Registros, r => r.Entidad == entidad && r.EntidadId == entidadId && r.Accion == accion);

    // ---- Anular la anterior y crear la nueva ----

    [Fact]
    public async Task Anular_sin_permiso_clientes_anular_responde_403_y_no_guarda_nada()
    {
        var vieja = Ficha();

        var resultado = await Crear(Permisos.ClientesCrear, Permisos.ClientesEditar).HandleAsync(Alta(anular: vieja.Id), default);

        Assert.Equal(TipoError.Prohibido, resultado.Error!.Tipo);
        Assert.Equal("sin_permiso_anular", resultado.Error.Codigo);
        Assert.Single(_clientes.Clientes);
        Assert.False(vieja.EstaAnulada);
        Assert.Empty(_auditoria.Registros);
        Assert.Empty(_clientes.Bloqueos);
    }

    [Fact]
    public async Task Anular_y_crear_pasa_equipos_ordenes_codigo_y_cuenta_web_a_la_nueva_y_audita_en_las_dos()
    {
        var vieja = Ficha();
        var generadoEn = Ahora.AddDays(-3);
        vieja.AsignarCodigoSeguimiento("huella-vieja", "cifrado-viejo", generadoEn);
        var equipo = Dispositivo.Registrar(LocalId, vieja.Id, "Apple", "iPhone 13", null, null, null, null, null, Ahora);
        _dispositivos.Dispositivos.Add(equipo);
        var orden = OrdenReparacion.Recibir(
            LocalId, vieja.Id, equipo.Id, "No carga", [TiposDeReparacion.ConectorDeCarga], null, null, null, null, null, null, Ahora);
        _ordenes.Ordenes.Add(orden);
        var cuenta = Cuenta("ana@x.com", vieja.Id);

        // Mismo teléfono que la vieja: con anularClienteId no se vuelve a avisar del duplicado.
        var resultado = await Crear(Permisos.ClientesCrear, Permisos.ClientesAnular).HandleAsync(Alta(anular: vieja.Id), default);

        Assert.True(resultado.EsExitoso);
        var nueva = Assert.Single(_clientes.Clientes, c => c.Id == resultado.Valor!.Id);
        Assert.True(vieja.EstaAnulada);
        Assert.Equal(nueva.Id, vieja.ReemplazadaPorClienteId);
        Assert.Equal(UsuarioId, vieja.AnuladaPorUsuarioId);
        Assert.Equal(Ahora, vieja.AnuladaEn);

        Assert.Equal(nueva.Id, equipo.ClienteId);
        Assert.Equal(nueva.Id, orden.ClienteId);

        Assert.Equal("huella-vieja", nueva.CodigoSeguimientoHuella);
        Assert.Equal("cifrado-viejo", nueva.CodigoSeguimientoCifrado);
        Assert.Equal(generadoEn, nueva.CodigoSeguimientoGeneradoEn);
        Assert.Null(vieja.CodigoSeguimientoHuella);

        Assert.Equal(nueva.Id, cuenta.ClienteId);
        Assert.Equal(new CuentaWebVinculadaDto(cuenta.Id, "ana@x.com"), resultado.Valor!.CuentaWeb);
        Assert.Null(resultado.Valor.Anulada);
        Assert.Equal(generadoEn, resultado.Valor.CodigoSeguimientoGeneradoEn);

        var anulada = Registro(EntidadesAuditadas.Cliente, vieja.Id, AccionesAuditadas.Anulada);
        Assert.Equal(UsuarioId, anulada.UsuarioId);
        Assert.Contains(new CambioDeCampo("reemplazada_por", null, nueva.Id.ToString()), anulada.Cambios);
        Assert.Contains(new CambioDeCampo("equipos_movidos", null, "1"), anulada.Cambios);
        Assert.Contains(new CambioDeCampo("reparaciones_movidas", null, "1"), anulada.Cambios);
        Assert.Contains(new CambioDeCampo("cuenta_web", "ana@x.com", null), anulada.Cambios);
        Assert.Contains(anulada.Cambios, c => c.Campo == "codigo_seguimiento");

        var reemplaza = Registro(EntidadesAuditadas.Cliente, nueva.Id, AccionesAuditadas.ReemplazaAnulada);
        Assert.Contains(new CambioDeCampo("anulada", null, vieja.Id.ToString()), reemplaza.Cambios);
        Assert.Contains(new CambioDeCampo("equipos_recibidos", null, "1"), reemplaza.Cambios);
        Assert.Contains(new CambioDeCampo("reparaciones_recibidas", null, "1"), reemplaza.Cambios);
        Assert.Contains(new CambioDeCampo("cuenta_web", null, "ana@x.com"), reemplaza.Cambios);
        Assert.DoesNotContain(reemplaza.Cambios, c => c.Nuevo?.Contains("huella") == true);

        Registro(EntidadesAuditadas.Cliente, nueva.Id, AccionesAuditadas.Creado);
        var vinculo = Registro(EntidadesAuditadas.CuentaCliente, cuenta.Id, AccionesAuditadas.Vinculada);
        Assert.Equal(UsuarioId, vinculo.UsuarioId);
        Assert.Equal(new CambioDeCampo("cliente", vieja.Id.ToString(), nueva.Id.ToString()), Assert.Single(vinculo.Cambios));

        // Las dos fichas y la cuenta se bloquean en una sola transacción.
        var bloqueo = Assert.Single(_clientes.Bloqueos);
        Assert.Equal(vieja.Id, Assert.Single(bloqueo.Clientes));
    }

    [Fact]
    public async Task Anular_una_ficha_sin_equipos_ni_codigo_ni_cuenta_igual_la_anula_y_cuenta_cero()
    {
        var vieja = Ficha();

        var resultado = await Crear(Permisos.ClientesAnular).HandleAsync(Alta(anular: vieja.Id), default);

        Assert.True(resultado.EsExitoso);
        Assert.True(vieja.EstaAnulada);
        Assert.Null(resultado.Valor!.CuentaWeb);
        Assert.Null(resultado.Valor.CodigoSeguimientoGeneradoEn);
        var anulada = Registro(EntidadesAuditadas.Cliente, vieja.Id, AccionesAuditadas.Anulada);
        Assert.Contains(new CambioDeCampo("equipos_movidos", null, "0"), anulada.Cambios);
        Assert.DoesNotContain(anulada.Cambios, c => c.Campo is "codigo_seguimiento" or "cuenta_web");
        Assert.DoesNotContain(_auditoria.Registros, r => r.Entidad == EntidadesAuditadas.CuentaCliente);
    }

    [Fact]
    public async Task Anular_una_ficha_ya_anulada_responde_409_ficha_anulada_y_no_crea_nada()
    {
        var vieja = FichaAnulada();
        var antes = _clientes.Clientes.Count;

        var resultado = await Crear(Permisos.ClientesAnular).HandleAsync(Alta(anular: vieja.Id), default);

        Assert.Equal(TipoError.Conflicto, resultado.Error!.Tipo);
        Assert.Equal("ficha_anulada", resultado.Error.Codigo);
        Assert.Equal(antes, _clientes.Clientes.Count);
        Assert.Empty(_auditoria.Registros);
    }

    [Fact]
    public async Task Anular_una_ficha_inexistente_responde_404()
    {
        var resultado = await Crear(Permisos.ClientesAnular).HandleAsync(Alta(anular: Guid.NewGuid()), default);

        Assert.Equal(TipoError.NoEncontrado, resultado.Error!.Tipo);
        Assert.Equal("cliente_inexistente", resultado.Error.Codigo);
        Assert.Empty(_clientes.Clientes);
    }

    [Fact]
    public async Task Anular_una_ficha_vinculada_con_otra_cuenta_web_responde_409_y_no_hace_nada()
    {
        var vieja = Ficha();
        var deLaVieja = Cuenta("ana@x.com", vieja.Id);
        var otra = Cuenta("otra@x.com");

        var resultado = await Crear(Permisos.ClientesAnular)
            .HandleAsync(Alta(cuentaWebId: otra.Id, anular: vieja.Id), default);

        Assert.Equal(TipoError.Conflicto, resultado.Error!.Tipo);
        Assert.Equal("ficha_vinculada_a_otra_cuenta", resultado.Error.Codigo);
        Assert.Single(_clientes.Clientes);
        Assert.False(vieja.EstaAnulada);
        Assert.Equal(vieja.Id, deLaVieja.ClienteId);
        Assert.Null(otra.ClienteId);
        Assert.Empty(_auditoria.Registros);
    }

    [Fact]
    public async Task Anular_desde_la_misma_cuenta_web_de_la_anterior_la_pasa_a_la_nueva()
    {
        var vieja = Ficha();
        var cuenta = Cuenta("ana@x.com", vieja.Id);

        var resultado = await Crear(Permisos.ClientesAnular)
            .HandleAsync(Alta(cuentaWebId: cuenta.Id, anular: vieja.Id), default);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(resultado.Valor!.Id, cuenta.ClienteId);
        Assert.True(vieja.EstaAnulada);
    }

    // ---- Crear la ficha desde una cuenta web ----

    [Fact]
    public async Task Crear_desde_una_cuenta_web_vincula_la_ficha_nueva_y_audita_en_las_dos()
    {
        var cuenta = Cuenta("ana@x.com");

        var resultado = await Crear(Permisos.ClientesCrear).HandleAsync(Alta(cuentaWebId: cuenta.Id), default);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(resultado.Valor!.Id, cuenta.ClienteId);
        Assert.Equal(Ahora, cuenta.VinculadaEn);
        Assert.Equal("ana@x.com", resultado.Valor.CuentaWeb!.Email);
        var enLaFicha = Registro(EntidadesAuditadas.Cliente, resultado.Valor.Id, AccionesAuditadas.CuentaWebVinculada);
        Assert.Equal(new CambioDeCampo("cuenta_web", null, "ana@x.com"), Assert.Single(enLaFicha.Cambios));
        var enLaCuenta = Registro(EntidadesAuditadas.CuentaCliente, cuenta.Id, AccionesAuditadas.Vinculada);
        Assert.Equal(UsuarioId, enLaCuenta.UsuarioId);
        Assert.Equal(1, _cuentas.Guardados);
    }

    [Fact]
    public async Task Crear_desde_una_cuenta_vinculada_inexistente_o_del_personal_no_crea_la_ficha()
    {
        var conFicha = Cuenta("ana@x.com", Ficha().Id);
        var personal = Cuenta("personal@x.com");
        _cuentas.EmailsDelPersonal.Add("personal@x.com");

        var yaVinculada = await Crear().HandleAsync(Alta(cuentaWebId: conFicha.Id, permitirDuplicado: true), default);
        var inexistente = await Crear().HandleAsync(Alta(cuentaWebId: Guid.NewGuid(), permitirDuplicado: true), default);
        var delPersonal = await Crear().HandleAsync(Alta(cuentaWebId: personal.Id, permitirDuplicado: true), default);

        Assert.Equal("cuenta_ya_vinculada", yaVinculada.Error!.Codigo);
        Assert.Equal(TipoError.Conflicto, yaVinculada.Error.Tipo);
        Assert.Equal("cuenta_inexistente", inexistente.Error!.Codigo);
        Assert.Equal(TipoError.NoEncontrado, inexistente.Error.Tipo);
        Assert.Equal("cuenta_inexistente", delPersonal.Error!.Codigo);
        Assert.Single(_clientes.Clientes);
        Assert.Null(personal.ClienteId);
    }

    [Fact]
    public async Task Telefono_duplicado_ignora_fichas_anuladas_y_muestra_la_cuenta_web_de_cada_coincidencia()
    {
        FichaAnulada();
        var vigente = Ficha("Ana", "Gómez");
        Cuenta("ana@x.com", vigente.Id);

        var resultado = await Crear(Permisos.ClientesCrear).HandleAsync(Alta(), default);

        Assert.Equal("telefono_duplicado", resultado.Error!.Codigo);
        var coincidencias = Assert.IsType<List<ClienteResumenDto>>(resultado.Error.Datos!["coincidencias"]);
        var unica = Assert.Single(coincidencias);
        Assert.Equal(vigente.Id, unica.Id);
        Assert.Equal("ana@x.com", unica.CuentaWeb!.Email);
        Assert.Null(unica.Anulada);
    }

    // ---- Vincular y desvincular por el personal ----

    [Fact]
    public async Task Vincular_una_ficha_existente_con_una_cuenta_web_audita_en_las_dos_y_repetirlo_no_cambia_nada()
    {
        var ficha = Ficha();
        var cuenta = Cuenta("ana@x.com");

        var resultado = await Vincular().HandleAsync(new VincularCuentaWebCommand(ficha.Id, cuenta.Id), default);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(ficha.Id, cuenta.ClienteId);
        Assert.Equal(new CuentaWebVinculadaDto(cuenta.Id, "ana@x.com"), resultado.Valor!.CuentaWeb);
        Assert.Equal(UsuarioId, Registro(EntidadesAuditadas.CuentaCliente, cuenta.Id, AccionesAuditadas.Vinculada).UsuarioId);
        Registro(EntidadesAuditadas.Cliente, ficha.Id, AccionesAuditadas.CuentaWebVinculada);
        Assert.Equal(ficha.Id, Assert.Single(Assert.Single(_clientes.Bloqueos).Clientes));

        var otraVez = await Vincular().HandleAsync(new VincularCuentaWebCommand(ficha.Id, cuenta.Id), default);

        Assert.True(otraVez.EsExitoso);
        Assert.Equal(2, _auditoria.Registros.Count);
        Assert.Equal(1, _cuentas.Guardados);
    }

    [Fact]
    public async Task Vincular_responde_409_si_la_cuenta_o_la_ficha_ya_estan_vinculadas()
    {
        var ficha = Ficha();
        var otraFicha = Ficha("Luis", "Gómez", "3498 222222");
        var cuentaDeOtra = Cuenta("luis@x.com", otraFicha.Id);
        Cuenta("ana@x.com", ficha.Id);
        var libre = Cuenta("libre@x.com");

        var cuentaOcupada = await Vincular().HandleAsync(new VincularCuentaWebCommand(ficha.Id, cuentaDeOtra.Id), default);
        var fichaOcupada = await Vincular().HandleAsync(new VincularCuentaWebCommand(ficha.Id, libre.Id), default);

        Assert.Equal("cuenta_ya_vinculada", cuentaOcupada.Error!.Codigo);
        Assert.Equal("cliente_ya_vinculado", fichaOcupada.Error!.Codigo);
        Assert.Equal(TipoError.Conflicto, fichaOcupada.Error.Tipo);
        Assert.Null(libre.ClienteId);
        Assert.Equal(otraFicha.Id, cuentaDeOtra.ClienteId);
        Assert.Empty(_auditoria.Registros);
    }

    [Fact]
    public async Task Vincular_responde_404_si_la_ficha_esta_anulada_o_no_existe_o_la_cuenta_no_existe()
    {
        var anulada = FichaAnulada();
        var ficha = Ficha("Eva", "Ruiz", "3498 333333");
        var cuenta = Cuenta("ana@x.com");

        var conAnulada = await Vincular().HandleAsync(new VincularCuentaWebCommand(anulada.Id, cuenta.Id), default);
        var sinFicha = await Vincular().HandleAsync(new VincularCuentaWebCommand(Guid.NewGuid(), cuenta.Id), default);
        var sinCuenta = await Vincular().HandleAsync(new VincularCuentaWebCommand(ficha.Id, Guid.NewGuid()), default);

        Assert.Equal("cliente_inexistente", conAnulada.Error!.Codigo);
        Assert.Equal(TipoError.NoEncontrado, conAnulada.Error.Tipo);
        Assert.Equal("cliente_inexistente", sinFicha.Error!.Codigo);
        Assert.Equal("cuenta_inexistente", sinCuenta.Error!.Codigo);
        Assert.Null(cuenta.ClienteId);
    }

    [Fact]
    public async Task Vincular_traduce_la_carrera_del_indice_unico_a_409_cliente_ya_vinculado()
    {
        var ficha = Ficha();
        var cuenta = Cuenta("ana@x.com");
        _cuentas.FallaPorClienteVinculado = true;

        var resultado = await Vincular().HandleAsync(new VincularCuentaWebCommand(ficha.Id, cuenta.Id), default);

        Assert.Equal("cliente_ya_vinculado", resultado.Error!.Codigo);
    }

    [Fact]
    public async Task Desvincular_quita_el_vinculo_y_audita_en_las_dos_y_sin_vinculo_no_hace_nada()
    {
        var ficha = Ficha();
        var cuenta = Cuenta("ana@x.com", ficha.Id);

        var resultado = await Desvincular().HandleAsync(ficha.Id, default);

        Assert.True(resultado.EsExitoso);
        Assert.Null(resultado.Valor!.CuentaWeb);
        Assert.Null(cuenta.ClienteId);
        var enLaCuenta = Registro(EntidadesAuditadas.CuentaCliente, cuenta.Id, AccionesAuditadas.Desvinculada);
        Assert.Equal(UsuarioId, enLaCuenta.UsuarioId);
        Assert.Equal(new CambioDeCampo("cliente", ficha.Id.ToString(), null), Assert.Single(enLaCuenta.Cambios));
        var enLaFicha = Registro(EntidadesAuditadas.Cliente, ficha.Id, AccionesAuditadas.CuentaWebDesvinculada);
        Assert.Equal(new CambioDeCampo("cuenta_web", "ana@x.com", null), Assert.Single(enLaFicha.Cambios));

        var otraVez = await Desvincular().HandleAsync(ficha.Id, default);

        Assert.True(otraVez.EsExitoso);
        Assert.Equal(2, _auditoria.Registros.Count);
        Assert.Equal(1, _cuentas.Guardados);
    }

    [Fact]
    public async Task Desvincular_una_ficha_anulada_responde_409_y_una_inexistente_404()
    {
        var anulada = FichaAnulada();

        var conAnulada = await Desvincular().HandleAsync(anulada.Id, default);
        var inexistente = await Desvincular().HandleAsync(Guid.NewGuid(), default);

        Assert.Equal("ficha_anulada", conAnulada.Error!.Codigo);
        Assert.Equal("cliente_inexistente", inexistente.Error!.Codigo);
    }

    // ---- Cuentas web sin ficha ----

    [Fact]
    public async Task Listar_cuentas_web_excluye_las_que_tienen_ficha_y_las_del_personal_y_busca_por_varios_campos()
    {
        var sinFicha = Cuenta("ana@x.com", apellido: "Pérez", telefono: "3498 555555");
        Cuenta("con-ficha@x.com", Ficha().Id);
        Cuenta("personal@x.com");
        _cuentas.EmailsDelPersonal.Add("personal@x.com");
        var handler = new ListarCuentasWebHandler(_cuentas);

        var todas = await handler.HandleAsync(null, new PageRequest(), default);
        var porApellido = await handler.HandleAsync("pérez", new PageRequest(), default);
        var porEmail = await handler.HandleAsync("ANA@X", new PageRequest(), default);
        var porTelefono = await handler.HandleAsync("555555", new PageRequest(), default);
        var nada = await handler.HandleAsync("zzz", new PageRequest(), default);

        var item = Assert.Single(todas.Items);
        Assert.Equal(
            new CuentaWebDto(sinFicha.Id, "ana@x.com", "Ana", "Pérez", "3498 555555", "San Justo", "Santa Fe", sinFicha.CreadaEn),
            item);
        Assert.Equal(sinFicha.Id, Assert.Single(porApellido.Items).Id);
        Assert.Equal(sinFicha.Id, Assert.Single(porEmail.Items).Id);
        Assert.Equal(sinFicha.Id, Assert.Single(porTelefono.Items).Id);
        Assert.Empty(nada.Items);
    }

    [Fact]
    public async Task Obtener_una_cuenta_web_responde_404_si_no_existe_o_es_del_personal()
    {
        var cuenta = Cuenta("ana@x.com");
        var personal = Cuenta("personal@x.com");
        _cuentas.EmailsDelPersonal.Add("personal@x.com");
        var handler = new ObtenerCuentaWebHandler(_cuentas);

        Assert.Equal("ana@x.com", (await handler.HandleAsync(cuenta.Id, default)).Valor!.Email);
        Assert.Equal("cuenta_inexistente", (await handler.HandleAsync(personal.Id, default)).Error!.Codigo);
        Assert.Equal("cuenta_inexistente", (await handler.HandleAsync(Guid.NewGuid(), default)).Error!.Codigo);
    }

    // ---- Fichas anuladas en listados y en la ficha ----

    [Fact]
    public async Task Buscar_clientes_excluye_anuladas_y_muestra_la_cuenta_web()
    {
        var anulada = FichaAnulada();
        var vigente = Ficha("Eva", "Ruiz", "3498 333333");
        Cuenta("eva@x.com", vigente.Id);

        var pagina = await new BuscarClientesHandler(_clientes, _cuentas).HandleAsync(null, new PageRequest(), default);

        Assert.DoesNotContain(pagina.Items, c => c.Id == anulada.Id);
        Assert.Equal(2, pagina.TotalCount);
        Assert.Equal("eva@x.com", Assert.Single(pagina.Items, c => c.Id == vigente.Id).CuentaWeb!.Email);
        Assert.All(pagina.Items, c => Assert.Null(c.Anulada));
    }

    [Fact]
    public async Task Obtener_una_ficha_anulada_la_devuelve_con_la_ficha_que_la_reemplazo()
    {
        var anulada = FichaAnulada();

        var resultado = await new ObtenerClienteHandler(_clientes, _cuentas).HandleAsync(anulada.Id, default);

        Assert.True(resultado.EsExitoso);
        var datos = resultado.Valor!.Anulada!;
        Assert.Equal(Ahora.AddDays(-1), datos.En);
        Assert.Equal(anulada.ReemplazadaPorClienteId, datos.ReemplazadaPorId);
        Assert.Equal("Gómez, Luis", datos.ReemplazadaPorNombre);
        Assert.Null(resultado.Valor.CuentaWeb);
    }

    [Fact]
    public async Task Las_mutaciones_sobre_una_ficha_anulada_responden_409_ficha_anulada()
    {
        var anulada = FichaAnulada();
        var local = new LocalFijo(LocalId);
        var usuario = new UsuarioFijo(UsuarioId);
        var reloj = new RelojFijo(Ahora);

        var editar = await new ActualizarClienteHandler(_clientes, _cuentas, _auditoria, local, usuario, reloj)
            .HandleAsync(new ActualizarClienteCommand(anulada.Id, "Ana", "Gómez", Telefono, null, null, null, true), default);
        var equipo = await new CrearDispositivoHandler(_clientes, _dispositivos, _auditoria, local, usuario, reloj)
            .HandleAsync(new CrearDispositivoCommand(anulada.Id, "Apple", "iPhone 13", null, null, null, null), default);
        var generar = await new GenerarCodigoSeguimientoHandler(_clientes, _auditoria, new CifradoDePrueba(), local, usuario, reloj)
            .HandleAsync(anulada.Id, default);
        var consultar = await new ConsultarCodigoSeguimientoHandler(_clientes, _auditoria, new CifradoDePrueba(), local, usuario, reloj)
            .HandleAsync(anulada.Id, default);
        var orden = await new RecibirEquipoHandler(
                Operaciones.OperacionesEnMemoria.Nuevas(),
                _ordenes,
                _clientes,
                _dispositivos,
                _auditoria,
                new DirectorioFijo([]),
                new CifradoDePrueba(),
                local,
                usuario,
                reloj,
                Notificadores.SinDestinatarios(_clientes, _dispositivos))
            .HandleAsync(
                new RecibirEquipoCommand(
                    anulada.Id,
                    null,
                    new EquipoNuevo("Apple", "iPhone 13", null, null, null),
                    "No carga",
                    [TiposDeReparacion.ConectorDeCarga],
                    null,
                    null,
                    null,
                    null,
                    null),
                default);

        foreach (var error in new[] { editar.Error, equipo.Error, generar.Error, consultar.Error, orden.Error })
        {
            Assert.Equal(TipoError.Conflicto, error!.Tipo);
            Assert.Equal("ficha_anulada", error.Codigo);
        }

        Assert.Empty(_dispositivos.Dispositivos);
        Assert.Empty(_ordenes.Ordenes);
        Assert.Empty(_auditoria.Registros);
        Assert.Equal("Pérez", anulada.Apellido);
    }

    [Fact]
    public async Task El_codigo_de_una_ficha_anulada_ya_no_la_encuentra()
    {
        var vieja = Ficha();
        vieja.AsignarCodigoSeguimiento("huella", "cifrado", Ahora);

        await Crear(Permisos.ClientesAnular).HandleAsync(Alta(anular: vieja.Id), default);

        var encontrada = await _clientes.ObtenerPorHuellaDeCodigoAsync("huella", default);
        Assert.NotNull(encontrada);
        Assert.NotEqual(vieja.Id, encontrada.Id);
        Assert.False(encontrada.EstaAnulada);
    }
}
