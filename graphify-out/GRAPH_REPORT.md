# Graph Report - Punto iOS  (2026-11-26)

## Corpus Check
- 325 files · ~138,076 words
- Verdict: corpus is large enough that graph structure adds value.
- Unclassified: 8 file(s) not represented in the graph (top: (none) 5, .example 1, .ico 1)

## Summary
- 2923 nodes · 10179 edges · 136 communities (98 shown, 38 thin omitted)
- Extraction: 92% EXTRACTED · 8% INFERRED · 0% AMBIGUOUS · INFERRED: 838 edges (avg confidence: 0.84)
- Token cost: 0 input · 0 output

## Graph Freshness
- Built from commit: `63e37bf1`
- Run `git rev-parse HEAD` and compare to check if the graph is stale.
- Run `graphify update .` after code changes (no API cost).

## Community Hubs (Navigation)
- Punto iOS — Software Design Document (SDD)
- PuntoIOS.ArchitectureTests.csproj
- 3. Fases
- 0001-decisiones-iniciales.md
- MigrationBuilder
- Dispositivo.Registrar
- use-remote-checks.ts
- portal-seguimiento.tsx
- Instrucciones para Codex / Claude Code — Punto iOS
- Punto iOS
- ControlDeIntentosTests
- postgres
- CLAUDE.md
- compilerOptions
- http
- Task
- PuntoIosDbContext
- PuntoIOS.Application/AssemblyMarker.cs
- PuntoIOS.Domain/AssemblyMarker.cs
- ServiceCollectionExtensions.cs
- auth-provider.tsx
- seguimiento-cliente.tsx
- IdentidadConfiguraciones.cs
- ResponderPresupuestoPortalHandlerTests
- Fact
- puntoios_application_common_results
- PuntoIOS.Infrastructure.Persistence.Migrations
- ReparacionesEndpointTests.OrdenesDeDosTecnicosAsync
- dispositivo-form.tsx
- CodigoSeguimiento.Generar
- Rol
- useAuth
- OrdenRepoEnMemoria
- reparaciones/api.ts
- MotivoDeRechazoDeRespuesta
- reparaciones/api.ts
- IClassFixture
- TestApi.CrearAsync
- MaquinaDeEstadosTests
- TestApi.CrearAsync
- LocalUnico
- ObtenerFotoHandler.HandleAsync
- OrdenReparacion
- Cliente
- UsuarioLocalClaims.AsociarAsync
- UsuariosController.cs
- CancellationToken
- List
- LayerDependencyTests
- RegistroAuditoria
- LocalFijo
- ChecklistYFotosTests
- PortalEndpointTests.cs
- EntregarOrdenEndpointTests
- puntoios_application_features_auditoria_puertos
- package.json
- ObtenerUsuarioActualHandler
- Guid
- PageRequest
- EntityTypeBuilder
- login-form.tsx
- IAuditoriaRepositorio
- DatosTecnicosEndpointTests.OrdenAsync
- NotificacionesEndpointTests
- ServiceCollectionExtensions.AddCasosDeUso
- Usuario.Registrar
- vitest
- PuntoIOS.Domain.Reparaciones
- CrearVersionPresupuestoHandlerTests
- HttpClient
- CurrentUser
- Resultado
- ControlDeIntentosEnMemoria
- DirectorioFijo
- DateTimeOffset
- DispositivoRepoEnMemoria
- react
- EntregarOrdenHandlerTests
- orden-detalle.test.tsx
- ArmadorDeOrdenes.CompletasAsync
- NotificacionesEnHandlersTests
- Session state (auto-saved — last known reality)
- DotEnv
- RequireAuth
- Theory
- DependencyInjection.AddInfrastructure
- IReadOnlyDictionary
- OrdenReparacion
- VersionDePresupuesto
- EncabezadosDelPortalAttribute
- PostgresFixture
- ResponderPresupuestoPortalHandler.HandleAsync
- Task
- apiGet
- CambiarEstadoOrdenHandlerTests
- FotoOrden
- DecisionDelControl
- RecibirEquipoHandlerTests
- CifradoConDataProtection
- PermisoConfiguration
- EmailValidator.cs
- ListarOrdenesHandlerTests
- EstadoDeIp
- FormatoDeImagen.Detectar
- AyudasPortal.CrearClienteAsync
- Desenlace
- NotificadorDeReparacionesTests
- TrabajoRealizadoDeOrden
- List
- Permiso
- AuditoriaRepoEnMemoria
- ArgumentException
- usuarios-page.test.tsx
- SeguimientoClienteHandlersTests
- campana-notificaciones.test.tsx
- IdentificarUsuarioHandler.HandleAsync
- NotificacionesInternas
- notificaciones-page.test.tsx
- TiposDeReparacion.cs
- scripts
- seguimiento/page.tsx
- cliente-detalle.test.tsx
- @playwright/test
- nueva-orden-form.test.tsx
- dependencies
- reparaciones-page.test.tsx
- VersionesPresupuesto

