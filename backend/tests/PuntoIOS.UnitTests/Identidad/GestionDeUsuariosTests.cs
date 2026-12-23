using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Identidad.ActualizarUsuario;
using PuntoIOS.Application.Features.Identidad.RegistrarUsuario;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.UnitTests.Clientes;

namespace PuntoIOS.UnitTests.Identidad;

public class GestionDeUsuariosTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 7, 12, 0, 0, TimeSpan.Zero);

    private readonly Rol _admin = Roles.Administrador();
    private readonly Rol _tecnico = Roles.Tecnico();
    private readonly UsuarioRepositorioEnMemoria _repo = new();
    private readonly AuditoriaRepoEnMemoria _auditoria = new();
    private readonly LocalFijo _local = new(Guid.CreateVersion7());
    private readonly Usuario _jefe;

    /// <summary>Quien hace los cambios es, salvo que la prueba diga otra cosa, un Administrador activo.</summary>
    public GestionDeUsuariosTests()
    {
        _jefe = Usuario.Registrar("jefe@x.com", "Jefe", _admin, Ahora);
        _repo.Usuarios.Add(_jefe);
    }

    private RegistrarUsuarioHandler Registrar() =>
        new(_repo, new RolRepositorioEnMemoria(_admin, _tecnico), _auditoria, _local, new UsuarioFijo(_jefe.Id), new RelojFijo(Ahora));

    private ActualizarUsuarioHandler Actualizar(Guid? usuarioActual = null) =>
        new(
            _repo,
            new RolRepositorioEnMemoria(_admin, _tecnico),
            _auditoria,
            _local,
            new UsuarioFijo(usuarioActual ?? _jefe.Id),
            new RelojFijo(Ahora));

    [Fact]
    public async Task Registrar_crea_el_usuario_con_email_normalizado()
    {
        var resultado = await Registrar().HandleAsync(new RegistrarUsuarioCommand(" Ana@Taller.com ", "Ana", _tecnico.Id), default);

        Assert.True(resultado.EsExitoso);
        Assert.Equal("ana@taller.com", resultado.Valor!.Email);
        Assert.Equal(RolesDeSistema.Tecnico, resultado.Valor.Rol);
        Assert.False(resultado.Valor.Vinculado);
        Assert.Single(_repo.Usuarios, u => u != _jefe);
    }

    [Theory]
    [InlineData("no-es-un-email")]
    [InlineData("")]
    [InlineData("a b@c.com")]
    public async Task Registrar_rechaza_emails_invalidos(string email)
    {
        var resultado = await Registrar().HandleAsync(new RegistrarUsuarioCommand(email, "Ana", _tecnico.Id), default);

        Assert.Equal(TipoError.Validacion, resultado.Error!.Tipo);
        Assert.Same(_jefe, Assert.Single(_repo.Usuarios));
    }

    [Fact]
    public async Task Registrar_rechaza_rol_inexistente_y_email_duplicado()
    {
        var rolInexistente = await Registrar().HandleAsync(new RegistrarUsuarioCommand("a@b.com", "A", Guid.NewGuid()), default);
        Assert.Equal("rol_inexistente", rolInexistente.Error!.Codigo);

        await Registrar().HandleAsync(new RegistrarUsuarioCommand("a@b.com", "A", _tecnico.Id), default);
        var duplicado = await Registrar().HandleAsync(new RegistrarUsuarioCommand("A@B.com", "Otra", _tecnico.Id), default);

        Assert.Equal(TipoError.Conflicto, duplicado.Error!.Tipo);
        Assert.Single(_repo.Usuarios, u => u != _jefe);
    }

    [Fact]
    public async Task Actualizar_cambia_rol_y_estado()
    {
        var usuario = Usuario.Registrar("t@x.com", "T", _tecnico, Ahora);
        _repo.Usuarios.Add(usuario);

        var resultado = await Actualizar().HandleAsync(new ActualizarUsuarioCommand(usuario.Id, _admin.Id, false), default);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(RolesDeSistema.AdministradorId, usuario.RolId);
        Assert.False(usuario.Activo);
    }

    [Fact]
    public async Task Actualizar_usuario_inexistente_responde_no_encontrado()
    {
        var resultado = await Actualizar().HandleAsync(new ActualizarUsuarioCommand(Guid.NewGuid(), null, false), default);

        Assert.Equal(TipoError.NoEncontrado, resultado.Error!.Tipo);
    }

    [Fact]
    public async Task Un_administrador_ya_desactivado_no_saca_al_que_queda()
    {
        // Otro Administrador que ya no está activo no cuenta, y tampoco puede hacer el cambio: el que queda es el último.
        var admin = Usuario.Registrar("admin@x.com", "Admin", _admin, Ahora);
        _repo.Usuarios.Add(admin);
        _jefe.Desactivar();

        var desactivar = await Actualizar().HandleAsync(new ActualizarUsuarioCommand(admin.Id, null, false), default);
        var degradar = await Actualizar().HandleAsync(new ActualizarUsuarioCommand(admin.Id, _tecnico.Id, null), default);

        Assert.Equal("solo_administrador", desactivar.Error!.Codigo);
        Assert.Equal("solo_administrador", degradar.Error!.Codigo);
        Assert.True(admin.Activo);
        Assert.Equal(RolesDeSistema.AdministradorId, admin.RolId);
    }

    [Fact]
    public async Task Con_dos_administradores_se_puede_desactivar_uno()
    {
        var a = Usuario.Registrar("a@x.com", "A", _admin, Ahora);
        var b = Usuario.Registrar("b@x.com", "B", _admin, Ahora);
        _repo.Usuarios.AddRange([a, b]);

        var resultado = await Actualizar().HandleAsync(new ActualizarUsuarioCommand(a.Id, null, false), default);

        Assert.True(resultado.EsExitoso);
        Assert.False(a.Activo);
    }

    [Fact]
    public async Task Un_administrador_no_puede_cambiar_su_propio_rol_ni_desactivarse()
    {
        var a = Usuario.Registrar("a@x.com", "A", _admin, Ahora);
        var b = Usuario.Registrar("b@x.com", "B", _admin, Ahora);
        _repo.Usuarios.AddRange([a, b]);

        var degradar = await Actualizar(a.Id).HandleAsync(
            new ActualizarUsuarioCommand(a.Id, _tecnico.Id, null), default);
        var desactivar = await Actualizar(a.Id).HandleAsync(
            new ActualizarUsuarioCommand(a.Id, null, false), default);

        Assert.Equal("administrador_protegido", degradar.Error!.Codigo);
        Assert.Equal("administrador_protegido", desactivar.Error!.Codigo);
        Assert.True(a.Activo);
        Assert.Equal(RolesDeSistema.AdministradorId, a.RolId);
    }

    [Fact]
    public async Task Un_admin2_no_degrada_a_un_administrador_aunque_tenga_todos_los_permisos()
    {
        var admin = Usuario.Registrar("admin@x.com", "Admin", _admin, Ahora);
        var rolAdmin2 = new Rol(RolesDeSistema.Admin2Id, RolesDeSistema.Admin2, "Todo", true);
        foreach (var permiso in Permisos.Catalogo.Keys)
        {
            rolAdmin2.Conceder(permiso);
        }

        var segundo = Usuario.Registrar("admin2@x.com", "Admin2", rolAdmin2, Ahora);
        _repo.Usuarios.AddRange([admin, segundo]);

        var resultado = await Actualizar(segundo.Id).HandleAsync(
            new ActualizarUsuarioCommand(admin.Id, _tecnico.Id, null), default);

        Assert.Equal(TipoError.Prohibido, resultado.Error!.Tipo);
        Assert.Equal("solo_administrador", resultado.Error.Codigo);
        Assert.Equal(RolesDeSistema.AdministradorId, admin.RolId);
    }
}
