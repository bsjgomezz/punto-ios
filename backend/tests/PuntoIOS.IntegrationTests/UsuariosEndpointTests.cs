using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PuntoIOS.Api.Controllers;
using PuntoIOS.Application.Common.Pagination;
using PuntoIOS.Application.Features.Celulares;
using PuntoIOS.Application.Features.Clientes;
using PuntoIOS.Application.Features.Identidad;
using PuntoIOS.Application.Features.Identidad.Puertos;
using PuntoIOS.Domain.Identidad;
using PuntoIOS.Domain.Locales;
using PuntoIOS.Domain.Notificaciones;
using PuntoIOS.Infrastructure.Persistence;

namespace PuntoIOS.IntegrationTests;

public class UsuariosEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task Los_roles_de_sistema_vienen_sembrados_con_sus_permisos()
    {
        using var api = await TestApi.CrearAsync(postgres);

        var roles = await api.ClienteAdministrador().GetFromJsonAsync<List<RolDto>>("/api/v1/roles");

        Assert.NotNull(roles);
        string[] esperados =
        [
            RolesDeSistema.Administrador, RolesDeSistema.RecepcionVentas, RolesDeSistema.Tecnico,
            RolesDeSistema.Gestion, RolesDeSistema.Admin2,
        ];
        Assert.Equal(esperados.Order(StringComparer.Ordinal), roles.Select(r => r.Nombre).Order(StringComparer.Ordinal));
        Assert.All(roles, r => Assert.True(r.EsDeSistema));
        Assert.Equal(Permisos.Catalogo.Count, roles.Single(r => r.Id == RolesDeSistema.AdministradorId).Permisos.Count);
        Assert.Equal(55, roles.Single(r => r.Id == RolesDeSistema.AdministradorId).Permisos.Count);
        Assert.Equal(Permisos.Catalogo.Count - 2, roles.Single(r => r.Id == RolesDeSistema.Admin2Id).Permisos.Count);
        Assert.Equal(53, roles.Single(r => r.Id == RolesDeSistema.Admin2Id).Permisos.Count);

        // Admin2: todo el catálogo excepto la gestión de roles (S23.7) y deshacer entregas cobradas, que son del Administrador.
        var todos = Permisos.Catalogo.Keys.Order(StringComparer.Ordinal).ToList();
        Assert.Equal(todos, roles.Single(r => r.Id == RolesDeSistema.AdministradorId).Permisos);
        Assert.Equal(todos.Except([Permisos.RolesGestionar, Permisos.EntregasAnular]), roles.Single(r => r.Id == RolesDeSistema.Admin2Id).Permisos);
        Assert.Contains(Permisos.RolesVer, roles.Single(r => r.Id == RolesDeSistema.Admin2Id).Permisos);
        Assert.DoesNotContain(Permisos.RolesGestionar, roles.Single(r => r.Id == RolesDeSistema.Admin2Id).Permisos);

        // Gestión: todo el catálogo menos la administración de usuarios y roles y los retiros personales (F11: solo el
        // Administrador y Admin2 cargan retiros) y los datos bancarios de la tienda (tienda.configurar).
        var gestion = roles.Single(r => r.Id == RolesDeSistema.GestionId);
        Assert.Equal(
            todos.Except(new[]
            {
                Permisos.UsuariosVer, Permisos.UsuariosGestionar, Permisos.RolesVer, Permisos.RolesGestionar,
                Permisos.FinanzasRetiros, Permisos.TiendaConfigurar, Permisos.EntregasAnular,
            }),
            gestion.Permisos);
        Assert.Equal(Permisos.Catalogo.Count - 7, gestion.Permisos.Count);
        Assert.Equal(48, gestion.Permisos.Count);
        Assert.Contains(Permisos.FinanzasVer, gestion.Permisos);
        Assert.Contains(Permisos.FinanzasGastos, gestion.Permisos);
        Assert.Contains(Permisos.CajaOperar, gestion.Permisos);
        Assert.Contains(Permisos.PreciosDefinir, gestion.Permisos);
        foreach (var rolId in new[] { RolesDeSistema.RecepcionVentasId, RolesDeSistema.TecnicoId })
        {
            Assert.DoesNotContain(Permisos.PreciosDefinir, roles.Single(r => r.Id == rolId).Permisos);
            Assert.DoesNotContain(Permisos.EntregasAnular, roles.Single(r => r.Id == rolId).Permisos);
        }

        Assert.DoesNotContain(Permisos.UsuariosVer, gestion.Permisos);
        Assert.DoesNotContain(Permisos.UsuariosGestionar, gestion.Permisos);
        Assert.DoesNotContain(Permisos.RolesVer, gestion.Permisos);
        Assert.DoesNotContain(Permisos.RolesGestionar, gestion.Permisos);
        // Flujo simplificado (Fase 8b): los tres roles de administración tienen las tres acciones de la orden.
        foreach (var rolId in new[] { RolesDeSistema.AdministradorId, RolesDeSistema.Admin2Id, RolesDeSistema.GestionId })
        {
            var permisos = roles.Single(r => r.Id == rolId).Permisos;
            Assert.Contains(Permisos.ReparacionesRecepcion, permisos);
            Assert.Contains(Permisos.ReparacionesTrabajoTecnico, permisos);
            Assert.Contains(Permisos.ReparacionesCancelar, permisos);
        }

        Assert.DoesNotContain("reparaciones.cambiar_estado", Permisos.Catalogo.Keys);
        Assert.DoesNotContain("reparaciones.entregar", Permisos.Catalogo.Keys);
        Assert.Contains(Permisos.ReparacionesReparar, gestion.Permisos);
        Assert.Contains(Permisos.PresupuestosGestionar, gestion.Permisos);
        Assert.Contains(Permisos.CelularesVer, gestion.Permisos);
        Assert.Contains(Permisos.CelularesGestionar, gestion.Permisos);
        Assert.Contains(Permisos.CelularesVerImei, gestion.Permisos);
        Assert.Contains(Permisos.CelularesVerCostos, gestion.Permisos);
        Assert.Contains(Permisos.CelularesVerCostos, roles.Single(r => r.Id == RolesDeSistema.AdministradorId).Permisos);
        Assert.Contains(Permisos.CelularesVerCostos, roles.Single(r => r.Id == RolesDeSistema.Admin2Id).Permisos);
        Assert.Contains(Permisos.AccesoriosVerCostos, gestion.Permisos);
        Assert.Contains(Permisos.AccesoriosVerCostos, roles.Single(r => r.Id == RolesDeSistema.Admin2Id).Permisos);

        // Técnico (13, con presupuestos.mano_de_obra y repuestos.ver desde S29b: consulta el stock de repuestos sin costos) y Recepción/Ventas (24, con
        // clientes.anular desde S23.8b, accesorios desde S23.9, pedidos desde S23.10, celulares.vender desde la Fase 9 y
        // ventas_mostrador.registrar desde S30b y canjes desde el plan canje; descuento y anular quedan para administración) no
        // ven costos de celulares, accesorios ni repuestos: sus listas exactas no incluyen ningún ver_costos. Pedidos (ver y gestionar) y celulares.vender los tienen
        // los mismos roles que accesorios.gestionar; el técnico no reserva ni vende celulares.
        // Ninguno de los dos cancela órdenes; el técnico no recibe ni entrega y Recepción no hace el trabajo técnico.
        Assert.Equal(
            [
                Permisos.AccesoriosVer,
                Permisos.CelularesVer, Permisos.ClientesVer, Permisos.DispositivosVer, Permisos.DispositivosVerImei,
                Permisos.PresupuestosAjustes, Permisos.PresupuestosGestionar, Permisos.PresupuestosManoDeObra,
                Permisos.ReparacionesReparar, Permisos.ReparacionesTrabajoTecnico, Permisos.ReparacionesVer,
                Permisos.ReparacionesVerDesbloqueo,
                Permisos.RepuestosVer,
            ],
            roles.Single(r => r.Id == RolesDeSistema.TecnicoId).Permisos);
        Assert.Equal(
            [
                Permisos.AccesoriosGestionar, Permisos.AccesoriosStock, Permisos.AccesoriosVer,
                Permisos.CajaOperar,
                Permisos.CanjesGestionar, Permisos.CanjesVer,
                Permisos.CelularesVender, Permisos.CelularesVer, Permisos.ClientesAnular, Permisos.ClientesCrear,
                Permisos.ClientesEditar,
                Permisos.ClientesSeguimiento, Permisos.ClientesVer,
                Permisos.DispositivosCrear, Permisos.DispositivosEditar, Permisos.DispositivosVer, Permisos.DispositivosVerImei,
                Permisos.PedidosGestionar, Permisos.PedidosVer,
                Permisos.PresupuestosGestionar, Permisos.PresupuestosManoDeObra, Permisos.ReparacionesCrear, Permisos.ReparacionesRecepcion,
                Permisos.ReparacionesVer,
                Permisos.VentasMostradorRegistrar,
            ],
            roles.Single(r => r.Id == RolesDeSistema.RecepcionVentasId).Permisos);
    }

    [Fact]
    public async Task Listar_devuelve_la_respuesta_paginada()
    {
        using var api = await TestApi.CrearAsync(postgres);
        await api.RegistrarUsuarioAsync("a@x.com", RolesDeSistema.TecnicoId);
        await api.RegistrarUsuarioAsync("b@x.com", RolesDeSistema.TecnicoId);

        var pagina = await api.ClienteAdministrador()
            .GetFromJsonAsync<PagedResult<UsuarioDto>>("/api/v1/usuarios?page=1&pageSize=2");

        Assert.Equal(2, pagina!.Items.Count);
        Assert.Equal(3, pagina.TotalCount); // administrador inicial + 2
        Assert.Equal(2, pagina.TotalPages);
    }

    [Fact]
    public async Task Registrar_crea_el_usuario_y_luego_puede_ingresar_con_su_email_verificado()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();

        var creado = await admin.PostAsJsonAsync("/api/v1/usuarios",
            new RegistrarUsuarioRequest("Nuevo@Taller.com", "Nuevo", RolesDeSistema.TecnicoId));

        Assert.Equal(HttpStatusCode.Created, creado.StatusCode);
        var token = TestApi.CrearToken("uid-nuevo", "nuevo@taller.com");
        Assert.Equal(HttpStatusCode.OK, (await api.Cliente(token).GetAsync("/api/v1/me")).StatusCode);
    }

    [Fact]
    public async Task Registrar_con_email_repetido_responde_409_y_con_email_invalido_400()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();

        var repetido = await admin.PostAsJsonAsync("/api/v1/usuarios",
            new RegistrarUsuarioRequest(TestApi.EmailAdministrador, "Otro", RolesDeSistema.TecnicoId));
        var invalido = await admin.PostAsJsonAsync("/api/v1/usuarios",
            new RegistrarUsuarioRequest("no-es-email", "Otro", RolesDeSistema.TecnicoId));

        Assert.Equal(HttpStatusCode.Conflict, repetido.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalido.StatusCode);
    }

    [Fact]
    public async Task Quien_no_gestiona_usuarios_no_puede_registrar()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var tecnico = await api.RegistrarUsuarioAsync("tec@x.com", RolesDeSistema.TecnicoId);

        var response = await api.Cliente(tecnico).PostAsJsonAsync("/api/v1/usuarios",
            new RegistrarUsuarioRequest("otro@x.com", "Otro", RolesDeSistema.TecnicoId));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Desactivar_a_un_usuario_le_quita_el_acceso_y_no_se_puede_dejar_sin_administradores()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var tokenTecnico = await api.RegistrarUsuarioAsync("tec@x.com", RolesDeSistema.TecnicoId);
        var pagina = await admin.GetFromJsonAsync<PagedResult<UsuarioDto>>("/api/v1/usuarios");
        var tecnico = pagina!.Items.Single(u => u.Email == "tec@x.com");
        var yo = pagina.Items.Single(u => u.Email == TestApi.EmailAdministrador);

        Assert.Equal(HttpStatusCode.OK, (await api.Cliente(tokenTecnico).GetAsync("/api/v1/me")).StatusCode);

        var baja = await admin.PatchAsJsonAsync($"/api/v1/usuarios/{tecnico.Id}", new ActualizarUsuarioRequest(null, false));
        Assert.Equal(HttpStatusCode.OK, baja.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await api.Cliente(tokenTecnico).GetAsync("/api/v1/me")).StatusCode);

        var ultimo = await admin.PatchAsJsonAsync($"/api/v1/usuarios/{yo.Id}", new ActualizarUsuarioRequest(null, false));
        Assert.Equal(HttpStatusCode.Conflict, ultimo.StatusCode);

        var inexistente = await admin.PatchAsJsonAsync($"/api/v1/usuarios/{Guid.NewGuid()}", new ActualizarUsuarioRequest(null, false));
        Assert.Equal(HttpStatusCode.NotFound, inexistente.StatusCode);
    }

    [Fact]
    public async Task Gestion_opera_el_taller_pero_no_administra_usuarios_ni_roles()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var gestion = api.Cliente(await api.RegistrarUsuarioAsync("gestion@x.com", RolesDeSistema.GestionId));

        // Operación del taller: clientes y reparaciones.
        Assert.Equal(HttpStatusCode.OK, (await gestion.GetAsync("/api/v1/clientes")).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await gestion.PostAsJsonAsync("/api/v1/clientes",
            new CrearClienteRequest("Ana", "Pérez", "3498 111111", null, null, null))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await gestion.GetAsync("/api/v1/reparaciones")).StatusCode);

        // Administración: sin acceso.
        Assert.Equal(HttpStatusCode.Forbidden, (await gestion.GetAsync("/api/v1/usuarios")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await gestion.GetAsync("/api/v1/roles")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await gestion.PostAsJsonAsync("/api/v1/usuarios",
            new RegistrarUsuarioRequest("otro@x.com", "Otro", RolesDeSistema.TecnicoId))).StatusCode);
    }

    [Fact]
    public async Task Admin2_administra_usuarios_pero_no_roles()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin2 = api.Cliente(await api.RegistrarUsuarioAsync("admin2@x.com", RolesDeSistema.Admin2Id));

        Assert.Equal(HttpStatusCode.OK, (await admin2.GetAsync("/api/v1/usuarios")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin2.GetAsync("/api/v1/roles")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin2.GetAsync("/api/v1/clientes")).StatusCode);

        var creado = await admin2.PostAsJsonAsync("/api/v1/usuarios",
            new RegistrarUsuarioRequest("nuevo@x.com", "Nuevo", RolesDeSistema.GestionId));
        Assert.Equal(HttpStatusCode.Created, creado.StatusCode);
    }

    [Fact]
    public async Task El_rol_administrador_esta_protegido_para_si_mismo_y_para_el_ultimo_activo()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var admin2 = api.Cliente(await api.RegistrarUsuarioAsync("admin2@x.com", RolesDeSistema.Admin2Id));
        var segundoAdmin = api.Cliente(await api.RegistrarUsuarioAsync("otro-admin@x.com", RolesDeSistema.AdministradorId));
        var yo = await BuscarAsync(admin, TestApi.EmailAdministrador);
        var outroAdmin = await BuscarAsync(admin, "otro-admin@x.com");

        // Un Administrador no puede degradarse ni desactivarse a sí mismo, aunque haya otro.
        var propio = await admin.PatchAsJsonAsync($"/api/v1/usuarios/{yo.Id}",
            new ActualizarUsuarioRequest(RolesDeSistema.GestionId, null));
        Assert.Equal(HttpStatusCode.Conflict, propio.StatusCode);
        Assert.Equal("administrador_protegido", await CodigoAsync(propio));

        // Otro Administrador sí puede degradarlo: ya no es el último con ese rol.
        var degradado = await segundoAdmin.PatchAsJsonAsync($"/api/v1/usuarios/{yo.Id}",
            new ActualizarUsuarioRequest(RolesDeSistema.GestionId, null));
        Assert.Equal(HttpStatusCode.OK, degradado.StatusCode);

        // Queda un solo Administrador activo: Admin2 no puede degradarlo ni darlo de baja.
        var sinAdmin = await admin2.PatchAsJsonAsync($"/api/v1/usuarios/{outroAdmin.Id}",
            new ActualizarUsuarioRequest(RolesDeSistema.GestionId, null));
        Assert.Equal(HttpStatusCode.Forbidden, sinAdmin.StatusCode);
        Assert.Equal("solo_administrador", await CodigoAsync(sinAdmin));

        var baja = await admin2.PatchAsJsonAsync($"/api/v1/usuarios/{outroAdmin.Id}",
            new ActualizarUsuarioRequest(null, false));
        Assert.Equal(HttpStatusCode.Forbidden, baja.StatusCode);
        Assert.Equal("solo_administrador", await CodigoAsync(baja));
    }

    private static async Task<UsuarioDto> BuscarAsync(HttpClient admin, string email) =>
        (await admin.GetFromJsonAsync<PagedResult<UsuarioDto>>("/api/v1/usuarios"))!.Items.Single(u => u.Email == email);

    private static async Task<string?> CodigoAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString();

    [Fact]
    public async Task Eliminar_un_usuario_sin_actividad_borra_su_cuenta_y_sus_notificaciones_y_libera_el_email()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var tokenViejo = await api.RegistrarUsuarioAsync("equivocado@x.com", RolesDeSistema.TecnicoId);

        // Primer ingreso: queda vinculado a su cuenta de Firebase.
        Assert.Equal(HttpStatusCode.OK, (await api.Cliente(tokenViejo).GetAsync("/api/v1/me")).StatusCode);
        var usuario = await BuscarAsync(admin, "equivocado@x.com");
        await using (var scope = api.Servicios.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
            db.Notificaciones.Add(Notificacion.Crear(
                LocalesDeSistema.PrincipalId, usuario.Id, TiposDeNotificacion.EquipoRecibido,
                "Equipo recibido", "Orden #1", "/reparaciones", null, DateTimeOffset.UtcNow));
            await db.SaveChangesAsync();
        }

        var borrado = await admin.DeleteAsync($"/api/v1/usuarios/{usuario.Id}");

        Assert.Equal(HttpStatusCode.NoContent, borrado.StatusCode);
        var pagina = await admin.GetFromJsonAsync<PagedResult<UsuarioDto>>("/api/v1/usuarios");
        Assert.DoesNotContain(pagina!.Items, u => u.Id == usuario.Id);
        await using (var scope = api.Servicios.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
            Assert.False(await db.Notificaciones.IgnoreQueryFilters().AnyAsync(n => n.UsuarioId == usuario.Id));
        }

        Assert.Equal(HttpStatusCode.Forbidden, (await api.Cliente(tokenViejo).GetAsync("/api/v1/me")).StatusCode);

        // El email quedó libre: se registra de nuevo y se vincula a otra cuenta de Firebase.
        var registrado = await admin.PostAsJsonAsync("/api/v1/usuarios",
            new RegistrarUsuarioRequest("equivocado@x.com", "Correcto", RolesDeSistema.TecnicoId));
        Assert.Equal(HttpStatusCode.Created, registrado.StatusCode);
        var tokenNuevo = TestApi.CrearToken("uid-cuenta-correcta", "equivocado@x.com");
        Assert.Equal(HttpStatusCode.OK, (await api.Cliente(tokenNuevo).GetAsync("/api/v1/me")).StatusCode);
    }

    [Fact]
    public async Task Eliminar_un_usuario_inexistente_responde_404_y_la_propia_cuenta_409()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var yo = await BuscarAsync(admin, TestApi.EmailAdministrador);

        var inexistente = await admin.DeleteAsync($"/api/v1/usuarios/{Guid.NewGuid()}");
        var propia = await admin.DeleteAsync($"/api/v1/usuarios/{yo.Id}");

        Assert.Equal(HttpStatusCode.NotFound, inexistente.StatusCode);
        Assert.Equal("usuario_inexistente", await CodigoAsync(inexistente));
        Assert.Equal(HttpStatusCode.Conflict, propia.StatusCode);
        Assert.Equal("no_podes_eliminarte", await CodigoAsync(propia));
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/api/v1/me")).StatusCode);
    }

    [Fact]
    public async Task Eliminar_un_usuario_con_actividad_responde_409_y_lo_conserva()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        await api.RegistrarUsuarioAsync("tec@x.com", RolesDeSistema.TecnicoId);
        var recepcion = api.Cliente(await api.RegistrarUsuarioAsync("recepcion@x.com", RolesDeSistema.RecepcionVentasId));
        var tecnico = await BuscarAsync(admin, "tec@x.com");
        var vendedor = await BuscarAsync(admin, "recepcion@x.com");

        // Recepción dio de alta un cliente; al técnico le asignaron una orden que cargó el administrador.
        var alta = await recepcion.PostAsJsonAsync("/api/v1/clientes",
            new CrearClienteRequest("Ana", "Pérez", "3498 111111", null, null, null));
        Assert.Equal(HttpStatusCode.Created, alta.StatusCode);
        var cliente = (await alta.Content.ReadFromJsonAsync<ClienteDto>())!;
        var orden = await admin.PostAsJsonAsync("/api/v1/reparaciones", new RecibirEquipoRequest(
            cliente.Id, null, new EquipoNuevoRequest("Apple", "iPhone 13", null, null, null),
            "No carga", ["conector_carga"], null, tecnico.Id, null, null, null));
        Assert.Equal(HttpStatusCode.Created, orden.StatusCode);

        foreach (var usuario in new[] { tecnico, vendedor })
        {
            var response = await admin.DeleteAsync($"/api/v1/usuarios/{usuario.Id}");

            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Equal("usuario_con_historial", await CodigoAsync(response));
        }

        var pagina = await admin.GetFromJsonAsync<PagedResult<UsuarioDto>>("/api/v1/usuarios");
        Assert.Contains(pagina!.Items, u => u.Id == tecnico.Id);
        Assert.Contains(pagina.Items, u => u.Id == vendedor.Id);
    }

    [Fact]
    public async Task Eliminar_un_usuario_que_cargo_un_gasto_de_reacondicionamiento_responde_409()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        await api.RegistrarUsuarioAsync("gestion@x.com", RolesDeSistema.GestionId);
        var usuario = await BuscarAsync(admin, "gestion@x.com");
        var alta = await admin.PostAsJsonAsync("/api/v1/celulares", new CrearCelularRequest(
            "Apple", "iPhone 13", "128 GB", null, "excelente", null, "490154203237518", PrecioVenta: 450_000m));
        Assert.Equal(HttpStatusCode.Created, alta.StatusCode);
        var celularId = (await alta.Content.ReadFromJsonAsync<CelularDto>())!.Id;

        // Solo el gasto lo vincula (sin registro de auditoría a su nombre): así se prueba ese control en particular.
        await using (var scope = api.Servicios.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
            var celular = await db.CelularesEnVenta.IgnoreQueryFilters().SingleAsync(c => c.Id == celularId);
            db.GastosReacondicionamiento.Add(celular.RegistrarGasto("Batería", 10_000m, usuario.Id, DateTimeOffset.UtcNow));
            await db.SaveChangesAsync();
            Assert.False(await db.Auditoria.IgnoreQueryFilters().AnyAsync(r => r.UsuarioId == usuario.Id));
        }

        var response = await admin.DeleteAsync($"/api/v1/usuarios/{usuario.Id}");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("usuario_con_historial", await CodigoAsync(response));
        Assert.Contains((await admin.GetFromJsonAsync<PagedResult<UsuarioDto>>("/api/v1/usuarios"))!.Items, u => u.Id == usuario.Id);
    }

    /// <summary>
    /// Todas las tablas que guardan quién hizo algo cuentan como actividad, también las que se agreguen: la lista sale del
    /// modelo. Cada una se prueba sola, sin nada en la auditoría.
    /// </summary>
    [Fact]
    public async Task Cualquier_registro_con_el_id_del_usuario_cuenta_como_actividad()
    {
        using var api = await TestApi.CrearAsync(postgres);
        await using var scope = api.Servicios.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
        var usuarios = scope.ServiceProvider.GetRequiredService<IUsuarioRepositorio>();

        var columnas = await db.Database.SqlQuery<string>($"""
            SELECT table_name || '.' || column_name AS "Value" FROM information_schema.columns
            WHERE table_schema = 'public' AND column_name LIKE '%usuario_id' AND table_name <> 'notificaciones'
            """).ToListAsync();
        Assert.Contains("movimientos_dinero.usuario_id", columnas);
        Assert.Contains("conteos_de_efectivo.usuario_id", columnas);

        // Sin las claves foráneas ni las obligatorias alcanza con una fila que tenga solo ese dato.
        await db.Database.OpenConnectionAsync();
        await db.Database.ExecuteSqlRawAsync("SET session_replication_role = replica");
        foreach (var columna in columnas)
        {
            var (tabla, campo) = (columna.Split('.')[0], columna.Split('.')[1]);
            var id = Guid.NewGuid();
            Assert.False(await usuarios.TieneActividadAsync(id, default));

            await using var transaccion = await db.Database.BeginTransactionAsync();
            var obligatorias = await db.Database.SqlQuery<string>($"""
                SELECT column_name AS "Value" FROM information_schema.columns
                WHERE table_name = {tabla} AND is_nullable = 'NO' AND column_name <> {campo}
                """).ToListAsync();
#pragma warning disable EF1002 // Los nombres salen del esquema de la base de prueba.
            foreach (var obligatoria in obligatorias)
            {
                await db.Database.ExecuteSqlRawAsync($"ALTER TABLE \"{tabla}\" DROP CONSTRAINT IF EXISTS \"PK_{tabla}\" CASCADE");
                await db.Database.ExecuteSqlRawAsync($"ALTER TABLE \"{tabla}\" ALTER COLUMN \"{obligatoria}\" DROP NOT NULL");
            }

            await db.Database.ExecuteSqlRawAsync($"INSERT INTO \"{tabla}\" (\"{campo}\") VALUES ('{id}')");
#pragma warning restore EF1002
            Assert.True(await usuarios.TieneActividadAsync(id, default), columna);
            await transaccion.RollbackAsync();
        }
    }

    [Fact]
    public async Task Un_usuario_que_conto_la_plata_o_cargo_un_gasto_no_se_elimina()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        var cajero = api.Cliente(await api.RegistrarUsuarioAsync("caja@x.com", RolesDeSistema.GestionId));
        Assert.Equal(HttpStatusCode.Created, (await cajero.PostAsJsonAsync(
            "/api/v1/finanzas/efectivo/conteos", new { contado = 1000m, esperado = 0m })).StatusCode);
        await using (var scope = api.Servicios.CreateAsyncScope())
        {
            // Sin su rastro en la auditoría, así cuenta solo el conteo.
            var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
            db.Auditoria.RemoveRange(await db.Auditoria.IgnoreQueryFilters().ToListAsync());
            await db.SaveChangesAsync();
        }

        var borrado = await admin.DeleteAsync($"/api/v1/usuarios/{(await BuscarAsync(admin, "caja@x.com")).Id}");

        Assert.Equal(HttpStatusCode.Conflict, borrado.StatusCode);
        Assert.Equal("usuario_con_historial", await CodigoAsync(borrado));
    }

    [Fact]
    public async Task La_semilla_no_vuelve_a_crear_al_administrador_si_ya_hay_uno_activo()
    {
        using var api = await TestApi.CrearAsync(postgres);
        await api.RegistrarUsuarioAsync("nuevo-dueno@x.com", RolesDeSistema.AdministradorId);
        await using var scope = api.Servicios.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PuntoIosDbContext>();
        var inicializador = scope.ServiceProvider.GetRequiredService<InicializadorBaseDeDatos>();
        db.Usuarios.Remove(await db.Usuarios.SingleAsync(u => u.Email == TestApi.EmailAdministrador));
        await db.SaveChangesAsync();

        // El primero ya no está (lo eliminaron) y hay otro: reiniciar la API no lo trae de vuelta.
        await inicializador.EjecutarAsync(TestApi.EmailAdministrador);
        Assert.False(await db.Usuarios.AnyAsync(u => u.Email == TestApi.EmailAdministrador));

        // Sin ningún Administrador activo sí, para no quedarse afuera.
        (await db.Usuarios.SingleAsync(u => u.Email == "nuevo-dueno@x.com")).Desactivar();
        await db.SaveChangesAsync();
        await inicializador.EjecutarAsync(TestApi.EmailAdministrador);
        Assert.True(await db.Usuarios.AnyAsync(u => u.Email == TestApi.EmailAdministrador && u.Activo));
    }

    [Fact]
    public async Task Quien_no_gestiona_usuarios_no_puede_eliminar_y_sin_token_responde_401()
    {
        using var api = await TestApi.CrearAsync(postgres);
        var admin = api.ClienteAdministrador();
        await api.RegistrarUsuarioAsync("otro@x.com", RolesDeSistema.TecnicoId);
        var tecnico = api.Cliente(await api.RegistrarUsuarioAsync("tec@x.com", RolesDeSistema.TecnicoId));
        var gestion = api.Cliente(await api.RegistrarUsuarioAsync("gestion@x.com", RolesDeSistema.GestionId));
        var ruta = $"/api/v1/usuarios/{(await BuscarAsync(admin, "otro@x.com")).Id}";

        Assert.Equal(HttpStatusCode.Forbidden, (await tecnico.DeleteAsync(ruta)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await gestion.DeleteAsync(ruta)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.Cliente().DeleteAsync(ruta)).StatusCode);
        Assert.Equal("otro@x.com", (await BuscarAsync(admin, "otro@x.com")).Email);
    }

}
