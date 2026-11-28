# Graph Report - Punto iOS  (2026-11-27)

## Corpus Check
- 326 files · ~138,957 words
- Verdict: corpus is large enough that graph structure adds value.
- Unclassified: 8 file(s) not represented in the graph (top: (none) 5, .example 1, .ico 1)

## Summary
- 2933 nodes · 10189 edges · 133 communities (90 shown, 43 thin omitted)
- Extraction: 92% EXTRACTED · 8% INFERRED · 0% AMBIGUOUS · INFERRED: 838 edges (avg confidence: 0.84)
- Token cost: 0 input · 0 output

## Graph Freshness
- Built from commit: `cc563c81`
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
- PostgresFixture
- seguimiento-cliente.tsx
- ReparacionesConfiguraciones.cs
- ConsultarPortalHandlerTests
- Fact
- PuntoIOS.Domain.Clientes
- PuntoIOS.Infrastructure.Persistence.Migrations
- ReparacionesEndpointTests.OrdenesDeDosTecnicosAsync
- dispositivo-form.tsx
- CodigoSeguimiento.Huella
- Rol
- useAuth
- OrdenRepoEnMemoria
- puntoios_application_common_results
- MotivoDeRechazoDeRespuesta
- reparaciones/api.ts
- DispositivosEndpointTests
- ResponderPresupuestoPortalHandlerTests
- MaquinaDeEstadosTests
- TestApi.CrearAsync
- LocalUnico
- Notificacion
- OrdenReparacion
- Cliente
- TestApi.cs
- PuntoIOS.Domain.Identidad
- Task
- List
- LayerDependencyTests
- RegistroAuditoria
- LocalFijo
- ObtenerFotoHandler.HandleAsync
- PortalEndpointTests.cs
- EntregarOrdenEndpointTests
- DependencyInjection.cs
- devDependencies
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
- RecibirEquipoRequest
- CrearVersionPresupuestoHandlerTests
- HttpClient
- CurrentUser
- Resultado
- PuntoIOS.Domain.Notificaciones
- DirectorioFijo
- PortalDtos.cs
- DispositivoRepoEnMemoria
- react
- EntregarOrdenHandlerTests
- orden-detalle.test.tsx
- MarcarNotificacionLeidaHandler.HandleAsync
- NotificacionesEnHandlersTests
- Session state (auto-saved — last known reality)
- DotEnv
- useAuth
- Theory
- DependencyInjection.AddInfrastructure
- ResponderPresupuestoHandlerTests
- IReadOnlyDictionary
- OrdenReparacion
- DecisionDelControl
- EncabezadosDelPortalAttribute
- CrearClienteHandlerTests
- ResponderPresupuestoPortalHandler
- PagedResult
- VersionDePresupuesto
- CambiarEstadoOrdenHandlerTests
- FotoOrden
- ControlDeIntentosEnMemoria
- RecibirEquipoHandlerTests
- CifradoConDataProtection
- PermisoConfiguration
- EmailValidator.cs
- PageRequest
- EstadoDeIp
- FormatoDeImagen.Detectar
- AyudasPortal.CrearClienteAsync
- Roles.Administrador
- NotificadorDeReparacionesTests
- OrdenReparacion.Recibir
- Cliente
- package.json
- IdentificarUsuarioHandler
- InlineData
- usuarios-page.test.tsx
- eslint.config.mjs
- PuntoIOS.Application.Common.Security
- @testing-library/jest-dom
- @types/react-dom@^19
- scripts
- @playwright/test
- dependencies
- Usar Punto iOS desde internet con el backend en la PC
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

## Communities (133 total, 43 thin omitted)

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
Cohesion: 0.06
Nodes (17): InicialIdentidad, ClientesYLocales, AuditoriaYEdicionClientes, DispositivosDeClientes, CodigoSeguimientoClientes, OrdenesDeReparacion, ChecklistYFotosDeOrdenes, PermisoCambiarEstado (+9 more)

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
Cohesion: 0.07
Nodes (24): UsuariosController, ActualizarUsuarioHandler, ListarRolesHandler, ListarUsuariosHandler, IRolRepositorio, IUsuarioRepositorio, UsuarioDto, Usuario (+16 more)

### Community 16 - "PuntoIosDbContext"
Cohesion: 0.10
Nodes (16): DesignTimeDbContextFactory, InicializadorBaseDeDatos, PuntoIosDbContext, Auditoria, Clientes, Dispositivos, FotosOrden, LocalActualId (+8 more)

