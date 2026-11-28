# Graph Report - Punto iOS  (2026-11-28)

## Corpus Check
- 329 files · ~141,377 words
- Verdict: corpus is large enough that graph structure adds value.
- Unclassified: 9 file(s) not represented in the graph (top: (none) 5, .example 1, .ico 1)

## Summary
- 2984 nodes · 10350 edges · 120 communities (81 shown, 39 thin omitted)
- Extraction: 92% EXTRACTED · 8% INFERRED · 0% AMBIGUOUS · INFERRED: 854 edges (avg confidence: 0.84)
- Token cost: 0 input · 0 output

## Graph Freshness
- Built from commit: `75a7ab8d`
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
- PuntoIOS.Api.Controllers
- seguimiento-cliente.tsx
- PuntoIOS.Domain.Reparaciones
- ConsultarPortalHandlerTests
- Fact
- PuntoIOS.Domain.Auditoria
- PuntoIOS.Infrastructure.Persistence.Migrations
- OrdenReparacionDto
- dispositivo-form.tsx
- CodigoSeguimiento.Huella
- ICurrentUserAccessor
- useAuth
- OrdenRepoEnMemoria
- puntoios_application_common_results
- MotivoDeRechazoDeRespuesta
- reparaciones/api.ts
- auth-provider.tsx
- ResponderPresupuestoPortalHandlerTests
- ChecklistYFotosTests
- TestApi.CrearAsync
- LocalUnico
- Notificacion
- OrdenReparacion
- Cliente
- RegistrarEntregaTests
- PuntoIOS.Domain.Identidad
- IReadOnlyList
- List
- LayerDependencyTests
- RegistroAuditoria
- LocalFijo
- Stream
- PortalEndpointTests.cs
- EntregarOrdenEndpointTests
- puntoios_domain_clientes
- devDependencies
- IClassFixture
- Guid
- PageRequest
- EntityTypeBuilder
- login-form.tsx
- IOrdenReparacionRepositorio
- DatosTecnicosEndpointTests.OrdenAsync
- NotificacionesEndpointTests
- ServiceCollectionExtensions.AddCasosDeUso
- Usuario.Registrar
- vitest
- SeguimientoClienteHandlersTests
- CrearVersionPresupuestoHandlerTests
- Task
- Rol
- Resultado
- PuntoIOS.Domain.Notificaciones
- DirectorioFijo
- PortalDtos.cs
- DispositivoRepoEnMemoria
- react
- EntregarOrdenHandlerTests
- portal-seguimiento.test.tsx
- Desenlace
- NotificacionesEnHandlersTests
- Session state (auto-saved — last known reality)
- DotEnv
- useAuth
- Theory
- DependencyInjection.AddInfrastructure
- IReadOnlyDictionary
- OrdenReparacion
- AuditoriaRepoEnMemoria
- EncabezadosDelPortalAttribute
- CrearClienteHandlerTests
- ResponderPresupuestoPortalHandler.HandleAsync
- PagedResult
- VersionDePresupuesto
- CambiarEstadoOrdenHandlerTests
- FotoOrden
- RecibirEquipoHandlerTests
- CifradoConDataProtection
- EmailValidator.cs
- AyudasPortal.CrearClienteAsync
- Usuario.Registrar
- NotificadorDeReparacionesTests
- OrdenReparacion.Recibir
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
2. `OrdenReparacion` - 51 edges
3. `OrdenDetalle()` - 51 edges
4. `PuntoIOS.Domain.Identidad` - 46 edges
5. `PuntoIosDbContext` - 45 edges
6. `useAuth()` - 43 edges
7. `Usuario` - 42 edges
8. `ResponderPresupuestoPortalHandlerTests` - 40 edges
9. `OrdenRepoEnMemoria` - 39 edges
10. `ConsultarPortalHandlerTests` - 38 edges

## Surprising Connections (you probably didn't know these)
- `Fase 6 — Reparación, entrega y garantía` --references--> `entregar()`  [INFERRED]
  docs/ROADMAP.md → frontend/src/features/reparaciones/orden-detalle.tsx
- `Fase 7 — Portal de seguimiento y notificaciones → Hito A` --references--> `entregar()`  [INFERRED]
  docs/ROADMAP.md → frontend/src/features/reparaciones/orden-detalle.tsx
- `Fase 6 — Reparación, entrega y garantía` --references--> `CobroYGarantiaDeEntrega`  [INFERRED]
  docs/ROADMAP.md → backend/src/PuntoIOS.Infrastructure/Persistence/Migrations/20261112190315_CobroYGarantiaDeEntrega.Designer.cs
