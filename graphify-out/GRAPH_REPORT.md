# Graph Report - Punto iOS  (2026-11-28)

## Corpus Check
- 339 files · ~147,829 words
- Verdict: corpus is large enough that graph structure adds value.
- Unclassified: 9 file(s) not represented in the graph (top: (none) 5, .example 1, .ico 1)

## Summary
- 3131 nodes · 10762 edges · 139 communities (100 shown, 39 thin omitted)
- Extraction: 92% EXTRACTED · 8% INFERRED · 0% AMBIGUOUS · INFERRED: 875 edges (avg confidence: 0.84)
- Token cost: 0 input · 0 output

## Graph Freshness
- Built from commit: `bbb468bc`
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
- DateTimeOffset
- seguimiento-cliente.tsx
- SolicitudAcceso
- ConsultarPortalHandlerTests
- Fact
- Fact
- PuntoIOS.Infrastructure.Persistence.Migrations
- ReparacionesEndpointTests.OrdenesDeDosTecnicosAsync
- dispositivo-form.tsx
- CodigoSeguimiento.Generar
- IOrdenReparacionRepositorio
- useAuth
- OrdenRepoEnMemoria
- puntoios_application_common_results
- MotivoDeRechazoDeRespuesta
- reparaciones/api.ts
- ClienteRepoEnMemoria
- ResponderPresupuestoPortalHandlerTests
- ChecklistYFotosTests
- TestApi.CrearAsync
- LocalUnico
- Notificacion
- OrdenReparacion
- Cliente
- DependencyInjection.cs
- PuntoIOS.Domain.Identidad
- Task
- List
- LayerDependencyTests
- CrearClienteRequest
- LocalFijo
- ObtenerFotoHandler.HandleAsync
- PortalEndpointTests.cs
- EntregarOrdenEndpointTests
- puntoios_domain_clientes
- package.json
- Task
- Guid
- usuarios-page.test.tsx
- EntityTypeBuilder
- login-form.tsx
- ResponderPresupuestoHandlerTests
- DatosTecnicosEndpointTests.OrdenAsync
- NotificacionesEndpointTests
- ServiceCollectionExtensions.AddCasosDeUso
- Usuario.Registrar
- vitest
- reparaciones/api.ts
- CrearVersionPresupuestoHandlerTests
- HttpResponseMessage
- ClienteDto
- Resultado
- ActualizarUsuarioHandler.cs
- DirectorioFijo
- PortalDtos.cs
- DispositivoRepoEnMemoria
- react
- EntregarOrdenHandlerTests
- orden-detalle.test.tsx
- Desenlace
- NotificacionesEnHandlersTests
- Session state (auto-saved — last known reality)
- DotEnv
- useAuth
- PageRequest
- DependencyInjection.AddInfrastructure
- IReadOnlyDictionary
- OrdenReparacion
- Rol
- EncabezadosDelPortalAttribute
- CrearClienteHandlerTests
- ResponderPresupuestoPortalHandler.HandleAsync
- PagedResult
- PuntoIOS.Domain.Reparaciones
- CambiarEstadoOrdenHandlerTests
- FotoOrden
- EstadoDeIp
- RecibirEquipoHandlerTests
- CifradoConDataProtection
- OrdenReparacion.CambiarEstado
- EmailValidator.cs
- RecibirEquipoRequest
- backend
- Theory
- AyudasPortal.CrearClienteAsync
- Usuario.Registrar
- NotificadorDeReparacionesTests
- PuntoIOS.Domain.Clientes
- TestApi.cs
- NotificacionRepoEnMemoria
- ArgumentException
- PuntoIOS.Infrastructure.Persistence
- RegistroAuditoria
- IdentificarUsuarioHandler
- HttpClient
- CurrentUser
- IDirectorioDeUsuarios
- Usuario.NormalizarEmail
- FormatoDeImagen.Detectar
- scripts
- EliminarUsuarioHandlerTests
- seguimiento/page.tsx
- @playwright/test
- nueva-orden-form.test.tsx
- auth-provider.tsx
- PermisoConfiguration
- Usar Punto iOS desde internet con el backend en la PC
- seguimiento-cliente.test.tsx
- reparaciones-page.test.tsx
- AuditoriaRepoEnMemoria

