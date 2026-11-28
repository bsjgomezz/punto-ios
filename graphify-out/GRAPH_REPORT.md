# Graph Report - Punto iOS  (2026-11-28)

## Corpus Check
- 338 files · ~147,444 words
- Verdict: corpus is large enough that graph structure adds value.
- Unclassified: 9 file(s) not represented in the graph (top: (none) 5, .example 1, .ico 1)

## Summary
- 3096 nodes · 10722 edges · 128 communities (86 shown, 42 thin omitted)
- Extraction: 92% EXTRACTED · 8% INFERRED · 0% AMBIGUOUS · INFERRED: 874 edges (avg confidence: 0.84)
- Token cost: 0 input · 0 output

## Graph Freshness
- Built from commit: `29c13669`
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
- CodigoSeguimiento.Huella
- IOrdenReparacionRepositorio
- useAuth
- OrdenRepoEnMemoria
- puntoios_application_common_results
- MotivoDeRechazoDeRespuesta
- reparaciones/api.ts
- Cliente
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
- devDependencies
- IClassFixture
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
- SeguimientoClienteHandlersTests
- CrearVersionPresupuestoHandlerTests
- HttpClient
- ClienteDto
- Resultado
- puntoios_application_common_pagination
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
- Theory
- DependencyInjection.AddInfrastructure
- IReadOnlyDictionary
- OrdenReparacion
- Rol
- EncabezadosDelPortalAttribute
- CrearClienteHandlerTests
- ResponderPresupuestoPortalHandler.HandleAsync
- PagedResult
- VersionDePresupuesto
- CambiarEstadoOrdenHandlerTests
- FotoOrden
- EstadoDeIp
- RecibirEquipoHandlerTests
- CifradoConDataProtection
- OrdenReparacion.CambiarEstado
- EmailValidator.cs
- RecibirEquipoRequest
- PostgresReadyCheck
- ListarOrdenesHandlerTests
- AyudasPortal.CrearClienteAsync
- Usuario.Registrar
- NotificadorDeReparacionesTests
- RecibirEquipoHandler.ValidarDatos
- TrabajoRealizadoDeOrden
- package.json
- ArgumentException
- eslint.config.mjs
- CurrentUser
- @testing-library/jest-dom
- @types/react-dom@^19
- scripts
- @playwright/test
- dependencies
- Usar Punto iOS desde internet con el backend en la PC

## God Nodes (most connected - your core abstractions)
1. `OrdenReparacionDto` - 59 edges
2. `PuntoIOS.Domain.Identidad` - 51 edges
3. `OrdenReparacion` - 51 edges
4. `OrdenDetalle()` - 51 edges
5. `PuntoIosDbContext` - 50 edges
6. `useAuth()` - 43 edges
7. `ResponderPresupuestoPortalHandlerTests` - 40 edges
8. `OrdenRepoEnMemoria` - 39 edges
9. `ConsultarPortalHandlerTests` - 38 edges
10. `SolicitudAcceso` - 35 edges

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

## Communities (128 total, 42 thin omitted)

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
Cohesion: 0.07
Nodes (15): InicialIdentidad, ClientesYLocales, AuditoriaYEdicionClientes, DispositivosDeClientes, CodigoSeguimientoClientes, OrdenesDeReparacion, ChecklistYFotosDeOrdenes, PermisoCambiarEstado (+7 more)

### Community 5 - "Dispositivo.Registrar"
Cohesion: 0.07
Nodes (27): AccionesAuditadas, CambioDeCampo, EntidadesAuditadas, RegistroAuditoria, Accion, Cambios, Entidad, EntidadId (+19 more)

### Community 6 - "use-remote-checks.ts"
Cohesion: 0.15
Nodes (14): Home(), REMOTE_CHECKS, RemoteCheckId, Row, RowState, StatusBoard(), subscribeToConnection(), useOnline() (+6 more)

### Community 7 - "portal-seguimiento.tsx"
Cohesion: 0.06
Nodes (54): decodificar(), metadata, Portal(), SeguimientoRoute(), CODIGOS_PARA_ACTUALIZAR, consultarPortal(), consultasEnVuelo, convieneActualizarTrasResponder() (+46 more)

