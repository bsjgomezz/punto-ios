# Graph Report - Punto iOS  (2026-11-12)

## Corpus Check
- 265 files · ~92,842 words
- Verdict: corpus is large enough that graph structure adds value.
- Unclassified: 8 file(s) not represented in the graph (top: (none) 5, .example 1, .ico 1)

## Summary
- 2180 nodes · 7111 edges · 111 communities (74 shown, 37 thin omitted)
- Extraction: 92% EXTRACTED · 8% INFERRED · 0% AMBIGUOUS · INFERRED: 584 edges (avg confidence: 0.84)
- Token cost: 0 input · 0 output

## Graph Freshness
- Built from commit: `ca61c760`
- Run `git rev-parse HEAD` and compare to check if the graph is stale.
- Run `graphify update .` after code changes (no API cost).

## Community Hubs (Navigation)
- Punto iOS — Software Design Document (SDD)
- PuntoIOS.ArchitectureTests.csproj
- 3. Fases
- 0001-decisiones-iniciales.md
- MigrationBuilder
- Dispositivo
- use-remote-checks.ts
- cliente-detalle.tsx
- Instrucciones para Codex / Claude Code — Punto iOS
- Punto iOS
- PostgresReadyCheck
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
- UsuariosController.cs
- PuntoIOS.Domain.Reparaciones
- Fact
- PuntoIOS.Domain.Auditoria
- Resultado
- ReparacionesEndpointTests.OrdenesDeDosTecnicosAsync
- dispositivo-form.tsx
- ChecklistYFotosTests
- Rol
- DispositivoDto
- OrdenRepoEnMemoria
- VersionDePresupuesto
- IClassFixture
- reparaciones/api.ts
- IdentificarUsuarioHandler.cs
- TestApi.CrearAsync
- MaquinaDeEstadosTests
- TestApi.CrearAsync
- LocalUnico
- microsoft_entityframeworkcore
- OrdenReparacion
- Cliente
- UsuarioLocalClaims.AsociarAsync
- DispositivosController.cs
- IReadOnlyList
- List
- LayerDependencyTests
- RegistroAuditoria
- RelojFijo
- Permiso
- ReparacionesEndpointTests.cs
- EntregarOrdenEndpointTests
- puntoios_application_common_results
- package.json
- ObtenerUsuarioActualHandler
- Guid
- PuntoIOS.Application.Features.Identidad.ObtenerUsuarioActual
- EntityTypeBuilder
- login-form.tsx
- IAuditoriaRepositorio
- DatosTecnicosEndpointTests.OrdenAsync
- CrearClienteHandlerTests
- ServiceCollectionExtensions.AddCasosDeUso
- Usuario.Registrar
- vitest
- IRolRepositorio.ListarAsync
- CrearVersionPresupuestoHandlerTests
- HttpClient
- CurrentUser
- RecibirEquipoHandler.HandleAsync
- OrdenReparacionDto
- Theory
- PuntoIOS.Application.Common.Security
- RecibirEquipoHandlerTests
- RegistrarUsuarioHandler.HandleAsync
- EntregarOrdenHandlerTests
- orden-detalle.test.tsx
- ReparacionesConfiguraciones.cs
- Session state (auto-saved — last known reality)
- DotEnv
- useAuth
- RegistrarEntregaTests
- DependencyInjection.AddInfrastructure
- Program.cs
- IReadOnlyDictionary
- FotoOrden
- ArgumentException
- Theory
- PostgresFixture
- IDispositivoRepositorio
- PagedResult
- RecibirEquipoRequest
- CambiarEstadoOrdenHandlerTests
- FotoOrden
- ClienteRepositorio.cs
- Guid
- CifradoConDataProtection
- PermisoConfiguration
- EmailValidator.cs
- PuntoIosDbContextModelSnapshot

## God Nodes (most connected - your core abstractions)
1. `OrdenReparacionDto` - 67 edges
2. `OrdenReparacion` - 60 edges
3. `OrdenDetalle()` - 50 edges
4. `PuntoIosDbContext` - 42 edges
5. `PuntoIOS.Domain.Identidad` - 40 edges
6. `PuntoIOS.Domain.Auditoria` - 39 edges
7. `Usuario` - 39 edges
8. `VersionDePresupuesto` - 37 edges
9. `ReparacionesController` - 34 edges
10. `Cliente` - 31 edges