## God Nodes (most connected - your core abstractions)
1. `OrdenReparacionDto` - 59 edges
2. `OrdenReparacion` - 51 edges
3. `OrdenDetalle()` - 51 edges
4. `PuntoIosDbContext` - 47 edges
5. `PuntoIOS.Domain.Identidad` - 44 edges
6. `useAuth()` - 43 edges
7. `ResponderPresupuestoPortalHandlerTests` - 40 edges
8. `OrdenRepoEnMemoria` - 39 edges
9. `Usuario` - 39 edges
10. `ConsultarPortalHandlerTests` - 38 edges

## Surprising Connections (you probably didn't know these)
- `Fase 6 — Reparación, entrega y garantía` --references--> `entregar()`  [INFERRED]
  docs/ROADMAP.md → frontend/src/features/reparaciones/orden-detalle.tsx
- `Fase 7 — Portal de seguimiento y notificaciones → Hito A` --references--> `entregar()`  [INFERRED]
  docs/ROADMAP.md → frontend/src/features/reparaciones/orden-detalle.tsx
- `Fase 7 — Portal de seguimiento y notificaciones → Hito A` --references--> `NotificacionesInternas`  [INFERRED]
  docs/ROADMAP.md → backend/src/PuntoIOS.Infrastructure/Persistence/Migrations/20261126162337_NotificacionesInternas.Designer.cs
- `Fase 7 — Portal de seguimiento y notificaciones → Hito A` --references--> `RolesGestionYAdmin2`  [INFERRED]
  docs/ROADMAP.md → backend/src/PuntoIOS.Infrastructure/Persistence/Migrations/20261126172524_RolesGestionYAdmin2.Designer.cs
- `Fase 6 — Reparación, entrega y garantía` --references--> `CobroYGarantiaDeEntrega`  [INFERRED]
  docs/ROADMAP.md → backend/src/PuntoIOS.Infrastructure/Persistence/Migrations/20261112190315_CobroYGarantiaDeEntrega.Designer.cs

## Import Cycles
- None detected.

## Communities (136 total, 38 thin omitted)

### Community 0 - "Punto iOS — Software Design Document (SDD)"
Cohesion: 0.09
Nodes (21): 10. Notificaciones internas, 11. PWA y offline, 12. API, 13. Seguridad y auditoría, 14. Pruebas, 15. Diseño visual, 16. Observabilidad, 17. Definition of Done por slice (+13 more)

### Community 1 - "PuntoIOS.ArchitectureTests.csproj"
Cohesion: 0.06
Nodes (34): net10.0, Microsoft.EntityFrameworkCore.Design (10.0.14), net10.0, Microsoft.NET.Sdk, net10.0, Microsoft.NET.Sdk, net10.0, Microsoft.EntityFrameworkCore.Design (10.0.14) (+26 more)

### Community 2 - "3. Fases"
Cohesion: 0.11
Nodes (18): 1. Ciclo de cada slice, 2. Hitos de uso real, 3. Fases, 4. Flujos E2E mínimos (Playwright), 5. Definition of Done, 6. Estrategia Git, Fase 10 — Accesorios, repuestos e inventario, Fase 11 — Finanzas → Hito C (+10 more)

### Community 4 - "MigrationBuilder"
Cohesion: 0.14
Nodes (5): InicialIdentidad, DispositivosDeClientes, CodigoSeguimientoClientes, ChecklistYFotosDeOrdenes, PermisoCambiarEstado

### Community 5 - "Dispositivo.Registrar"
Cohesion: 0.10
Nodes (16): ResponderPresupuestoCommand, Dispositivo, Almacenamiento, ClienteId, Color, CreadoEn, CreadoPorUsuarioId, Id (+8 more)

