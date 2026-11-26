# Graph Report - Punto iOS  (2026-11-26)

## Corpus Check
- 288 files · ~116,127 words
- Verdict: corpus is large enough that graph structure adds value.
- Unclassified: 8 file(s) not represented in the graph (top: (none) 5, .example 1, .ico 1)

## Summary
- 2586 nodes · 8793 edges · 122 communities (78 shown, 44 thin omitted)
- Extraction: 92% EXTRACTED · 8% INFERRED · 0% AMBIGUOUS · INFERRED: 704 edges (avg confidence: 0.84)
- Token cost: 0 input · 0 output

## Graph Freshness
- Built from commit: `afb7f4cd`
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
- microsoft_entityframeworkcore
- ConsultarPortalHandlerTests
- Fact
- puntoios_application_common_results
- PuntoIOS.Infrastructure.Persistence.Migrations
- ReparacionesEndpointTests.OrdenesDeDosTecnicosAsync
- dispositivo-form.tsx
- CodigoSeguimiento.Generar
- Rol
- ResponderPresupuestoPortalHandlerTests
- Guid
- ResponderPresupuestoHandlerTests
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
- RecibirEquipoHandler.HandleAsync
- List
- LayerDependencyTests
- RegistroAuditoria
- LocalFijo
- ChecklistYFotosTests
- PortalEndpointTests.cs
- OrdenReparacionDto
- puntoios_application_features_auditoria_puertos
- package.json
- ObtenerUsuarioActualHandler
- Guid
- PagedResult
- EntityTypeBuilder
- login-form.tsx
- IAuditoriaRepositorio
- DatosTecnicosEndpointTests.OrdenAsync
- HttpClient
- ServiceCollectionExtensions.AddCasosDeUso
- Usuario.Registrar
- vitest
- VersionDePresupuesto
- CrearVersionPresupuestoHandlerTests
- HttpClient
- CurrentUser
- RecibirEquipoHandler.HandleAsync
- ControlDeIntentosEnMemoria
- DirectorioFijo
- PortalDtos.cs
- DispositivoRepoEnMemoria
- RegistrarUsuarioHandler.HandleAsync
- EntregarOrdenHandlerTests
- orden-detalle.test.tsx
- CrearClienteHandlerTests
- TimeSpan
- Session state (auto-saved — last known reality)
- DotEnv
- useAuth
- Theory
- DependencyInjection.AddInfrastructure
- TestApi.cs
- IReadOnlyDictionary
- PageRequest
- VersionDePresupuesto
- EncabezadosDelPortalAttribute
- PostgresFixture
- ResponderPresupuestoPortalHandler.HandleAsync
- Task
- RecibirEquipoRequest
- CambiarEstadoOrdenHandlerTests
- FotoOrden
- DecisionDelControl
- RecibirEquipoHandlerTests
- CifradoConDataProtection
- PermisoConfiguration
- DispositivoValidacion.Validar
- ListarOrdenesHandlerTests
- EstadoDeIp
- FormatoDeImagen.Detectar
- AyudasPortal.CrearClienteAsync
- Desenlace
- PortalOptions
- TrabajoRealizadoDeOrden
- Permiso
- AuditoriaRepoEnMemoria
- ClienteRepoEnMemoria
- ListarVersionesPresupuestoHandler

## God Nodes (most connected - your core abstractions)
1. `OrdenReparacionDto` - 74 edges
2. `OrdenDetalle()` - 51 edges
3. `OrdenReparacion` - 51 edges
4. `ResponderPresupuestoPortalHandlerTests` - 40 edges
5. `Usuario` - 39 edges
6. `PuntoIOS.Domain.Identidad` - 39 edges
7. `ConsultarPortalHandlerTests` - 38 edges
8. `PuntoIosDbContext` - 38 edges
9. `OrdenRepoEnMemoria` - 36 edges
10. `IOrdenReparacionRepositorio` - 35 edges

## Surprising Connections (you probably didn't know these)
- `Fase 6 — Reparación, entrega y garantía` --references--> `CobroYGarantiaDeEntrega`  [INFERRED]
  docs/ROADMAP.md → backend/src/PuntoIOS.Infrastructure/Persistence/Migrations/20261112190315_CobroYGarantiaDeEntrega.Designer.cs
