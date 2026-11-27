# Graph Report - Punto iOS  (2026-11-27)

## Corpus Check
- 326 files · ~138,352 words
- Verdict: corpus is large enough that graph structure adds value.
- Unclassified: 8 file(s) not represented in the graph (top: (none) 5, .example 1, .ico 1)

## Summary
- 2929 nodes · 10184 edges · 139 communities (95 shown, 44 thin omitted)
- Extraction: 92% EXTRACTED · 8% INFERRED · 0% AMBIGUOUS · INFERRED: 838 edges (avg confidence: 0.84)
- Token cost: 0 input · 0 output

## Graph Freshness
- Built from commit: `1d8cd824`
- Run `git rev-parse HEAD` and compare to check if the graph is stale.
- Run `graphify update .` after code changes (no API cost).

## Community Hubs (Navigation)
- Punto iOS — Software Design Document (SDD)
- PuntoIOS.ArchitectureTests.csproj
- 3. Fases
- 0001-decisiones-iniciales.md
- DateTimeOffset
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
- ReparacionesConfiguraciones.cs
- ConsultarPortalHandlerTests
- Fact
- PuntoIOS.Domain.Clientes
- PuntoIOS.Infrastructure.Persistence.Migrations
- ReparacionesEndpointTests.OrdenesDeDosTecnicosAsync
- dispositivo-form.tsx
- CodigoSeguimiento.Generar
- Rol
- useAuth
- OrdenRepoEnMemoria
- puntoios_application_common_results
- BitacoraEnMemoria
- reparaciones/api.ts
- IClassFixture
- ResponderPresupuestoPortalHandlerTests
- MaquinaDeEstadosTests
- TestApi.CrearAsync
- LocalUnico
- Notificacion
- OrdenReparacion
- Cliente
- TestApi.cs
- UsuariosController.cs
- Task
- List
- LayerDependencyTests
- RegistroAuditoria
- LocalFijo
- ChecklistYFotosTests
- PortalEndpointTests.cs
- EntregarOrdenEndpointTests
- puntoios_domain_clientes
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
- INotificacionRepositorio
- DirectorioFijo
- PortalDtos.cs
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
- ResponderPresupuestoHandlerTests
- IReadOnlyDictionary
- OrdenReparacion
- BitacoraDelPortalConLogger
- EncabezadosDelPortalAttribute
- CrearClienteHandlerTests
- ConsultarPortalHandler
- CancellationToken
- VersionDePresupuesto
- CambiarEstadoOrdenHandlerTests
- FotoOrden
- MotivoDeRechazoDeRespuesta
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
- PuntoIOS.Application.Common.Security
- ResponderPresupuestoPortalHandler.HandleAsync
- Permiso
- AuditoriaRepoEnMemoria
- ArgumentException
- usuarios-page.test.tsx
- PuntoIOS.Application.Features.Portal.ConsultarPortal
- campana-notificaciones.test.tsx
- IdentificarUsuarioHandler.HandleAsync
- clientes-page.test.tsx
- notificaciones-page.test.tsx
- ProblemaConReintento
- scripts
- seguimiento/page.tsx
- cliente-detalle.test.tsx
- @playwright/test
- nueva-orden-form.test.tsx
- dependencies
- BuscarClientesHandler.cs
- Usar Punto iOS desde internet con el backend en la PC
- seguimiento-cliente.test.tsx
- RolConfiguration
- ListarVersionesPresupuestoHandler

## God Nodes (most connected - your core abstractions)
1. `OrdenReparacionDto` - 59 edges
2. `OrdenReparacion` - 51 edges
3. `OrdenDetalle()` - 51 edges
4. `PuntoIosDbContext` - 47 edges
5. `PuntoIOS.Domain.Identidad` - 44 edges
6. `useAuth()` - 43 edges
7. `ResponderPresupuestoPortalHandlerTests` - 40 edges
8. `Usuario` - 39 edges
9. `OrdenRepoEnMemoria` - 39 edges
10. `ConsultarPortalHandlerTests` - 38 edges

