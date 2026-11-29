# Graph Report - Punto iOS  (2026-11-29)

## Corpus Check
- 362 files · ~166,319 words
- Verdict: corpus is large enough that graph structure adds value.
- Unclassified: 9 file(s) not represented in the graph (top: (none) 5, .example 1, .ico 1)

## Summary
- 3355 nodes · 11814 edges · 149 communities (92 shown, 57 thin omitted)
- Extraction: 92% EXTRACTED · 8% INFERRED · 0% AMBIGUOUS · INFERRED: 989 edges (avg confidence: 0.84)
- Token cost: 0 input · 0 output

## Graph Freshness
- Built from commit: `97bb79c4`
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
- RegistrarUsuarioHandler.HandleAsync
- PuntoIosDbContext
- PuntoIOS.Application/AssemblyMarker.cs
- PuntoIOS.Domain/AssemblyMarker.cs
- ServiceCollectionExtensions.cs
- seguimiento-cliente.tsx
- SolicitudAcceso
- ConsultarPortalHandlerTests
- Fact
- Fact
- PuntoIOS.Infrastructure.Persistence.Migrations
- ReparacionesEndpointTests.OrdenesDeDosTecnicosAsync
- cliente-form.tsx
- CodigoSeguimiento.Generar
- IOrdenReparacionRepositorio
- useAuth
- Proveedor
- puntoios_application_common_results
- MotivoDeRechazoDeRespuesta
- reparaciones/api.ts
- ClienteRepoEnMemoria
- ResponderPresupuestoPortalHandlerTests
- ChecklistYFotosTests
- TestApi.CrearAsync
- LocalUnico
- ArgumentException
- OrdenReparacion
- Cliente
- TestApi.cs
- PuntoIOS.Domain.Identidad
- Guid
- List
- LayerDependencyTests
- PuntoIOS.UnitTests.Notificaciones
- LocalFijo
- ObtenerFotoHandler.HandleAsync
- PortalEndpointTests.cs
- EntregarOrdenEndpointTests
- ControlDeIntentosTests.cs
- package.json
- Task
- Guid
- usuarios-page.test.tsx
- EntityTypeBuilder
- login-form.tsx
- VersionDePresupuesto
- DatosTecnicosEndpointTests.OrdenAsync
- NotificacionesEndpointTests
- ServiceCollectionExtensions.AddCasosDeUso
- Usuario.Registrar
- vitest
- NotificacionesInternas
- CrearVersionPresupuestoHandlerTests
- HttpResponseMessage
- selector-de-proveedor.tsx
- Resultado
- Proveedor.Registrar
- DirectorioFijo
- PortalDtos.cs
- DispositivoRepoEnMemoria
- react
- EntregarOrdenHandlerTests
- EliminarPresupuestoHandlerTests
- Desenlace
- NotificacionesEnHandlersTests
- Session state (auto-saved — last known reality)
- DotEnv
- useAuth
- PageRequest
- DependencyInjection.AddInfrastructure
- IReadOnlyDictionary
- Usuario
- Rol
- EncabezadosDelPortalAttribute
- CrearClienteHandlerTests
- ResponderPresupuestoPortalHandler
- PagedResult
- PuntoIOS.Domain.Reparaciones
- CambiarEstadoOrdenHandlerTests
- FotoOrden
- IClassFixture
- RecibirEquipoHandlerTests
- CifradoConDataProtection
- OrdenReparacion.CambiarEstado
- Error
- JsonElement
- backend
- Theory
- AyudasPortal.CrearClienteAsync
- Usuario.Registrar
- Notificacion
- PuntoIOS.Domain.Clientes
- ProveedoresTests.cs
- INotificacionRepositorio
- RegistrarEntregaTests
- NotificacionTests
- PostgresFixture
- RegistroAuditoria
- ResponderPresupuestoPortalHandler.HandleAsync
- CurrentUser
- SeguimientoClienteHandlersTests
- FormatoDeImagen.Detectar
- ListarOrdenesHandlerTests
- EliminarUsuarioHandlerTests
- SolicitudAccesoRepositorioEnMemoria
- ICifradoDeDatos
- auth-provider.tsx
- OrdenesDeReparacion
- Usar Punto iOS desde internet con el backend en la PC
- PuntoIosDbContextModelSnapshot