### Community 19 - "ServiceCollectionExtensions.cs"
Cohesion: 0.05
Nodes (10): PuntoIOS.Application.Features.Reparaciones.CrearVersionPresupuesto, PuntoIOS.Application.Features.Reparaciones.ListarVersionesPresupuesto, PuntoIOS.Application.Features.Portal.ResponderPresupuesto, PuntoIOS.Application.Features.Reparaciones.ResponderPresupuesto, PuntoIOS.Application.Features.Portal.ConsultarPortal, PuntoIOS.Application.Features.Reparaciones.EntregarOrden, PuntoIOS.Application.Features.Reparaciones.RecibirEquipo, PuntoIOS.Application.Features.Reparaciones.CambiarEstado (+2 more)

### Community 20 - "PostgresFixture"
Cohesion: 0.11
Nodes (4): PostgresReadyCheck, PostgresFixture, ConnectionString, PuntoIOS.Api.Health

### Community 22 - "seguimiento-cliente.tsx"
Cohesion: 0.19
Nodes (19): formatoFecha, Props, SeguimientoCliente(), conToken(), enviarPorWhatsapp(), generar(), ver(), ana (+11 more)

### Community 26 - "PuntoIOS.Domain.Clientes"
Cohesion: 0.09
Nodes (15): HistorialDeAuditoria, PuntoIOS.UnitTests.Clientes, PuntoIOS.Application.Features.Clientes.ActualizarCliente, PuntoIOS.Application.Features.Dispositivos.HistorialDispositivo, PuntoIOS.Application.Features.Dispositivos.CrearDispositivo, PuntoIOS.Application.Features.Dispositivos, PuntoIOS.Application.Features.Dispositivos.ActualizarDispositivo, PuntoIOS.Application.Features.Dispositivos.ListarDispositivos (+7 more)

### Community 28 - "ReparacionesEndpointTests.OrdenesDeDosTecnicosAsync"
Cohesion: 0.27
Nodes (3): EntregarOrdenRequest, OrdenResumenDto, ReparacionesEndpointTests

### Community 29 - "dispositivo-form.tsx"
Cohesion: 0.06
Nodes (50): CambioDeCampo, Coincidencia, crearCliente(), DatosCliente, EquipoNuevo, NuevoCliente, RegistroHistorial, TAMANO_PAGINA (+42 more)

### Community 31 - "Rol"
Cohesion: 0.15
Nodes (9): Rol, Descripcion, EsDeSistema, Id, Nombre, Permisos, RolPermiso, PermisoCodigo (+1 more)

### Community 32 - "useAuth"
Cohesion: 0.06
Nodes (52): contarNoLeidas(), enlaceSeguro(), formatearHoraRelativa(), listarNotificaciones(), marcarLeida(), marcarTodasLeidas(), MESES, Notificacion (+44 more)

### Community 33 - "OrdenRepoEnMemoria"
Cohesion: 0.07
Nodes (13): ClienteResumenDto, ListarFotosHandler, ArmadorDeOrdenes, IOrdenReparacionRepositorio, OrdenReparacionRepositorio, OrdenRepoEnMemoria, EjecucionesBloqueadas, EjecucionesEnTransaccion (+5 more)

### Community 34 - "puntoios_application_common_results"
Cohesion: 0.14
Nodes (10): PuntoIOS.Application.Features.Reparaciones.Puertos, PuntoIOS.Application.Features.Reparaciones.ConsultarOrdenes, PuntoIOS.Application.Features.Reparaciones.VerDesbloqueo, PuntoIOS.Application.Features.Reparaciones.ActualizarDatosTecnicos, PuntoIOS.Application.Features.Dispositivos.Puertos, PuntoIOS.UnitTests.Reparaciones, PuntoIOS.Application.Features.Reparaciones.Fotos, PuntoIOS.Application.Features.Auditoria.Puertos (+2 more)

### Community 35 - "MotivoDeRechazoDeRespuesta"
Cohesion: 0.08
Nodes (18): BitacoraDelPortalConLogger, IBitacoraDelPortal, MotivoDeRechazoDeRespuesta, Bloqueado, CodigoConFormatoInvalido, CodigoInexistente, Cupo, FueraDeEsperandoAprobacion (+10 more)

### Community 36 - "reparaciones/api.ts"
Cohesion: 0.06
Nodes (67): actualizarDatosTecnicos(), AVISO_FECHA_ESTIMADA, cambiarEstadoDeOrden(), Checklist, CHECKLIST_CATALOGO, crearVersionPresupuesto(), DatosTecnicos, entregarOrden() (+59 more)