## Surprising Connections (you probably didn't know these)
- `Fase 6 — Reparación, entrega y garantía` --references--> `CobroYGarantiaDeEntrega`  [INFERRED]
  docs/ROADMAP.md → backend/src/PuntoIOS.Infrastructure/Persistence/Migrations/20261112190315_CobroYGarantiaDeEntrega.Designer.cs
- `Fase 6 — Reparación, entrega y garantía` --references--> `entregar()`  [INFERRED]
  docs/ROADMAP.md → frontend/src/features/reparaciones/orden-detalle.tsx
- `montoEnPantalla()` --calls--> `formatearMonto()`  [EXTRACTED]
  frontend/src/features/reparaciones/orden-detalle.test.tsx → frontend/src/features/reparaciones/api.ts
- `TestApi` --references--> `Program`  [EXTRACTED]
  backend/tests/PuntoIOS.IntegrationTests/TestApi.cs → backend/src/PuntoIOS.Api/Program.cs
- `ReparacionesController` --references--> `CambiarEstadoOrdenHandler`  [EXTRACTED]
  backend/src/PuntoIOS.Api/Controllers/ReparacionesController.cs → backend/src/PuntoIOS.Application/Features/Reparaciones/CambiarEstado/CambiarEstadoOrdenHandler.cs

## Import Cycles
- None detected.

## Communities (111 total, 37 thin omitted)

### Community 0 - "Punto iOS — Software Design Document (SDD)"
Cohesion: 0.09
Nodes (21): 10. Notificaciones internas, 11. PWA y offline, 12. API, 13. Seguridad y auditoría, 14. Pruebas, 15. Diseño visual, 16. Observabilidad, 17. Definition of Done por slice (+13 more)

### Community 1 - "PuntoIOS.ArchitectureTests.csproj"
Cohesion: 0.06
Nodes (35): net10.0, Microsoft.EntityFrameworkCore.Design (10.0.14), net10.0, Microsoft.NET.Sdk, net10.0, Microsoft.NET.Sdk, net10.0, Microsoft.EntityFrameworkCore.Design (10.0.14) (+27 more)

### Community 2 - "3. Fases"
Cohesion: 0.10
Nodes (20): 1. Ciclo de cada slice, 2. Hitos de uso real, 3. Fases, 4. Flujos E2E mínimos (Playwright), 5. Definition of Done, 6. Estrategia Git, Fase 10 — Accesorios, repuestos e inventario, Fase 11 — Finanzas → Hito C (+12 more)

### Community 4 - "MigrationBuilder"
Cohesion: 0.08
Nodes (13): InicialIdentidad, ClientesYLocales, AuditoriaYEdicionClientes, DispositivosDeClientes, CodigoSeguimientoClientes, OrdenesDeReparacion, ChecklistYFotosDeOrdenes, PermisoCambiarEstado (+5 more)

### Community 5 - "Dispositivo"
Cohesion: 0.12
Nodes (14): Dispositivo, Almacenamiento, ClienteId, Color, CreadoEn, CreadoPorUsuarioId, Id, ImeiSerie (+6 more)

### Community 6 - "use-remote-checks.ts"
Cohesion: 0.15
Nodes (14): Home(), REMOTE_CHECKS, RemoteCheckId, Row, RowState, StatusBoard(), subscribeToConnection(), useOnline() (+6 more)

### Community 7 - "cliente-detalle.tsx"
Cohesion: 0.10
Nodes (31): IngresarPage(), BackLink(), EstadoMe, useMe(), actualizarCliente(), CambioDeCampo, Cliente, crearCliente() (+23 more)

### Community 8 - "Instrucciones para Codex / Claude Code — Punto iOS"
Cohesion: 0.50
Nodes (3): Instrucciones para Codex / Claude Code — Punto iOS, Primer encargo, Reglas de trabajo

### Community 9 - "Punto iOS"
Cohesion: 0.25
Nodes (7): Cómo ejecutar, Documentación, Estado, Estructura, Pruebas, Punto iOS, Requisitos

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
Cohesion: 0.09
Nodes (16): IUsuarioRepositorio, Usuario, Activo, CreadoEn, Email, FirebaseUid, Id, Nombre (+8 more)

### Community 16 - "PuntoIosDbContext"
Cohesion: 0.11
Nodes (14): DesignTimeDbContextFactory, PuntoIosDbContext, Auditoria, Clientes, Dispositivos, FotosOrden, LocalActualId, Locales (+6 more)