## God Nodes (most connected - your core abstractions)
1. `OrdenReparacion` - 85 edges
2. `OrdenReparacionDto` - 80 edges
3. `PuntoIosDbContext` - 63 edges
4. `OrdenDetalle()` - 60 edges
5. `VersionDePresupuesto` - 56 edges
6. `useAuth()` - 45 edges
7. `ResponderPresupuestoPortalHandlerTests` - 42 edges
8. `OrdenRepoEnMemoria` - 40 edges
9. `ConsultarPortalHandlerTests` - 39 edges
10. `IOrdenReparacionRepositorio` - 38 edges

## Surprising Connections (you probably didn't know these)
- `Fase 6 — Reparación, entrega y garantía` --references--> `CobroYGarantiaDeEntrega`  [INFERRED]
  docs/ROADMAP.md → backend/src/PuntoIOS.Infrastructure/Persistence/Migrations/20261112190315_CobroYGarantiaDeEntrega.Designer.cs
- `Fase 7 — Portal de seguimiento y notificaciones → Hito A` --references--> `entregar()`  [INFERRED]
  docs/ROADMAP.md → frontend/src/features/reparaciones/orden-detalle.tsx
- `Fase 7 — Portal de seguimiento y notificaciones → Hito A` --references--> `ProveedoresYDetalleDeRepuestos`  [INFERRED]
  docs/ROADMAP.md → backend/src/PuntoIOS.Infrastructure/Persistence/Migrations/20261129033452_ProveedoresYDetalleDeRepuestos.Designer.cs
- `Fase 6 — Reparación, entrega y garantía` --references--> `entregar()`  [INFERRED]
  docs/ROADMAP.md → frontend/src/features/reparaciones/orden-detalle.tsx
- `Fase 7 — Portal de seguimiento y notificaciones → Hito A` --references--> `NotificacionesInternas`  [INFERRED]
  docs/ROADMAP.md → backend/src/PuntoIOS.Infrastructure/Persistence/Migrations/20261126162337_NotificacionesInternas.Designer.cs

## Import Cycles
- None detected.

## Communities (149 total, 57 thin omitted)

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
Nodes (13): InicialIdentidad, ClientesYLocales, AuditoriaYEdicionClientes, DispositivosDeClientes, CodigoSeguimientoClientes, ChecklistYFotosDeOrdenes, PermisoCambiarEstado, DatosTecnicosDeOrden (+5 more)

### Community 5 - "Dispositivo.Registrar"
Cohesion: 0.11
Nodes (14): Dispositivo, Almacenamiento, ClienteId, Color, CreadoEn, CreadoPorUsuarioId, Id, ImeiSerie (+6 more)

### Community 6 - "use-remote-checks.ts"
Cohesion: 0.17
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
Cohesion: 0.06
Nodes (27): PostgresReadyCheck, PortalOptions, ConsultasPorMinutoPorCodigo, ConsultasPorMinutoPorIp, IntentosInvalidosParaBloquear, DecisionDelControl, Permitir, IControlDeIntentosDelPortal (+19 more)

### Community 11 - "postgres"
Cohesion: 0.11
Nodes (18): POSTGRES_DB, POSTGRES_PASSWORD, POSTGRES_USER, interval, retries, test, timeout, container_name (+10 more)

### Community 13 - "compilerOptions"
Cohesion: 0.11
Nodes (18): compilerOptions, allowJs, esModuleInterop, incremental, isolatedModules, jsx, lib, module (+10 more)

### Community 14 - "http"
Cohesion: 0.20
Nodes (9): ASPNETCORE_ENVIRONMENT, applicationUrl, commandName, dotnetRunMessages, environmentVariables, launchBrowser, profiles, http (+1 more)