- `Fase 6 — Reparación, entrega y garantía` --references--> `entregar()`  [INFERRED]
  docs/ROADMAP.md → frontend/src/features/reparaciones/orden-detalle.tsx
- `monto()` --calls--> `formatearMonto()`  [EXTRACTED]
  frontend/src/features/portal/portal-seguimiento.test.tsx → frontend/src/features/reparaciones/api.ts
- `montoEnPantalla()` --calls--> `formatearMonto()`  [EXTRACTED]
  frontend/src/features/reparaciones/orden-detalle.test.tsx → frontend/src/features/reparaciones/api.ts
- `TestApi` --references--> `Program`  [EXTRACTED]
  backend/tests/PuntoIOS.IntegrationTests/TestApi.cs → backend/src/PuntoIOS.Api/Program.cs

## Import Cycles
- None detected.

## Communities (122 total, 44 thin omitted)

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
Cohesion: 0.07
Nodes (14): InicialIdentidad, ClientesYLocales, AuditoriaYEdicionClientes, DispositivosDeClientes, CodigoSeguimientoClientes, OrdenesDeReparacion, ChecklistYFotosDeOrdenes, PermisoCambiarEstado (+6 more)

### Community 5 - "Dispositivo"
Cohesion: 0.13
Nodes (13): Dispositivo, Almacenamiento, ClienteId, Color, CreadoEn, CreadoPorUsuarioId, Id, ImeiSerie (+5 more)

### Community 6 - "use-remote-checks.ts"
Cohesion: 0.17
Nodes (14): Home(), REMOTE_CHECKS, RemoteCheckId, Row, RowState, StatusBoard(), subscribeToConnection(), useOnline() (+6 more)

### Community 7 - "portal-seguimiento.tsx"
Cohesion: 0.06
Nodes (52): decodificar(), metadata, Portal(), SeguimientoRoute(), CODIGOS_PARA_ACTUALIZAR, consultarPortal(), consultasEnVuelo, convieneActualizarTrasResponder() (+44 more)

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
Cohesion: 0.08
Nodes (21): ActualizarUsuarioHandler, ListarRolesHandler, IRolRepositorio, IUsuarioRepositorio, Usuario, Activo, CreadoEn, Email (+13 more)

### Community 16 - "PuntoIosDbContext"
Cohesion: 0.11
Nodes (15): DesignTimeDbContextFactory, InicializadorBaseDeDatos, PuntoIosDbContext, Auditoria, Clientes, Dispositivos, FotosOrden, LocalActualId (+7 more)

### Community 19 - "ServiceCollectionExtensions.cs"
Cohesion: 0.05
Nodes (12): ConsultaPortalRequest, RespuestaPresupuestoPortalRequest, EntregarOrdenRequest, ResponderPresupuestoRequest, PuntoIOS.Application.Features.Reparaciones.CrearVersionPresupuesto, PuntoIOS.Application.Features.Reparaciones.ListarVersionesPresupuesto, PuntoIOS.Application.Features.Reparaciones.ResponderPresupuesto, PuntoIOS.Application.Features.Reparaciones.EntregarOrden (+4 more)

### Community 20 - "auth-provider.tsx"
Cohesion: 0.16
Nodes (14): firebase@^13.2.0, body, display, metadata, RootLayout(), viewport, AuthContext, AuthContextValue (+6 more)

### Community 22 - "seguimiento-cliente.tsx"
Cohesion: 0.19
Nodes (19): formatoFecha, Props, SeguimientoCliente(), conToken(), enviarPorWhatsapp(), generar(), ver(), ana (+11 more)

### Community 23 - "microsoft_entityframeworkcore"
Cohesion: 0.12
Nodes (6): PuntoIOS.Infrastructure.Persistence.Configurations, PuntoIOS.Application.Features.Clientes.Puertos, PuntoIOS.Application.Features.Clientes.BuscarClientes, PuntoIOS.Infrastructure.Persistence, PuntoIOS.Application.Features.Identidad.Puertos, PuntoIOS.Domain.Reparaciones

