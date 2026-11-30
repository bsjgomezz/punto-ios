using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Identidad.ObtenerSesion;
using PuntoIOS.Domain.Cuentas;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.UnitTests.Identidad;

public class ObtenerSesionHandlerTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 7, 12, 0, 0, TimeSpan.Zero);

    private readonly UsuarioRepositorioEnMemoria _usuarios = new();
    private readonly CuentaClienteRepositorioEnMemoria _cuentas = new();
    private readonly RelojFijo _reloj = new(Ahora);

    private ObtenerSesionHandler Crear() => new(_usuarios, _cuentas, _reloj);

    private Usuario Registrado(string email, bool activo = true)
    {
        var rol = Roles.Administrador();
        var usuario = Usuario.Registrar(email, "Nombre del personal", rol, Ahora);
        usuario.VincularFirebase("uid-personal", Ahora);
        if (!activo)
        {
            usuario.Desactivar();
        }

        _usuarios.Usuarios.Add(usuario);
        return usuario;
    }

    [Fact]
    public async Task Personal_activo_devuelve_tipo_personal_con_nombre_rol_y_permisos()
    {
        Registrado("personal@x.com");
        var resultado = await Crear().HandleAsync(
            new CurrentUser("uid-personal", "personal@x.com", true, "Otro nombre"), default);

        var personal = Assert.IsType<SesionDto.Personal>(resultado);
        Assert.Equal("personal", personal.Tipo);
        Assert.Equal("Nombre del personal", personal.Nombre);
        Assert.Equal(RolesDeSistema.Administrador, personal.Rol);
        Assert.Contains(Permisos.UsuariosGestionar, personal.Permisos);
        Assert.Empty(_cuentas.Cuentas);
    }

    [Fact]
    public async Task Cuenta_nueva_crea_la_cuenta_y_devuelve_tipo_cliente()
    {
        var resultado = await Crear().HandleAsync(
            new CurrentUser("uid-cliente", " Cliente@X.com ", false, " Cliente "), default);

        var cliente = Assert.IsType<SesionDto.Cliente>(resultado);
        Assert.Equal("cliente", cliente.Tipo);
        Assert.Equal("cliente@x.com", cliente.Email);
        Assert.Equal("Cliente", cliente.Nombre);
        var cuenta = Assert.Single(_cuentas.Cuentas);
        Assert.Equal("uid-cliente", cuenta.FirebaseUid);
        Assert.False(cuenta.EmailVerificado);
        Assert.Equal(Ahora, cuenta.UltimoIngresoEn);
        Assert.Equal(1, _cuentas.Guardados);
    }

    [Fact]
    public async Task Cuenta_sin_email_se_crea_igual_y_devuelve_email_vacio()
    {
        var resultado = await Crear().HandleAsync(new CurrentUser("uid-anonimo", null, false, null), default);

        var cliente = Assert.IsType<SesionDto.Cliente>(resultado);
        Assert.Equal(string.Empty, cliente.Email);
        Assert.Null(cliente.Nombre);
        Assert.Equal(string.Empty, Assert.Single(_cuentas.Cuentas).Email);
    }

    [Fact]
    public async Task Cuenta_existente_no_se_vuelve_a_crear_ni_a_escribir()
    {
        var cuenta = CuentaCliente.Crear("uid-cliente", "cliente@x.com", true, "Cliente", Ahora);
        _cuentas.Cuentas.Add(cuenta);
        var identidad = new CurrentUser("uid-cliente", "cliente@x.com", true, "Cliente");

        await Crear().HandleAsync(identidad, default);

        Assert.Single(_cuentas.Cuentas);
        Assert.Equal(0, _cuentas.Guardados);
    }

    [Fact]
    public async Task Personal_desactivado_cae_a_cliente_y_crea_su_cuenta()
    {
        Registrado("personal@x.com", activo: false);

        var resultado = await Crear().HandleAsync(
            new CurrentUser("uid-personal", "personal@x.com", true, "Usuario de prueba"), default);

        var cliente = Assert.IsType<SesionDto.Cliente>(resultado);
        Assert.Equal("personal@x.com", cliente.Email);
        Assert.Equal("Usuario de prueba", cliente.Nombre);
        Assert.Single(_cuentas.Cuentas);
    }

    [Fact]
    public async Task Otro_uid_con_email_de_personal_no_se_apropia_del_usuario_y_es_cliente()
    {
        Registrado("personal@x.com");

        var resultado = await Crear().HandleAsync(
            new CurrentUser("uid-intruso", "personal@x.com", true, "Intruso"), default);

        Assert.IsType<SesionDto.Cliente>(resultado);
        Assert.Equal("uid-intruso", Assert.Single(_cuentas.Cuentas).FirebaseUid);
    }

    [Fact]
    public async Task Refresca_email_verificado_y_nombre_cuando_cambian()
    {
        var cuenta = CuentaCliente.Crear("uid-cliente", "viejo@x.com", false, "Viejo", Ahora);
        _cuentas.Cuentas.Add(cuenta);
        _reloj.Ahora = Ahora.AddMinutes(1);

        var resultado = await Crear().HandleAsync(
            new CurrentUser("uid-cliente", "Nuevo@X.com", true, "Nuevo"), default);

        Assert.Equal("nuevo@x.com", ((SesionDto.Cliente)resultado).Email);
        Assert.True(cuenta.EmailVerificado);
        Assert.Equal("Nuevo", cuenta.Nombre);
        Assert.Equal(_reloj.Ahora, cuenta.UltimoIngresoEn);
        Assert.Equal(1, _cuentas.Guardados);
    }

    [Fact]
    public async Task El_ingreso_se_registra_como_mucho_cada_15_minutos_si_no_cambian_los_datos()
    {
        var cuenta = CuentaCliente.Crear("uid-cliente", "cliente@x.com", true, "Cliente", Ahora);
        _cuentas.Cuentas.Add(cuenta);
        var identidad = new CurrentUser("uid-cliente", "cliente@x.com", true, "Cliente");

        _reloj.Ahora = Ahora.AddMinutes(5);
        await Crear().HandleAsync(identidad, default);
        Assert.Equal(Ahora, cuenta.UltimoIngresoEn);
        Assert.Equal(0, _cuentas.Guardados);

        _reloj.Ahora = Ahora.AddMinutes(16);
        await Crear().HandleAsync(identidad, default);
        Assert.Equal(Ahora.AddMinutes(16), cuenta.UltimoIngresoEn);
        Assert.Equal(1, _cuentas.Guardados);
    }

    [Fact]
    public async Task Carrera_de_creacion_relee_la_cuenta_ganadora_del_indice_unico()
    {
        var ganadora = CuentaCliente.Crear("uid-cliente", "cliente@x.com", true, "Cliente", Ahora);
        _cuentas.FallaAlGuardar = true;
        _cuentas.UidGanador = ganadora;

        var resultado = await Crear().HandleAsync(
            new CurrentUser("uid-cliente", "cliente@x.com", true, "Cliente"), default);

        Assert.Equal("cliente@x.com", ((SesionDto.Cliente)resultado).Email);
        Assert.Single(_cuentas.Cuentas);
        Assert.Same(ganadora, _cuentas.Cuentas[0]);
        Assert.Equal(Ahora, ganadora.UltimoIngresoEn);
    }
}