### Community 37 - "DispositivosEndpointTests"
Cohesion: 0.42
Nodes (3): ActualizarDispositivoRequest, CrearDispositivoRequest, DispositivosEndpointTests

### Community 40 - "TestApi.CrearAsync"
Cohesion: 0.09
Nodes (10): ActualizarClienteRequest, CrearClienteRequest, EquipoNuevoRequest, RegistrarUsuarioRequest, ClientesEndpointTests, MeEndpointTests, PortalLimitesEndpointTests, ResponderPresupuestoPortalLimitesEndpointTests (+2 more)

### Community 41 - "LocalUnico"
Cohesion: 0.17
Nodes (10): ILocalActual, LocalId, Local, Id, Nombre, LocalesDeSistema, LocalUnico, LocalId (+2 more)

### Community 42 - "Notificacion"
Cohesion: 0.10
Nodes (22): NotificacionesController, ContarNotificacionesNoLeidasHandler, ListarNotificacionesHandler, MarcarNotificacionLeidaHandler, MarcarTodasLeidasHandler, INotificacionRepositorio, Notificacion, CreadaEn (+14 more)

### Community 43 - "OrdenReparacion"
Cohesion: 0.06
Nodes (33): OrdenReparacion, ChecklistItems, ClienteId, ComponentesAfectados, CreadoEn, CreadoPorUsuarioId, DesbloqueoCifrado, DesbloqueoTipo (+25 more)

### Community 44 - "Cliente"
Cohesion: 0.08
Nodes (17): Cliente, Apellido, CodigoSeguimientoCifrado, CodigoSeguimientoGeneradoEn, CodigoSeguimientoHuella, CreadoEn, CreadoPorUsuarioId, Direccion (+9 more)

### Community 45 - "TestApi.cs"
Cohesion: 0.08
Nodes (5): Program, TiposDeNotificacion, AssemblyMarker, PuntoIOS.Infrastructure, PuntoIOS.Api.Extensions

### Community 46 - "PuntoIOS.Domain.Identidad"
Cohesion: 0.08
Nodes (16): Permiso, Codigo, Descripcion, RolesDeSistema, PuntoIOS.Application.Common.Results, PuntoIOS.Application.Features.Clientes.Puertos, PuntoIOS.Application.Features.Clientes.BuscarClientes, PuntoIOS.UnitTests.Identidad (+8 more)

### Community 47 - "Task"
Cohesion: 0.08
Nodes (9): UsuarioAutorizado, IDirectorioDeUsuarios, UsuarioResumen, IDestinatariosDeNotificaciones, DirectorioDeUsuarios, DispositivoRepositorio, DestinatariosDeNotificaciones, DestinatariosEnMemoria (+1 more)

### Community 48 - "List"
Cohesion: 0.23
Nodes (6): ItemPresupuestoRequest, ItemPresupuestoDto, OrdenReparacionDto, VersionDePresupuestoDto, PresupuestoEndpointTests, ResponderPresupuestoEndpointTests

### Community 50 - "RegistroAuditoria"
Cohesion: 0.13
Nodes (14): AccionesAuditadas, CambioDeCampo, EntidadesAuditadas, RegistroAuditoria, Accion, Cambios, Entidad, EntidadId (+6 more)

### Community 51 - "LocalFijo"
Cohesion: 0.35
Nodes (3): ActualizarDispositivoCommand, CrearDispositivoCommand, DispositivoHandlersTests

### Community 52 - "ObtenerFotoHandler.HandleAsync"
Cohesion: 0.27
Nodes (4): IAlmacenDeArchivos, ArchivoDeFoto, ObtenerFotoHandler, AlmacenEnDisco

### Community 53 - "PortalEndpointTests.cs"
Cohesion: 0.27
Nodes (3): PuntoIOS.Api.Controllers, PuntoIOS.IntegrationTests, PuntoIOS.Application.Features.Reparaciones

### Community 55 - "DependencyInjection.cs"
Cohesion: 0.16
Nodes (5): PuntoIOS.Application.Features.Portal.Puertos, PuntoIOS.Application.Features.Portal, PuntoIOS.Application.Features.Clientes.CrearCliente, PuntoIOS.Infrastructure.Portal, PuntoIOS.UnitTests.Portal

