using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Identidad.ActualizarRol;
using PuntoIOS.Application.Features.Identidad.CrearRol;
using PuntoIOS.Application.Features.Identidad.EliminarRol;
using PuntoIOS.Application.Features.Identidad.ListarPermisos;
using PuntoIOS.Domain.Auditoria;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.UnitTests.Clientes;

namespace PuntoIOS.UnitTests.Identidad;

public class GestionDeRolesTests
{
    private static readonly Guid LocalId = Guid.CreateVersion7();
    private static readonly Guid UsuarioId = Guid.CreateVersion7();
    private static readonly DateTimeOffset Ahora = new(2026, 11, 30, 3, 0, 0, TimeSpan.Zero);

    /// <summary>Quien edita los roles: tiene todos los permisos, así que los puede dar.</summary>
    private sealed class AdministradorFijo : ICurrentUserAccessor
    {
        public CurrentUser? GetCurrentUser() =>
            new("uid", "a@b.com", true, null, UsuarioId, RolesDeSistema.Administrador, [.. Permisos.Catalogo.Keys]);
    }

    [Fact]
    public void Normalizar_nombre_ignora_mayusculas_acentos_y_espacios()
    {
        Assert.Equal("recepcion/ventas", Rol.NormalizarNombre("  Recepción/Ventas "));
        Assert.Equal("tecnico", Rol.NormalizarNombre("TÉCNICO"));
    }

    [Fact]
    public void Renombrar_y_reemplazar_permisos_valida_los_limites_del_catalogo()
    {
        var rol = new Rol(Guid.CreateVersion7(), "Viejo", "Antes", false);

        rol.Renombrar("  Nuevo Época  ", "Después");
        Assert.Equal("Nuevo Época", rol.Nombre);
        Assert.Equal("nuevo epoca", rol.NombreNormalizado);
        Assert.Equal("Después", rol.Descripcion);

        rol.ReemplazarPermisos([Permisos.ClientesVer, Permisos.ClientesCrear]);
        Assert.Equal([Permisos.ClientesCrear, Permisos.ClientesVer], rol.CodigosDePermisos());

        Assert.Throws<ArgumentException>(() => rol.ReemplazarPermisos(["permiso.inexistente"]));
        Assert.Throws<ArgumentException>(() =>
            rol.ReemplazarPermisos([Permisos.ClientesVer, Permisos.ClientesVer]));
        Assert.Throws<ArgumentException>(() => rol.Renombrar(" ", "x"));
        Assert.Throws<ArgumentException>(() => rol.Renombrar("Válido", new string('x', 201)));
    }

    [Fact]
    public void El_catalogo_agrupado_incluye_cada_permiso_una_sola_vez_y_en_orden()
    {
        Assert.Equal(Permisos.Catalogo.Count, Permisos.Grupos.Count);
        Assert.All(Permisos.Catalogo.Keys, codigo => Assert.True(Permisos.Grupos.ContainsKey(codigo)));
        Assert.Equal(
            Permisos.OrdenDeGrupos.Order(StringComparer.Ordinal),
            Permisos.Grupos.Values.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal));

        var grupos = new ListarPermisosHandler().Handle();