## God Nodes (most connected - your core abstractions)
1. `OrdenReparacionDto` - 59 edges
2. `OrdenReparacion` - 51 edges
3. `OrdenDetalle()` - 51 edges
4. `PuntoIOS.Domain.Identidad` - 51 edges
5. `PuntoIosDbContext` - 50 edges
6. `useAuth()` - 43 edges
7. `ResponderPresupuestoPortalHandlerTests` - 40 edges
8. `OrdenRepoEnMemoria` - 39 edges
9. `ConsultarPortalHandlerTests` - 38 edges
10. `SolicitudAcceso` - 35 edges

## Surprising Connections (you probably didn't know these)
- `Fase 6 — Reparación, entrega y garantía` --references--> `CobroYGarantiaDeEntrega`  [INFERRED]
  docs/ROADMAP.md → backend/src/PuntoIOS.Infrastructure/Persistence/Migrations/20261112190315_CobroYGarantiaDeEntrega.Designer.cs
- `Fase 6 — Reparación, entrega y garantía` --references--> `entregar()`  [INFERRED]
  docs/ROADMAP.md → frontend/src/features/reparaciones/orden-detalle.tsx
- `Fase 7 — Portal de seguimiento y notificaciones → Hito A` --references--> `entregar()`  [INFERRED]
  docs/ROADMAP.md → frontend/src/features/reparaciones/orden-detalle.tsx
- `Fase 7 — Portal de seguimiento y notificaciones → Hito A` --references--> `NotificacionesInternas`  [INFERRED]
  docs/ROADMAP.md → backend/src/PuntoIOS.Infrastructure/Persistence/Migrations/20261126162337_NotificacionesInternas.Designer.cs
- `Fase 7 — Portal de seguimiento y notificaciones → Hito A` --references--> `RolesGestionYAdmin2`  [INFERRED]
  docs/ROADMAP.md → backend/src/PuntoIOS.Infrastructure/Persistence/Migrations/20261126172524_RolesGestionYAdmin2.Designer.cs

## Import Cycles
- None detected.

## Communities (139 total, 39 thin omitted)

### Community 0 - "Punto iOS — Software Design Document (SDD)"
Cohesion: 0.09
Nodes (21): 10. Notificaciones internas, 11. PWA y offline, 12. API, 13. Seguridad y auditoría, 14. Pruebas, 15. Diseño visual, 16. Observabilidad, 17. Definition of Done por slice (+13 more)

### Community 1 - "PuntoIOS.ArchitectureTests.csproj"
Cohesion: 0.06
Nodes (34): net10.0, Microsoft.EntityFrameworkCore.Design (10.0.14), net10.0, Microsoft.NET.Sdk, net10.0, Microsoft.NET.Sdk, net10.0, Microsoft.EntityFrameworkCore.Design (10.0.14) (+26 more)

### Community 2 - "3. Fases"
Cohesion: 0.10
Nodes (19): 1. Ciclo de cada slice, 2. Hitos de uso real, 3. Fases, 4. Flujos E2E mínimos (Playwright), 5. Definition of Done, 6. Estrategia Git, Fase 10 — Accesorios, repuestos e inventario, Fase 11 — Finanzas → Hito C (+11 more)

### Community 4 - "DateTimeOffset"
Cohesion: 0.07
Nodes (16): InicialIdentidad, ClientesYLocales, AuditoriaYEdicionClientes, DispositivosDeClientes, CodigoSeguimientoClientes, OrdenesDeReparacion, ChecklistYFotosDeOrdenes, PermisoCambiarEstado (+8 more)

### Community 5 - "Dispositivo.Registrar"
Cohesion: 0.10
Nodes (16): FiltroDeOrdenes, Dispositivo, Almacenamiento, ClienteId, Color, CreadoEn, CreadoPorUsuarioId, Id (+8 more)

### Community 6 - "use-remote-checks.ts"
Cohesion: 0.15
Nodes (14): Home(), REMOTE_CHECKS, RemoteCheckId, Row, RowState, StatusBoard(), subscribeToConnection(), useOnline() (+6 more)

### Community 7 - "portal-seguimiento.tsx"
Cohesion: 0.06
Nodes (57): decodificar(), metadata, Portal(), SeguimientoRoute(), CODIGOS_PARA_ACTUALIZAR, consultarPortal(), consultasEnVuelo, convieneActualizarTrasResponder() (+49 more)