### Community 15 - "RegistrarUsuarioHandler.HandleAsync"
Cohesion: 0.16
Nodes (6): ActualizarUsuarioHandler, ListarRolesHandler, ListarUsuariosHandler, IRolRepositorio, IUsuarioRepositorio, UsuarioDto

### Community 16 - "PuntoIosDbContext"
Cohesion: 0.08
Nodes (18): DesignTimeDbContextFactory, InicializadorBaseDeDatos, PuntoIosDbContext, Auditoria, Clientes, Dispositivos, FotosOrden, LocalActualId (+10 more)

### Community 19 - "ServiceCollectionExtensions.cs"
Cohesion: 0.07
Nodes (5): PuntoIOS.Application.Features.Reparaciones.CrearVersionPresupuesto, PuntoIOS.Application.Features.Reparaciones.ListarVersionesPresupuesto, PuntoIOS.Api.Seguridad, PuntoIOS.Application.Features.Reparaciones.EliminarPresupuesto, PuntoIOS.Application.Features.Clientes.SeguimientoCliente

### Community 22 - "seguimiento-cliente.tsx"
Cohesion: 0.19
Nodes (19): formatoFecha, Props, SeguimientoCliente(), conToken(), enviarPorWhatsapp(), generar(), ver(), ana (+11 more)

### Community 23 - "SolicitudAcceso"
Cohesion: 0.10
Nodes (10): SolicitudAcceso, CreadaEn, Email, EmailVerificado, FirebaseUid, Id, Nombre, UltimaVezEn (+2 more)

### Community 28 - "ReparacionesEndpointTests.OrdenesDeDosTecnicosAsync"
Cohesion: 0.23
Nodes (3): RecibirEquipoRequest, OrdenResumenDto, ReparacionesEndpointTests

### Community 29 - "cliente-form.tsx"
Cohesion: 0.08
Nodes (30): Coincidencia, Aviso, enviar(), onSubmit(), leerEquipo(), Props, actualizarDispositivo(), crearDispositivo() (+22 more)

### Community 31 - "IOrdenReparacionRepositorio"
Cohesion: 0.23
Nodes (26): ActualizarClienteHandler, CrearClienteHandler, HistorialClienteHandler, ConsultarCodigoSeguimientoHandler, GenerarCodigoSeguimientoHandler, ActualizarDispositivoHandler, CrearDispositivoHandler, HistorialDispositivoHandler (+18 more)

### Community 32 - "useAuth"
Cohesion: 0.06
Nodes (50): contarNoLeidas(), enlaceSeguro(), formatearHoraRelativa(), listarNotificaciones(), marcarLeida(), marcarTodasLeidas(), MESES, Notificacion (+42 more)

### Community 33 - "Proveedor"
Cohesion: 0.12
Nodes (15): BuscarProveedoresHandler, IProveedorRepositorio, Proveedor, CreadoEn, CreadoPorUsuarioId, Id, LocalId, Nombre (+7 more)

### Community 34 - "puntoios_application_common_results"
Cohesion: 0.11
Nodes (13): ICurrentUserAccessor, PuntoIOS.Application.Features.Reparaciones.Puertos, PuntoIOS.Application.Features.Reparaciones.ConsultarOrdenes, PuntoIOS.Application.Features.Reparaciones.ResponderPresupuesto, PuntoIOS.Application.Features.Reparaciones.VerDesbloqueo, PuntoIOS.Application.Features.Reparaciones.EntregarOrden, PuntoIOS.Application.Features.Reparaciones.RecibirEquipo, PuntoIOS.Application.Features.Reparaciones.ActualizarDatosTecnicos (+5 more)

### Community 35 - "MotivoDeRechazoDeRespuesta"
Cohesion: 0.09
Nodes (14): BitacoraDelPortalConLogger, IBitacoraDelPortal, MotivoDeRechazoDeRespuesta, Bloqueado, CodigoConFormatoInvalido, CodigoInexistente, Cupo, FueraDeEsperandoAprobacion (+6 more)