- `Fase 7 — Portal de seguimiento y notificaciones → Hito A` --references--> `NotificacionesInternas`  [INFERRED]
  docs/ROADMAP.md → backend/src/PuntoIOS.Infrastructure/Persistence/Migrations/20261126162337_NotificacionesInternas.Designer.cs
- `Fase 7 — Portal de seguimiento y notificaciones → Hito A` --references--> `RolesGestionYAdmin2`  [INFERRED]
  docs/ROADMAP.md → backend/src/PuntoIOS.Infrastructure/Persistence/Migrations/20261126172524_RolesGestionYAdmin2.Designer.cs

## Import Cycles
- None detected.

## Communities (120 total, 39 thin omitted)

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
Cohesion: 0.10
Nodes (16): FiltroDeOrdenes, Dispositivo, Almacenamiento, ClienteId, Color, CreadoEn, CreadoPorUsuarioId, Id (+8 more)

### Community 6 - "use-remote-checks.ts"
Cohesion: 0.17
Nodes (14): Home(), REMOTE_CHECKS, RemoteCheckId, Row, RowState, StatusBoard(), subscribeToConnection(), useOnline() (+6 more)

### Community 7 - "portal-seguimiento.tsx"
Cohesion: 0.08
Nodes (46): decodificar(), metadata, Portal(), SeguimientoRoute(), CODIGOS_PARA_ACTUALIZAR, consultarPortal(), consultasEnVuelo, convieneActualizarTrasResponder() (+38 more)

### Community 8 - "Instrucciones para Codex / Claude Code — Punto iOS"
Cohesion: 0.50
Nodes (3): Instrucciones para Codex / Claude Code — Punto iOS, Primer encargo, Reglas de trabajo

### Community 9 - "Punto iOS"
Cohesion: 0.25
Nodes (7): Cómo ejecutar, Documentación, Estado, Estructura, Pruebas, Punto iOS, Requisitos

### Community 10 - "ControlDeIntentosTests"
Cohesion: 0.05
Nodes (30): PostgresReadyCheck, PortalOptions, ConsultasPorMinutoPorCodigo, ConsultasPorMinutoPorIp, IntentosInvalidosParaBloquear, DecisionDelControl, Permitir, IControlDeIntentosDelPortal (+22 more)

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
Cohesion: 0.06
Nodes (22): ActualizarUsuarioHandler, EliminarUsuarioHandler, IRolRepositorio, IUsuarioRepositorio, RolDto, UsuarioDto, Usuario, Activo (+14 more)

### Community 16 - "PuntoIosDbContext"
Cohesion: 0.09
Nodes (17): PermisoConfiguration, RolPermisoConfiguration, DesignTimeDbContextFactory, PuntoIosDbContext, Auditoria, Clientes, Dispositivos, FotosOrden (+9 more)

### Community 19 - "ServiceCollectionExtensions.cs"
Cohesion: 0.05
Nodes (5): ActualizarClienteRequest, AssemblyMarker, PuntoIOS.Infrastructure, PuntoIOS.Api.Seguridad, PuntoIOS.Api.Extensions

### Community 20 - "PuntoIOS.Api.Controllers"
Cohesion: 0.10
Nodes (14): ConsultaPortalRequest, RespuestaPresupuestoPortalRequest, RolesController, ListarRolesHandler, PuntoIOS.Application.Features.Dispositivos.HistorialDispositivo, PuntoIOS.Application.Features.Portal.ConsultarPortal, PuntoIOS.Api.Controllers, PuntoIOS.Application.Features.Dispositivos.CrearDispositivo (+6 more)

### Community 22 - "seguimiento-cliente.tsx"
Cohesion: 0.19
Nodes (19): formatoFecha, Props, SeguimientoCliente(), conToken(), enviarPorWhatsapp(), generar(), ver(), ana (+11 more)

### Community 23 - "PuntoIOS.Domain.Reparaciones"
Cohesion: 0.12
Nodes (7): TiposDeNotificacion, ItemDePresupuesto, TiposDeItemPresupuesto, EstadosDeReparacion, TiposDeDesbloqueo, TiposDeReparacion, PuntoIOS.Domain.Reparaciones