### Community 8 - "Instrucciones para Codex / Claude Code — Punto iOS"
Cohesion: 0.50
Nodes (3): Instrucciones para Codex / Claude Code — Punto iOS, Primer encargo, Reglas de trabajo

### Community 9 - "Punto iOS"
Cohesion: 0.25
Nodes (7): Cómo ejecutar, Documentación, Estado, Estructura, Pruebas, Punto iOS, Requisitos

### Community 10 - "ControlDeIntentosTests"
Cohesion: 0.07
Nodes (20): PostgresReadyCheck, PortalOptions, ConsultasPorMinutoPorCodigo, ConsultasPorMinutoPorIp, IntentosInvalidosParaBloquear, DecisionDelControl, Permitir, IControlDeIntentosDelPortal (+12 more)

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
Nodes (17): ActualizarUsuarioHandler, ListarUsuariosHandler, IRolRepositorio, IUsuarioRepositorio, UsuarioDto, Usuario, Activo, CreadoEn (+9 more)

### Community 16 - "PuntoIosDbContext"
Cohesion: 0.10
Nodes (16): DesignTimeDbContextFactory, PuntoIosDbContext, Auditoria, Clientes, Dispositivos, FotosOrden, LocalActualId, Locales (+8 more)

### Community 19 - "ServiceCollectionExtensions.cs"
Cohesion: 0.05
Nodes (8): PuntoIOS.Application.Features.Identidad.ListarSolicitudesAcceso, PuntoIOS.Application.Features.Portal.ConsultarPortal, PuntoIOS.Application.Features.Identidad.RegistrarUsuario, PuntoIOS.Application.Features.Notificaciones.ConsultarNotificaciones, PuntoIOS.Application.Features.Identidad.DescartarSolicitudAcceso, PuntoIOS.Api.Seguridad, PuntoIOS.Application.Features.Notificaciones.MarcarLeidas, PuntoIOS.Application.Features.Clientes.SeguimientoCliente

### Community 22 - "seguimiento-cliente.tsx"
Cohesion: 0.29
Nodes (14): formatoFecha, Props, SeguimientoCliente(), conToken(), enviarPorWhatsapp(), generar(), ver(), CodigoSeguimiento (+6 more)

### Community 23 - "SolicitudAcceso"
Cohesion: 0.11
Nodes (14): SolicitudAcceso, CreadaEn, Email, EmailVerificado, FirebaseUid, Id, Nombre, UltimaVezEn (+6 more)

### Community 24 - "ConsultarPortalHandlerTests"
Cohesion: 0.15
Nodes (4): ChecklistIngreso, ItemChecklist, ItemsDeChecklist, ConsultarPortalHandlerTests

### Community 28 - "ReparacionesEndpointTests.OrdenesDeDosTecnicosAsync"
Cohesion: 0.27
Nodes (3): EntregarOrdenRequest, OrdenResumenDto, ReparacionesEndpointTests

### Community 29 - "dispositivo-form.tsx"
Cohesion: 0.06
Nodes (56): dependencies, next@16.4.5, react@19.3.0, ClienteRoute(), Detalle(), IngresarPage(), BackLink(), actualizarCliente() (+48 more)

### Community 30 - "CodigoSeguimiento.Generar"
Cohesion: 0.15
Nodes (3): CodigoSeguimiento, CodigoSeguimientoTests, SeguimientoClienteHandlersTests

### Community 31 - "IOrdenReparacionRepositorio"
Cohesion: 0.32
Nodes (16): ActualizarClienteHandler, CrearClienteHandler, HistorialClienteHandler, ConsultarCodigoSeguimientoHandler, GenerarCodigoSeguimientoHandler, ActualizarDispositivoHandler, CrearDispositivoHandler, RevelarImeiHandler (+8 more)

### Community 32 - "useAuth"
Cohesion: 0.06
Nodes (52): contarNoLeidas(), enlaceSeguro(), formatearHoraRelativa(), listarNotificaciones(), marcarLeida(), marcarTodasLeidas(), MESES, Notificacion (+44 more)

### Community 33 - "OrdenRepoEnMemoria"
Cohesion: 0.08
Nodes (12): ListarFotosHandler, FotoDto, IOrdenReparacionRepositorio, OrdenReparacionRepositorio, OrdenRepoEnMemoria, EjecucionesBloqueadas, EjecucionesEnTransaccion, Fotos (+4 more)