### Community 6 - "use-remote-checks.ts"
Cohesion: 0.15
Nodes (14): Home(), REMOTE_CHECKS, RemoteCheckId, Row, RowState, StatusBoard(), subscribeToConnection(), useOnline() (+6 more)

### Community 7 - "portal-seguimiento.tsx"
Cohesion: 0.06
Nodes (59): decodificar(), metadata, Portal(), SeguimientoRoute(), CODIGOS_PARA_ACTUALIZAR, consultarPortal(), consultasEnVuelo, convieneActualizarTrasResponder() (+51 more)

### Community 8 - "Instrucciones para Codex / Claude Code — Punto iOS"
Cohesion: 0.50
Nodes (3): Instrucciones para Codex / Claude Code — Punto iOS, Primer encargo, Reglas de trabajo

### Community 9 - "Punto iOS"
Cohesion: 0.25
Nodes (7): Cómo ejecutar, Documentación, Estado, Estructura, Pruebas, Punto iOS, Requisitos

### Community 10 - "ControlDeIntentosTests"
Cohesion: 0.24
Nodes (5): PortalOptions, ConsultasPorMinutoPorCodigo, ConsultasPorMinutoPorIp, IntentosInvalidosParaBloquear, ControlDeIntentosTests

### Community 11 - "postgres"
Cohesion: 0.11
Nodes (18): POSTGRES_DB, POSTGRES_PASSWORD, POSTGRES_USER, interval, retries, test, timeout, container_name (+10 more)

### Community 13 - "compilerOptions"
Cohesion: 0.11
Nodes (18): compilerOptions, allowJs, esModuleInterop, incremental, isolatedModules, jsx, lib, module (+10 more)

### Community 14 - "http"
Cohesion: 0.20
Nodes (9): ASPNETCORE_ENVIRONMENT, applicationUrl, commandName, dotnetRunMessages, environmentVariables, launchBrowser, profiles, http (+1 more)

### Community 15 - "Task"
Cohesion: 0.10
Nodes (16): IUsuarioRepositorio, Usuario, Activo, CreadoEn, Email, FirebaseUid, Id, Nombre (+8 more)

### Community 16 - "PuntoIosDbContext"
Cohesion: 0.11
Nodes (15): DesignTimeDbContextFactory, PuntoIosDbContext, Auditoria, Clientes, Dispositivos, FotosOrden, LocalActualId, Locales (+7 more)

### Community 19 - "ServiceCollectionExtensions.cs"
Cohesion: 0.05
Nodes (8): ActualizarClienteRequest, Program, AssemblyMarker, PuntoIOS.Application.Features.Reparaciones.ListarVersionesPresupuesto, PuntoIOS.Infrastructure, PuntoIOS.Api.Seguridad, PuntoIOS.Api.Extensions, PuntoIOS.Application.Features.Clientes.SeguimientoCliente

### Community 20 - "auth-provider.tsx"
Cohesion: 0.17
Nodes (13): body, display, metadata, RootLayout(), viewport, AuthContext, AuthContextValue, AuthProvider() (+5 more)

### Community 22 - "seguimiento-cliente.tsx"
Cohesion: 0.19
Nodes (19): formatoFecha, Props, SeguimientoCliente(), conToken(), enviarPorWhatsapp(), generar(), ver(), ana (+11 more)

### Community 23 - "IdentidadConfiguraciones.cs"
Cohesion: 0.28
Nodes (3): RolConfiguration, NotificacionConfiguration, PuntoIOS.Infrastructure.Persistence.Configurations

### Community 24 - "ResponderPresupuestoPortalHandlerTests"
Cohesion: 0.05
Nodes (19): EquipoPortalDto, ChecklistIngreso, ItemChecklist, ItemsDeChecklist, VersionDePresupuesto, CreadoEn, CreadoPorUsuarioId, Id (+11 more)

### Community 26 - "puntoios_application_common_results"
Cohesion: 0.08
Nodes (18): CrearDispositivoRequest, HistorialDeAuditoria, PuntoIOS.Application.Features.Clientes.ActualizarCliente, PuntoIOS.Application.Features.Dispositivos.HistorialDispositivo, PuntoIOS.Application.Features.Dispositivos.CrearDispositivo, PuntoIOS.Application.Features.Dispositivos, PuntoIOS.Application.Features.Dispositivos.ActualizarDispositivo, PuntoIOS.Application.Features.Dispositivos.ListarDispositivos (+10 more)