### Community 26 - "PuntoIOS.Domain.Auditoria"
Cohesion: 0.12
Nodes (10): ICurrentUserAccessor, IAuditoriaRepositorio, PuntoIOS.Application.Features.Clientes.ActualizarCliente, PuntoIOS.Application.Common.Security, PuntoIOS.Application.Features.Clientes, PuntoIOS.Application.Features.Auditoria.Puertos, PuntoIOS.Application.Features.Clientes.HistorialCliente, PuntoIOS.Domain.Clientes (+2 more)

### Community 28 - "OrdenReparacionDto"
Cohesion: 0.13
Nodes (9): CrearDispositivoRequest, ChecklistRequest, EntregarOrdenRequest, RecibirEquipoRequest, OrdenReparacionDto, OrdenResumenDto, ChecklistYFotosEndpointTests, ReparacionesEndpointTests (+1 more)

### Community 29 - "dispositivo-form.tsx"
Cohesion: 0.05
Nodes (53): actualizarCliente(), CambioDeCampo, Cliente, Coincidencia, crearCliente(), DatosCliente, EquipoNuevo, historialDeCliente() (+45 more)

### Community 31 - "ICurrentUserAccessor"
Cohesion: 0.23
Nodes (15): ICifradoDeDatos, ActualizarClienteHandler, CrearClienteHandler, ConsultarCodigoSeguimientoHandler, GenerarCodigoSeguimientoHandler, ActualizarDispositivoHandler, CrearDispositivoHandler, HistorialDispositivoHandler (+7 more)

### Community 32 - "useAuth"
Cohesion: 0.06
Nodes (52): contarNoLeidas(), enlaceSeguro(), formatearHoraRelativa(), listarNotificaciones(), marcarLeida(), marcarTodasLeidas(), MESES, Notificacion (+44 more)

### Community 33 - "OrdenRepoEnMemoria"
Cohesion: 0.06
Nodes (18): ActualizarUsuarioRequest, ActualizarClienteCommand, IDestinatariosDeNotificaciones, ChecklistDto, MetodosDePago, OpcionesDeGarantia, DestinatariosDeNotificaciones, OrdenReparacionRepositorio (+10 more)

### Community 34 - "puntoios_application_common_results"
Cohesion: 0.16
Nodes (5): PuntoIOS.Application.Features.Reparaciones.ListarVersionesPresupuesto, PuntoIOS.Application.Features.Reparaciones.Puertos, PuntoIOS.Application.Features.Reparaciones.VerDesbloqueo, PuntoIOS.Application.Features.Dispositivos.Puertos, PuntoIOS.Application.Features.Reparaciones.Fotos

### Community 35 - "MotivoDeRechazoDeRespuesta"
Cohesion: 0.08
Nodes (18): BitacoraDelPortalConLogger, IBitacoraDelPortal, MotivoDeRechazoDeRespuesta, Bloqueado, CodigoConFormatoInvalido, CodigoInexistente, Cupo, FueraDeEsperandoAprobacion (+10 more)

### Community 36 - "reparaciones/api.ts"
Cohesion: 0.04
Nodes (83): Dispositivo, actualizarDatosTecnicos(), AVISO_FECHA_ESTIMADA, cambiarEstadoDeOrden(), Checklist, CHECKLIST_CATALOGO, crearVersionPresupuesto(), DatosTecnicos (+75 more)

### Community 37 - "auth-provider.tsx"
Cohesion: 0.17
Nodes (13): body, display, metadata, RootLayout(), viewport, AuthContext, AuthContextValue, AuthProvider() (+5 more)

### Community 40 - "TestApi.CrearAsync"
Cohesion: 0.10
Nodes (9): CrearClienteRequest, EquipoNuevoRequest, ActualizarDispositivoRequest, RegistrarUsuarioRequest, ImeiDto, ClientesEndpointTests, DispositivosEndpointTests, MeEndpointTests (+1 more)

### Community 41 - "LocalUnico"
Cohesion: 0.17
Nodes (10): ILocalActual, LocalId, Local, Id, Nombre, LocalesDeSistema, LocalUnico, LocalId (+2 more)

### Community 42 - "Notificacion"
Cohesion: 0.07
Nodes (23): NotificacionesController, ContarNotificacionesNoLeidasHandler, ListarNotificacionesHandler, NotificacionDto, NotificacionesMarcadasDto, NotificacionesNoLeidasDto, INotificacionRepositorio, Notificacion (+15 more)

### Community 43 - "OrdenReparacion"
Cohesion: 0.06
Nodes (33): OrdenReparacion, ChecklistItems, ClienteId, ComponentesAfectados, CreadoEn, CreadoPorUsuarioId, DesbloqueoCifrado, DesbloqueoTipo (+25 more)