### Community 19 - "ServiceCollectionExtensions.cs"
Cohesion: 0.08
Nodes (4): ActualizarClienteRequest, EntregarOrdenRequest, ResponderPresupuestoRequest, PuntoIOS.Application.Features.Clientes.SeguimientoCliente

### Community 20 - "auth-provider.tsx"
Cohesion: 0.13
Nodes (17): dependencies, firebase@^13.2.0, next@16.4.5, react@19.3.0, body, display, metadata, RootLayout() (+9 more)

### Community 22 - "seguimiento-cliente.tsx"
Cohesion: 0.18
Nodes (20): formatoFecha, Props, SeguimientoCliente(), conToken(), enviarPorWhatsapp(), generar(), ver(), ana (+12 more)

### Community 23 - "UsuariosController.cs"
Cohesion: 0.10
Nodes (12): RolesController, ObtenerClienteHandler, ListarRolesHandler, PuntoIOS.Application.Common.Results, PuntoIOS.UnitTests.Identidad, PuntoIOS.Application.Features.Identidad.ActualizarUsuario, PuntoIOS.Application.Features.Identidad.RegistrarUsuario, PuntoIOS.Application.Features.Identidad (+4 more)

### Community 24 - "PuntoIOS.Domain.Reparaciones"
Cohesion: 0.11
Nodes (11): PuntoIOS.Application.Features.Reparaciones.ConsultarOrdenes, PuntoIOS.Application.Features.Reparaciones.ResponderPresupuesto, PuntoIOS.Application.Features.Reparaciones.VerDesbloqueo, PuntoIOS.Application.Features.Reparaciones.EntregarOrden, PuntoIOS.Application.Features.Reparaciones.RecibirEquipo, PuntoIOS.Application.Features.Reparaciones.ActualizarDatosTecnicos, PuntoIOS.Application.Features.Reparaciones.CambiarEstado, PuntoIOS.Application.Features.Dispositivos.Puertos (+3 more)

### Community 26 - "PuntoIOS.Domain.Auditoria"
Cohesion: 0.13
Nodes (10): PuntoIOS.Application.Features.Reparaciones.CrearVersionPresupuesto, PuntoIOS.UnitTests.Clientes, PuntoIOS.Application.Features.Clientes.ActualizarCliente, PuntoIOS.Application.Features.Dispositivos, PuntoIOS.Application.Features.Clientes.CrearCliente, PuntoIOS.Application.Features.Clientes, PuntoIOS.Application.Features.Auditoria.Puertos, PuntoIOS.Application.Features.Clientes.HistorialCliente (+2 more)

### Community 27 - "Resultado"
Cohesion: 0.17
Nodes (10): ResultadoExtensions, Error, Resultado, Error, EsExitoso, Valor, TipoError, Conflicto (+2 more)

### Community 29 - "dispositivo-form.tsx"
Cohesion: 0.13
Nodes (22): Coincidencia, actualizarDispositivo(), crearDispositivo(), DatosDispositivo, Dispositivo, EdicionDispositivo, listarDispositivos(), NuevoDispositivo (+14 more)

### Community 30 - "ChecklistYFotosTests"
Cohesion: 0.09
Nodes (11): FormatoDeImagen, IAlmacenDeArchivos, ArchivoDeFoto, ObtenerFotoHandler, CodigoSeguimiento, ChecklistIngreso, ItemChecklist, ItemsDeChecklist (+3 more)

### Community 31 - "Rol"
Cohesion: 0.14
Nodes (10): RolDto, Rol, Descripcion, EsDeSistema, Id, Nombre, Permisos, RolPermiso (+2 more)

### Community 32 - "DispositivoDto"
Cohesion: 0.42
Nodes (3): ActualizarDispositivoRequest, CrearDispositivoRequest, DispositivosEndpointTests

### Community 33 - "OrdenRepoEnMemoria"
Cohesion: 0.14
Nodes (6): OrdenReparacionRepositorio, OrdenRepoEnMemoria, Fotos, Guardados, Ordenes, VersionesPresupuesto

### Community 34 - "VersionDePresupuesto"
Cohesion: 0.13
Nodes (14): ResponderPresupuestoCommand, VersionDePresupuesto, CreadoEn, CreadoPorUsuarioId, Id, Items, LocalId, Numero (+6 more)

### Community 35 - "IClassFixture"
Cohesion: 0.20
Nodes (3): RegistrarUsuarioRequest, HealthEndpointTests, UsuariosEndpointTests