### Community 56 - "devDependencies"
Cohesion: 0.18
Nodes (11): devDependencies, jsdom@^30.1.3, @tailwindcss/turbopack@^4, @testing-library/react@^16.3.3, @types/react@^19, typescript@^5, vitest@^5.1.0, jsdom (+3 more)

### Community 57 - "ObtenerUsuarioActualHandler"
Cohesion: 0.54
Nodes (3): ObtenerUsuarioActualHandler, FakeAccessor, ObtenerUsuarioActualHandlerTests

### Community 58 - "Guid"
Cohesion: 0.10
Nodes (13): DispositivosController, MeController, PortalController, TipoReparacionDto, RolesController, ActualizarClienteCommand, ClienteDto, CrearClienteCommand (+5 more)

### Community 59 - "PageRequest"
Cohesion: 0.22
Nodes (5): PagedResult, TotalPages, PagedResultTests, PuntoIOS.Application.Common.Pagination, PuntoIOS.UnitTests

### Community 60 - "EntityTypeBuilder"
Cohesion: 0.17
Nodes (8): ClienteConfiguration, DispositivoConfiguration, LocalConfiguration, RolConfiguration, UsuarioConfiguration, FotoOrdenConfiguration, OrdenReparacionConfiguration, VersionDePresupuestoConfiguration

### Community 61 - "login-form.tsx"
Cohesion: 0.15
Nodes (15): OjoAbierto(), OjoCerrado(), PasswordInput(), Props, describeAuthError(), LoginForm(), onGoogle(), onSubmit() (+7 more)

### Community 62 - "IAuditoriaRepositorio"
Cohesion: 0.22
Nodes (22): ActualizarClienteHandler, CrearClienteHandler, HistorialClienteHandler, ConsultarCodigoSeguimientoHandler, GenerarCodigoSeguimientoHandler, ActualizarDispositivoHandler, CrearDispositivoHandler, HistorialDispositivoHandler (+14 more)

### Community 64 - "NotificacionesEndpointTests"
Cohesion: 0.12
Nodes (7): CrearVersionPresupuestoRequest, NotificacionesMarcadasDto, NotificacionesNoLeidasDto, NotificacionesEndpointTests, Personal, TestApi, Servicios

### Community 65 - "ServiceCollectionExtensions.AddCasosDeUso"
Cohesion: 0.06
Nodes (3): ClientesController, ReparacionesController, ServiceCollectionExtensions

### Community 66 - "Usuario.Registrar"
Cohesion: 0.33
Nodes (3): ActualizarUsuarioCommand, RegistrarUsuarioCommand, GestionDeUsuariosTests

### Community 67 - "vitest"
Cohesion: 0.05
Nodes (28): metadata, SeguimientoIngresarPage(), mocks, ana, Handler, mocks, iphone, mocks (+20 more)

### Community 68 - "RecibirEquipoRequest"
Cohesion: 0.35
Nodes (3): ChecklistRequest, RecibirEquipoRequest, ChecklistYFotosEndpointTests

### Community 69 - "CrearVersionPresupuestoHandlerTests"
Cohesion: 0.40
Nodes (3): CrearVersionPresupuestoCommand, ItemPresupuestoInput, CrearVersionPresupuestoHandlerTests

### Community 72 - "Resultado"
Cohesion: 0.14
Nodes (7): CodigoSeguimientoDto, DispositivoDto, ImeiDto, DispositivoValidacion, ListarDispositivosHandler, ObtenerDispositivoHandler, IDispositivoRepositorio

### Community 73 - "PuntoIOS.Domain.Notificaciones"
Cohesion: 0.22
Nodes (6): HoraDeLectura, PuntoIOS.Application.Features.Notificaciones.Puertos, PuntoIOS.UnitTests.Notificaciones, PuntoIOS.Application.Features.Notificaciones.ConsultarNotificaciones, PuntoIOS.Application.Features.Notificaciones.MarcarLeidas, PuntoIOS.Domain.Notificaciones

### Community 75 - "PortalDtos.cs"
Cohesion: 0.36
Nodes (6): EquipoPortalDto, EstadosDePresupuestoPortal, ItemPresupuestoPortalDto, PortalDto, PresupuestoPortalDto, ReparacionPortalDto

### Community 76 - "DispositivoRepoEnMemoria"
Cohesion: 0.20
Nodes (7): ActualizarDatosTecnicosCommand, AuditoriaRepoEnMemoria, Registros, ClienteRepoEnMemoria, Clientes, Guardados, ActualizarDatosTecnicosHandlerTests