### Community 8 - "Instrucciones para Codex / Claude Code — Punto iOS"
Cohesion: 0.50
Nodes (3): Instrucciones para Codex / Claude Code — Punto iOS, Primer encargo, Reglas de trabajo

### Community 9 - "Punto iOS"
Cohesion: 0.25
Nodes (7): Cómo ejecutar, Documentación, Estado, Estructura, Pruebas, Punto iOS, Requisitos

### Community 10 - "ControlDeIntentosTests"
Cohesion: 0.11
Nodes (15): PortalOptions, ConsultasPorMinutoPorCodigo, ConsultasPorMinutoPorIp, IntentosInvalidosParaBloquear, DecisionDelControl, Permitir, IControlDeIntentosDelPortal, MotivoDeRechazo (+7 more)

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
Nodes (20): ActualizarUsuarioHandler, EliminarUsuarioHandler, IdentificarUsuarioHandler, UsuarioAutorizado, ListarUsuariosHandler, IUsuarioRepositorio, RegistrarUsuarioHandler, UsuarioDto (+12 more)

### Community 16 - "PuntoIosDbContext"
Cohesion: 0.08
Nodes (17): DesignTimeDbContextFactory, InicializadorBaseDeDatos, PuntoIosDbContext, Auditoria, Clientes, Dispositivos, FotosOrden, LocalActualId (+9 more)

### Community 19 - "ServiceCollectionExtensions.cs"
Cohesion: 0.05
Nodes (13): PuntoIOS.Application.Features.Dispositivos.HistorialDispositivo, PuntoIOS.Application.Features.Identidad.ListarSolicitudesAcceso, PuntoIOS.Api.Controllers, PuntoIOS.Application.Features.Dispositivos.CrearDispositivo, PuntoIOS.Application.Features.Dispositivos.ActualizarDispositivo, PuntoIOS.Application.Features.Identidad.DescartarSolicitudAcceso, PuntoIOS.Api.Seguridad, PuntoIOS.Application.Features.Dispositivos.ListarDispositivos (+5 more)

### Community 20 - "DateTimeOffset"
Cohesion: 0.16
Nodes (4): CobroYGarantiaDeEntrega, PuntoIosDbContextModelSnapshot, Entrada, Descartada

### Community 22 - "seguimiento-cliente.tsx"
Cohesion: 0.19
Nodes (19): formatoFecha, Props, SeguimientoCliente(), conToken(), enviarPorWhatsapp(), generar(), ver(), ana (+11 more)

### Community 23 - "SolicitudAcceso"
Cohesion: 0.10
Nodes (14): SolicitudAcceso, CreadaEn, Email, EmailVerificado, FirebaseUid, Id, Nombre, UltimaVezEn (+6 more)

### Community 28 - "ReparacionesEndpointTests.OrdenesDeDosTecnicosAsync"
Cohesion: 0.15
Nodes (4): OrdenResumenDto, ReparacionesEndpointTests, TestApi, Servicios

### Community 29 - "dispositivo-form.tsx"
Cohesion: 0.06
Nodes (47): CambioDeCampo, Cliente, Coincidencia, crearCliente(), DatosCliente, EquipoNuevo, NuevoCliente, TAMANO_PAGINA (+39 more)

### Community 30 - "CodigoSeguimiento.Huella"
Cohesion: 0.11
Nodes (5): FormatoDeImagen, CodigoSeguimiento, CodigoSeguimientoTests, PuntoIOS.Application.Common.Archivos, PuntoIOS.Infrastructure.Archivos

### Community 31 - "IOrdenReparacionRepositorio"
Cohesion: 0.20
Nodes (26): ActualizarClienteHandler, CrearClienteHandler, ConsultarCodigoSeguimientoHandler, GenerarCodigoSeguimientoHandler, ActualizarDispositivoHandler, CrearDispositivoHandler, HistorialDispositivoHandler, ListarDispositivosHandler (+18 more)

### Community 32 - "useAuth"
Cohesion: 0.06
Nodes (53): NotificacionesRoute(), contarNoLeidas(), enlaceSeguro(), formatearHoraRelativa(), listarNotificaciones(), marcarLeida(), marcarTodasLeidas(), MESES (+45 more)

### Community 33 - "OrdenRepoEnMemoria"
Cohesion: 0.08
Nodes (9): OrdenReparacionRepositorio, OrdenRepoEnMemoria, EjecucionesBloqueadas, EjecucionesEnTransaccion, Fotos, Guardados, ListadosPorCliente, Ordenes (+1 more)