### Community 36 - "reparaciones/api.ts"
Cohesion: 0.05
Nodes (87): actualizarDatosTecnicos(), AVISO_FECHA_ESTIMADA, cambiarEstadoDeOrden(), Checklist, CHECKLIST_CATALOGO, crearVersionPresupuesto(), DatosTecnicos, entregarOrden() (+79 more)

### Community 37 - "IdentificarUsuarioHandler.cs"
Cohesion: 0.25
Nodes (9): EstadoIdentificacion, Autorizado, Desactivado, NoRegistrado, IdentificarUsuarioHandler, ResultadoIdentificacion, Desactivado, NoRegistrado (+1 more)

### Community 38 - "TestApi.CrearAsync"
Cohesion: 0.22
Nodes (4): CrearClienteRequest, EquipoNuevoRequest, ClientesEndpointTests, SeguimientoClienteEndpointTests

### Community 40 - "TestApi.CrearAsync"
Cohesion: 0.11
Nodes (4): UsuarioActualDto, MeEndpointTests, TestApi, Servicios

### Community 41 - "LocalUnico"
Cohesion: 0.17
Nodes (10): ILocalActual, LocalId, Local, Id, Nombre, LocalesDeSistema, LocalUnico, LocalId (+2 more)

### Community 43 - "OrdenReparacion"
Cohesion: 0.06
Nodes (33): OrdenReparacion, ChecklistItems, ClienteId, ComponentesAfectados, CreadoEn, CreadoPorUsuarioId, DesbloqueoCifrado, DesbloqueoTipo (+25 more)

### Community 44 - "Cliente"
Cohesion: 0.08
Nodes (19): ActualizarClienteCommand, ClienteValidacion, Cliente, Apellido, CodigoSeguimientoCifrado, CodigoSeguimientoGeneradoEn, CodigoSeguimientoHuella, CreadoEn (+11 more)

### Community 46 - "DispositivosController.cs"
Cohesion: 0.21
Nodes (8): HistorialDeAuditoria, PuntoIOS.Application.Features.Dispositivos.HistorialDispositivo, PuntoIOS.Application.Features.Dispositivos.CrearDispositivo, PuntoIOS.Application.Features.Dispositivos.ActualizarDispositivo, PuntoIOS.Application.Features.Dispositivos.ListarDispositivos, PuntoIOS.Application.Features.Dispositivos.RevelarImei, PuntoIOS.Application.Features.Auditoria, PuntoIOS.Application.Features.Dispositivos.ObtenerDispositivo

### Community 47 - "IReadOnlyList"
Cohesion: 0.08
Nodes (9): IDirectorioDeUsuarios, UsuarioResumen, ListarTecnicosHandler, DirectorioDeUsuarios, DispositivoRepositorio, DirectorioFijo, DispositivoRepoEnMemoria, Dispositivos (+1 more)

### Community 48 - "List"
Cohesion: 0.32
Nodes (5): CrearVersionPresupuestoRequest, ItemPresupuestoRequest, ItemPresupuestoDto, VersionDePresupuestoDto, PresupuestoEndpointTests

### Community 50 - "RegistroAuditoria"
Cohesion: 0.12
Nodes (15): AccionesAuditadas, EntidadesAuditadas, RegistroAuditoria, Accion, Cambios, Entidad, EntidadId, Fecha (+7 more)

### Community 51 - "RelojFijo"
Cohesion: 0.35
Nodes (3): ActualizarDispositivoCommand, CrearDispositivoCommand, DispositivoHandlersTests

### Community 52 - "Permiso"
Cohesion: 0.50
Nodes (3): Permiso, Codigo, Descripcion

### Community 53 - "ReparacionesEndpointTests.cs"
Cohesion: 0.22
Nodes (6): RolesDeSistema, PuntoIOS.Api.Controllers, PuntoIOS.IntegrationTests, PuntoIOS.Application.Features.Identidad.Puertos, PuntoIOS.Domain.Identidad, PuntoIOS.Application.Features.Reparaciones

### Community 55 - "puntoios_application_common_results"
Cohesion: 0.22
Nodes (4): PuntoIOS.Application.Features.Reparaciones.ListarVersionesPresupuesto, PuntoIOS.Application.Features.Reparaciones.Puertos, PuntoIOS.Application.Common.Archivos, PuntoIOS.Infrastructure.Archivos