### Community 26 - "puntoios_application_common_results"
Cohesion: 0.08
Nodes (24): HistorialDeAuditoria, IAuditoriaRepositorio, PuntoIOS.UnitTests.Clientes, PuntoIOS.Application.Features.Clientes.ActualizarCliente, PuntoIOS.Application.Features.Dispositivos.HistorialDispositivo, PuntoIOS.Application.Features.Reparaciones.VerDesbloqueo, PuntoIOS.Application.Features.Dispositivos.CrearDispositivo, PuntoIOS.Application.Features.Dispositivos (+16 more)

### Community 29 - "dispositivo-form.tsx"
Cohesion: 0.05
Nodes (55): Coincidencia, DatosCliente, EquipoNuevo, Aviso, ClienteForm(), enviar(), onSubmit(), leerEquipo() (+47 more)

### Community 30 - "CodigoSeguimiento.Generar"
Cohesion: 0.16
Nodes (3): CodigoSeguimiento, CodigoSeguimientoTests, SeguimientoClienteHandlersTests

### Community 31 - "Rol"
Cohesion: 0.15
Nodes (9): Rol, Descripcion, EsDeSistema, Id, Nombre, Permisos, RolPermiso, PermisoCodigo (+1 more)

### Community 33 - "Guid"
Cohesion: 0.06
Nodes (16): ActualizarClienteCommand, UsuarioAutorizado, UsuarioActualDto, IDirectorioDeUsuarios, UsuarioResumen, RolDto, FotoDto, DirectorioDeUsuarios (+8 more)

### Community 35 - "MotivoDeRechazoDeRespuesta"
Cohesion: 0.08
Nodes (17): BitacoraDelPortalConLogger, IBitacoraDelPortal, MotivoDeRechazoDeRespuesta, Bloqueado, CodigoConFormatoInvalido, CodigoInexistente, Cupo, FueraDeEsperandoAprobacion (+9 more)

### Community 36 - "reparaciones/api.ts"
Cohesion: 0.06
Nodes (72): actualizarDatosTecnicos(), AVISO_FECHA_ESTIMADA, cambiarEstadoDeOrden(), Checklist, CHECKLIST_CATALOGO, crearVersionPresupuesto(), DatosTecnicos, entregarOrden() (+64 more)

### Community 37 - "IClassFixture"
Cohesion: 0.16
Nodes (4): RegistrarUsuarioRequest, HealthEndpointTests, SeguimientoClienteEndpointTests, UsuariosEndpointTests

### Community 38 - "TestApi.CrearAsync"
Cohesion: 0.18
Nodes (7): ActualizarClienteRequest, CrearClienteRequest, EquipoNuevoRequest, ActualizarDispositivoRequest, CrearDispositivoRequest, ClientesEndpointTests, DispositivosEndpointTests

### Community 40 - "TestApi.CrearAsync"
Cohesion: 0.13
Nodes (3): MeEndpointTests, TestApi, Servicios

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
Cohesion: 0.11
Nodes (16): Cliente, Apellido, CodigoSeguimientoCifrado, CodigoSeguimientoGeneradoEn, CodigoSeguimientoHuella, CreadoEn, CreadoPorUsuarioId, Direccion (+8 more)

### Community 45 - "UsuarioLocalClaims.AsociarAsync"
Cohesion: 0.12
Nodes (6): FirebaseClaims, HttpContextCurrentUserAccessor, ICurrentUserAccessor, IdentificarUsuarioHandler, PuntoIOS.Application.Common.Security, PuntoIOS.Api.Authentication

### Community 46 - "UsuariosController.cs"
Cohesion: 0.16
Nodes (7): PuntoIOS.Application.Common.Results, PuntoIOS.Application.Features.Identidad.ActualizarUsuario, PuntoIOS.Application.Features.Identidad.RegistrarUsuario, PuntoIOS.Application.Features.Identidad, PuntoIOS.Application.Features.Identidad.ListarUsuarios, PuntoIOS.Application.Features.Clientes.ObtenerCliente, PuntoIOS.Application.Features.Identidad.ListarRoles

