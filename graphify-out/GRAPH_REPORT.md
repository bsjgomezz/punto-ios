# Graph Report - Punto iOS  (2026-11-13)

## Corpus Check
- 283 files · ~103,664 words
- Verdict: corpus is large enough that graph structure adds value.
- Unclassified: 8 file(s) not represented in the graph (top: (none) 5, .example 1, .ico 1)

## Summary
- 2431 nodes · 7995 edges · 114 communities (79 shown, 35 thin omitted)
- Extraction: 92% EXTRACTED · 8% INFERRED · 0% AMBIGUOUS · INFERRED: 673 edges (avg confidence: 0.84)
- Token cost: 0 input · 0 output

## Graph Freshness
- Built from commit: `14f7b12a`
- Run `git rev-parse HEAD` and compare to check if the graph is stale.
- Run `graphify update .` after code changes (no API cost).

## Community Hubs (Navigation)
- Punto iOS — Software Design Document (SDD)
- PuntoIOS.ArchitectureTests.csproj
- 3. Fases
- 0001-decisiones-iniciales.md
- DateTimeOffset
- Dispositivo
- use-remote-checks.ts
- portal-seguimiento.tsx
- Instrucciones para Codex / Claude Code — Punto iOS
- Punto iOS
- ControlDeIntentosEnMemoria
- postgres
- CLAUDE.md
- compilerOptions
- http
- Task
- PuntoIosDbContext
- PuntoIOS.Application/AssemblyMarker.cs
- PuntoIOS.Domain/AssemblyMarker.cs
- ServiceCollectionExtensions.cs
- layout.tsx
- seguimiento-cliente.tsx
- PuntoIOS.Domain.Identidad
- ConsultarPortalHandlerTests
- Fact
- PuntoIOS.Domain.Auditoria
- Resultado
- ReparacionesEndpointTests.OrdenesDeDosTecnicosAsync
- dispositivo-form.tsx
- CodigoSeguimiento.Generar
- Rol
- DispositivoDto
- OrdenRepoEnMemoria
- ResponderPresupuestoHandlerTests
- MotivoDeRechazo
- reparaciones/api.ts
- IdentificarUsuarioHandler.cs
- TestApi.CrearAsync
- MaquinaDeEstadosTests
- TestApi.CrearAsync
- LocalUnico
- ObtenerFotoHandler.HandleAsync
- OrdenReparacion
- Cliente
- UsuarioLocalClaims.AsociarAsync
- PuntoIOS.Api.Controllers
- IReadOnlyList
- List
- LayerDependencyTests
- RegistroAuditoria
- RecibirEquipoHandlerTests
- DependencyInjection.cs
- PortalEndpointTests.cs
- EntregarOrdenEndpointTests
- PuntoIOS.Domain.Auditoria
- devDependencies
- ObtenerUsuarioActualHandler
- Guid
- PagedResult
- EntityTypeBuilder
- login-form.tsx
- IAuditoriaRepositorio
- DatosTecnicosEndpointTests.OrdenAsync
- ServiceCollectionExtensions.AddCasosDeUso
- Usuario.Registrar
- vitest
- RolesController.Listar
- CrearVersionPresupuestoHandlerTests
- HttpClient
- CurrentUser
- RecibirEquipoHandler.HandleAsync
- OrdenReparacionDto
- package.json
- PortalDtos.cs
- ActualizarDatosTecnicosHandlerTests
- RegistrarUsuarioHandler.HandleAsync
- EntregarOrdenHandlerTests
- orden-detalle.test.tsx
- ReparacionesConfiguraciones.cs
- scripts
- Session state (auto-saved — last known reality)
- DotEnv
- useAuth
- Theory
- DependencyInjection.AddInfrastructure
- Program.cs
- IReadOnlyDictionary
- ProblemaConReintento
- VersionDePresupuesto
- EncabezadosDelPortalAttribute
- PostgresFixture
- ConsultarPortalHandler.HandleAsync
- PagedResult
- RecibirEquipoRequest
- CambiarEstadoOrdenHandlerTests
- @playwright/test
- PatronDesbloqueo
- CifradoDePrueba
- CifradoConDataProtection
- PermisoConfiguration
- DispositivoValidacion.Validar
- eslint.config.mjs
- vitest.config.mts
- PortalEndpointTests.El_json_real_no_contiene_datos_privados
- @testing-library/jest-dom
- @types/react@^19
- @types/react-dom@^19