### Community 56 - "package.json"
Cohesion: 0.05
Nodes (42): CORS, eslintConfig, react-dom@19.3.0, devDependencies, eslint@^9, eslint-config-next@16.4.5, jsdom@^30.1.3, @playwright/test@^1.64.1 (+34 more)

### Community 57 - "ObtenerUsuarioActualHandler"
Cohesion: 0.54
Nodes (3): ObtenerUsuarioActualHandler, FakeAccessor, ObtenerUsuarioActualHandlerTests

### Community 58 - "Guid"
Cohesion: 0.13
Nodes (6): TipoReparacionDto, UsuariosController, ClienteDto, DispositivoDto, ListarUsuariosHandler, UsuarioDto

### Community 59 - "PuntoIOS.Application.Features.Identidad.ObtenerUsuarioActual"
Cohesion: 0.13
Nodes (10): PagedResult, TotalPages, PageRequest, Page, PageSize, Skip, PagedResultTests, PageRequestTests (+2 more)

### Community 60 - "EntityTypeBuilder"
Cohesion: 0.18
Nodes (7): ClienteConfiguration, DispositivoConfiguration, LocalConfiguration, RolConfiguration, UsuarioConfiguration, OrdenReparacionConfiguration, VersionDePresupuestoConfiguration

### Community 61 - "login-form.tsx"
Cohesion: 0.19
Nodes (12): OjoAbierto(), OjoCerrado(), PasswordInput(), Props, describeAuthError(), LoginForm(), onGoogle(), onSubmit() (+4 more)

### Community 62 - "IAuditoriaRepositorio"
Cohesion: 0.21
Nodes (23): ICifradoDeDatos, ActualizarClienteHandler, CrearClienteHandler, HistorialClienteHandler, ConsultarCodigoSeguimientoHandler, GenerarCodigoSeguimientoHandler, ActualizarDispositivoHandler, CrearDispositivoHandler (+15 more)

### Community 64 - "CrearClienteHandlerTests"
Cohesion: 0.31
Nodes (3): CrearClienteCommand, EquipoNuevo, CrearClienteHandlerTests

### Community 65 - "ServiceCollectionExtensions.AddCasosDeUso"
Cohesion: 0.07
Nodes (3): ClientesController, MeController, ReparacionesController

### Community 66 - "Usuario.Registrar"
Cohesion: 0.35
Nodes (3): ActualizarUsuarioCommand, RegistrarUsuarioCommand, GestionDeUsuariosTests

### Community 67 - "vitest"
Cohesion: 0.05
Nodes (27): mocks, ana, Handler, historial, mocks, ana, Handler, mocks (+19 more)

### Community 68 - "IRolRepositorio.ListarAsync"
Cohesion: 0.32
Nodes (4): ActualizarUsuarioHandler, IRolRepositorio, RolRepositorio, RolRepositorioEnMemoria

### Community 69 - "CrearVersionPresupuestoHandlerTests"
Cohesion: 0.26
Nodes (5): CrearVersionPresupuestoCommand, ItemPresupuestoInput, AlmacenEnMemoria, Archivos, CrearVersionPresupuestoHandlerTests

### Community 72 - "RecibirEquipoHandler.HandleAsync"
Cohesion: 0.12
Nodes (7): ClienteResumenDto, IClienteRepositorio, CodigoSeguimientoDto, ImeiDto, DispositivoValidacion, ArmadorDeOrdenes, CambioDeCampo

### Community 75 - "PuntoIOS.Application.Common.Security"
Cohesion: 0.16
Nodes (5): FirebaseClaims, ICurrentUserAccessor, PuntoIOS.Application.Features.Identidad.IdentificarUsuario, PuntoIOS.Application.Common.Security, PuntoIOS.Api.Authentication

### Community 76 - "RecibirEquipoHandlerTests"
Cohesion: 0.09
Nodes (12): ActualizarDatosTecnicosCommand, DesbloqueoDto, LocalFijo, LocalId, UsuarioFijo, CifradoDePrueba, SeguimientoClienteHandlersTests, RelojFijo (+4 more)

### Community 77 - "RegistrarUsuarioHandler.HandleAsync"
Cohesion: 0.20
Nodes (3): InicializadorBaseDeDatos, Roles, UsuarioTests

### Community 78 - "EntregarOrdenHandlerTests"
Cohesion: 0.40
Nodes (3): EntregarOrdenCommand, EntregarOrdenHandlerTests, OrigenesEntregables