### Community 47 - "RecibirEquipoHandler.HandleAsync"
Cohesion: 0.11
Nodes (8): ClienteResumenDto, ObtenerClienteHandler, DispositivoDto, DispositivoValidacion, ListarDispositivosHandler, ObtenerDispositivoHandler, IDispositivoRepositorio, DispositivoRepositorio

### Community 48 - "List"
Cohesion: 0.35
Nodes (5): CrearVersionPresupuestoRequest, ItemPresupuestoRequest, ItemPresupuestoDto, VersionDePresupuestoDto, PresupuestoEndpointTests

### Community 50 - "RegistroAuditoria"
Cohesion: 0.17
Nodes (11): RegistroAuditoria, Accion, Cambios, Entidad, EntidadId, Fecha, Id, LocalId (+3 more)

### Community 51 - "LocalFijo"
Cohesion: 0.24
Nodes (6): ActualizarDispositivoCommand, CrearDispositivoCommand, DispositivoHandlersTests, LocalFijo, LocalId, UsuarioFijo

### Community 52 - "ChecklistYFotosTests"
Cohesion: 0.32
Nodes (5): ChecklistIngreso, ItemChecklist, RelojFijo, Ahora, ChecklistYFotosTests

### Community 53 - "PortalEndpointTests.cs"
Cohesion: 0.20
Nodes (6): RolesDeSistema, PuntoIOS.Api.Controllers, PuntoIOS.IntegrationTests, PuntoIOS.UnitTests.Identidad, PuntoIOS.Domain.Identidad, PuntoIOS.Application.Features.Reparaciones

### Community 54 - "OrdenReparacionDto"
Cohesion: 0.16
Nodes (7): CambiarEstadoRequest, OrdenReparacionDto, AccionesAuditadas, CambioDeCampo, EntidadesAuditadas, EntregarOrdenEndpointTests, ResponderPresupuestoEndpointTests

### Community 55 - "puntoios_application_features_auditoria_puertos"
Cohesion: 0.15
Nodes (8): PuntoIOS.Application.Features.Reparaciones.Puertos, PuntoIOS.Application.Features.Portal.ResponderPresupuesto, PuntoIOS.Application.Features.Reparaciones.ConsultarOrdenes, PuntoIOS.Application.Features.Portal.ConsultarPortal, PuntoIOS.Application.Features.Portal.Puertos, PuntoIOS.Application.Features.Portal, PuntoIOS.Infrastructure.Portal, PuntoIOS.UnitTests.Portal

### Community 56 - "package.json"
Cohesion: 0.06
Nodes (39): CORS, eslintConfig, devDependencies, eslint@^9, eslint-config-next@16.4.5, jsdom@^30.1.3, @playwright/test@^1.64.1, tailwindcss@^4 (+31 more)

### Community 57 - "ObtenerUsuarioActualHandler"
Cohesion: 0.54
Nodes (3): ObtenerUsuarioActualHandler, FakeAccessor, ObtenerUsuarioActualHandlerTests

### Community 58 - "Guid"
Cohesion: 0.10
Nodes (12): ClientesController, DispositivosController, MeController, PortalController, ReparacionesController, TipoReparacionDto, RolesController, UsuariosController (+4 more)

### Community 59 - "PagedResult"
Cohesion: 0.17
Nodes (6): PagedResult, TotalPages, PagedResultTests, PuntoIOS.Application.Common.Pagination, PuntoIOS.UnitTests, PuntoIOS.Application.Features.Identidad.ObtenerUsuarioActual

### Community 60 - "EntityTypeBuilder"
Cohesion: 0.17
Nodes (8): ClienteConfiguration, DispositivoConfiguration, LocalConfiguration, RolConfiguration, UsuarioConfiguration, FotoOrdenConfiguration, OrdenReparacionConfiguration, VersionDePresupuestoConfiguration

### Community 61 - "login-form.tsx"
Cohesion: 0.19
Nodes (12): OjoAbierto(), OjoCerrado(), PasswordInput(), Props, describeAuthError(), LoginForm(), onGoogle(), onSubmit() (+4 more)

### Community 62 - "IAuditoriaRepositorio"
Cohesion: 0.26
Nodes (22): ActualizarClienteHandler, CrearClienteHandler, HistorialClienteHandler, ConsultarCodigoSeguimientoHandler, GenerarCodigoSeguimientoHandler, ActualizarDispositivoHandler, CrearDispositivoHandler, RevelarImeiHandler (+14 more)