## God Nodes (most connected - your core abstractions)
1. `OrdenReparacionDto` - 67 edges
2. `OrdenReparacion` - 60 edges
3. `OrdenDetalle()` - 50 edges
4. `ConsultarPortalHandlerTests` - 39 edges
5. `Usuario` - 39 edges
6. `PuntoIOS.Domain.Identidad` - 39 edges
7. `PuntoIosDbContext` - 38 edges
8. `PuntoIOS.Domain.Auditoria` - 38 edges
9. `ReparacionesController` - 34 edges
10. `Cliente` - 31 edges

## Surprising Connections (you probably didn't know these)
- `Fase 6 — Reparación, entrega y garantía` --references--> `CobroYGarantiaDeEntrega`  [INFERRED]
  docs/ROADMAP.md → backend/src/PuntoIOS.Infrastructure/Persistence/Migrations/20261112190315_CobroYGarantiaDeEntrega.Designer.cs
- `Fase 6 — Reparación, entrega y garantía` --references--> `entregar()`  [INFERRED]
  docs/ROADMAP.md → frontend/src/features/reparaciones/orden-detalle.tsx
- `TestApi` --references--> `Program`  [EXTRACTED]
  backend/tests/PuntoIOS.IntegrationTests/TestApi.cs → backend/src/PuntoIOS.Api/Program.cs
- `ConsultarPortalHandlerTests` --calls--> `PortalOptions`  [INFERRED]
  backend/tests/PuntoIOS.UnitTests/Portal/ConsultarPortalHandlerTests.cs → backend/src/PuntoIOS.Application/Features/Portal/PortalOptions.cs
- `PortalController` --references--> `ConsultarPortalHandler`  [EXTRACTED]
  backend/src/PuntoIOS.Api/Controllers/PortalController.cs → backend/src/PuntoIOS.Application/Features/Portal/ConsultarPortal/ConsultarPortalHandler.cs

## Import Cycles
- None detected.

## Communities (114 total, 35 thin omitted)

### Community 0 - "Punto iOS — Software Design Document (SDD)"
Cohesion: 0.09
Nodes (21): 10. Notificaciones internas, 11. PWA y offline, 12. API, 13. Seguridad y auditoría, 14. Pruebas, 15. Diseño visual, 16. Observabilidad, 17. Definition of Done por slice (+13 more)

### Community 1 - "PuntoIOS.ArchitectureTests.csproj"
Cohesion: 0.06
Nodes (34): net10.0, Microsoft.EntityFrameworkCore.Design (10.0.14), net10.0, Microsoft.NET.Sdk, net10.0, Microsoft.NET.Sdk, net10.0, Microsoft.EntityFrameworkCore.Design (10.0.14) (+26 more)

### Community 2 - "3. Fases"
Cohesion: 0.10
Nodes (20): 1. Ciclo de cada slice, 2. Hitos de uso real, 3. Fases, 4. Flujos E2E mínimos (Playwright), 5. Definition of Done, 6. Estrategia Git, Fase 10 — Accesorios, repuestos e inventario, Fase 11 — Finanzas → Hito C (+12 more)

### Community 4 - "DateTimeOffset"
Cohesion: 0.05
Nodes (25): FotoOrden, CreadoEn, CreadoPorUsuarioId, Id, LocalId, OrdenId, Ruta, Tamano (+17 more)

### Community 5 - "Dispositivo"
Cohesion: 0.12
Nodes (14): Dispositivo, Almacenamiento, ClienteId, Color, CreadoEn, CreadoPorUsuarioId, Id, ImeiSerie (+6 more)