### Community 44 - "Cliente"
Cohesion: 0.11
Nodes (16): Cliente, Apellido, CodigoSeguimientoCifrado, CodigoSeguimientoGeneradoEn, CodigoSeguimientoHuella, CreadoEn, CreadoPorUsuarioId, Direccion (+8 more)

### Community 46 - "PuntoIOS.Domain.Identidad"
Cohesion: 0.10
Nodes (14): ListarUsuariosHandler, Permiso, Codigo, Descripcion, Permisos, RolesDeSistema, PuntoIOS.Application.Common.Results, PuntoIOS.UnitTests.Identidad (+6 more)

### Community 47 - "IReadOnlyList"
Cohesion: 0.06
Nodes (15): BuscarClientesHandler, ObtenerClienteHandler, IClienteRepositorio, UsuarioActualDto, IDirectorioDeUsuarios, UsuarioResumen, DirectorioDeUsuarios, ClienteRepositorio (+7 more)

### Community 48 - "List"
Cohesion: 0.38
Nodes (4): ItemPresupuestoRequest, ItemPresupuestoDto, VersionDePresupuestoDto, PresupuestoEndpointTests

### Community 50 - "RegistroAuditoria"
Cohesion: 0.14
Nodes (13): AccionesAuditadas, CambioDeCampo, EntidadesAuditadas, RegistroAuditoria, Accion, Cambios, Entidad, EntidadId (+5 more)

### Community 51 - "LocalFijo"
Cohesion: 0.27
Nodes (4): ActualizarDispositivoCommand, CrearDispositivoCommand, DispositivoHandlersTests, UsuarioFijo

### Community 52 - "Stream"
Cohesion: 0.12
Nodes (9): FormatoDeImagen, IAlmacenDeArchivos, ArchivoDeFoto, ObtenerFotoHandler, AlmacenEnDisco, AlmacenEnMemoria, Archivos, PuntoIOS.Application.Common.Archivos (+1 more)

### Community 53 - "PortalEndpointTests.cs"
Cohesion: 0.11
Nodes (5): PuntoIOS.IntegrationTests, PuntoIOS.Application.Features.Dispositivos, PuntoIOS.Application.Features.Identidad.ObtenerUsuarioActual, PuntoIOS.Application.Features.Auditoria, PuntoIOS.Application.Features.Reparaciones

### Community 55 - "puntoios_domain_clientes"
Cohesion: 0.18
Nodes (13): PuntoIOS.Application.Features.Reparaciones.CrearVersionPresupuesto, PuntoIOS.Application.Features.Portal.ResponderPresupuesto, PuntoIOS.UnitTests.Clientes, PuntoIOS.Application.Features.Reparaciones.ConsultarOrdenes, PuntoIOS.Application.Features.Reparaciones.ResponderPresupuesto, PuntoIOS.Application.Features.Reparaciones.EntregarOrden, PuntoIOS.UnitTests.Notificaciones, PuntoIOS.Application.Features.Reparaciones.RecibirEquipo (+5 more)

### Community 56 - "devDependencies"
Cohesion: 0.18
Nodes (11): devDependencies, jsdom@^30.1.3, @tailwindcss/turbopack@^4, @testing-library/react@^16.3.3, @types/react@^19, typescript@^5, vitest@^5.1.0, jsdom (+3 more)

### Community 58 - "Guid"
Cohesion: 0.10
Nodes (14): ClientesController, DispositivosController, MeController, PortalController, ReparacionesController, TipoReparacionDto, UsuariosController, PageRequest (+6 more)

### Community 59 - "PageRequest"
Cohesion: 0.22
Nodes (5): PagedResult, TotalPages, PagedResultTests, PuntoIOS.Application.Common.Pagination, PuntoIOS.UnitTests

### Community 60 - "EntityTypeBuilder"
Cohesion: 0.12
Nodes (11): RegistroAuditoriaConfiguration, ClienteConfiguration, DispositivoConfiguration, LocalConfiguration, RolConfiguration, UsuarioConfiguration, NotificacionConfiguration, FotoOrdenConfiguration (+3 more)

### Community 61 - "login-form.tsx"
Cohesion: 0.15
Nodes (15): OjoAbierto(), OjoCerrado(), PasswordInput(), Props, describeAuthError(), LoginForm(), onGoogle(), onSubmit() (+7 more)