### Community 34 - "puntoios_application_common_results"
Cohesion: 0.14
Nodes (11): HistorialDeAuditoria, PuntoIOS.Application.Features.Reparaciones.Puertos, PuntoIOS.Application.Features.Reparaciones.VerDesbloqueo, PuntoIOS.Application.Features.Notificaciones.Puertos, PuntoIOS.Application.Features.Dispositivos.Puertos, PuntoIOS.Application.Features.Auditoria, PuntoIOS.Application.Features.Reparaciones.Fotos, PuntoIOS.Application.Features.Auditoria.Puertos (+3 more)

### Community 35 - "MotivoDeRechazoDeRespuesta"
Cohesion: 0.08
Nodes (16): BitacoraDelPortalConLogger, MotivoDeRechazoDeRespuesta, Bloqueado, CodigoConFormatoInvalido, CodigoInexistente, Cupo, FueraDeEsperandoAprobacion, OrdenInexistente (+8 more)

### Community 36 - "reparaciones/api.ts"
Cohesion: 0.06
Nodes (58): actualizarDatosTecnicos(), cambiarEstadoDeOrden(), crearVersionPresupuesto(), DatosTecnicos, entregarOrden(), ESTADOS_ENTREGABLES, Foto, ItemPresupuesto (+50 more)

### Community 37 - "ClienteRepoEnMemoria"
Cohesion: 0.50
Nodes (3): ClienteRepoEnMemoria, Clientes, Guardados

### Community 39 - "ChecklistYFotosTests"
Cohesion: 0.24
Nodes (3): RecibirEquipoCommand, TiposDeDesbloqueo, ChecklistYFotosTests

### Community 40 - "TestApi.CrearAsync"
Cohesion: 0.13
Nodes (5): ActualizarUsuarioRequest, RegistrarUsuarioRequest, MeEndpointTests, SeguimientoClienteEndpointTests, UsuariosEndpointTests

### Community 41 - "LocalUnico"
Cohesion: 0.17
Nodes (10): ILocalActual, LocalId, Local, Id, Nombre, LocalesDeSistema, LocalUnico, LocalId (+2 more)

### Community 42 - "Notificacion"
Cohesion: 0.13
Nodes (12): Notificacion, CreadaEn, Enlace, EntidadId, Id, LeidaEn, LocalId, Texto (+4 more)

### Community 43 - "OrdenReparacion"
Cohesion: 0.05
Nodes (33): OrdenReparacion, ChecklistItems, ClienteId, ComponentesAfectados, CreadoEn, CreadoPorUsuarioId, DesbloqueoCifrado, DesbloqueoTipo (+25 more)

### Community 44 - "Cliente"
Cohesion: 0.10
Nodes (16): Cliente, Apellido, CodigoSeguimientoCifrado, CodigoSeguimientoGeneradoEn, CodigoSeguimientoHuella, CreadoEn, CreadoPorUsuarioId, Direccion (+8 more)

### Community 45 - "DependencyInjection.cs"
Cohesion: 0.09
Nodes (6): Program, AssemblyMarker, DependencyInjection, PuntoIOS.Application.Features.Reparaciones.ListarVersionesPresupuesto, PuntoIOS.Infrastructure, PuntoIOS.Api.Extensions

### Community 46 - "PuntoIOS.Domain.Identidad"
Cohesion: 0.10
Nodes (10): Permiso, Codigo, Descripcion, RolesDeSistema, PuntoIOS.Infrastructure.Persistence.Configurations, PuntoIOS.UnitTests.Identidad, PuntoIOS.Application.Features.Identidad.IdentificarUsuario, PuntoIOS.Application.Features.Identidad.EliminarUsuario (+2 more)

### Community 47 - "Task"
Cohesion: 0.06
Nodes (15): ActualizarClienteCommand, ClienteResumenDto, DescartarSolicitudAccesoCommand, UsuarioActualDto, IDirectorioDeUsuarios, UsuarioResumen, SolicitudAccesoDto, RolDto (+7 more)

### Community 48 - "List"
Cohesion: 0.20
Nodes (7): CrearVersionPresupuestoRequest, ItemPresupuestoRequest, ItemPresupuestoDto, OrdenReparacionDto, VersionDePresupuestoDto, PresupuestoEndpointTests, ResponderPresupuestoEndpointTests

### Community 51 - "LocalFijo"
Cohesion: 0.35
Nodes (3): ActualizarDispositivoCommand, CrearDispositivoCommand, DispositivoHandlersTests