### Community 6 - "use-remote-checks.ts"
Cohesion: 0.17
Nodes (14): Home(), REMOTE_CHECKS, RemoteCheckId, Row, RowState, StatusBoard(), subscribeToConnection(), useOnline() (+6 more)

### Community 7 - "portal-seguimiento.tsx"
Cohesion: 0.08
Nodes (46): decodificar(), metadata, Portal(), SeguimientoRoute(), consultarPortal(), consultasEnVuelo, EquipoPortal, errorDeCorte() (+38 more)

### Community 8 - "Instrucciones para Codex / Claude Code — Punto iOS"
Cohesion: 0.50
Nodes (3): Instrucciones para Codex / Claude Code — Punto iOS, Primer encargo, Reglas de trabajo

### Community 9 - "Punto iOS"
Cohesion: 0.25
Nodes (7): Cómo ejecutar, Documentación, Estado, Estructura, Pruebas, Punto iOS, Requisitos

### Community 10 - "ControlDeIntentosEnMemoria"
Cohesion: 0.08
Nodes (20): PortalOptions, ConsultasPorMinutoPorCodigo, ConsultasPorMinutoPorIp, IntentosInvalidosParaBloquear, DecisionDelControl, Permitir, IControlDeIntentosDelPortal, ControlDeIntentosEnMemoria (+12 more)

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
Nodes (19): ActualizarUsuarioHandler, UsuarioAutorizado, ListarUsuariosHandler, IUsuarioRepositorio, Usuario, Activo, CreadoEn, Email (+11 more)

### Community 16 - "PuntoIosDbContext"
Cohesion: 0.11
Nodes (15): DesignTimeDbContextFactory, InicializadorBaseDeDatos, PuntoIosDbContext, Auditoria, Clientes, Dispositivos, FotosOrden, LocalActualId (+7 more)

### Community 20 - "layout.tsx"
Cohesion: 0.25
Nodes (7): body, display, metadata, RootLayout(), viewport, AuthProvider(), boot()

### Community 22 - "seguimiento-cliente.tsx"
Cohesion: 0.27
Nodes (15): formatoFecha, Props, SeguimientoCliente(), conToken(), enviarPorWhatsapp(), generar(), ver(), CodigoSeguimiento (+7 more)

### Community 23 - "PuntoIOS.Domain.Identidad"
Cohesion: 0.08
Nodes (18): BuscarClientesHandler, ObtenerClienteHandler, Permiso, Codigo, Descripcion, RolesDeSistema, PuntoIOS.Application.Common.Results, PuntoIOS.Application.Features.Reparaciones.Puertos (+10 more)

### Community 26 - "PuntoIOS.Domain.Auditoria"
Cohesion: 0.09
Nodes (11): PuntoIOS.UnitTests.Clientes, PuntoIOS.Application.Features.Clientes.ActualizarCliente, PuntoIOS.Application.Common.Archivos, PuntoIOS.Application.Features.Reparaciones.RecibirEquipo, PuntoIOS.Application.Features.Dispositivos.ActualizarDispositivo, PuntoIOS.Application.Features.Clientes.CrearCliente, PuntoIOS.Application.Features.Reparaciones.Fotos, PuntoIOS.Application.Features.Clientes (+3 more)

### Community 27 - "Resultado"
Cohesion: 0.21
Nodes (10): Error, Resultado, Error, EsExitoso, Valor, TipoError, Conflicto, DemasiadasSolicitudes (+2 more)

### Community 28 - "ReparacionesEndpointTests.OrdenesDeDosTecnicosAsync"
Cohesion: 0.26
Nodes (3): EntregarOrdenRequest, OrdenResumenDto, ReparacionesEndpointTests

### Community 29 - "dispositivo-form.tsx"
Cohesion: 0.08
Nodes (38): CambioDeCampo, Coincidencia, crearCliente(), DatosCliente, EquipoNuevo, NuevoCliente, Pagina, RegistroHistorial (+30 more)

### Community 30 - "CodigoSeguimiento.Generar"
Cohesion: 0.21
Nodes (3): FormatoDeImagen, CodigoSeguimiento, CodigoSeguimientoTests