### Community 66 - "Usuario.Registrar"
Cohesion: 0.33
Nodes (3): ActualizarUsuarioCommand, RegistrarUsuarioCommand, GestionDeUsuariosTests

### Community 67 - "vitest"
Cohesion: 0.05
Nodes (26): @testing-library/react@^16.3.3, metadata, SeguimientoIngresarPage(), ana, Handler, historial, mocks, ana (+18 more)

### Community 68 - "VersionDePresupuesto"
Cohesion: 0.15
Nodes (12): VersionDePresupuesto, CreadoEn, CreadoPorUsuarioId, Id, Items, LocalId, Numero, OrdenId (+4 more)

### Community 69 - "CrearVersionPresupuestoHandlerTests"
Cohesion: 0.40
Nodes (3): CrearVersionPresupuestoCommand, ItemPresupuestoInput, CrearVersionPresupuestoHandlerTests

### Community 73 - "ControlDeIntentosEnMemoria"
Cohesion: 0.23
Nodes (4): ControlDeIntentosEnMemoria, EntradasEnMemoria, Entrada, Descartada

### Community 75 - "PortalDtos.cs"
Cohesion: 0.36
Nodes (5): EquipoPortalDto, EstadosDePresupuestoPortal, ItemPresupuestoPortalDto, PresupuestoPortalDto, ReparacionPortalDto

### Community 76 - "DispositivoRepoEnMemoria"
Cohesion: 0.29
Nodes (5): ActualizarDatosTecnicosCommand, DispositivoRepoEnMemoria, Dispositivos, Guardados, ActualizarDatosTecnicosHandlerTests

### Community 78 - "EntregarOrdenHandlerTests"
Cohesion: 0.38
Nodes (3): EntregarOrdenCommand, EntregarOrdenHandlerTests, OrigenesEntregables

### Community 79 - "orden-detalle.test.tsx"
Cohesion: 0.31
Nodes (12): json(), me(), mocks, montoEnPantalla(), orden, PERMISOS_ESTADO, stubApi(), stubCambioDeEstado() (+4 more)

### Community 82 - "Session state (auto-saved — last known reality)"
Cohesion: 0.40
Nodes (4): Recent commits, Resume, Session state (auto-saved — last known reality), Uncommitted changes

### Community 84 - "useAuth"
Cohesion: 0.06
Nodes (56): nextConfig, dependencies, next@16.4.5, react@19.3.0, react-dom@19.3.0, ClienteRoute(), Detalle(), ClientesRoute() (+48 more)

### Community 89 - "TestApi.cs"
Cohesion: 0.06
Nodes (13): UsuarioLocalClaims, Program, EstadoIdentificacion, Autorizado, Desactivado, NoRegistrado, ResultadoIdentificacion, Desactivado (+5 more)

### Community 90 - "IReadOnlyDictionary"
Cohesion: 0.07
Nodes (21): ProblemaConReintento, ResultadoExtensions, Error, Resultado, Error, EsExitoso, Valor, TipoError (+13 more)

### Community 91 - "PageRequest"
Cohesion: 0.29
Nodes (5): PageRequest, Page, PageSize, Skip, PageRequestTests

### Community 92 - "VersionDePresupuesto"
Cohesion: 0.13
Nodes (5): AutorizacionTests, Endpoints, VersionDePresupuestoTests, ItemsInvalidos, RespuestaDePresupuestoTests

### Community 95 - "ResponderPresupuestoPortalHandler.HandleAsync"
Cohesion: 0.23
Nodes (4): ArmadorDelPortal, ConsultarPortalHandler, IControlDeIntentosDelPortal, ResponderPresupuestoPortalHandler

### Community 96 - "Task"
Cohesion: 0.10
Nodes (8): ActualizarUsuarioRequest, RegistroHistorialDto, BuscarClientesHandler, IClienteRepositorio, ImeiDto, HistorialDispositivoHandler, ListarUsuariosHandler, ClienteRepositorio