### Community 28 - "ReparacionesEndpointTests.OrdenesDeDosTecnicosAsync"
Cohesion: 0.27
Nodes (3): EntregarOrdenRequest, OrdenResumenDto, ReparacionesEndpointTests

### Community 29 - "dispositivo-form.tsx"
Cohesion: 0.06
Nodes (55): actualizarCliente(), Cliente, Coincidencia, crearCliente(), DatosCliente, EquipoNuevo, historialDeCliente(), NuevoCliente (+47 more)

### Community 31 - "Rol"
Cohesion: 0.11
Nodes (11): Rol, Descripcion, EsDeSistema, Id, Nombre, Permisos, RolPermiso, PermisoCodigo (+3 more)

### Community 32 - "useAuth"
Cohesion: 0.10
Nodes (39): useAuth(), SessionBar(), contarNoLeidas(), enlaceSeguro(), formatearHoraRelativa(), listarNotificaciones(), marcarLeida(), marcarTodasLeidas() (+31 more)

### Community 33 - "OrdenRepoEnMemoria"
Cohesion: 0.09
Nodes (11): ListarFotosHandler, IOrdenReparacionRepositorio, OrdenReparacionRepositorio, OrdenRepoEnMemoria, EjecucionesBloqueadas, EjecucionesEnTransaccion, Fotos, Guardados (+3 more)

### Community 34 - "reparaciones/api.ts"
Cohesion: 0.08
Nodes (38): nextConfig, Checklist, CHECKLIST_CATALOGO, DatosTecnicos, ESTADOS, ESTADOS_ENTREGABLES, formatearFecha(), Foto (+30 more)

### Community 35 - "MotivoDeRechazoDeRespuesta"
Cohesion: 0.07
Nodes (18): BitacoraDelPortalConLogger, IBitacoraDelPortal, MotivoDeRechazoDeRespuesta, Bloqueado, CodigoConFormatoInvalido, CodigoInexistente, Cupo, FueraDeEsperandoAprobacion (+10 more)

### Community 36 - "reparaciones/api.ts"
Cohesion: 0.06
Nodes (52): CambioDeCampo, actualizarDatosTecnicos(), cambiarEstadoDeOrden(), crearVersionPresupuesto(), entregarOrden(), listarVersionesPresupuesto(), nombreDeGarantia(), nombreDeMetodoDePago() (+44 more)

### Community 37 - "IClassFixture"
Cohesion: 0.23
Nodes (4): HealthEndpointTests, PortalLimitesEndpointTests, ResponderPresupuestoPortalLimitesEndpointTests, SeguimientoClienteEndpointTests

### Community 38 - "TestApi.CrearAsync"
Cohesion: 0.17
Nodes (6): CrearClienteRequest, EquipoNuevoRequest, ChecklistRequest, RecibirEquipoRequest, ChecklistYFotosEndpointTests, ClientesEndpointTests

### Community 40 - "TestApi.CrearAsync"
Cohesion: 0.12
Nodes (6): ActualizarDispositivoRequest, ActualizarUsuarioRequest, RegistrarUsuarioRequest, DispositivosEndpointTests, MeEndpointTests, UsuariosEndpointTests

### Community 41 - "LocalUnico"
Cohesion: 0.17
Nodes (10): ILocalActual, LocalId, Local, Id, Nombre, LocalesDeSistema, LocalUnico, LocalId (+2 more)

### Community 42 - "ObtenerFotoHandler.HandleAsync"
Cohesion: 0.27
Nodes (4): IAlmacenDeArchivos, ArchivoDeFoto, ObtenerFotoHandler, AlmacenEnDisco

### Community 43 - "OrdenReparacion"
Cohesion: 0.06
Nodes (33): OrdenReparacion, ChecklistItems, ClienteId, ComponentesAfectados, CreadoEn, CreadoPorUsuarioId, DesbloqueoCifrado, DesbloqueoTipo (+25 more)

### Community 44 - "Cliente"
Cohesion: 0.10
Nodes (16): Cliente, Apellido, CodigoSeguimientoCifrado, CodigoSeguimientoGeneradoEn, CodigoSeguimientoHuella, CreadoEn, CreadoPorUsuarioId, Direccion (+8 more)