### Community 31 - "Rol"
Cohesion: 0.15
Nodes (9): Rol, Descripcion, EsDeSistema, Id, Nombre, Permisos, RolPermiso, PermisoCodigo (+1 more)

### Community 32 - "DispositivoDto"
Cohesion: 0.29
Nodes (6): CrearClienteRequest, EquipoNuevoRequest, ActualizarDispositivoRequest, DispositivoDto, ImeiDto, DispositivosEndpointTests

### Community 33 - "OrdenRepoEnMemoria"
Cohesion: 0.10
Nodes (9): FiltroDeOrdenes, OrdenReparacionRepositorio, OrdenRepoEnMemoria, Fotos, Guardados, ListadosPorCliente, Ordenes, VersionesPresupuesto (+1 more)

### Community 35 - "MotivoDeRechazo"
Cohesion: 0.16
Nodes (10): BitacoraDelPortalConLogger, IBitacoraDelPortal, MotivoDeRechazo, Bloqueado, Cupo, Formato, Inexistente, BitacoraEnMemoria (+2 more)

### Community 36 - "reparaciones/api.ts"
Cohesion: 0.05
Nodes (77): portal, actualizarDatosTecnicos(), cambiarEstadoDeOrden(), Checklist, CHECKLIST_CATALOGO, crearVersionPresupuesto(), DatosTecnicos, entregarOrden() (+69 more)

### Community 37 - "IdentificarUsuarioHandler.cs"
Cohesion: 0.14
Nodes (10): ICurrentUserAccessor, EstadoIdentificacion, Autorizado, Desactivado, NoRegistrado, ResultadoIdentificacion, Desactivado, NoRegistrado (+2 more)

### Community 40 - "TestApi.CrearAsync"
Cohesion: 0.10
Nodes (6): RegistrarUsuarioRequest, MeEndpointTests, SeguimientoClienteEndpointTests, TestApi, Servicios, UsuariosEndpointTests

### Community 41 - "LocalUnico"
Cohesion: 0.17
Nodes (10): ILocalActual, LocalId, Local, Id, Nombre, LocalesDeSistema, LocalUnico, LocalId (+2 more)

### Community 42 - "ObtenerFotoHandler.HandleAsync"
Cohesion: 0.19
Nodes (6): IAlmacenDeArchivos, ArchivoDeFoto, ObtenerFotoHandler, AlmacenEnDisco, AlmacenEnMemoria, Archivos

### Community 43 - "OrdenReparacion"
Cohesion: 0.06
Nodes (33): OrdenReparacion, ChecklistItems, ClienteId, ComponentesAfectados, CreadoEn, CreadoPorUsuarioId, DesbloqueoCifrado, DesbloqueoTipo (+25 more)

### Community 44 - "Cliente"
Cohesion: 0.11
Nodes (16): Cliente, Apellido, CodigoSeguimientoCifrado, CodigoSeguimientoGeneradoEn, CodigoSeguimientoHuella, CreadoEn, CreadoPorUsuarioId, Direccion (+8 more)

### Community 45 - "UsuarioLocalClaims.AsociarAsync"
Cohesion: 0.14
Nodes (5): FirebaseClaims, HttpContextCurrentUserAccessor, UsuarioLocalClaims, IdentificarUsuarioHandler, PuntoIOS.Api.Authentication

### Community 46 - "PuntoIOS.Api.Controllers"
Cohesion: 0.18
Nodes (8): PuntoIOS.Application.Features.Dispositivos.HistorialDispositivo, PuntoIOS.Api.Controllers, PuntoIOS.Application.Features.Dispositivos.CrearDispositivo, PuntoIOS.Application.Features.Identidad, PuntoIOS.Application.Features.Dispositivos.ListarDispositivos, PuntoIOS.Application.Features.Dispositivos.RevelarImei, PuntoIOS.Application.Features.Dispositivos.ObtenerDispositivo, PuntoIOS.Application.Features.Identidad.ListarRoles