## Surprising Connections (you probably didn't know these)
- `Fase 6 — Reparación, entrega y garantía` --references--> `CobroYGarantiaDeEntrega`  [INFERRED]
  docs/ROADMAP.md → backend/src/PuntoIOS.Infrastructure/Persistence/Migrations/20261112190315_CobroYGarantiaDeEntrega.Designer.cs
- `Fase 7 — Portal de seguimiento y notificaciones → Hito A` --references--> `entregar()`  [INFERRED]
  docs/ROADMAP.md → frontend/src/features/reparaciones/orden-detalle.tsx
- `Fase 7 — Portal de seguimiento y notificaciones → Hito A` --references--> `NotificacionesInternas`  [INFERRED]
  docs/ROADMAP.md → backend/src/PuntoIOS.Infrastructure/Persistence/Migrations/20261126162337_NotificacionesInternas.Designer.cs
- `Fase 7 — Portal de seguimiento y notificaciones → Hito A` --references--> `RolesGestionYAdmin2`  [INFERRED]
  docs/ROADMAP.md → backend/src/PuntoIOS.Infrastructure/Persistence/Migrations/20261126172524_RolesGestionYAdmin2.Designer.cs
- `Fase 6 — Reparación, entrega y garantía` --references--> `entregar()`  [INFERRED]
  docs/ROADMAP.md → frontend/src/features/reparaciones/orden-detalle.tsx

## Import Cycles
- None detected.

## Communities (139 total, 44 thin omitted)

### Community 0 - "Punto iOS — Software Design Document (SDD)"
Cohesion: 0.09
Nodes (21): 10. Notificaciones internas, 11. PWA y offline, 12. API, 13. Seguridad y auditoría, 14. Pruebas, 15. Diseño visual, 16. Observabilidad, 17. Definition of Done por slice (+13 more)

### Community 1 - "PuntoIOS.ArchitectureTests.csproj"
Cohesion: 0.06
Nodes (34): net10.0, Microsoft.EntityFrameworkCore.Design (10.0.14), net10.0, Microsoft.NET.Sdk, net10.0, Microsoft.NET.Sdk, net10.0, Microsoft.EntityFrameworkCore.Design (10.0.14) (+26 more)

### Community 2 - "3. Fases"
Cohesion: 0.11
Nodes (18): 1. Ciclo de cada slice, 2. Hitos de uso real, 3. Fases, 4. Flujos E2E mínimos (Playwright), 5. Definition of Done, 6. Estrategia Git, Fase 10 — Accesorios, repuestos e inventario, Fase 11 — Finanzas → Hito C (+10 more)

### Community 4 - "DateTimeOffset"
Cohesion: 0.06
Nodes (18): InicialIdentidad, ClientesYLocales, AuditoriaYEdicionClientes, DispositivosDeClientes, CodigoSeguimientoClientes, OrdenesDeReparacion, ChecklistYFotosDeOrdenes, PermisoCambiarEstado (+10 more)

### Community 5 - "Dispositivo.Registrar"
Cohesion: 0.11
Nodes (14): Dispositivo, Almacenamiento, ClienteId, Color, CreadoEn, CreadoPorUsuarioId, Id, ImeiSerie (+6 more)

### Community 6 - "use-remote-checks.ts"
Cohesion: 0.15
Nodes (14): Home(), REMOTE_CHECKS, RemoteCheckId, Row, RowState, StatusBoard(), subscribeToConnection(), useOnline() (+6 more)

### Community 7 - "portal-seguimiento.tsx"
Cohesion: 0.06
Nodes (55): CODIGOS_PARA_ACTUALIZAR, consultarPortal(), consultasEnVuelo, convieneActualizarTrasResponder(), EquipoPortal, errorDeCorte(), esCodigoInvalido(), esCodigoInvalidoAlResponder() (+47 more)