### Community 52 - "ObtenerFotoHandler.HandleAsync"
Cohesion: 0.27
Nodes (4): IAlmacenDeArchivos, ArchivoDeFoto, ObtenerFotoHandler, AlmacenEnDisco

### Community 53 - "PortalEndpointTests.cs"
Cohesion: 0.29
Nodes (3): PuntoIOS.Api.Controllers, PuntoIOS.IntegrationTests, PuntoIOS.Application.Features.Reparaciones

### Community 55 - "puntoios_domain_clientes"
Cohesion: 0.12
Nodes (16): PuntoIOS.Application.Features.Reparaciones.CrearVersionPresupuesto, PuntoIOS.Application.Features.Portal.ResponderPresupuesto, PuntoIOS.UnitTests.Clientes, PuntoIOS.Application.Features.Reparaciones.ResponderPresupuesto, PuntoIOS.Application.Features.Reparaciones.EntregarOrden, PuntoIOS.UnitTests.Notificaciones, PuntoIOS.Application.Features.Portal.Puertos, PuntoIOS.Application.Features.Reparaciones.RecibirEquipo (+8 more)

### Community 56 - "package.json"
Cohesion: 0.08
Nodes (31): eslintConfig, react-dom@19.3.0, devDependencies, eslint@^9, eslint-config-next@16.4.5, jsdom@^30.1.3, tailwindcss@^4, @tailwindcss/turbopack@^4 (+23 more)

### Community 57 - "Task"
Cohesion: 0.06
Nodes (12): DescartarSolicitudAccesoHandler, ListarSolicitudesAccesoHandler, ISolicitudAccesoRepositorio, RegistrarUsuarioHandler, NotificacionRepositorio, SolicitudAccesoRepositorio, RolRepositorio, RolRepositorioEnMemoria (+4 more)

### Community 58 - "Guid"
Cohesion: 0.09
Nodes (15): DispositivosController, MeController, PortalController, TipoReparacionDto, RolesController, UsuariosController, ClienteDto, CrearClienteCommand (+7 more)

### Community 59 - "usuarios-page.test.tsx"
Cohesion: 0.14
Nodes (13): dueno, exEmpleado, GESTION, Handler, json(), me(), mocks, pagina() (+5 more)

### Community 60 - "EntityTypeBuilder"
Cohesion: 0.18
Nodes (8): ClienteConfiguration, DispositivoConfiguration, LocalConfiguration, SolicitudAccesoConfiguration, UsuarioConfiguration, FotoOrdenConfiguration, OrdenReparacionConfiguration, VersionDePresupuestoConfiguration

### Community 61 - "login-form.tsx"
Cohesion: 0.20
Nodes (12): OjoAbierto(), OjoCerrado(), PasswordInput(), Props, describeAuthError(), LoginForm(), onGoogle(), onSubmit() (+4 more)

### Community 62 - "ResponderPresupuestoHandlerTests"
Cohesion: 0.12
Nodes (15): ResponderPresupuestoCommand, VersionDePresupuesto, CreadoEn, CreadoPorUsuarioId, Id, Items, LocalId, Numero (+7 more)

### Community 63 - "DatosTecnicosEndpointTests.OrdenAsync"
Cohesion: 0.42
Nodes (3): CrearDispositivoRequest, ActualizarDatosTecnicosRequest, DatosTecnicosEndpointTests

### Community 64 - "NotificacionesEndpointTests"
Cohesion: 0.12
Nodes (7): CambiarEstadoRequest, NotificacionesMarcadasDto, NotificacionesNoLeidasDto, NotificacionesEndpointTests, Personal, TestApi, Servicios

### Community 66 - "Usuario.Registrar"
Cohesion: 0.29
Nodes (3): ActualizarUsuarioCommand, RegistrarUsuarioCommand, GestionDeUsuariosTests

### Community 67 - "vitest"
Cohesion: 0.07
Nodes (17): completar(), completarRegistro(), mocks, mocks, ana, Handler, historial, mocks (+9 more)

### Community 68 - "reparaciones/api.ts"
Cohesion: 0.09
Nodes (35): listarDispositivos(), CamposEquipo(), AVISO_FECHA_ESTIMADA, Checklist, CHECKLIST_CATALOGO, ESTADOS, formatearFecha(), ITEM_ENCIENDE (+27 more)