### Community 77 - "react"
Cohesion: 0.12
Nodes (27): Pagina, actualizarUsuario(), CambioUsuario, crearUsuario(), listarRoles(), listarUsuarios(), NuevoUsuario, Rol (+19 more)

### Community 78 - "EntregarOrdenHandlerTests"
Cohesion: 0.38
Nodes (3): EntregarOrdenCommand, EntregarOrdenHandlerTests, OrigenesEntregables

### Community 79 - "orden-detalle.test.tsx"
Cohesion: 0.31
Nodes (12): json(), me(), mocks, montoEnPantalla(), orden, PERMISOS_ESTADO, stubApi(), stubCambioDeEstado() (+4 more)

### Community 81 - "NotificacionesEnHandlersTests"
Cohesion: 0.13
Nodes (10): ResponderPresupuestoPortalCommand, RecibirEquipoCommand, DirectorioFijo, LocalFijo, LocalId, UsuarioFijo, RelojFijo, Ahora (+2 more)

### Community 82 - "Session state (auto-saved — last known reality)"
Cohesion: 0.40
Nodes (4): Recent commits, Resume, Session state (auto-saved — last known reality), Uncommitted changes

### Community 84 - "useAuth"
Cohesion: 0.04
Nodes (68): nextConfig, ClienteRoute(), Detalle(), ClientesRoute(), IngresarPage(), body, display, metadata (+60 more)

### Community 86 - "Theory"
Cohesion: 0.14
Nodes (5): AutorizacionTests, Endpoints, VersionDePresupuestoTests, ItemsInvalidos, RespuestaDePresupuestoTests

### Community 88 - "DependencyInjection.AddInfrastructure"
Cohesion: 0.12
Nodes (4): RegistrarUsuarioHandler, DependencyInjection, AlmacenEnMemoria, Archivos

### Community 90 - "IReadOnlyDictionary"
Cohesion: 0.08
Nodes (20): ProblemaConReintento, ResultadoExtensions, Error, Resultado, Error, EsExitoso, Valor, TipoError (+12 more)

### Community 92 - "DecisionDelControl"
Cohesion: 0.18
Nodes (8): DecisionDelControl, Permitir, IControlDeIntentosDelPortal, MotivoDeRechazo, Bloqueado, Cupo, Formato, Inexistente

### Community 94 - "CrearClienteHandlerTests"
Cohesion: 0.25
Nodes (4): CrearClienteHandlerTests, DispositivoRepoEnMemoria, Dispositivos, Guardados

### Community 95 - "ResponderPresupuestoPortalHandler"
Cohesion: 0.12
Nodes (11): ClienteValidacion, ConsultarPortalHandler, Desenlace, Aplicada, FueraDeEsperandoAprobacion, OrdenInexistente, PresupuestoDesactualizado, PresupuestoYaRespondido (+3 more)

### Community 96 - "PagedResult"
Cohesion: 0.17
Nodes (3): ActualizarUsuarioRequest, RegistroHistorialDto, IAuditoriaRepositorio

### Community 97 - "VersionDePresupuesto"
Cohesion: 0.15
Nodes (12): VersionDePresupuesto, CreadoEn, CreadoPorUsuarioId, Id, Items, LocalId, Numero, OrdenId (+4 more)

### Community 99 - "FotoOrden"
Cohesion: 0.20
Nodes (9): FotoOrden, CreadoEn, CreadoPorUsuarioId, Id, LocalId, OrdenId, Ruta, Tamano (+1 more)

### Community 100 - "ControlDeIntentosEnMemoria"
Cohesion: 0.24
Nodes (4): ControlDeIntentosEnMemoria, EntradasEnMemoria, Entrada, Descartada

### Community 101 - "RecibirEquipoHandlerTests"
Cohesion: 0.14
Nodes (6): ICifradoDeDatos, DesbloqueoDto, TiposDeDesbloqueo, CifradoDePrueba, RecibirEquipoHandlerTests, Invalidos

### Community 105 - "PageRequest"
Cohesion: 0.29
Nodes (5): PageRequest, Page, PageSize, Skip, PageRequestTests

### Community 106 - "EstadoDeIp"
Cohesion: 0.18
Nodes (8): EstadoDeCodigo, Cupo, EstadoDeIp, BloqueadaHasta, Cupo, Fallas, UltimaFalla, VentanaFija