### Community 47 - "IReadOnlyList"
Cohesion: 0.09
Nodes (6): IDirectorioDeUsuarios, UsuarioResumen, DirectorioDeUsuarios, ClienteRepositorio, DispositivoRepositorio, DirectorioFijo

### Community 48 - "List"
Cohesion: 0.29
Nodes (4): ItemPresupuestoRequest, ItemPresupuestoDto, VersionDePresupuestoDto, PresupuestoEndpointTests

### Community 50 - "RegistroAuditoria"
Cohesion: 0.13
Nodes (13): AccionesAuditadas, EntidadesAuditadas, RegistroAuditoria, Accion, Cambios, Entidad, EntidadId, Fecha (+5 more)

### Community 51 - "RecibirEquipoHandlerTests"
Cohesion: 0.06
Nodes (26): ActualizarDispositivoCommand, CrearDispositivoCommand, RecibirEquipoCommand, DesbloqueoDto, ChecklistIngreso, ItemChecklist, ItemsDeChecklist, ActualizarClienteHandlerTests (+18 more)

### Community 52 - "DependencyInjection.cs"
Cohesion: 0.22
Nodes (5): PuntoIOS.Application.Features.Portal.Puertos, PuntoIOS.Application.Features.Portal, PuntoIOS.Infrastructure.Portal, PuntoIOS.UnitTests.Portal, PuntoIOS.Api.Portal

### Community 53 - "PortalEndpointTests.cs"
Cohesion: 0.11
Nodes (7): PuntoIOS.Application.Features.Portal.ConsultarPortal, PuntoIOS.IntegrationTests, PuntoIOS.Application.Features.Dispositivos, PuntoIOS.Application.Features.Identidad.ObtenerUsuarioActual, PuntoIOS.Application.Features.Auditoria, PuntoIOS.Application.Features.Reparaciones, PuntoIOS.Application.Features.Clientes.SeguimientoCliente

### Community 54 - "EntregarOrdenEndpointTests"
Cohesion: 0.27
Nodes (3): CambiarEstadoRequest, ResponderPresupuestoRequest, EntregarOrdenEndpointTests

### Community 55 - "PuntoIOS.Domain.Auditoria"
Cohesion: 0.13
Nodes (11): PuntoIOS.Application.Features.Reparaciones.CrearVersionPresupuesto, PuntoIOS.Application.Features.Reparaciones.ListarVersionesPresupuesto, PuntoIOS.Application.Features.Reparaciones.ResponderPresupuesto, PuntoIOS.Application.Features.Reparaciones.EntregarOrden, PuntoIOS.Application.Features.Reparaciones.ActualizarDatosTecnicos, PuntoIOS.Application.Features.Reparaciones.CambiarEstado, PuntoIOS.Application.Features.Dispositivos.Puertos, PuntoIOS.UnitTests.Reparaciones (+3 more)

### Community 56 - "devDependencies"
Cohesion: 0.15
Nodes (13): devDependencies, jsdom@^30.1.3, tailwindcss@^4, @tailwindcss/turbopack@^4, @testing-library/react@^16.3.3, @types/node@^24.19.2, typescript@^5, vitest@^5.1.0 (+5 more)

### Community 57 - "ObtenerUsuarioActualHandler"
Cohesion: 0.54
Nodes (3): ObtenerUsuarioActualHandler, FakeAccessor, ObtenerUsuarioActualHandlerTests

### Community 58 - "Guid"
Cohesion: 0.11
Nodes (13): ClientesController, MeController, PortalController, TipoReparacionDto, ActualizarUsuarioRequest, UsuariosController, ActualizarClienteCommand, ClienteDto (+5 more)

### Community 59 - "PagedResult"
Cohesion: 0.22
Nodes (5): PagedResult, TotalPages, PagedResultTests, PuntoIOS.Application.Common.Pagination, PuntoIOS.UnitTests

### Community 60 - "EntityTypeBuilder"
Cohesion: 0.21
Nodes (6): ClienteConfiguration, LocalConfiguration, UsuarioConfiguration, FotoOrdenConfiguration, OrdenReparacionConfiguration, VersionDePresupuestoConfiguration