        Assert.Equal(Permisos.OrdenDeGrupos, grupos.Select(g => g.Nombre));
        Assert.Equal(Permisos.Catalogo.Count, grupos.Sum(g => g.Permisos.Count));
        Assert.All(grupos, grupo =>
        {
            Assert.Equal(
                grupo.Permisos.Select(p => p.Codigo).Order(StringComparer.Ordinal),
                grupo.Permisos.Select(p => p.Codigo));
            Assert.All(grupo.Permisos, p =>
            {
                Assert.Equal(grupo.Nombre, p.Grupo);
                Assert.Equal(Permisos.Catalogo[p.Codigo], p.Descripcion);
            });
        });
    }

    [Fact]
    public async Task Crear_rol_registra_la_alta_y_rechaza_nombres_repetidos_sin_acentos()
    {
        var roles = new RolRepositorioEnMemoria(Roles.Administrador());
        var auditoria = new AuditoriaRepoEnMemoria();
        var handler = new CrearRolHandler(
            roles, auditoria, new LocalFijo(LocalId), new AdministradorFijo(), new RelojFijo(Ahora));

        var creado = await handler.HandleAsync(
            new CrearRolCommand("  Ventas Época ", "Vende", [Permisos.ClientesVer]), CancellationToken.None);

        Assert.True(creado.EsExitoso);
        Assert.Equal("Ventas Época", creado.Valor!.Nombre);
        Assert.Equal("ventas epoca", roles.Roles.Single(r => r.Id == creado.Valor.Id).NombreNormalizado);
        var alta = Assert.Single(auditoria.Registros);
        Assert.Equal(EntidadesAuditadas.Rol, alta.Entidad);
        Assert.Equal(AccionesAuditadas.Creado, alta.Accion);
        Assert.Equal(UsuarioId, alta.UsuarioId);
        Assert.Equal(LocalId, alta.LocalId);
        Assert.Contains(new CambioDeCampo("permisos_agregados", null, Permisos.ClientesVer), alta.Cambios);

        var repetido = await handler.HandleAsync(
            new CrearRolCommand("véntas época", "Otro", [Permisos.ClientesVer]), CancellationToken.None);

        Assert.False(repetido.EsExitoso);
        Assert.Equal("rol_duplicado", repetido.Error!.Codigo);
    }

    [Fact]
    public async Task Actualizar_rol_controla_version_y_no_toca_los_permisos_del_administrador()
    {
        var administrador = Roles.Administrador();
        var roles = new RolRepositorioEnMemoria(administrador);
        var auditoria = new AuditoriaRepoEnMemoria();
        var handler = new ActualizarRolHandler(
            roles, auditoria, new LocalFijo(LocalId), new AdministradorFijo(), new RelojFijo(Ahora));

        var sinPermiso = await handler.HandleAsync(
            new ActualizarRolCommand(
                administrador.Id, administrador.Nombre, "Todo",
                Permisos.Catalogo.Keys.Except([Permisos.RolesGestionar]).ToList(), "0"),
            CancellationToken.None);

        Assert.False(sinPermiso.EsExitoso);
        Assert.Equal("rol_administrador_protegido", sinPermiso.Error!.Codigo);

        var inexistente = await handler.HandleAsync(
            new ActualizarRolCommand(Guid.NewGuid(), "Otro nombre", "Nueva descripción", [], "0"),
            CancellationToken.None);
        Assert.False(inexistente.EsExitoso);
        Assert.Equal("rol_inexistente", inexistente.Error!.Codigo);

        var descripcion = await handler.HandleAsync(
            new ActualizarRolCommand(
                administrador.Id, administrador.Nombre, "Acceso total (revisado)", Permisos.Catalogo.Keys.ToList(), "0"),
            CancellationToken.None);

        Assert.True(descripcion.EsExitoso);
        Assert.Equal(Permisos.Catalogo.Count, descripcion.Valor!.Permisos.Count);
        Assert.Contains(new CambioDeCampo("descripcion", "Todo", "Acceso total (revisado)"),
            auditoria.Registros.Single().Cambios);

        var otro = new Rol(Guid.CreateVersion7(), "Consulta", "Solo leer", false);
        var repoConcurrente = new RolRepositorioEnMemoria(otro) { FallaPorConcurrencia = true };
        var concurrente = await new ActualizarRolHandler(
                repoConcurrente, new AuditoriaRepoEnMemoria(), new LocalFijo(LocalId),
                new AdministradorFijo(), new RelojFijo(Ahora))
            .HandleAsync(
                new ActualizarRolCommand(otro.Id, "Otra", "Cambio", [Permisos.ClientesVer], "0"),
                CancellationToken.None);

        Assert.False(concurrente.EsExitoso);
        Assert.Equal("rol_modificado", concurrente.Error!.Codigo);
    }

    [Fact]
    public async Task Eliminar_rol_no_toca_roles_de_sistema_ni_roles_con_usuarios()
    {
        var administrador = Roles.Administrador();
        var tecnico = Roles.Tecnico();
        var configurable = new Rol(Guid.CreateVersion7(), "Consulta", "Solo leer", false);
        var roles = new RolRepositorioEnMemoria(administrador, tecnico, configurable);
        var auditoria = new AuditoriaRepoEnMemoria();
        var handler = new EliminarRolHandler(
            roles, auditoria, new LocalFijo(LocalId), new AdministradorFijo(), new RelojFijo(Ahora));

        var admin = await handler.HandleAsync(new EliminarRolCommand(administrador.Id), CancellationToken.None);
        Assert.Equal("rol_administrador_protegido", admin.Error!.Codigo);

        var sistema = await handler.HandleAsync(new EliminarRolCommand(tecnico.Id), CancellationToken.None);
        Assert.Equal("rol_de_sistema", sistema.Error!.Codigo);

        roles.CantidadesDeUsuarios[configurable.Id] = 2;
        var conUsuarios = await handler.HandleAsync(new EliminarRolCommand(configurable.Id), CancellationToken.None);
        Assert.Equal("rol_con_usuarios", conUsuarios.Error!.Codigo);
        Assert.Equal(2, conUsuarios.Error!.Datos!["cantidadUsuarios"]);

        roles.CantidadesDeUsuarios[configurable.Id] = 0;
        var borrado = await handler.HandleAsync(new EliminarRolCommand(configurable.Id), CancellationToken.None);
        Assert.True(borrado.EsExitoso);
        Assert.DoesNotContain(configurable, roles.Roles);
        Assert.Equal(AccionesAuditadas.Eliminado, Assert.Single(auditoria.Registros).Accion);
    }
}