### Community 36 - "reparaciones/api.ts"
Cohesion: 0.04
Nodes (102): Fase 6 — Reparación, entrega y garantía, actualizarDatosTecnicos(), AVISO_FECHA_ESTIMADA, CALIDADES_SUGERIDAS, cambiarEstadoDeOrden(), Checklist, CHECKLIST_CATALOGO, crearVersionPresupuesto() (+94 more)

### Community 37 - "ClienteRepoEnMemoria"
Cohesion: 0.50
Nodes (3): ClienteRepoEnMemoria, Clientes, Guardados

### Community 39 - "ChecklistYFotosTests"
Cohesion: 0.28
Nodes (4): RecibirEquipoCommand, ChecklistIngreso, ItemChecklist, ChecklistYFotosTests

### Community 40 - "TestApi.CrearAsync"
Cohesion: 0.09
Nodes (11): ActualizarClienteRequest, CrearClienteRequest, EquipoNuevoRequest, ActualizarDispositivoRequest, ActualizarUsuarioRequest, RegistrarUsuarioRequest, UsuarioActualDto, ClientesEndpointTests (+3 more)

### Community 41 - "LocalUnico"
Cohesion: 0.17
Nodes (10): ILocalActual, LocalId, Local, Id, Nombre, LocalesDeSistema, LocalUnico, LocalId (+2 more)

### Community 42 - "ArgumentException"
Cohesion: 0.18
Nodes (5): ItemDePresupuesto, VersionDePresupuestoTests, ItemsInvalidos, ManoDeObraConDatosDeRepuesto, RepuestosInvalidos

### Community 43 - "OrdenReparacion"
Cohesion: 0.05
Nodes (33): OrdenReparacion, ChecklistItems, ClienteId, ComponentesAfectados, CreadoEn, CreadoPorUsuarioId, DesbloqueoCifrado, DesbloqueoTipo (+25 more)

### Community 44 - "Cliente"
Cohesion: 0.11
Nodes (16): Cliente, Apellido, CodigoSeguimientoCifrado, CodigoSeguimientoGeneradoEn, CodigoSeguimientoHuella, CreadoEn, CreadoPorUsuarioId, Direccion (+8 more)

### Community 45 - "TestApi.cs"
Cohesion: 0.08
Nodes (6): Program, AssemblyMarker, TestApi, Servicios, PuntoIOS.Infrastructure, PuntoIOS.Api.Extensions

### Community 46 - "PuntoIOS.Domain.Identidad"
Cohesion: 0.05
Nodes (23): ConsultaPortalRequest, RespuestaPresupuestoPortalRequest, IDirectorioDeUsuarios, Permiso, Codigo, Descripcion, RolesDeSistema, DirectorioDeUsuarios (+15 more)

### Community 47 - "Guid"
Cohesion: 0.06
Nodes (15): UsuarioResumen, RolDto, IDestinatariosDeNotificaciones, FotoDto, DispositivoRepositorio, DestinatariosDeNotificaciones, OrdenReparacionRepositorio, OrdenRepoEnMemoria (+7 more)

### Community 48 - "List"
Cohesion: 0.19
Nodes (8): CrearVersionPresupuestoRequest, ItemPresupuestoRequest, ItemPresupuestoDto, OrdenReparacionDto, VersionDePresupuestoDto, PresupuestoEndpointTests, AyudasProveedores, ResponderPresupuestoEndpointTests

### Community 50 - "PuntoIOS.UnitTests.Notificaciones"
Cohesion: 0.20
Nodes (7): HoraDeLectura, PuntoIOS.Application.Features.Notificaciones.Puertos, PuntoIOS.UnitTests.Notificaciones, PuntoIOS.Application.Features.Notificaciones.ConsultarNotificaciones, PuntoIOS.Application.Features.Notificaciones.MarcarLeidas, PuntoIOS.Domain.Notificaciones, PuntoIOS.Application.Features.Notificaciones