### Community 8 - "Instrucciones para Codex / Claude Code — Punto iOS"
Cohesion: 0.50
Nodes (3): Instrucciones para Codex / Claude Code — Punto iOS, Primer encargo, Reglas de trabajo

### Community 9 - "Punto iOS"
Cohesion: 0.25
Nodes (7): Cómo ejecutar, Documentación, Estado, Estructura, Pruebas, Punto iOS, Requisitos

### Community 10 - "ControlDeIntentosTests"
Cohesion: 0.06
Nodes (21): PostgresReadyCheck, PortalOptions, ConsultasPorMinutoPorCodigo, ConsultasPorMinutoPorIp, IntentosInvalidosParaBloquear, DecisionDelControl, Permitir, IControlDeIntentosDelPortal (+13 more)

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
Cohesion: 0.08
Nodes (17): ActualizarUsuarioHandler, IUsuarioRepositorio, Usuario, Activo, CreadoEn, Email, FirebaseUid, Id (+9 more)

### Community 16 - "PuntoIosDbContext"
Cohesion: 0.10
Nodes (16): DesignTimeDbContextFactory, InicializadorBaseDeDatos, PuntoIosDbContext, Auditoria, Clientes, Dispositivos, FotosOrden, LocalActualId (+8 more)

### Community 20 - "auth-provider.tsx"
Cohesion: 0.17
Nodes (13): body, display, metadata, RootLayout(), viewport, AuthContext, AuthContextValue, AuthProvider() (+5 more)

### Community 22 - "seguimiento-cliente.tsx"
Cohesion: 0.29
Nodes (14): formatoFecha, Props, SeguimientoCliente(), conToken(), enviarPorWhatsapp(), generar(), ver(), CodigoSeguimiento (+6 more)

### Community 24 - "ConsultarPortalHandlerTests"
Cohesion: 0.12
Nodes (4): ChecklistIngreso, ItemChecklist, ItemsDeChecklist, ConsultarPortalHandlerTests

### Community 26 - "PuntoIOS.Domain.Clientes"
Cohesion: 0.11
Nodes (11): ImeiDto, PuntoIOS.Application.Features.Dispositivos.HistorialDispositivo, PuntoIOS.Application.Features.Dispositivos.CrearDispositivo, PuntoIOS.Application.Features.Dispositivos, PuntoIOS.Application.Features.Dispositivos.ActualizarDispositivo, PuntoIOS.Application.Features.Dispositivos.ListarDispositivos, PuntoIOS.Application.Features.Dispositivos.RevelarImei, PuntoIOS.Application.Features.Auditoria (+3 more)

### Community 28 - "ReparacionesEndpointTests.OrdenesDeDosTecnicosAsync"
Cohesion: 0.16
Nodes (6): CrearDispositivoRequest, ChecklistRequest, RecibirEquipoRequest, OrdenResumenDto, ChecklistYFotosEndpointTests, ReparacionesEndpointTests

### Community 29 - "dispositivo-form.tsx"
Cohesion: 0.06
Nodes (58): ClienteRoute(), Detalle(), actualizarCliente(), Cliente, Coincidencia, crearCliente(), DatosCliente, EquipoNuevo (+50 more)

### Community 30 - "CodigoSeguimiento.Generar"
Cohesion: 0.13
Nodes (3): CodigoSeguimiento, CodigoSeguimientoTests, SeguimientoClienteHandlersTests

### Community 31 - "Rol"
Cohesion: 0.10
Nodes (11): Rol, Descripcion, EsDeSistema, Id, Nombre, Permisos, RolPermiso, PermisoCodigo (+3 more)

### Community 32 - "useAuth"
Cohesion: 0.11
Nodes (37): contarNoLeidas(), enlaceSeguro(), formatearHoraRelativa(), listarNotificaciones(), marcarLeida(), marcarTodasLeidas(), MESES, Notificacion (+29 more)

