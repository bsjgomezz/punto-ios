using PuntoIOS.Application.Common.Results;
using PuntoIOS.Application.Features.Identidad.EliminarUsuario;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.UnitTests.Clientes;

namespace PuntoIOS.UnitTests.Identidad;

public class EliminarUsuarioHandlerTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);

    private readonly Rol _admin = Roles.Administrador();
    private readonly Rol _tecnico = Roles.Tecnico();
    private readonly UsuarioRepositorioEnMemoria _repo = new();

    private readonly AuditoriaRepoEnMemoria _auditoria = new();

    /// <summary>Quien llama es otro usuario (no el que se borra).</summary>
    private EliminarUsuarioHandler Eliminar(Guid? quien = null) => new(
        _repo, _auditoria, new LocalFijo(Guid.CreateVersion7()), new UsuarioFijo(quien ?? Guid.NewGuid()), new RelojFijo(Ahora));

    [Fact]
    public async Task Quien_no_es_administrador_no_puede_eliminar_a_uno()
    {
        var admin = Usuario.Registrar("admin@x.com", "Admin", _admin, Ahora);
        _repo.Usuarios.Add(admin);

        var resultado = await Eliminar().HandleAsync(new EliminarUsuarioCommand(admin.Id), default);

        Assert.Equal(TipoError.Prohibido, resultado.Error!.Tipo);
        Assert.Equal("solo_administrador", resultado.Error.Codigo);
        Assert.Empty(_auditoria.Registros);
        Assert.Single(_repo.Usuarios);
        Assert.Equal(0, _repo.Guardados);
    }

    [Fact]
    public async Task Con_dos_administradores_se_puede_eliminar_uno_sin_actividad()
    {
        var a = Usuario.Registrar("a@x.com", "A", _admin, Ahora);
        var b = Usuario.Registrar("b@x.com", "B", _admin, Ahora);
        _repo.Usuarios.AddRange([a, b]);

        var resultado = await Eliminar(b.Id).HandleAsync(new EliminarUsuarioCommand(a.Id), default);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(a.Id, resultado.Valor);
        Assert.Same(b, Assert.Single(_repo.Usuarios));
        Assert.Equal(1, _repo.Guardados);
    }

    [Fact]
    public async Task Un_usuario_con_actividad_no_se_elimina()
    {
        var tecnico = Usuario.Registrar("t@x.com", "T", _tecnico, Ahora);
        _repo.Usuarios.Add(tecnico);
        _repo.ConActividad.Add(tecnico.Id);

        var resultado = await Eliminar().HandleAsync(new EliminarUsuarioCommand(tecnico.Id), default);

        Assert.Equal("usuario_con_historial", resultado.Error!.Codigo);
        Assert.Single(_repo.Usuarios);
        Assert.Equal(0, _repo.Guardados);
    }
}