### Community 34 - "puntoios_application_common_results"
Cohesion: 0.21
Nodes (6): PuntoIOS.Application.Features.Reparaciones.Puertos, PuntoIOS.Application.Features.Reparaciones.VerDesbloqueo, PuntoIOS.Application.Features.Dispositivos.Puertos, PuntoIOS.Application.Features.Reparaciones.Fotos, PuntoIOS.Domain.Auditoria, PuntoIOS.Application.Features.Notificaciones

### Community 35 - "MotivoDeRechazoDeRespuesta"
Cohesion: 0.08
Nodes (18): BitacoraDelPortalConLogger, IBitacoraDelPortal, MotivoDeRechazoDeRespuesta, Bloqueado, CodigoConFormatoInvalido, CodigoInexistente, Cupo, FueraDeEsperandoAprobacion (+10 more)

### Community 36 - "reparaciones/api.ts"
Cohesion: 0.06
Nodes (74): Fase 6 — Reparación, entrega y garantía, actualizarDatosTecnicos(), AVISO_FECHA_ESTIMADA, cambiarEstadoDeOrden(), Checklist, CHECKLIST_CATALOGO, crearVersionPresupuesto(), DatosTecnicos (+66 more)

### Community 37 - "Cliente"
Cohesion: 0.13
Nodes (4): ClienteRepositorio, ClienteRepoEnMemoria, Clientes, Guardados

### Community 40 - "TestApi.CrearAsync"
Cohesion: 0.10
Nodes (6): ActualizarUsuarioRequest, RegistrarUsuarioRequest, MeEndpointTests, PostgresFixture, ConnectionString, UsuariosEndpointTests

### Community 41 - "LocalUnico"
Cohesion: 0.17
Nodes (10): ILocalActual, LocalId, Local, Id, Nombre, LocalesDeSistema, LocalUnico, LocalId (+2 more)

### Community 42 - "Notificacion"
Cohesion: 0.07
Nodes (23): ContarNotificacionesNoLeidasHandler, ListarNotificacionesHandler, MarcarTodasLeidasHandler, NotificacionDto, NotificacionesNoLeidasDto, INotificacionRepositorio, Notificacion, CreadaEn (+15 more)

### Community 43 - "OrdenReparacion"
Cohesion: 0.06
Nodes (33): OrdenReparacion, ChecklistItems, ClienteId, ComponentesAfectados, CreadoEn, CreadoPorUsuarioId, DesbloqueoCifrado, DesbloqueoTipo (+25 more)

### Community 44 - "Cliente"
Cohesion: 0.11
Nodes (16): Cliente, Apellido, CodigoSeguimientoCifrado, CodigoSeguimientoGeneradoEn, CodigoSeguimientoHuella, CreadoEn, CreadoPorUsuarioId, Direccion (+8 more)

### Community 45 - "DependencyInjection.cs"
Cohesion: 0.10
Nodes (5): Program, AssemblyMarker, PuntoIOS.Application.Features.Reparaciones.ListarVersionesPresupuesto, PuntoIOS.Infrastructure, PuntoIOS.Api.Extensions

### Community 46 - "PuntoIOS.Domain.Identidad"
Cohesion: 0.06
Nodes (21): EstadoIdentificacion, Autorizado, Desactivado, NoRegistrado, ResultadoIdentificacion, Desactivado, NoRegistrado, Permiso (+13 more)

### Community 47 - "Task"
Cohesion: 0.06
Nodes (16): ObtenerDispositivoHandler, ListarRolesHandler, ListarSolicitudesAccesoHandler, IDirectorioDeUsuarios, UsuarioResumen, IRolRepositorio, ISolicitudAccesoRepositorio, IDestinatariosDeNotificaciones (+8 more)

### Community 48 - "List"
Cohesion: 0.20
Nodes (6): ItemPresupuestoRequest, ItemPresupuestoDto, OrdenReparacionDto, VersionDePresupuestoDto, PresupuestoEndpointTests, ResponderPresupuestoEndpointTests