### Community 62 - "IOrdenReparacionRepositorio"
Cohesion: 0.21
Nodes (17): HistorialClienteHandler, ListarDispositivosHandler, ArmadorDelPortal, ResponderPresupuestoPortalHandler, ActualizarDatosTecnicosHandler, CambiarEstadoOrdenHandler, HistorialOrdenHandler, ListarOrdenesHandler (+9 more)

### Community 64 - "NotificacionesEndpointTests"
Cohesion: 0.13
Nodes (7): CambiarEstadoRequest, CrearVersionPresupuestoRequest, Program, NotificacionesEndpointTests, Personal, TestApi, Servicios

### Community 66 - "Usuario.Registrar"
Cohesion: 0.35
Nodes (3): ActualizarUsuarioCommand, RegistrarUsuarioCommand, GestionDeUsuariosTests

### Community 67 - "vitest"
Cohesion: 0.04
Nodes (36): metadata, SeguimientoIngresarPage(), mocks, ana, Handler, mocks, IngresarCodigo(), mocks (+28 more)

### Community 69 - "CrearVersionPresupuestoHandlerTests"
Cohesion: 0.40
Nodes (3): CrearVersionPresupuestoCommand, ItemPresupuestoInput, CrearVersionPresupuestoHandlerTests

### Community 70 - "Task"
Cohesion: 0.16
Nodes (5): AutorizacionTests, Endpoints, CambiarEstadoEndpointTests, PostgresFixture, ConnectionString

### Community 71 - "Rol"
Cohesion: 0.31
Nodes (3): RegistrarUsuarioHandler, RolRepositorio, RolRepositorioEnMemoria

### Community 72 - "Resultado"
Cohesion: 0.10
Nodes (8): ClienteResumenDto, ClienteValidacion, CodigoSeguimientoDto, DispositivoDto, DispositivoValidacion, ObtenerDispositivoHandler, ArmadorDeOrdenes, FotoDto

### Community 73 - "PuntoIOS.Domain.Notificaciones"
Cohesion: 0.19
Nodes (6): Notificadores, PuntoIOS.Application.Features.Notificaciones.Puertos, PuntoIOS.Application.Features.Notificaciones.ConsultarNotificaciones, PuntoIOS.Application.Features.Notificaciones.MarcarLeidas, PuntoIOS.Domain.Notificaciones, PuntoIOS.Application.Features.Notificaciones

### Community 75 - "PortalDtos.cs"
Cohesion: 0.36
Nodes (6): EquipoPortalDto, EstadosDePresupuestoPortal, ItemPresupuestoPortalDto, PortalDto, PresupuestoPortalDto, ReparacionPortalDto

### Community 76 - "DispositivoRepoEnMemoria"
Cohesion: 0.26
Nodes (5): ActualizarDatosTecnicosCommand, DispositivoRepoEnMemoria, Dispositivos, Guardados, ActualizarDatosTecnicosHandlerTests

### Community 77 - "react"
Cohesion: 0.14
Nodes (26): actualizarUsuario(), CambioUsuario, crearUsuario(), eliminarUsuario(), mensajeDeErrorAlEliminar(), NuevoUsuario, Rol, TAMANO_PAGINA_USUARIOS (+18 more)

### Community 78 - "EntregarOrdenHandlerTests"
Cohesion: 0.38
Nodes (3): EntregarOrdenCommand, EntregarOrdenHandlerTests, OrigenesEntregables

### Community 79 - "portal-seguimiento.test.tsx"
Cohesion: 0.11
Nodes (22): activa, cerrada, datos, errorJson(), iphone, iphoneViejo, json(), monto() (+14 more)

### Community 80 - "Desenlace"
Cohesion: 0.25
Nodes (8): Desenlace, Aplicada, FueraDeEsperandoAprobacion, OrdenInexistente, PresupuestoDesactualizado, PresupuestoYaRespondido, Repetida, SinPresupuestoVigente

### Community 81 - "NotificacionesEnHandlersTests"
Cohesion: 0.21
Nodes (6): DirectorioFijo, LocalFijo, LocalId, RelojFijo, Ahora, NotificacionesEnHandlersTests

### Community 82 - "Session state (auto-saved — last known reality)"
Cohesion: 0.40
Nodes (4): Recent commits, Resume, Session state (auto-saved — last known reality), Uncommitted changes

### Community 84 - "useAuth"
Cohesion: 0.07
Nodes (45): nextConfig, ClienteRoute(), Detalle(), ClientesRoute(), IngresarPage(), NotificacionesRoute(), PanelPage(), Detalle() (+37 more)