### Community 33 - "OrdenRepoEnMemoria"
Cohesion: 0.06
Nodes (20): ListarRolesHandler, IRolRepositorio, RolDto, IDestinatariosDeNotificaciones, ListarFotosHandler, FotoDto, DestinatariosDeNotificaciones, OrdenReparacionRepositorio (+12 more)

### Community 34 - "puntoios_application_common_results"
Cohesion: 0.15
Nodes (10): IAuditoriaRepositorio, PuntoIOS.Application.Features.Reparaciones.Puertos, PuntoIOS.Application.Features.Clientes.ActualizarCliente, PuntoIOS.Application.Features.Reparaciones.VerDesbloqueo, PuntoIOS.Application.Features.Clientes.CrearCliente, PuntoIOS.Application.Features.Dispositivos.Puertos, PuntoIOS.Application.Features.Reparaciones.Fotos, PuntoIOS.Application.Features.Auditoria.Puertos (+2 more)

### Community 35 - "BitacoraEnMemoria"
Cohesion: 0.15
Nodes (5): IBitacoraDelPortal, BitacoraEnMemoria, Rechazos, Respuestas, Validas

### Community 36 - "reparaciones/api.ts"
Cohesion: 0.04
Nodes (83): Fase 6 — Reparación, entrega y garantía, CambioDeCampo, actualizarDatosTecnicos(), cambiarEstadoDeOrden(), Checklist, CHECKLIST_CATALOGO, crearVersionPresupuesto(), DatosTecnicos (+75 more)

### Community 37 - "IClassFixture"
Cohesion: 0.19
Nodes (8): CrearClienteRequest, EquipoNuevoRequest, ActualizarDispositivoRequest, DispositivoDto, DispositivosEndpointTests, PortalLimitesEndpointTests, ResponderPresupuestoPortalLimitesEndpointTests, SeguimientoClienteEndpointTests

### Community 40 - "TestApi.CrearAsync"
Cohesion: 0.11
Nodes (6): ActualizarClienteRequest, ActualizarUsuarioRequest, RegistrarUsuarioRequest, ClientesEndpointTests, MeEndpointTests, UsuariosEndpointTests

### Community 41 - "LocalUnico"
Cohesion: 0.17
Nodes (10): ILocalActual, LocalId, Local, Id, Nombre, LocalesDeSistema, LocalUnico, LocalId (+2 more)

### Community 42 - "Notificacion"
Cohesion: 0.10
Nodes (15): Notificacion, CreadaEn, Enlace, EntidadId, Id, LeidaEn, LocalId, Texto (+7 more)

### Community 43 - "OrdenReparacion"
Cohesion: 0.05
Nodes (33): OrdenReparacion, ChecklistItems, ClienteId, ComponentesAfectados, CreadoEn, CreadoPorUsuarioId, DesbloqueoCifrado, DesbloqueoTipo (+25 more)

### Community 44 - "Cliente"
Cohesion: 0.11
Nodes (16): Cliente, Apellido, CodigoSeguimientoCifrado, CodigoSeguimientoGeneradoEn, CodigoSeguimientoHuella, CreadoEn, CreadoPorUsuarioId, Direccion (+8 more)

### Community 45 - "TestApi.cs"
Cohesion: 0.05
Nodes (10): FirebaseClaims, HttpContextCurrentUserAccessor, UsuarioLocalClaims, Program, AssemblyMarker, HealthEndpointTests, PuntoIOS.Application.Features.Identidad.IdentificarUsuario, PuntoIOS.Infrastructure (+2 more)

### Community 46 - "UsuariosController.cs"
Cohesion: 0.09
Nodes (13): ConsultaPortalRequest, RespuestaPresupuestoPortalRequest, ListarUsuariosHandler, PuntoIOS.Application.Common.Results, PuntoIOS.Application.Features.Identidad.ActualizarUsuario, PuntoIOS.Application.Features.Identidad.Puertos, PuntoIOS.Application.Features.Identidad.RegistrarUsuario, PuntoIOS.Application.Features.Notificaciones.ConsultarNotificaciones (+5 more)