### Community 51 - "LocalFijo"
Cohesion: 0.30
Nodes (5): ActualizarDispositivoCommand, CrearDispositivoCommand, DispositivoHandlersTests, LocalFijo, LocalId

### Community 52 - "ObtenerFotoHandler.HandleAsync"
Cohesion: 0.27
Nodes (4): IAlmacenDeArchivos, ArchivoDeFoto, ObtenerFotoHandler, AlmacenEnDisco

### Community 53 - "PortalEndpointTests.cs"
Cohesion: 0.30
Nodes (4): PuntoIOS.Application.Features.Portal.ConsultarPortal, PuntoIOS.Api.Controllers, PuntoIOS.IntegrationTests, PuntoIOS.Application.Features.Reparaciones

### Community 55 - "ControlDeIntentosTests.cs"
Cohesion: 0.38
Nodes (4): PuntoIOS.Application.Features.Portal.Puertos, PuntoIOS.Application.Features.Portal, PuntoIOS.Infrastructure.Portal, PuntoIOS.UnitTests.Portal

### Community 56 - "package.json"
Cohesion: 0.05
Nodes (46): CORS, eslintConfig, dependencies, firebase@^13.2.0, next@16.4.5, react@19.3.0, react-dom@19.3.0, devDependencies (+38 more)

### Community 57 - "Task"
Cohesion: 0.05
Nodes (13): DescartarSolicitudAccesoCommand, DescartarSolicitudAccesoHandler, ListarSolicitudesAccesoHandler, ISolicitudAccesoRepositorio, RegistrarUsuarioHandler, SolicitudAccesoDto, SolicitudAccesoRepositorio, UsuarioRepositorio (+5 more)

### Community 58 - "Guid"
Cohesion: 0.09
Nodes (11): DispositivosController, MeController, NotificacionesController, ProveedoresController, TipoReparacionDto, RolesController, UsuariosController, ClienteDto (+3 more)

### Community 59 - "usuarios-page.test.tsx"
Cohesion: 0.14
Nodes (13): dueno, exEmpleado, GESTION, Handler, json(), me(), mocks, pagina() (+5 more)

### Community 60 - "EntityTypeBuilder"
Cohesion: 0.14
Nodes (10): ClienteConfiguration, DispositivoConfiguration, LocalConfiguration, PermisoConfiguration, RolPermisoConfiguration, UsuarioConfiguration, ProveedorConfiguration, FotoOrdenConfiguration (+2 more)

### Community 61 - "login-form.tsx"
Cohesion: 0.15
Nodes (15): OjoAbierto(), OjoCerrado(), PasswordInput(), Props, describeAuthError(), LoginForm(), onGoogle(), onSubmit() (+7 more)

### Community 62 - "VersionDePresupuesto"
Cohesion: 0.09
Nodes (16): VersionDePresupuesto, CreadoEn, CreadoPorUsuarioId, EliminadaEn, EliminadaPorUsuarioId, EstaEliminada, Id, Items (+8 more)

### Community 65 - "ServiceCollectionExtensions.AddCasosDeUso"
Cohesion: 0.06
Nodes (4): ClientesController, ReparacionesController, ServiceCollectionExtensions, ListarVersionesPresupuestoHandler

### Community 66 - "Usuario.Registrar"
Cohesion: 0.22
Nodes (5): ActualizarUsuarioCommand, RegistrarUsuarioCommand, RolRepositorio, RolRepositorioEnMemoria, GestionDeUsuariosTests

### Community 67 - "vitest"
Cohesion: 0.05
Nodes (36): metadata, SeguimientoIngresarPage(), mocks, mocks, ana, Handler, historial, mocks (+28 more)

### Community 68 - "NotificacionesInternas"
Cohesion: 0.12
Nodes (5): NotificacionesInternas, RolesGestionYAdmin2, SolicitudesDeAcceso, ProveedoresYDetalleDeRepuestos, Fase 7 — Portal de seguimiento y notificaciones → Hito A