### Community 97 - "RecibirEquipoRequest"
Cohesion: 0.25
Nodes (5): ChecklistRequest, RecibirEquipoRequest, ChecklistYFotosEndpointTests, AlmacenEnMemoria, Archivos

### Community 99 - "FotoOrden"
Cohesion: 0.20
Nodes (9): FotoOrden, CreadoEn, CreadoPorUsuarioId, Id, LocalId, OrdenId, Ruta, Tamano (+1 more)

### Community 100 - "DecisionDelControl"
Cohesion: 0.28
Nodes (7): DecisionDelControl, Permitir, MotivoDeRechazo, Bloqueado, Cupo, Formato, Inexistente

### Community 101 - "RecibirEquipoHandlerTests"
Cohesion: 0.18
Nodes (6): ICifradoDeDatos, RecibirEquipoCommand, DesbloqueoDto, CifradoDePrueba, RecibirEquipoHandlerTests, Invalidos

### Community 104 - "DispositivoValidacion.Validar"
Cohesion: 0.19
Nodes (4): EmailValidator, ClienteValidacion, ItemsDeChecklist, PuntoIOS.Application.Common.Validation

### Community 106 - "EstadoDeIp"
Cohesion: 0.25
Nodes (7): EstadoDeCodigo, Cupo, EstadoDeIp, BloqueadaHasta, Cupo, Fallas, UltimaFalla

### Community 107 - "FormatoDeImagen.Detectar"
Cohesion: 0.25
Nodes (3): FormatoDeImagen, PuntoIOS.Application.Common.Archivos, PuntoIOS.Infrastructure.Archivos

### Community 108 - "AyudasPortal.CrearClienteAsync"
Cohesion: 0.17
Nodes (7): PortalDto, AyudasPortal, PortalEndpointTests, PortalLimitesEndpointTests, AyudasRespuestaPortal, ResponderPresupuestoPortalEndpointTests, ResponderPresupuestoPortalLimitesEndpointTests

### Community 110 - "Desenlace"
Cohesion: 0.25
Nodes (8): Desenlace, Aplicada, FueraDeEsperandoAprobacion, OrdenInexistente, PresupuestoDesactualizado, PresupuestoYaRespondido, Repetida, SinPresupuestoVigente

### Community 111 - "PortalOptions"
Cohesion: 0.29
Nodes (4): PortalOptions, ConsultasPorMinutoPorCodigo, ConsultasPorMinutoPorIp, IntentosInvalidosParaBloquear

### Community 114 - "Permiso"
Cohesion: 0.50
Nodes (3): Permiso, Codigo, Descripcion

### Community 116 - "ClienteRepoEnMemoria"
Cohesion: 0.50
Nodes (3): ClienteRepoEnMemoria, Clientes, Guardados

## Knowledge Gaps
- **226 isolated node(s):** `Bloqueado`, `Cupo`, `SolicitudInvalida`, `CodigoConFormatoInvalido`, `CodigoInexistente` (+221 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 619 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **44 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `Fase 6 — Reparación, entrega y garantía` connect `3. Fases` to `DateTimeOffset`, `reparaciones/api.ts`?**
  _High betweenness centrality (0.291) - this node is a cross-community bridge._
- **What connects `Bloqueado`, `Cupo`, `SolicitudInvalida` to the rest of the system?**
  _226 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `Punto iOS — Software Design Document (SDD)` be split into smaller, more focused modules?**
  _Cohesion score 0.09090909090909091 - nodes in this community are weakly interconnected._
- **Why does `CobroYGarantiaDeEntrega` connect `DateTimeOffset` to `3. Fases`, `PuntoIOS.Infrastructure.Persistence.Migrations`?**
  _High betweenness centrality (0.289) - this node is a cross-community bridge._
- **Should `PuntoIOS.ArchitectureTests.csproj` be split into smaller, more focused modules?**
  _Cohesion score 0.06387921022067364 - nodes in this community are weakly interconnected._
- **Why does `entregar()` connect `reparaciones/api.ts` to `3. Fases`?**
  _High betweenness centrality (0.278) - this node is a cross-community bridge._
- **Should `3. Fases` be split into smaller, more focused modules?**
  _Cohesion score 0.09523809523809523 - nodes in this community are weakly interconnected._