### Community 47 - "Task"
Cohesion: 0.08
Nodes (9): IClienteRepositorio, ArmadorDelPortal, ConsultarPortalCommand, ClienteRepositorio, DispositivoRepositorio, NotificacionRepositorio, ClienteRepoEnMemoria, Clientes (+1 more)

### Community 48 - "List"
Cohesion: 0.22
Nodes (7): CrearVersionPresupuestoRequest, ItemPresupuestoRequest, ItemPresupuestoDto, OrdenReparacionDto, VersionDePresupuestoDto, PresupuestoEndpointTests, ResponderPresupuestoEndpointTests

### Community 50 - "RegistroAuditoria"
Cohesion: 0.13
Nodes (14): AccionesAuditadas, CambioDeCampo, EntidadesAuditadas, RegistroAuditoria, Accion, Cambios, Entidad, EntidadId (+6 more)

### Community 51 - "LocalFijo"
Cohesion: 0.35
Nodes (3): ActualizarDispositivoCommand, CrearDispositivoCommand, DispositivoHandlersTests

### Community 53 - "PortalEndpointTests.cs"
Cohesion: 0.20
Nodes (6): Permisos, RolesDeSistema, PuntoIOS.Api.Controllers, PuntoIOS.IntegrationTests, PuntoIOS.Domain.Identidad, PuntoIOS.Application.Features.Reparaciones

### Community 55 - "puntoios_domain_clientes"
Cohesion: 0.13
Nodes (15): PuntoIOS.Application.Features.Reparaciones.CrearVersionPresupuesto, PuntoIOS.Application.Features.Portal.ResponderPresupuesto, PuntoIOS.UnitTests.Clientes, PuntoIOS.Application.Features.Reparaciones.ConsultarOrdenes, PuntoIOS.Application.Features.Reparaciones.ResponderPresupuesto, PuntoIOS.Application.Features.Reparaciones.EntregarOrden, PuntoIOS.Application.Features.Notificaciones.Puertos, PuntoIOS.UnitTests.Notificaciones (+7 more)

### Community 56 - "package.json"
Cohesion: 0.09
Nodes (29): eslintConfig, devDependencies, eslint@^9, eslint-config-next@16.4.5, jsdom@^30.1.3, tailwindcss@^4, @tailwindcss/turbopack@^4, @testing-library/jest-dom@^7.0.1 (+21 more)

### Community 57 - "ObtenerUsuarioActualHandler"
Cohesion: 0.54
Nodes (3): ObtenerUsuarioActualHandler, FakeAccessor, ObtenerUsuarioActualHandlerTests

### Community 58 - "Guid"
Cohesion: 0.09
Nodes (14): ClientesController, DispositivosController, MeController, PortalController, ReparacionesController, TipoReparacionDto, RolesController, UsuariosController (+6 more)

### Community 59 - "PageRequest"
Cohesion: 0.13
Nodes (10): PagedResult, TotalPages, PageRequest, Page, PageSize, Skip, PagedResultTests, PageRequestTests (+2 more)

### Community 60 - "EntityTypeBuilder"
Cohesion: 0.19
Nodes (7): ClienteConfiguration, DispositivoConfiguration, LocalConfiguration, UsuarioConfiguration, NotificacionConfiguration, FotoOrdenConfiguration, VersionDePresupuestoConfiguration

### Community 61 - "login-form.tsx"
Cohesion: 0.18
Nodes (13): IngresarPage(), OjoAbierto(), OjoCerrado(), PasswordInput(), Props, describeAuthError(), LoginForm(), onGoogle() (+5 more)

### Community 62 - "IAuditoriaRepositorio"
Cohesion: 0.21
Nodes (24): ActualizarClienteHandler, CrearClienteHandler, HistorialClienteHandler, ConsultarCodigoSeguimientoHandler, GenerarCodigoSeguimientoHandler, ActualizarDispositivoHandler, CrearDispositivoHandler, HistorialDispositivoHandler (+16 more)