### Community 45 - "UsuarioLocalClaims.AsociarAsync"
Cohesion: 0.09
Nodes (8): FirebaseClaims, HttpContextCurrentUserAccessor, UsuarioLocalClaims, ICurrentUserAccessor, PuntoIOS.Application.Features.Identidad.IdentificarUsuario, PuntoIOS.Application.Common.Security, PuntoIOS.Api.Authentication, PuntoIOS.Application.Features.Identidad.ObtenerUsuarioActual

### Community 46 - "UsuariosController.cs"
Cohesion: 0.06
Nodes (22): ConsultaPortalRequest, RespuestaPresupuestoPortalRequest, ActualizarUsuarioHandler, ListarRolesHandler, IRolRepositorio, HoraDeLectura, RolRepositorio, RolRepositorioEnMemoria (+14 more)

### Community 47 - "CancellationToken"
Cohesion: 0.06
Nodes (9): RolDto, IDestinatariosDeNotificaciones, ArmadorDelPortal, ConsultarPortalCommand, ClienteRepositorio, DispositivoRepositorio, DestinatariosDeNotificaciones, DestinatariosEnMemoria (+1 more)

### Community 48 - "List"
Cohesion: 0.20
Nodes (6): ItemPresupuestoRequest, ItemPresupuestoDto, OrdenReparacionDto, VersionDePresupuestoDto, PresupuestoEndpointTests, ResponderPresupuestoEndpointTests

### Community 50 - "RegistroAuditoria"
Cohesion: 0.12
Nodes (14): AccionesAuditadas, CambioDeCampo, EntidadesAuditadas, RegistroAuditoria, Accion, Cambios, Entidad, EntidadId (+6 more)

### Community 51 - "LocalFijo"
Cohesion: 0.27
Nodes (4): ActualizarDispositivoCommand, CrearDispositivoCommand, DispositivoHandlersTests, UsuarioFijo

### Community 52 - "ChecklistYFotosTests"
Cohesion: 0.28
Nodes (4): DispositivoRepoEnMemoria, Dispositivos, Guardados, ChecklistYFotosTests

### Community 53 - "PortalEndpointTests.cs"
Cohesion: 0.19
Nodes (7): Permisos, RolesDeSistema, PuntoIOS.Api.Controllers, PuntoIOS.IntegrationTests, PuntoIOS.UnitTests.Identidad, PuntoIOS.Domain.Identidad, PuntoIOS.Application.Features.Reparaciones

### Community 55 - "puntoios_application_features_auditoria_puertos"
Cohesion: 0.10
Nodes (21): EstadosDePresupuestoPortal, PuntoIOS.Application.Features.Reparaciones.CrearVersionPresupuesto, PuntoIOS.Application.Features.Reparaciones.Puertos, PuntoIOS.UnitTests.Clientes, PuntoIOS.Application.Features.Reparaciones.ConsultarOrdenes, PuntoIOS.Application.Features.Reparaciones.ResponderPresupuesto, PuntoIOS.Application.Features.Reparaciones.VerDesbloqueo, PuntoIOS.Application.Features.Portal.ConsultarPortal (+13 more)

### Community 56 - "package.json"
Cohesion: 0.09
Nodes (29): eslintConfig, devDependencies, eslint@^9, eslint-config-next@16.4.5, jsdom@^30.1.3, tailwindcss@^4, @tailwindcss/turbopack@^4, @testing-library/jest-dom@^7.0.1 (+21 more)

### Community 57 - "ObtenerUsuarioActualHandler"
Cohesion: 0.54
Nodes (3): ObtenerUsuarioActualHandler, FakeAccessor, ObtenerUsuarioActualHandlerTests

### Community 58 - "Guid"
Cohesion: 0.09
Nodes (17): DispositivosController, MeController, NotificacionesController, PortalController, TipoReparacionDto, RolesController, UsuariosController, ActualizarClienteCommand (+9 more)

### Community 59 - "PageRequest"
Cohesion: 0.13
Nodes (10): PagedResult, TotalPages, PageRequest, Page, PageSize, Skip, PagedResultTests, PageRequestTests (+2 more)