### Community 69 - "CrearVersionPresupuestoHandlerTests"
Cohesion: 0.36
Nodes (3): CrearVersionPresupuestoCommand, ItemPresupuestoInput, CrearVersionPresupuestoHandlerTests

### Community 71 - "selector-de-proveedor.tsx"
Cohesion: 0.24
Nodes (15): buscarProveedores(), crearProveedor(), esProveedor(), limpiarNombreDeProveedor(), normalizarNombreDeProveedor(), Proveedor, ESPERA_SUGERENCIAS_MS, mensajeDeErrorAlAgregar() (+7 more)

### Community 72 - "Resultado"
Cohesion: 0.10
Nodes (12): ActualizarClienteCommand, BuscarClientesHandler, ClienteResumenDto, IClienteRepositorio, CodigoSeguimientoDto, DispositivoDto, ImeiDto, DispositivoValidacion (+4 more)

### Community 73 - "Proveedor.Registrar"
Cohesion: 0.24
Nodes (3): CrearProveedorCommand, CrearProveedorHandlerTests, ProveedorTests

### Community 75 - "PortalDtos.cs"
Cohesion: 0.36
Nodes (5): EquipoPortalDto, EstadosDePresupuestoPortal, ItemPresupuestoPortalDto, PresupuestoPortalDto, ReparacionPortalDto

### Community 76 - "DispositivoRepoEnMemoria"
Cohesion: 0.21
Nodes (7): ActualizarDatosTecnicosCommand, AuditoriaRepoEnMemoria, Registros, DispositivoRepoEnMemoria, Dispositivos, Guardados, ActualizarDatosTecnicosHandlerTests

### Community 77 - "react"
Cohesion: 0.13
Nodes (27): actualizarUsuario(), CambioUsuario, crearUsuario(), descartarSolicitud(), eliminarUsuario(), listarSolicitudes(), mensajeDeErrorAlEliminar(), NuevoUsuario (+19 more)

### Community 78 - "EntregarOrdenHandlerTests"
Cohesion: 0.38
Nodes (3): EntregarOrdenCommand, EntregarOrdenHandlerTests, OrigenesEntregables

### Community 80 - "Desenlace"
Cohesion: 0.25
Nodes (8): Desenlace, Aplicada, FueraDeEsperandoAprobacion, OrdenInexistente, PresupuestoDesactualizado, PresupuestoYaRespondido, Repetida, SinPresupuestoVigente

### Community 81 - "NotificacionesEnHandlersTests"
Cohesion: 0.20
Nodes (5): DirectorioFijo, UsuarioFijo, RelojFijo, Ahora, NotificacionesEnHandlersTests

### Community 82 - "Session state (auto-saved — last known reality)"
Cohesion: 0.40
Nodes (4): Recent commits, Resume, Session state (auto-saved — last known reality), Uncommitted changes

### Community 84 - "useAuth"
Cohesion: 0.04
Nodes (76): nextConfig, ClienteRoute(), Detalle(), ClientesRoute(), IngresarPage(), NotificacionesRoute(), PanelPage(), Detalle() (+68 more)

### Community 86 - "PageRequest"
Cohesion: 0.13
Nodes (10): PagedResult, TotalPages, PageRequest, Page, PageSize, Skip, PagedResultTests, PageRequestTests (+2 more)

### Community 88 - "DependencyInjection.AddInfrastructure"
Cohesion: 0.11
Nodes (3): DependencyInjection, AlmacenEnMemoria, Archivos

### Community 90 - "IReadOnlyDictionary"
Cohesion: 0.13
Nodes (12): ProblemaConReintento, ResultadoExtensions, Error, Resultado, Error, EsExitoso, Valor, TipoError (+4 more)

### Community 91 - "Usuario"
Cohesion: 0.15
Nodes (10): Usuario, Activo, CreadoEn, Email, FirebaseUid, Id, Nombre, Rol (+2 more)