### Community 79 - "orden-detalle.test.tsx"
Cohesion: 0.31
Nodes (12): json(), me(), mocks, montoEnPantalla(), orden, PERMISOS_ESTADO, stubApi(), stubCambioDeEstado() (+4 more)

### Community 82 - "Session state (auto-saved — last known reality)"
Cohesion: 0.40
Nodes (4): Recent commits, Resume, Session state (auto-saved — last known reality), Uncommitted changes

### Community 84 - "useAuth"
Cohesion: 0.08
Nodes (30): nextConfig, ClienteRoute(), Detalle(), ClientesRoute(), PanelPage(), Detalle(), OrdenRoute(), ReparacionesRoute() (+22 more)

### Community 88 - "DependencyInjection.AddInfrastructure"
Cohesion: 0.12
Nodes (3): ServiceCollectionExtensions, RegistrarUsuarioHandler, DependencyInjection

### Community 89 - "Program.cs"
Cohesion: 0.18
Nodes (4): Program, AssemblyMarker, PuntoIOS.Infrastructure, PuntoIOS.Api.Extensions

### Community 90 - "IReadOnlyDictionary"
Cohesion: 0.12
Nodes (9): ChecklistDto, Permisos, MetodosDePago, OpcionesDeGarantia, MaquinaDeEstados, TiposDeItemPresupuesto, EstadosDeReparacion, TiposDeDesbloqueo (+1 more)

### Community 91 - "FotoOrden"
Cohesion: 0.20
Nodes (9): FotoOrden, CreadoEn, CreadoPorUsuarioId, Id, LocalId, OrdenId, Ruta, Tamano (+1 more)

### Community 92 - "ArgumentException"
Cohesion: 0.25
Nodes (3): ItemDePresupuesto, VersionDePresupuestoTests, ItemsInvalidos

### Community 95 - "IDispositivoRepositorio"
Cohesion: 0.60
Nodes (5): DispositivosController, HistorialDispositivoHandler, ListarDispositivosHandler, ObtenerDispositivoHandler, IDispositivoRepositorio

### Community 96 - "PagedResult"
Cohesion: 0.12
Nodes (6): RegistroHistorialDto, IAuditoriaRepositorio, ClienteRepositorio, ClienteRepoEnMemoria, Clientes, Guardados

### Community 97 - "RecibirEquipoRequest"
Cohesion: 0.40
Nodes (3): ChecklistRequest, RecibirEquipoRequest, ChecklistYFotosEndpointTests

### Community 100 - "ClienteRepositorio.cs"
Cohesion: 0.33
Nodes (3): BuscarClientesHandler, PuntoIOS.Application.Features.Clientes.Puertos, PuntoIOS.Application.Features.Clientes.BuscarClientes

### Community 101 - "Guid"
Cohesion: 0.15
Nodes (4): FotoDto, FiltroDeOrdenes, RecibirEquipoCommand, ListarOrdenesHandlerTests

## Knowledge Gaps
- **190 isolated node(s):** `Id`, `LocalId`, `Entidad`, `EntidadId`, `Accion` (+185 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 534 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **37 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `Fase 6 — Reparación, entrega y garantía` connect `3. Fases` to `MigrationBuilder`, `reparaciones/api.ts`?**
  _High betweenness centrality (0.317) - this node is a cross-community bridge._
- **What connects `Id`, `LocalId`, `Entidad` to the rest of the system?**
  _190 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `Punto iOS — Software Design Document (SDD)` be split into smaller, more focused modules?**
  _Cohesion score 0.09090909090909091 - nodes in this community are weakly interconnected._
- **Why does `CobroYGarantiaDeEntrega` connect `MigrationBuilder` to `microsoft_entityframeworkcore`, `3. Fases`, `Guid`?**
  _High betweenness centrality (0.312) - this node is a cross-community bridge._
- **Should `PuntoIOS.ArchitectureTests.csproj` be split into smaller, more focused modules?**
  _Cohesion score 0.059800664451827246 - nodes in this community are weakly interconnected._
- **Why does `entregar()` connect `reparaciones/api.ts` to `3. Fases`?**
  _High betweenness centrality (0.296) - this node is a cross-community bridge._
- **Should `3. Fases` be split into smaller, more focused modules?**
  _Cohesion score 0.09523809523809523 - nodes in this community are weakly interconnected._