### Community 50 - "CrearClienteRequest"
Cohesion: 0.26
Nodes (7): CrearClienteRequest, EquipoNuevoRequest, ActualizarDispositivoRequest, CrearDispositivoRequest, DispositivoDto, ImeiDto, DispositivosEndpointTests

### Community 51 - "LocalFijo"
Cohesion: 0.30
Nodes (5): ActualizarDispositivoCommand, CrearDispositivoCommand, DispositivoHandlersTests, LocalFijo, LocalId

### Community 52 - "ObtenerFotoHandler.HandleAsync"
Cohesion: 0.27
Nodes (4): IAlmacenDeArchivos, ArchivoDeFoto, ObtenerFotoHandler, AlmacenEnDisco

### Community 53 - "PortalEndpointTests.cs"
Cohesion: 0.11
Nodes (7): HistorialDeAuditoria, PuntoIOS.Application.Features.Portal.ConsultarPortal, PuntoIOS.IntegrationTests, PuntoIOS.Application.Features.Dispositivos, PuntoIOS.Application.Features.Auditoria, PuntoIOS.Domain.Reparaciones, PuntoIOS.Application.Features.Reparaciones

### Community 55 - "puntoios_domain_clientes"
Cohesion: 0.10
Nodes (20): PuntoIOS.Application.Features.Reparaciones.CrearVersionPresupuesto, PuntoIOS.Application.Features.Portal.ResponderPresupuesto, PuntoIOS.UnitTests.Clientes, PuntoIOS.Application.Features.Clientes.ActualizarCliente, PuntoIOS.Application.Features.Reparaciones.ConsultarOrdenes, PuntoIOS.Application.Features.Reparaciones.ResponderPresupuesto, PuntoIOS.Application.Features.Reparaciones.EntregarOrden, PuntoIOS.UnitTests.Notificaciones (+12 more)

### Community 56 - "devDependencies"
Cohesion: 0.18
Nodes (11): devDependencies, jsdom@^30.1.3, @tailwindcss/turbopack@^4, @testing-library/react@^16.3.3, @types/react@^19, typescript@^5, vitest@^5.1.0, jsdom (+3 more)

### Community 57 - "IClassFixture"
Cohesion: 0.36
Nodes (3): PortalLimitesEndpointTests, ResponderPresupuestoPortalLimitesEndpointTests, SeguimientoClienteEndpointTests

### Community 58 - "Guid"
Cohesion: 0.09
Nodes (17): ClientesController, DispositivosController, MeController, NotificacionesController, PortalController, TipoReparacionDto, RolesController, UsuariosController (+9 more)

### Community 59 - "usuarios-page.test.tsx"
Cohesion: 0.14
Nodes (13): dueno, exEmpleado, GESTION, Handler, json(), me(), mocks, pagina() (+5 more)

### Community 60 - "EntityTypeBuilder"
Cohesion: 0.13
Nodes (11): RegistroAuditoriaConfiguration, ClienteConfiguration, DispositivoConfiguration, LocalConfiguration, PermisoConfiguration, RolPermisoConfiguration, SolicitudAccesoConfiguration, UsuarioConfiguration (+3 more)

### Community 61 - "login-form.tsx"
Cohesion: 0.15
Nodes (15): OjoAbierto(), OjoCerrado(), PasswordInput(), Props, describeAuthError(), LoginForm(), onGoogle(), onSubmit() (+7 more)

### Community 64 - "NotificacionesEndpointTests"
Cohesion: 0.21
Nodes (5): CambiarEstadoRequest, CrearVersionPresupuestoRequest, NotificacionesMarcadasDto, NotificacionesEndpointTests, Personal

### Community 66 - "Usuario.Registrar"
Cohesion: 0.30
Nodes (3): ActualizarUsuarioCommand, RegistrarUsuarioCommand, GestionDeUsuariosTests

### Community 67 - "vitest"
Cohesion: 0.04
Nodes (32): metadata, SeguimientoIngresarPage(), mocks, ana, Handler, historial, mocks, ana (+24 more)

### Community 69 - "CrearVersionPresupuestoHandlerTests"
Cohesion: 0.40
Nodes (3): CrearVersionPresupuestoCommand, ItemPresupuestoInput, CrearVersionPresupuestoHandlerTests

### Community 72 - "Resultado"
Cohesion: 0.12
Nodes (6): ClienteResumenDto, IClienteRepositorio, CodigoSeguimientoDto, DispositivoValidacion, ArmadorDeOrdenes, FotoDto