### Community 64 - "NotificacionesEndpointTests"
Cohesion: 0.13
Nodes (6): NotificacionDto, NotificacionesMarcadasDto, NotificacionesEndpointTests, Personal, TestApi, Servicios

### Community 66 - "Usuario.Registrar"
Cohesion: 0.35
Nodes (3): ActualizarUsuarioCommand, RegistrarUsuarioCommand, GestionDeUsuariosTests

### Community 67 - "vitest"
Cohesion: 0.12
Nodes (11): mocks, iphone, mocks, TODOS, json(), me(), mocks, stubApi() (+3 more)

### Community 68 - "PuntoIOS.Domain.Reparaciones"
Cohesion: 0.11
Nodes (7): TiposDeNotificacion, ItemDePresupuesto, TiposDeItemPresupuesto, EstadosDeReparacion, TiposDeDesbloqueo, TiposDeReparacion, PuntoIOS.Domain.Reparaciones

### Community 69 - "CrearVersionPresupuestoHandlerTests"
Cohesion: 0.40
Nodes (3): CrearVersionPresupuestoCommand, ItemPresupuestoInput, CrearVersionPresupuestoHandlerTests

### Community 72 - "Resultado"
Cohesion: 0.12
Nodes (6): ClienteResumenDto, ObtenerClienteHandler, CodigoSeguimientoDto, DispositivoValidacion, ArmadorDeOrdenes, IOrdenReparacionRepositorio

### Community 73 - "INotificacionRepositorio"
Cohesion: 0.19
Nodes (9): NotificacionesController, ContarNotificacionesNoLeidasHandler, ListarNotificacionesHandler, HoraDeLectura, MarcarNotificacionLeidaHandler, MarcarTodasLeidasHandler, NotificacionesNoLeidasDto, INotificacionRepositorio (+1 more)

### Community 75 - "PortalDtos.cs"
Cohesion: 0.36
Nodes (6): EquipoPortalDto, EstadosDePresupuestoPortal, ItemPresupuestoPortalDto, PortalDto, PresupuestoPortalDto, ReparacionPortalDto

### Community 76 - "DispositivoRepoEnMemoria"
Cohesion: 0.29
Nodes (5): ActualizarDatosTecnicosCommand, DispositivoRepoEnMemoria, Dispositivos, Guardados, ActualizarDatosTecnicosHandlerTests

### Community 77 - "react"
Cohesion: 0.10
Nodes (35): PanelPage(), useAuth(), AvisoEmailSinVerificar(), enviar(), describirErrorDeEnvio(), emailSinVerificar(), Envio, ServerIdentity() (+27 more)

### Community 78 - "EntregarOrdenHandlerTests"
Cohesion: 0.38
Nodes (3): EntregarOrdenCommand, EntregarOrdenHandlerTests, OrigenesEntregables

### Community 79 - "orden-detalle.test.tsx"
Cohesion: 0.31
Nodes (12): json(), me(), mocks, montoEnPantalla(), orden, PERMISOS_ESTADO, stubApi(), stubCambioDeEstado() (+4 more)

### Community 80 - "ArmadorDeOrdenes.CompletasAsync"
Cohesion: 0.16
Nodes (7): IDirectorioDeUsuarios, UsuarioResumen, ChecklistDto, MetodosDePago, OpcionesDeGarantia, MaquinaDeEstados, DirectorioDeUsuarios

### Community 81 - "NotificacionesEnHandlersTests"
Cohesion: 0.20
Nodes (7): DirectorioFijo, LocalFijo, LocalId, UsuarioFijo, RelojFijo, Ahora, NotificacionesEnHandlersTests

### Community 82 - "Session state (auto-saved — last known reality)"
Cohesion: 0.40
Nodes (4): Recent commits, Resume, Session state (auto-saved — last known reality), Uncommitted changes