### Community 90 - "IReadOnlyDictionary"
Cohesion: 0.13
Nodes (12): ProblemaConReintento, ResultadoExtensions, Error, Resultado, Error, EsExitoso, Valor, TipoError (+4 more)

### Community 95 - "ResponderPresupuestoPortalHandler.HandleAsync"
Cohesion: 0.19
Nodes (3): ConsultarPortalCommand, ConsultarPortalHandler, ResponderPresupuestoPortalCommand

### Community 97 - "VersionDePresupuesto"
Cohesion: 0.11
Nodes (14): VersionDePresupuesto, CreadoEn, CreadoPorUsuarioId, Id, Items, LocalId, Numero, OrdenId (+6 more)

### Community 99 - "FotoOrden"
Cohesion: 0.20
Nodes (9): FotoOrden, CreadoEn, CreadoPorUsuarioId, Id, LocalId, OrdenId, Ruta, Tamano (+1 more)

### Community 101 - "RecibirEquipoHandlerTests"
Cohesion: 0.26
Nodes (4): DesbloqueoDto, CifradoDePrueba, RecibirEquipoHandlerTests, Invalidos

### Community 108 - "AyudasPortal.CrearClienteAsync"
Cohesion: 0.14
Nodes (8): ResponderPresupuestoRequest, ConcurrenciaDeOrdenesEndpointTests, AyudasPortal, PortalEndpointTests, PortalLimitesEndpointTests, AyudasRespuestaPortal, ResponderPresupuestoPortalEndpointTests, ResponderPresupuestoPortalLimitesEndpointTests

### Community 110 - "Usuario.Registrar"
Cohesion: 0.17
Nodes (5): EliminarUsuarioCommand, InicializadorBaseDeDatos, EliminarUsuarioHandlerTests, Roles, UsuarioTests

### Community 111 - "NotificadorDeReparacionesTests"
Cohesion: 0.11
Nodes (5): ResponderPresupuestoCommand, MaquinaDeEstados, NotificadorDeReparacionesTests, MaquinaDeEstadosTests, ResponderPresupuestoHandlerTests

### Community 112 - "OrdenReparacion.Recibir"
Cohesion: 0.24
Nodes (3): ChecklistIngreso, ItemChecklist, ItemsDeChecklist

### Community 114 - "package.json"
Cohesion: 0.20
Nodes (9): tailwindcss@^4, @types/node@^24.19.2, @vitejs/plugin-react@^6.2.1, name, private, version, tailwindcss, @types/node (+1 more)

### Community 122 - "eslint.config.mjs"
Cohesion: 0.33
Nodes (5): eslintConfig, eslint@^9, eslint-config-next@16.4.5, eslint, eslint-config-next

### Community 124 - "CurrentUser"
Cohesion: 0.05
Nodes (28): FirebaseClaims, HttpContextCurrentUserAccessor, UsuarioLocalClaims, CurrentUser, EstadoIdentificacion, Autorizado, Desactivado, NoRegistrado (+20 more)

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
- **242 isolated node(s):** `Id`, `FirebaseUid`, `Email`, `Nombre`, `Activo` (+237 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 694 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **39 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `entregar()` connect `reparaciones/api.ts` to `DateTimeOffset`?**
  _High betweenness centrality (0.336) - this node is a cross-community bridge._
- **What connects `Id`, `FirebaseUid`, `Email` to the rest of the system?**
  _242 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `Punto iOS — Software Design Document (SDD)` be split into smaller, more focused modules?**
  _Cohesion score 0.09090909090909091 - nodes in this community are weakly interconnected._
- **Why does `Fase 7 — Portal de seguimiento y notificaciones → Hito A` connect `DateTimeOffset` to `3. Fases`, `reparaciones/api.ts`?**
  _High betweenness centrality (0.236) - this node is a cross-community bridge._
- **Should `PuntoIOS.ArchitectureTests.csproj` be split into smaller, more focused modules?**
  _Cohesion score 0.06387921022067364 - nodes in this community are weakly interconnected._
- **Why does `OrdenDetalle()` connect `reparaciones/api.ts` to `vitest`, `useAuth`, `portal-seguimiento.tsx`, `portal-seguimiento.test.tsx`?**
  _High betweenness centrality (0.213) - this node is a cross-community bridge._
- **Should `3. Fases` be split into smaller, more focused modules?**
  _Cohesion score 0.10526315789473684 - nodes in this community are weakly interconnected._