### Community 69 - "CrearVersionPresupuestoHandlerTests"
Cohesion: 0.40
Nodes (3): CrearVersionPresupuestoCommand, ItemPresupuestoInput, CrearVersionPresupuestoHandlerTests

### Community 71 - "ClienteDto"
Cohesion: 0.25
Nodes (4): ActualizarClienteRequest, CrearClienteRequest, EquipoNuevoRequest, ClientesEndpointTests

### Community 72 - "Resultado"
Cohesion: 0.13
Nodes (4): DispositivoValidacion, ObtenerDispositivoHandler, IDispositivoRepositorio, ArmadorDeOrdenes

### Community 73 - "ActualizarUsuarioHandler.cs"
Cohesion: 0.20
Nodes (5): PuntoIOS.Application.Common.Results, PuntoIOS.Application.Features.Clientes.Puertos, PuntoIOS.Application.Features.Clientes.BuscarClientes, PuntoIOS.Application.Features.Identidad.ActualizarUsuario, PuntoIOS.Application.Features.Clientes.ObtenerCliente

### Community 75 - "PortalDtos.cs"
Cohesion: 0.36
Nodes (6): EquipoPortalDto, EstadosDePresupuestoPortal, ItemPresupuestoPortalDto, PortalDto, PresupuestoPortalDto, ReparacionPortalDto

### Community 76 - "DispositivoRepoEnMemoria"
Cohesion: 0.29
Nodes (5): ActualizarDatosTecnicosCommand, DispositivoRepoEnMemoria, Dispositivos, Guardados, ActualizarDatosTecnicosHandlerTests

### Community 77 - "react"
Cohesion: 0.10
Nodes (35): actualizarUsuario(), CambioUsuario, crearUsuario(), descartarSolicitud(), eliminarUsuario(), listarRoles(), listarSolicitudes(), listarUsuarios() (+27 more)

### Community 78 - "EntregarOrdenHandlerTests"
Cohesion: 0.38
Nodes (3): EntregarOrdenCommand, EntregarOrdenHandlerTests, OrigenesEntregables

### Community 79 - "orden-detalle.test.tsx"
Cohesion: 0.31
Nodes (12): json(), me(), mocks, montoEnPantalla(), orden, PERMISOS_ESTADO, stubApi(), stubCambioDeEstado() (+4 more)

### Community 80 - "Desenlace"
Cohesion: 0.25
Nodes (8): Desenlace, Aplicada, FueraDeEsperandoAprobacion, OrdenInexistente, PresupuestoDesactualizado, PresupuestoYaRespondido, Repetida, SinPresupuestoVigente

### Community 81 - "NotificacionesEnHandlersTests"
Cohesion: 0.21
Nodes (7): DirectorioFijo, LocalFijo, LocalId, UsuarioFijo, RelojFijo, Ahora, NotificacionesEnHandlersTests

### Community 82 - "Session state (auto-saved — last known reality)"
Cohesion: 0.40
Nodes (4): Recent commits, Resume, Session state (auto-saved — last known reality), Uncommitted changes

### Community 84 - "useAuth"
Cohesion: 0.08
Nodes (28): nextConfig, ClientesRoute(), NotificacionesRoute(), PanelPage(), Detalle(), OrdenRoute(), ReparacionesRoute(), UsuariosRoute() (+20 more)

### Community 86 - "PageRequest"
Cohesion: 0.29
Nodes (5): PageRequest, Page, PageSize, Skip, PageRequestTests

### Community 88 - "DependencyInjection.AddInfrastructure"
Cohesion: 0.09
Nodes (3): ServiceCollectionExtensions, AlmacenEnMemoria, Archivos

### Community 90 - "IReadOnlyDictionary"
Cohesion: 0.08
Nodes (20): ProblemaConReintento, ResultadoExtensions, Error, Resultado, Error, EsExitoso, Valor, TipoError (+12 more)

### Community 92 - "Rol"
Cohesion: 0.15
Nodes (9): Rol, Descripcion, EsDeSistema, Id, Nombre, Permisos, RolPermiso, PermisoCodigo (+1 more)

### Community 95 - "ResponderPresupuestoPortalHandler.HandleAsync"
Cohesion: 0.20
Nodes (5): ArmadorDelPortal, ConsultarPortalCommand, ConsultarPortalHandler, IBitacoraDelPortal, ResponderPresupuestoPortalHandler