### Community 107 - "FormatoDeImagen.Detectar"
Cohesion: 0.25
Nodes (3): FormatoDeImagen, PuntoIOS.Application.Common.Archivos, PuntoIOS.Infrastructure.Archivos

### Community 108 - "AyudasPortal.CrearClienteAsync"
Cohesion: 0.16
Nodes (7): ConsultaPortalRequest, RespuestaPresupuestoPortalRequest, ResponderPresupuestoRequest, AyudasPortal, PortalEndpointTests, AyudasRespuestaPortal, ResponderPresupuestoPortalEndpointTests

### Community 112 - "OrdenReparacion.Recibir"
Cohesion: 0.27
Nodes (3): ChecklistIngreso, ItemChecklist, ItemsDeChecklist

### Community 113 - "Cliente"
Cohesion: 0.15
Nodes (4): BuscarClientesHandler, IClienteRepositorio, ArmadorDelPortal, ClienteRepositorio

### Community 114 - "package.json"
Cohesion: 0.20
Nodes (9): tailwindcss@^4, @types/node@^24.19.2, @vitejs/plugin-react@^6.2.1, name, private, version, tailwindcss, @types/node (+1 more)

### Community 117 - "usuarios-page.test.tsx"
Cohesion: 0.19
Nodes (11): dueno, exEmpleado, GESTION, Handler, json(), me(), mocks, pagina() (+3 more)

### Community 122 - "eslint.config.mjs"
Cohesion: 0.33
Nodes (5): eslintConfig, eslint@^9, eslint-config-next@16.4.5, eslint, eslint-config-next

### Community 124 - "PuntoIOS.Application.Common.Security"
Cohesion: 0.10
Nodes (13): FirebaseClaims, UsuarioLocalClaims, ICurrentUserAccessor, EstadoIdentificacion, Autorizado, Desactivado, NoRegistrado, ResultadoIdentificacion (+5 more)

### Community 128 - "scripts"
Cohesion: 0.25
Nodes (8): scripts, build, dev, lint, start, test, test:e2e, typecheck

### Community 131 - "@playwright/test"
Cohesion: 0.29
Nodes (3): CORS, @playwright/test@^1.64.1, @playwright/test

### Community 133 - "dependencies"
Cohesion: 0.33
Nodes (6): dependencies, firebase@^13.2.0, next@16.4.5, react@19.3.0, react-dom@19.3.0, react-dom

### Community 135 - "Usar Punto iOS desde internet con el backend en la PC"
Cohesion: 0.33
Nodes (5): Cada vez que se quiera usar, Configuración que esto requiere, Dirección del backend, Problemas conocidos, Usar Punto iOS desde internet con el backend en la PC

## Knowledge Gaps
- **241 isolated node(s):** `Microsoft.EntityFrameworkCore.Design (10.0.14)`, `Microsoft.EntityFrameworkCore.Design (10.0.14)`, `coverlet.collector (6.0.4)`, `Microsoft.NET.Test.Sdk (17.14.1)`, `xunit (2.9.3)` (+236 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 685 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **43 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `entregar()` connect `reparaciones/api.ts` to `3. Fases`, `DateTimeOffset`?**
  _High betweenness centrality (0.343) - this node is a cross-community bridge._
- **What connects `Microsoft.EntityFrameworkCore.Design (10.0.14)`, `Microsoft.EntityFrameworkCore.Design (10.0.14)`, `coverlet.collector (6.0.4)` to the rest of the system?**
  _241 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `Punto iOS — Software Design Document (SDD)` be split into smaller, more focused modules?**
  _Cohesion score 0.09090909090909091 - nodes in this community are weakly interconnected._
- **Why does `Fase 7 — Portal de seguimiento y notificaciones → Hito A` connect `DateTimeOffset` to `3. Fases`, `reparaciones/api.ts`?**
  _High betweenness centrality (0.240) - this node is a cross-community bridge._
- **Should `PuntoIOS.ArchitectureTests.csproj` be split into smaller, more focused modules?**
  _Cohesion score 0.06387921022067364 - nodes in this community are weakly interconnected._
- **Why does `OrdenDetalle()` connect `reparaciones/api.ts` to `vitest`, `portal-seguimiento.tsx`, `orden-detalle.test.tsx`, `useAuth`, `dispositivo-form.tsx`?**
  _High betweenness centrality (0.233) - this node is a cross-community bridge._
- **Should `3. Fases` be split into smaller, more focused modules?**
  _Cohesion score 0.1 - nodes in this community are weakly interconnected._