### Community 84 - "RequireAuth"
Cohesion: 0.09
Nodes (26): nextConfig, ClientesRoute(), NotificacionesRoute(), Detalle(), OrdenRoute(), ReparacionesRoute(), decodificar(), metadata (+18 more)

### Community 86 - "Theory"
Cohesion: 0.16
Nodes (4): AutorizacionTests, Endpoints, RegistrarEntregaTests, RespuestaDePresupuestoTests

### Community 88 - "DependencyInjection.AddInfrastructure"
Cohesion: 0.12
Nodes (4): RegistrarUsuarioHandler, DependencyInjection, AlmacenEnMemoria, Archivos

### Community 90 - "IReadOnlyDictionary"
Cohesion: 0.21
Nodes (10): Error, Resultado, Error, EsExitoso, Valor, TipoError, Conflicto, DemasiadasSolicitudes (+2 more)

### Community 96 - "CancellationToken"
Cohesion: 0.14
Nodes (6): IAlmacenDeArchivos, HistorialDeAuditoria, RegistroHistorialDto, ArchivoDeFoto, ObtenerFotoHandler, AlmacenEnDisco

### Community 97 - "VersionDePresupuesto"
Cohesion: 0.17
Nodes (12): VersionDePresupuesto, CreadoEn, CreadoPorUsuarioId, Id, Items, LocalId, Numero, OrdenId (+4 more)

### Community 99 - "FotoOrden"
Cohesion: 0.20
Nodes (9): FotoOrden, CreadoEn, CreadoPorUsuarioId, Id, LocalId, OrdenId, Ruta, Tamano (+1 more)

### Community 100 - "MotivoDeRechazoDeRespuesta"
Cohesion: 0.18
Nodes (11): MotivoDeRechazoDeRespuesta, Bloqueado, CodigoConFormatoInvalido, CodigoInexistente, Cupo, FueraDeEsperandoAprobacion, OrdenInexistente, PresupuestoDesactualizado (+3 more)

### Community 101 - "RecibirEquipoHandlerTests"
Cohesion: 0.21
Nodes (5): ICifradoDeDatos, DesbloqueoDto, CifradoDePrueba, RecibirEquipoHandlerTests, Invalidos

### Community 106 - "EstadoDeIp"
Cohesion: 0.25
Nodes (7): EstadoDeCodigo, Cupo, EstadoDeIp, BloqueadaHasta, Cupo, Fallas, UltimaFalla

### Community 107 - "FormatoDeImagen.Detectar"
Cohesion: 0.40
Nodes (3): FormatoDeImagen, PuntoIOS.Application.Common.Archivos, PuntoIOS.Infrastructure.Archivos

### Community 108 - "AyudasPortal.CrearClienteAsync"
Cohesion: 0.15
Nodes (6): ResponderPresupuestoRequest, ConcurrenciaDeOrdenesEndpointTests, AyudasPortal, PortalEndpointTests, AyudasRespuestaPortal, ResponderPresupuestoPortalEndpointTests

### Community 110 - "Desenlace"
Cohesion: 0.25
Nodes (8): Desenlace, Aplicada, FueraDeEsperandoAprobacion, OrdenInexistente, PresupuestoDesactualizado, PresupuestoYaRespondido, Repetida, SinPresupuestoVigente

### Community 112 - "PuntoIOS.Application.Common.Security"
Cohesion: 0.20
Nodes (4): ICurrentUserAccessor, PuntoIOS.UnitTests.Identidad, PuntoIOS.Application.Common.Security, PuntoIOS.Application.Features.Clientes.SeguimientoCliente

### Community 114 - "Permiso"
Cohesion: 0.50
Nodes (3): Permiso, Codigo, Descripcion

### Community 116 - "ArgumentException"
Cohesion: 0.13
Nodes (3): NotificacionTests, VersionDePresupuestoTests, ItemsInvalidos