### Community 96 - "PagedResult"
Cohesion: 0.12
Nodes (5): RegistroHistorialDto, IAuditoriaRepositorio, BuscarClientesHandler, IClienteRepositorio, ClienteRepositorio

### Community 99 - "FotoOrden"
Cohesion: 0.20
Nodes (9): FotoOrden, CreadoEn, CreadoPorUsuarioId, Id, LocalId, OrdenId, Ruta, Tamano (+1 more)

### Community 100 - "EstadoDeIp"
Cohesion: 0.20
Nodes (7): EstadoDeCodigo, Cupo, EstadoDeIp, BloqueadaHasta, Cupo, Fallas, UltimaFalla

### Community 101 - "RecibirEquipoHandlerTests"
Cohesion: 0.19
Nodes (5): ICifradoDeDatos, DesbloqueoDto, CifradoDePrueba, RecibirEquipoHandlerTests, Invalidos

### Community 104 - "EmailValidator.cs"
Cohesion: 0.29
Nodes (3): EmailValidator, ClienteValidacion, PuntoIOS.Application.Common.Validation

### Community 105 - "RecibirEquipoRequest"
Cohesion: 0.24
Nodes (5): ChecklistRequest, RecibirEquipoRequest, ChecklistYFotosEndpointTests, PortalLimitesEndpointTests, ResponderPresupuestoPortalLimitesEndpointTests

### Community 106 - "backend"
Cohesion: 0.07
Nodes (34): defaults, name, runs-on, steps, timeout-minutes, concurrency, cancel-in-progress, group (+26 more)

### Community 107 - "Theory"
Cohesion: 0.13
Nodes (6): AutorizacionTests, Endpoints, PostgresFixture, ConnectionString, VersionDePresupuestoTests, ItemsInvalidos

### Community 108 - "AyudasPortal.CrearClienteAsync"
Cohesion: 0.17
Nodes (7): ConsultaPortalRequest, RespuestaPresupuestoPortalRequest, ResponderPresupuestoRequest, AyudasPortal, PortalEndpointTests, AyudasRespuestaPortal, ResponderPresupuestoPortalEndpointTests

### Community 110 - "Usuario.Registrar"
Cohesion: 0.24
Nodes (3): RolConfiguration, Roles, UsuarioTests

### Community 112 - "PuntoIOS.Domain.Clientes"
Cohesion: 0.11
Nodes (11): PuntoIOS.Application.Features.Clientes.ActualizarCliente, PuntoIOS.Application.Features.Dispositivos.HistorialDispositivo, PuntoIOS.Application.Features.Dispositivos.CrearDispositivo, PuntoIOS.Application.Features.Dispositivos, PuntoIOS.Application.Features.Dispositivos.ActualizarDispositivo, PuntoIOS.Application.Features.Dispositivos.ListarDispositivos, PuntoIOS.Application.Features.Dispositivos.RevelarImei, PuntoIOS.Application.Features.Clientes (+3 more)

### Community 114 - "NotificacionRepoEnMemoria"
Cohesion: 0.19
Nodes (12): NotificacionesController, ContarNotificacionesNoLeidasHandler, ListarNotificacionesHandler, HoraDeLectura, MarcarNotificacionLeidaHandler, MarcarTodasLeidasHandler, INotificacionRepositorio, ConsultarYMarcarNotificacionesTests (+4 more)

### Community 118 - "PuntoIOS.Infrastructure.Persistence"
Cohesion: 0.12
Nodes (4): PuntoIOS.Infrastructure.Persistence, PuntoIOS.Application.Features.Identidad.Puertos, PuntoIOS.Application.Features.Identidad.ListarUsuarios, PuntoIOS.Application.Features.Identidad.ListarRoles

### Community 120 - "RegistroAuditoria"
Cohesion: 0.13
Nodes (14): AccionesAuditadas, CambioDeCampo, EntidadesAuditadas, RegistroAuditoria, Accion, Cambios, Entidad, EntidadId (+6 more)

### Community 122 - "IdentificarUsuarioHandler"
Cohesion: 0.22
Nodes (9): EstadoIdentificacion, Autorizado, Desactivado, NoRegistrado, IdentificarUsuarioHandler, ResultadoIdentificacion, Desactivado, NoRegistrado (+1 more)