### Community 73 - "puntoios_application_common_pagination"
Cohesion: 0.09
Nodes (12): IAuditoriaRepositorio, BuscarClientesHandler, ObtenerClienteHandler, HoraDeLectura, PuntoIOS.Application.Features.Clientes.Puertos, PuntoIOS.Application.Features.Clientes.BuscarClientes, PuntoIOS.Application.Features.Notificaciones.Puertos, PuntoIOS.Application.Features.Notificaciones.ConsultarNotificaciones (+4 more)

### Community 75 - "PortalDtos.cs"
Cohesion: 0.23
Nodes (7): ArmadorDelPortal, ConsultarPortalCommand, EquipoPortalDto, EstadosDePresupuestoPortal, ItemPresupuestoPortalDto, PresupuestoPortalDto, ReparacionPortalDto

### Community 76 - "DispositivoRepoEnMemoria"
Cohesion: 0.20
Nodes (7): ActualizarDatosTecnicosCommand, AuditoriaRepoEnMemoria, Registros, DispositivoRepoEnMemoria, Dispositivos, Guardados, ActualizarDatosTecnicosHandlerTests

### Community 77 - "react"
Cohesion: 0.10
Nodes (37): Pagina, actualizarUsuario(), CambioUsuario, crearUsuario(), descartarSolicitud(), eliminarUsuario(), listarRoles(), listarSolicitudes() (+29 more)

### Community 78 - "EntregarOrdenHandlerTests"
Cohesion: 0.21
Nodes (5): EntregarOrdenCommand, AutorizacionTests, Endpoints, EntregarOrdenHandlerTests, OrigenesEntregables

### Community 79 - "orden-detalle.test.tsx"
Cohesion: 0.31
Nodes (12): json(), me(), mocks, montoEnPantalla(), orden, PERMISOS_ESTADO, stubApi(), stubCambioDeEstado() (+4 more)

### Community 80 - "Desenlace"
Cohesion: 0.25
Nodes (8): Desenlace, Aplicada, FueraDeEsperandoAprobacion, OrdenInexistente, PresupuestoDesactualizado, PresupuestoYaRespondido, Repetida, SinPresupuestoVigente

### Community 81 - "NotificacionesEnHandlersTests"
Cohesion: 0.21
Nodes (5): DirectorioFijo, UsuarioFijo, RelojFijo, Ahora, NotificacionesEnHandlersTests

### Community 82 - "Session state (auto-saved — last known reality)"
Cohesion: 0.40
Nodes (4): Recent commits, Resume, Session state (auto-saved — last known reality), Uncommitted changes

### Community 84 - "useAuth"
Cohesion: 0.05
Nodes (62): nextConfig, ClienteRoute(), Detalle(), ClientesRoute(), IngresarPage(), body, display, metadata (+54 more)

### Community 86 - "Theory"
Cohesion: 0.10
Nodes (7): PageRequest, Page, PageSize, Skip, PageRequestTests, RegistrarEntregaTests, RespuestaDePresupuestoTests

### Community 88 - "DependencyInjection.AddInfrastructure"
Cohesion: 0.09
Nodes (4): ListarVersionesPresupuestoHandler, DependencyInjection, AlmacenEnMemoria, Archivos

### Community 90 - "IReadOnlyDictionary"
Cohesion: 0.06
Nodes (23): ProblemaConReintento, ResultadoExtensions, Error, Resultado, Error, EsExitoso, Valor, TipoError (+15 more)

### Community 92 - "Rol"
Cohesion: 0.15
Nodes (9): Rol, Descripcion, EsDeSistema, Id, Nombre, Permisos, RolPermiso, PermisoCodigo (+1 more)

### Community 95 - "ResponderPresupuestoPortalHandler.HandleAsync"
Cohesion: 0.23
Nodes (3): ClienteValidacion, ResponderPresupuestoPortalCommand, ResponderPresupuestoPortalHandler

### Community 96 - "PagedResult"
Cohesion: 0.14
Nodes (5): RegistroHistorialDto, UsuarioRepositorioEnMemoria, ConActividad, Guardados, Usuarios