### Community 117 - "usuarios-page.test.tsx"
Cohesion: 0.19
Nodes (11): dueno, exEmpleado, GESTION, Handler, json(), me(), mocks, pagina() (+3 more)

### Community 122 - "PuntoIOS.Application.Features.Portal.ConsultarPortal"
Cohesion: 0.32
Nodes (4): PuntoIOS.Application.Features.Portal.ConsultarPortal, PuntoIOS.Application.Features.Portal.Puertos, PuntoIOS.Application.Features.Portal, PuntoIOS.Infrastructure.Portal

### Community 123 - "campana-notificaciones.test.tsx"
Cohesion: 0.20
Nodes (8): ahora, json(), leida, Llamada, mocks, noLeida, pagina(), stubApi()

### Community 124 - "IdentificarUsuarioHandler.HandleAsync"
Cohesion: 0.25
Nodes (9): EstadoIdentificacion, Autorizado, Desactivado, NoRegistrado, IdentificarUsuarioHandler, ResultadoIdentificacion, Desactivado, NoRegistrado (+1 more)

### Community 125 - "clientes-page.test.tsx"
Cohesion: 0.25
Nodes (3): ana, Handler, mocks

### Community 126 - "notificaciones-page.test.tsx"
Cohesion: 0.28
Nodes (7): ahora, json(), Llamada, mocks, notificacion(), stubApi(), reiniciarContadorNotificaciones()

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

### Community 134 - "BuscarClientesHandler.cs"
Cohesion: 0.29
Nodes (4): BuscarClientesHandler, PuntoIOS.Application.Features.Clientes.Puertos, PuntoIOS.Application.Features.Clientes.BuscarClientes, PuntoIOS.Application.Features.Clientes.ObtenerCliente

### Community 135 - "Usar Punto iOS desde internet con el backend en la PC"
Cohesion: 0.33
Nodes (5): Cada vez que se quiera usar, Configuración que esto requiere, Dirección del backend, Problemas conocidos, Usar Punto iOS desde internet con el backend en la PC

### Community 136 - "seguimiento-cliente.test.tsx"
Cohesion: 0.40
Nodes (5): ana, json(), mocks, respuestaCodigo, stubApi()

## Knowledge Gaps
- **241 isolated node(s):** `Microsoft.EntityFrameworkCore.Design (10.0.14)`, `Microsoft.EntityFrameworkCore.Design (10.0.14)`, `coverlet.collector (6.0.4)`, `Microsoft.NET.Test.Sdk (17.14.1)`, `xunit (2.9.3)` (+236 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 683 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **44 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `entregar()` connect `reparaciones/api.ts` to `DateTimeOffset`?**
  _High betweenness centrality (0.326) - this node is a cross-community bridge._
- **What connects `Microsoft.EntityFrameworkCore.Design (10.0.14)`, `Microsoft.EntityFrameworkCore.Design (10.0.14)`, `coverlet.collector (6.0.4)` to the rest of the system?**
  _241 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `Punto iOS — Software Design Document (SDD)` be split into smaller, more focused modules?**
  _Cohesion score 0.09090909090909091 - nodes in this community are weakly interconnected._
- **Why does `OrdenDetalle()` connect `reparaciones/api.ts` to `RequireAuth`, `react`, `orden-detalle.test.tsx`, `portal-seguimiento.tsx`?**
  _High betweenness centrality (0.233) - this node is a cross-community bridge._
- **Should `PuntoIOS.ArchitectureTests.csproj` be split into smaller, more focused modules?**
  _Cohesion score 0.06387921022067364 - nodes in this community are weakly interconnected._
- **Why does `Fase 7 — Portal de seguimiento y notificaciones → Hito A` connect `DateTimeOffset` to `3. Fases`, `reparaciones/api.ts`?**
  _High betweenness centrality (0.228) - this node is a cross-community bridge._
- **Should `3. Fases` be split into smaller, more focused modules?**
  _Cohesion score 0.10526315789473684 - nodes in this community are weakly interconnected._