### Community 124 - "CurrentUser"
Cohesion: 0.07
Nodes (16): FirebaseClaims, HttpContextCurrentUserAccessor, UsuarioLocalClaims, PagedResult, TotalPages, CurrentUser, ICurrentUserAccessor, ObtenerUsuarioActualHandler (+8 more)

### Community 125 - "IDirectorioDeUsuarios"
Cohesion: 0.27
Nodes (7): HistorialDispositivoHandler, HistorialOrdenHandler, ListarOrdenesHandler, ListarTecnicosHandler, ObtenerOrdenHandler, ListarVersionesPresupuestoHandler, PuntoIOS.Application.Features.Reparaciones.ConsultarOrdenes

### Community 127 - "FormatoDeImagen.Detectar"
Cohesion: 0.25
Nodes (3): FormatoDeImagen, PuntoIOS.Application.Common.Archivos, PuntoIOS.Infrastructure.Archivos

### Community 128 - "scripts"
Cohesion: 0.25
Nodes (8): scripts, build, dev, lint, start, test, test:e2e, typecheck

### Community 129 - "EliminarUsuarioHandlerTests"
Cohesion: 0.46
Nodes (3): EliminarUsuarioCommand, EliminarUsuarioHandler, EliminarUsuarioHandlerTests

### Community 130 - "seguimiento/page.tsx"
Cohesion: 0.36
Nodes (4): metadata, SeguimientoIngresarPage(), IngresarCodigo(), mocks

### Community 131 - "@playwright/test"
Cohesion: 0.29
Nodes (3): CORS, @playwright/test@^1.64.1, @playwright/test

### Community 132 - "nueva-orden-form.test.tsx"
Cohesion: 0.33
Nodes (5): ana, iphone, json(), mocks, stubApi()

### Community 133 - "auth-provider.tsx"
Cohesion: 0.16
Nodes (14): firebase@^13.2.0, body, display, metadata, RootLayout(), viewport, AuthContext, AuthContextValue (+6 more)

### Community 135 - "Usar Punto iOS desde internet con el backend en la PC"
Cohesion: 0.33
Nodes (5): Cada vez que se quiera usar, Configuración que esto requiere, Dirección del backend, Problemas conocidos, Usar Punto iOS desde internet con el backend en la PC

### Community 136 - "seguimiento-cliente.test.tsx"
Cohesion: 0.40
Nodes (5): ana, json(), mocks, respuestaCodigo, stubApi()

### Community 137 - "reparaciones-page.test.tsx"
Cohesion: 0.47
Nodes (4): json(), me(), mocks, stubApi()

## Knowledge Gaps
- **255 isolated node(s):** `Microsoft.EntityFrameworkCore.Design (10.0.14)`, `Microsoft.EntityFrameworkCore.Design (10.0.14)`, `coverlet.collector (6.0.4)`, `Microsoft.NET.Test.Sdk (17.14.1)`, `xunit (2.9.3)` (+250 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 734 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **39 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `entregar()` connect `reparaciones/api.ts` to `3. Fases`, `DateTimeOffset`?**
  _High betweenness centrality (0.324) - this node is a cross-community bridge._
- **What connects `Microsoft.EntityFrameworkCore.Design (10.0.14)`, `Microsoft.EntityFrameworkCore.Design (10.0.14)`, `coverlet.collector (6.0.4)` to the rest of the system?**
  _255 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `Punto iOS — Software Design Document (SDD)` be split into smaller, more focused modules?**
  _Cohesion score 0.09090909090909091 - nodes in this community are weakly interconnected._
- **Why does `Fase 7 — Portal de seguimiento y notificaciones → Hito A` connect `DateTimeOffset` to `3. Fases`, `reparaciones/api.ts`?**
  _High betweenness centrality (0.257) - this node is a cross-community bridge._
- **Should `PuntoIOS.ArchitectureTests.csproj` be split into smaller, more focused modules?**
  _Cohesion score 0.06387921022067364 - nodes in this community are weakly interconnected._
- **Why does `OrdenDetalle()` connect `reparaciones/api.ts` to `reparaciones/api.ts`, `portal-seguimiento.tsx`, `orden-detalle.test.tsx`, `useAuth`, `dispositivo-form.tsx`?**
  _High betweenness centrality (0.230) - this node is a cross-community bridge._
- **Should `3. Fases` be split into smaller, more focused modules?**
  _Cohesion score 0.1 - nodes in this community are weakly interconnected._