### Community 60 - "EntityTypeBuilder"
Cohesion: 0.19
Nodes (7): ClienteConfiguration, DispositivoConfiguration, LocalConfiguration, UsuarioConfiguration, FotoOrdenConfiguration, OrdenReparacionConfiguration, VersionDePresupuestoConfiguration

### Community 61 - "login-form.tsx"
Cohesion: 0.19
Nodes (12): OjoAbierto(), OjoCerrado(), PasswordInput(), Props, describeAuthError(), LoginForm(), onGoogle(), onSubmit() (+4 more)

### Community 62 - "IAuditoriaRepositorio"
Cohesion: 0.17
Nodes (23): ICifradoDeDatos, ActualizarClienteHandler, CrearClienteHandler, HistorialClienteHandler, ConsultarCodigoSeguimientoHandler, GenerarCodigoSeguimientoHandler, ActualizarDispositivoHandler, CrearDispositivoHandler (+15 more)

### Community 64 - "NotificacionesEndpointTests"
Cohesion: 0.13
Nodes (7): CambiarEstadoRequest, CrearVersionPresupuestoRequest, NotificacionesMarcadasDto, NotificacionesEndpointTests, Personal, TestApi, Servicios

### Community 65 - "ServiceCollectionExtensions.AddCasosDeUso"
Cohesion: 0.06
Nodes (3): ClientesController, ReparacionesController, ServiceCollectionExtensions

### Community 66 - "Usuario.Registrar"
Cohesion: 0.22
Nodes (4): ActualizarUsuarioCommand, RegistrarUsuarioCommand, InicializadorBaseDeDatos, GestionDeUsuariosTests

### Community 67 - "vitest"
Cohesion: 0.10
Nodes (10): mocks, ana, Handler, mocks, iphone, mocks, TODOS, mocks (+2 more)

### Community 68 - "PuntoIOS.Domain.Reparaciones"
Cohesion: 0.29
Nodes (3): ItemDePresupuesto, TiposDeItemPresupuesto, PuntoIOS.Domain.Reparaciones

### Community 69 - "CrearVersionPresupuestoHandlerTests"
Cohesion: 0.40
Nodes (3): CrearVersionPresupuestoCommand, ItemPresupuestoInput, CrearVersionPresupuestoHandlerTests

### Community 72 - "Resultado"
Cohesion: 0.13
Nodes (6): ObtenerClienteHandler, IClienteRepositorio, CodigoSeguimientoDto, ImeiDto, DispositivoValidacion, IDispositivoRepositorio

### Community 73 - "ControlDeIntentosEnMemoria"
Cohesion: 0.24
Nodes (4): ControlDeIntentosEnMemoria, EntradasEnMemoria, Entrada, Descartada

### Community 75 - "DateTimeOffset"
Cohesion: 0.16
Nodes (6): ItemPresupuestoPortalDto, PresupuestoPortalDto, ReparacionPortalDto, ClientesYLocales, AuditoriaYEdicionClientes, RespuestaPresupuesto

### Community 76 - "DispositivoRepoEnMemoria"
Cohesion: 0.29
Nodes (5): ActualizarDatosTecnicosCommand, ClienteRepoEnMemoria, Clientes, Guardados, ActualizarDatosTecnicosHandlerTests

### Community 77 - "react"
Cohesion: 0.13
Nodes (23): IngresarPage(), BackLink(), Pagina, actualizarUsuario(), CambioUsuario, crearUsuario(), listarRoles(), listarUsuarios() (+15 more)

### Community 78 - "EntregarOrdenHandlerTests"
Cohesion: 0.38
Nodes (3): EntregarOrdenCommand, EntregarOrdenHandlerTests, OrigenesEntregables

### Community 79 - "orden-detalle.test.tsx"
Cohesion: 0.35
Nodes (11): json(), me(), mocks, orden, PERMISOS_ESTADO, stubApi(), stubCambioDeEstado(), stubDatosTecnicos() (+3 more)

### Community 80 - "ArmadorDeOrdenes.CompletasAsync"
Cohesion: 0.12
Nodes (8): ClienteResumenDto, IDirectorioDeUsuarios, UsuarioResumen, ArmadorDeOrdenes, ChecklistDto, MetodosDePago, OpcionesDeGarantia, DirectorioDeUsuarios