### Community 61 - "login-form.tsx"
Cohesion: 0.22
Nodes (12): IngresarPage(), OjoAbierto(), OjoCerrado(), PasswordInput(), Props, describeAuthError(), LoginForm(), onGoogle() (+4 more)

### Community 62 - "IAuditoriaRepositorio"
Cohesion: 0.17
Nodes (29): DispositivosController, IAuditoriaRepositorio, ActualizarClienteHandler, CrearClienteHandler, HistorialClienteHandler, ConsultarCodigoSeguimientoHandler, GenerarCodigoSeguimientoHandler, ActualizarDispositivoHandler (+21 more)

### Community 66 - "Usuario.Registrar"
Cohesion: 0.33
Nodes (3): ActualizarUsuarioCommand, RegistrarUsuarioCommand, GestionDeUsuariosTests

### Community 67 - "vitest"
Cohesion: 0.05
Nodes (31): metadata, SeguimientoIngresarPage(), mocks, ana, Handler, historial, mocks, ana (+23 more)

### Community 68 - "RolesController.Listar"
Cohesion: 0.22
Nodes (6): RolesController, ListarRolesHandler, IRolRepositorio, RolDto, RolRepositorio, RolRepositorioEnMemoria

### Community 69 - "CrearVersionPresupuestoHandlerTests"
Cohesion: 0.46
Nodes (3): CrearVersionPresupuestoCommand, ItemPresupuestoInput, CrearVersionPresupuestoHandlerTests

### Community 72 - "RecibirEquipoHandler.HandleAsync"
Cohesion: 0.19
Nodes (3): CodigoSeguimientoDto, ArmadorDeOrdenes, CambioDeCampo

### Community 73 - "OrdenReparacionDto"
Cohesion: 0.43
Nodes (3): CrearVersionPresupuestoRequest, OrdenReparacionDto, ResponderPresupuestoEndpointTests

### Community 74 - "package.json"
Cohesion: 0.22
Nodes (10): dependencies, firebase@^13.2.0, next@16.4.5, react@19.3.0, react-dom@19.3.0, name, private, version (+2 more)

### Community 75 - "PortalDtos.cs"
Cohesion: 0.36
Nodes (5): EquipoPortalDto, EstadosDePresupuestoPortal, ItemPresupuestoPortalDto, PresupuestoPortalDto, ReparacionPortalDto

### Community 76 - "ActualizarDatosTecnicosHandlerTests"
Cohesion: 0.18
Nodes (3): ActualizarDatosTecnicosCommand, SeguimientoClienteHandlersTests, ActualizarDatosTecnicosHandlerTests

### Community 78 - "EntregarOrdenHandlerTests"
Cohesion: 0.20
Nodes (5): EntregarOrdenCommand, AutorizacionTests, Endpoints, EntregarOrdenHandlerTests, OrigenesEntregables

### Community 79 - "orden-detalle.test.tsx"
Cohesion: 0.35
Nodes (11): json(), me(), mocks, orden, PERMISOS_ESTADO, stubApi(), stubCambioDeEstado(), stubDatosTecnicos() (+3 more)

### Community 80 - "ReparacionesConfiguraciones.cs"
Cohesion: 0.27
Nodes (3): DispositivoConfiguration, RolConfiguration, PuntoIOS.Infrastructure.Persistence.Configurations

### Community 81 - "scripts"
Cohesion: 0.25
Nodes (8): scripts, build, dev, lint, start, test, test:e2e, typecheck

### Community 82 - "Session state (auto-saved — last known reality)"
Cohesion: 0.40
Nodes (4): Recent commits, Resume, Session state (auto-saved — last known reality), Uncommitted changes

### Community 84 - "useAuth"
Cohesion: 0.06
Nodes (54): nextConfig, ClienteRoute(), Detalle(), ClientesRoute(), PanelPage(), Detalle(), OrdenRoute(), ReparacionesRoute() (+46 more)