### Community 92 - "Rol"
Cohesion: 0.15
Nodes (9): Rol, Descripcion, EsDeSistema, Id, Nombre, Permisos, RolPermiso, PermisoCodigo (+1 more)

### Community 95 - "ResponderPresupuestoPortalHandler"
Cohesion: 0.17
Nodes (5): ResponderPresupuestoPortalHandler, BitacoraEnMemoria, Rechazos, Respuestas, Validas

### Community 97 - "PuntoIOS.Domain.Reparaciones"
Cohesion: 0.10
Nodes (10): ChecklistDto, Permisos, MetodosDePago, OpcionesDeGarantia, MaquinaDeEstados, TiposDeItemPresupuesto, EstadosDeReparacion, TiposDeReparacion (+2 more)

### Community 99 - "FotoOrden"
Cohesion: 0.20
Nodes (9): FotoOrden, CreadoEn, CreadoPorUsuarioId, Id, LocalId, OrdenId, Ruta, Tamano (+1 more)

### Community 101 - "RecibirEquipoHandlerTests"
Cohesion: 0.26
Nodes (4): DesbloqueoDto, CifradoDePrueba, RecibirEquipoHandlerTests, Invalidos

### Community 104 - "Error"
Cohesion: 0.11
Nodes (7): EmailValidator, ClienteValidacion, MarcarNotificacionLeidaHandler, ConsultarPortalHandler, ErroresDeProveedores, ItemsDeChecklist, PuntoIOS.Application.Common.Validation

### Community 105 - "JsonElement"
Cohesion: 0.20
Nodes (6): CrearDispositivoRequest, CrearProveedorRequest, ChecklistRequest, ProveedorDto, ChecklistYFotosEndpointTests, ProveedoresEndpointTests

### Community 106 - "backend"
Cohesion: 0.07
Nodes (34): defaults, name, runs-on, steps, timeout-minutes, concurrency, cancel-in-progress, group (+26 more)

### Community 107 - "Theory"
Cohesion: 0.17
Nodes (4): TiposDeDesbloqueo, AutorizacionTests, Endpoints, RespuestaDePresupuestoTests

### Community 108 - "AyudasPortal.CrearClienteAsync"
Cohesion: 0.12
Nodes (11): ResponderPresupuestoRequest, PortalDto, CambioDeCampo, ConcurrenciaDeOrdenesEndpointTests, EliminarPresupuestoEndpointTests, AyudasPortal, PortalEndpointTests, PortalLimitesEndpointTests (+3 more)

### Community 110 - "Usuario.Registrar"
Cohesion: 0.22
Nodes (3): RolConfiguration, Roles, UsuarioTests

### Community 111 - "Notificacion"
Cohesion: 0.06
Nodes (24): ListarNotificacionesHandler, NotificadorDeReparaciones, ResponderPresupuestoCommand, Notificacion, CreadaEn, Enlace, EntidadId, Id (+16 more)

### Community 112 - "PuntoIOS.Domain.Clientes"
Cohesion: 0.09
Nodes (19): HistorialDeAuditoria, IAuditoriaRepositorio, PuntoIOS.UnitTests.Clientes, PuntoIOS.Application.Features.Clientes.ActualizarCliente, PuntoIOS.Application.Features.Dispositivos.HistorialDispositivo, PuntoIOS.Application.Features.Dispositivos.CrearDispositivo, PuntoIOS.Application.Features.Dispositivos, PuntoIOS.Application.Features.Dispositivos.ActualizarDispositivo (+11 more)

### Community 113 - "ProveedoresTests.cs"
Cohesion: 0.14
Nodes (6): TiposDeNotificacion, PuntoIOS.Application.Features.Proveedores.BuscarProveedores, PuntoIOS.Application.Features.Proveedores.Puertos, PuntoIOS.Application.Features.Proveedores.CrearProveedor, PuntoIOS.Application.Features.Proveedores, PuntoIOS.Domain.Proveedores