### Community 81 - "NotificacionesEnHandlersTests"
Cohesion: 0.21
Nodes (6): DirectorioFijo, LocalFijo, LocalId, RelojFijo, Ahora, NotificacionesEnHandlersTests

### Community 82 - "Session state (auto-saved — last known reality)"
Cohesion: 0.40
Nodes (4): Recent commits, Resume, Session state (auto-saved — last known reality), Uncommitted changes

### Community 84 - "RequireAuth"
Cohesion: 0.13
Nodes (13): ClienteRoute(), Detalle(), ClientesRoute(), NotificacionesRoute(), Detalle(), OrdenRoute(), ReparacionesRoute(), UsuariosRoute() (+5 more)

### Community 88 - "DependencyInjection.AddInfrastructure"
Cohesion: 0.12
Nodes (4): RegistrarUsuarioHandler, DependencyInjection, AlmacenEnMemoria, Archivos

### Community 90 - "IReadOnlyDictionary"
Cohesion: 0.13
Nodes (12): ProblemaConReintento, ResultadoExtensions, Error, Resultado, Error, EsExitoso, Valor, TipoError (+4 more)

### Community 92 - "VersionDePresupuesto"
Cohesion: 0.20
Nodes (4): AutorizacionTests, Endpoints, VersionDePresupuestoTests, ItemsInvalidos

### Community 94 - "PostgresFixture"
Cohesion: 0.11
Nodes (4): PostgresReadyCheck, PostgresFixture, ConnectionString, PuntoIOS.Api.Health

### Community 95 - "ResponderPresupuestoPortalHandler.HandleAsync"
Cohesion: 0.17
Nodes (5): ClienteValidacion, MarcarNotificacionLeidaHandler, ConsultarPortalHandler, ResponderPresupuestoPortalCommand, ResponderPresupuestoPortalHandler

### Community 96 - "Task"
Cohesion: 0.06
Nodes (26): RegistroHistorialDto, IAuditoriaRepositorio, BuscarClientesHandler, ListarUsuariosHandler, ContarNotificacionesNoLeidasHandler, ListarNotificacionesHandler, MarcarTodasLeidasHandler, NotificacionDto (+18 more)

### Community 97 - "apiGet"
Cohesion: 0.17
Nodes (16): PanelPage(), AvisoEmailSinVerificar(), enviar(), describirErrorDeEnvio(), emailSinVerificar(), Envio, ServerIdentity(), State (+8 more)

### Community 99 - "FotoOrden"
Cohesion: 0.20
Nodes (9): FotoOrden, CreadoEn, CreadoPorUsuarioId, Id, LocalId, OrdenId, Ruta, Tamano (+1 more)

### Community 100 - "DecisionDelControl"
Cohesion: 0.20
Nodes (8): DecisionDelControl, Permitir, IControlDeIntentosDelPortal, MotivoDeRechazo, Bloqueado, Cupo, Formato, Inexistente

### Community 101 - "RecibirEquipoHandlerTests"
Cohesion: 0.29
Nodes (4): RecibirEquipoCommand, DesbloqueoDto, RecibirEquipoHandlerTests, Invalidos

### Community 106 - "EstadoDeIp"
Cohesion: 0.18
Nodes (8): EstadoDeCodigo, Cupo, EstadoDeIp, BloqueadaHasta, Cupo, Fallas, UltimaFalla, VentanaFija

### Community 107 - "FormatoDeImagen.Detectar"
Cohesion: 0.29
Nodes (3): FormatoDeImagen, PuntoIOS.Application.Common.Archivos, PuntoIOS.Infrastructure.Archivos

### Community 108 - "AyudasPortal.CrearClienteAsync"
Cohesion: 0.14
Nodes (7): ResponderPresupuestoRequest, PortalDto, ConcurrenciaDeOrdenesEndpointTests, AyudasPortal, PortalEndpointTests, AyudasRespuestaPortal, ResponderPresupuestoPortalEndpointTests

### Community 110 - "Desenlace"
Cohesion: 0.25
Nodes (8): Desenlace, Aplicada, FueraDeEsperandoAprobacion, OrdenInexistente, PresupuestoDesactualizado, PresupuestoYaRespondido, Repetida, SinPresupuestoVigente

### Community 113 - "List"
Cohesion: 0.16
Nodes (5): OrdenesDeReparacion, DatosTecnicosDeOrden, CobroYGarantiaDeEntrega, PuntoIosDbContextModelSnapshot, Fase 6 — Reparación, entrega y garantía