### Community 97 - "VersionDePresupuesto"
Cohesion: 0.15
Nodes (12): VersionDePresupuesto, CreadoEn, CreadoPorUsuarioId, Id, Items, LocalId, Numero, OrdenId (+4 more)

### Community 99 - "FotoOrden"
Cohesion: 0.20
Nodes (9): FotoOrden, CreadoEn, CreadoPorUsuarioId, Id, LocalId, OrdenId, Ruta, Tamano (+1 more)

### Community 100 - "EstadoDeIp"
Cohesion: 0.18
Nodes (8): EstadoDeCodigo, Cupo, EstadoDeIp, BloqueadaHasta, Cupo, Fallas, UltimaFalla, VentanaFija

### Community 101 - "RecibirEquipoHandlerTests"
Cohesion: 0.18
Nodes (6): ICifradoDeDatos, RecibirEquipoCommand, DesbloqueoDto, CifradoDePrueba, RecibirEquipoHandlerTests, Invalidos

### Community 105 - "RecibirEquipoRequest"
Cohesion: 0.35
Nodes (3): ChecklistRequest, RecibirEquipoRequest, ChecklistYFotosEndpointTests

### Community 108 - "AyudasPortal.CrearClienteAsync"
Cohesion: 0.16
Nodes (9): ConsultaPortalRequest, RespuestaPresupuestoPortalRequest, EntregarOrdenRequest, ResponderPresupuestoRequest, PortalDto, AyudasPortal, PortalEndpointTests, AyudasRespuestaPortal (+1 more)

### Community 110 - "Usuario.Registrar"
Cohesion: 0.23
Nodes (5): EliminarUsuarioCommand, RolConfiguration, EliminarUsuarioHandlerTests, Roles, UsuarioTests

### Community 112 - "RecibirEquipoHandler.ValidarDatos"
Cohesion: 0.33
Nodes (3): ChecklistIngreso, ItemChecklist, ItemsDeChecklist

### Community 114 - "package.json"
Cohesion: 0.20
Nodes (9): tailwindcss@^4, @types/node@^24.19.2, @vitejs/plugin-react@^6.2.1, name, private, version, tailwindcss, @types/node (+1 more)

### Community 116 - "ArgumentException"
Cohesion: 0.11
Nodes (4): SolicitudAccesoTests, NotificacionTests, VersionDePresupuestoTests, ItemsInvalidos

### Community 122 - "eslint.config.mjs"
Cohesion: 0.33
Nodes (5): eslintConfig, eslint@^9, eslint-config-next@16.4.5, eslint, eslint-config-next

### Community 124 - "CurrentUser"
Cohesion: 0.07
Nodes (16): FirebaseClaims, HttpContextCurrentUserAccessor, UsuarioLocalClaims, PagedResult, TotalPages, CurrentUser, ICurrentUserAccessor, ObtenerUsuarioActualHandler (+8 more)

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
- **255 isolated node(s):** `Autorizado`, `NoRegistrado`, `Desactivado`, `NoRegistrado`, `Desactivado` (+250 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 716 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **42 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `entregar()` connect `reparaciones/api.ts` to `DateTimeOffset`?**
  _High betweenness centrality (0.329) - this node is a cross-community bridge._
- **What connects `Autorizado`, `NoRegistrado`, `Desactivado` to the rest of the system?**
  _255 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `Punto iOS — Software Design Document (SDD)` be split into smaller, more focused modules?**
  _Cohesion score 0.09090909090909091 - nodes in this community are weakly interconnected._
- **Why does `Fase 7 — Portal de seguimiento y notificaciones → Hito A` connect `DateTimeOffset` to `3. Fases`, `reparaciones/api.ts`?**
  _High betweenness centrality (0.229) - this node is a cross-community bridge._
- **Should `PuntoIOS.ArchitectureTests.csproj` be split into smaller, more focused modules?**
  _Cohesion score 0.06387921022067364 - nodes in this community are weakly interconnected._
- **Why does `OrdenDetalle()` connect `reparaciones/api.ts` to `vitest`, `useAuth`, `orden-detalle.test.tsx`, `portal-seguimiento.tsx`?**
  _High betweenness centrality (0.190) - this node is a cross-community bridge._
- **Should `3. Fases` be split into smaller, more focused modules?**
  _Cohesion score 0.10526315789473684 - nodes in this community are weakly interconnected._