### Community 86 - "Theory"
Cohesion: 0.13
Nodes (6): PageRequest, Page, PageSize, Skip, PageRequestTests, RegistrarEntregaTests

### Community 88 - "DependencyInjection.AddInfrastructure"
Cohesion: 0.13
Nodes (3): IClienteRepositorio, RegistrarUsuarioHandler, DependencyInjection

### Community 89 - "Program.cs"
Cohesion: 0.17
Nodes (4): Program, AssemblyMarker, PuntoIOS.Infrastructure, PuntoIOS.Api.Extensions

### Community 90 - "IReadOnlyDictionary"
Cohesion: 0.15
Nodes (8): ChecklistDto, Permisos, MetodosDePago, OpcionesDeGarantia, TiposDeItemPresupuesto, EstadosDeReparacion, TiposDeDesbloqueo, TiposDeReparacion

### Community 92 - "VersionDePresupuesto"
Cohesion: 0.10
Nodes (16): ItemDePresupuesto, VersionDePresupuesto, CreadoEn, CreadoPorUsuarioId, Id, Items, LocalId, Numero (+8 more)

### Community 94 - "PostgresFixture"
Cohesion: 0.11
Nodes (4): PostgresReadyCheck, PostgresFixture, ConnectionString, PuntoIOS.Api.Health

### Community 95 - "ConsultarPortalHandler.HandleAsync"
Cohesion: 0.48
Nodes (3): ConsultarPortalCommand, ConsultarPortalHandler, PortalDto

### Community 97 - "RecibirEquipoRequest"
Cohesion: 0.38
Nodes (4): CrearDispositivoRequest, ChecklistRequest, RecibirEquipoRequest, ChecklistYFotosEndpointTests

### Community 99 - "@playwright/test"
Cohesion: 0.29
Nodes (3): CORS, @playwright/test@^1.64.1, @playwright/test

### Community 100 - "PatronDesbloqueo"
Cohesion: 0.43
Nodes (5): centro(), PatronDesbloqueo(), Props, PUNTOS, Editor()

### Community 104 - "DispositivoValidacion.Validar"
Cohesion: 0.16
Nodes (5): EmailValidator, ClienteResumenDto, ClienteValidacion, DispositivoValidacion, PuntoIOS.Application.Common.Validation

### Community 105 - "eslint.config.mjs"
Cohesion: 0.33
Nodes (5): eslintConfig, eslint@^9, eslint-config-next@16.4.5, eslint, eslint-config-next

### Community 108 - "PortalEndpointTests.El_json_real_no_contiene_datos_privados"
Cohesion: 0.22
Nodes (4): ConsultaPortalRequest, AyudasPortal, PortalEndpointTests, PortalLimitesEndpointTests

## Knowledge Gaps
- **207 isolated node(s):** `Validacion`, `NoEncontrado`, `Conflicto`, `DemasiadasSolicitudes`, `Valor` (+202 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 586 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **35 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `Fase 6 — Reparación, entrega y garantía` connect `3. Fases` to `DateTimeOffset`, `reparaciones/api.ts`?**
  _High betweenness centrality (0.276) - this node is a cross-community bridge._
- **What connects `Validacion`, `NoEncontrado`, `Conflicto` to the rest of the system?**
  _207 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `Punto iOS — Software Design Document (SDD)` be split into smaller, more focused modules?**
  _Cohesion score 0.09090909090909091 - nodes in this community are weakly interconnected._
- **Why does `CobroYGarantiaDeEntrega` connect `DateTimeOffset` to `3. Fases`?**
  _High betweenness centrality (0.270) - this node is a cross-community bridge._
- **Should `PuntoIOS.ArchitectureTests.csproj` be split into smaller, more focused modules?**
  _Cohesion score 0.06387921022067364 - nodes in this community are weakly interconnected._
- **Why does `entregar()` connect `reparaciones/api.ts` to `3. Fases`?**
  _High betweenness centrality (0.247) - this node is a cross-community bridge._
- **Should `3. Fases` be split into smaller, more focused modules?**
  _Cohesion score 0.09523809523809523 - nodes in this community are weakly interconnected._