### Community 114 - "INotificacionRepositorio"
Cohesion: 0.12
Nodes (7): ContarNotificacionesNoLeidasHandler, MarcarTodasLeidasHandler, NotificacionDto, NotificacionesMarcadasDto, NotificacionesNoLeidasDto, INotificacionRepositorio, NotificacionRepositorio

### Community 120 - "RegistroAuditoria"
Cohesion: 0.13
Nodes (13): AccionesAuditadas, EntidadesAuditadas, RegistroAuditoria, Accion, Cambios, Entidad, EntidadId, Fecha (+5 more)

### Community 123 - "ResponderPresupuestoPortalHandler.HandleAsync"
Cohesion: 0.38
Nodes (3): PortalController, ConsultarPortalCommand, ResponderPresupuestoPortalCommand

### Community 124 - "CurrentUser"
Cohesion: 0.08
Nodes (18): FirebaseClaims, HttpContextCurrentUserAccessor, UsuarioLocalClaims, CurrentUser, EstadoIdentificacion, Autorizado, Desactivado, NoRegistrado (+10 more)

### Community 127 - "FormatoDeImagen.Detectar"
Cohesion: 0.25
Nodes (3): FormatoDeImagen, PuntoIOS.Application.Common.Archivos, PuntoIOS.Infrastructure.Archivos

### Community 129 - "EliminarUsuarioHandlerTests"
Cohesion: 0.27
Nodes (5): EliminarUsuarioCommand, EliminarUsuarioHandler, EliminarUsuarioHandlerTests, PuntoIOS.UnitTests.Identidad, PuntoIOS.Application.Features.Identidad.EliminarUsuario

### Community 131 - "SolicitudAccesoRepositorioEnMemoria"
Cohesion: 0.29
Nodes (6): SolicitudAccesoRepositorioEnMemoria, CantidadSimulada, EmailsRegistrados, Falla, Guardados, Solicitudes

### Community 133 - "auth-provider.tsx"
Cohesion: 0.17
Nodes (13): body, display, metadata, RootLayout(), viewport, AuthContext, AuthContextValue, AuthProvider() (+5 more)

### Community 135 - "Usar Punto iOS desde internet con el backend en la PC"
Cohesion: 0.33
Nodes (5): Cada vez que se quiera usar, Configuración que esto requiere, Dirección del backend, Problemas conocidos, Usar Punto iOS desde internet con el backend en la PC

## Knowledge Gaps
- **270 isolated node(s):** `Autorizado`, `NoRegistrado`, `Desactivado`, `NoRegistrado`, `Desactivado` (+265 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 772 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **57 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `entregar()` connect `reparaciones/api.ts` to `NotificacionesInternas`?**
  _High betweenness centrality (0.294) - this node is a cross-community bridge._
- **What connects `Autorizado`, `NoRegistrado`, `Desactivado` to the rest of the system?**
  _270 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `Punto iOS — Software Design Document (SDD)` be split into smaller, more focused modules?**
  _Cohesion score 0.09090909090909091 - nodes in this community are weakly interconnected._
- **Why does `Fase 7 — Portal de seguimiento y notificaciones → Hito A` connect `NotificacionesInternas` to `3. Fases`, `reparaciones/api.ts`?**
  _High betweenness centrality (0.254) - this node is a cross-community bridge._
- **Should `PuntoIOS.ArchitectureTests.csproj` be split into smaller, more focused modules?**
  _Cohesion score 0.06387921022067364 - nodes in this community are weakly interconnected._
- **Why does `OrdenDetalle()` connect `reparaciones/api.ts` to `vitest`, `useAuth`, `portal-seguimiento.tsx`, `selector-de-proveedor.tsx`?**
  _High betweenness centrality (0.185) - this node is a cross-community bridge._
- **Should `3. Fases` be split into smaller, more focused modules?**
  _Cohesion score 0.10526315789473684 - nodes in this community are weakly interconnected._