### Community 114 - "Permiso"
Cohesion: 0.50
Nodes (3): Permiso, Codigo, Descripcion

### Community 117 - "usuarios-page.test.tsx"
Cohesion: 0.19
Nodes (11): dueno, exEmpleado, GESTION, Handler, json(), me(), mocks, pagina() (+3 more)

### Community 123 - "campana-notificaciones.test.tsx"
Cohesion: 0.20
Nodes (8): ahora, json(), leida, Llamada, mocks, noLeida, pagina(), stubApi()

### Community 124 - "IdentificarUsuarioHandler.HandleAsync"
Cohesion: 0.25
Nodes (9): EstadoIdentificacion, Autorizado, Desactivado, NoRegistrado, IdentificarUsuarioHandler, ResultadoIdentificacion, Desactivado, NoRegistrado (+1 more)

### Community 125 - "NotificacionesInternas"
Cohesion: 0.22
Nodes (3): NotificacionesInternas, RolesGestionYAdmin2, Fase 7 — Portal de seguimiento y notificaciones → Hito A

### Community 126 - "notificaciones-page.test.tsx"
Cohesion: 0.28
Nodes (7): ahora, json(), Llamada, mocks, notificacion(), stubApi(), reiniciarContadorNotificaciones()

### Community 127 - "TiposDeReparacion.cs"
Cohesion: 0.25
Nodes (4): TiposDeNotificacion, EstadosDeReparacion, TiposDeDesbloqueo, TiposDeReparacion

### Community 128 - "scripts"
Cohesion: 0.25
Nodes (8): scripts, build, dev, lint, start, test, test:e2e, typecheck

### Community 129 - "seguimiento/page.tsx"
Cohesion: 0.36
Nodes (4): metadata, SeguimientoIngresarPage(), IngresarCodigo(), mocks

### Community 130 - "cliente-detalle.test.tsx"
Cohesion: 0.25
Nodes (4): ana, Handler, historial, mocks

### Community 131 - "@playwright/test"
Cohesion: 0.29
Nodes (3): CORS, @playwright/test@^1.64.1, @playwright/test

### Community 132 - "nueva-orden-form.test.tsx"
Cohesion: 0.33
Nodes (5): ana, iphone, json(), mocks, stubApi()

### Community 133 - "dependencies"
Cohesion: 0.33
Nodes (6): dependencies, firebase@^13.2.0, next@16.4.5, react@19.3.0, react-dom@19.3.0, react-dom

### Community 134 - "reparaciones-page.test.tsx"
Cohesion: 0.47
Nodes (4): json(), me(), mocks, stubApi()

## Knowledge Gaps
- **241 isolated node(s):** `Aplicada`, `Repetida`, `OrdenInexistente`, `SinPresupuestoVigente`, `PresupuestoDesactualizado` (+236 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 678 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **38 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `entregar()` connect `reparaciones/api.ts` to `List`, `NotificacionesInternas`?**
  _High betweenness centrality (0.335) - this node is a cross-community bridge._
- **What connects `Aplicada`, `Repetida`, `OrdenInexistente` to the rest of the system?**
  _241 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `Punto iOS — Software Design Document (SDD)` be split into smaller, more focused modules?**
  _Cohesion score 0.09090909090909091 - nodes in this community are weakly interconnected._
- **Why does `Fase 7 — Portal de seguimiento y notificaciones → Hito A` connect `NotificacionesInternas` to `3. Fases`, `reparaciones/api.ts`?**
  _High betweenness centrality (0.240) - this node is a cross-community bridge._
- **Should `PuntoIOS.ArchitectureTests.csproj` be split into smaller, more focused modules?**
  _Cohesion score 0.06387921022067364 - nodes in this community are weakly interconnected._
- **Why does `OrdenDetalle()` connect `reparaciones/api.ts` to `useAuth`, `apiGet`, `reparaciones/api.ts`, `portal-seguimiento.tsx`, `react`, `orden-detalle.test.tsx`, `RequireAuth`?**
  _High betweenness centrality (0.239) - this node is a cross-community bridge._
- **Should `3. Fases` be split into smaller, more focused modules?**
  _Cohesion score 0.10526315789473684 - nodes in this community are weakly interconnected._