# Graph Report - Punto iOS  (2026-11-29)

## Corpus Check
- 446 files · ~237,049 words
- Verdict: corpus is large enough that graph structure adds value.
- Unclassified: 10 file(s) not represented in the graph (top: (none) 5, .css 2, .example 1)

## Summary
- 4355 nodes · 16069 edges · 162 communities (112 shown, 50 thin omitted)
- Extraction: 91% EXTRACTED · 9% INFERRED · 0% AMBIGUOUS · INFERRED: 1382 edges (avg confidence: 0.84)
- Token cost: 0 input · 0 output

## Graph Freshness
- Built from commit: `c3914d82`
- Run `git rev-parse HEAD` and compare to check if the graph is stale.
- Run `graphify update .` after code changes (no API cost).

## Community Hubs (Navigation)
- Punto iOS — Software Design Document (SDD)
- PuntoIOS.ArchitectureTests.csproj
- 3. Fases
- 0001-decisiones-iniciales.md
- EntregarOrdenEndpointTests
- Dispositivo.Registrar
- use-remote-checks.ts
- portal-seguimiento.tsx
- Instrucciones para Codex / Claude Code — Punto iOS
- Punto iOS
- VersionDePresupuesto
- postgres
- CLAUDE.md
- compilerOptions
- http
- celular-detalle.tsx
- PuntoIosDbContext
- PuntoIOS.Application/AssemblyMarker.cs
- PuntoIOS.Domain/AssemblyMarker.cs
- ServiceCollectionExtensions.cs
- DateTimeOffset
- seguimiento-cliente.tsx
- SolicitudAcceso
- ConsultarPortalHandlerTests
- CancellationToken
- Fact
- microsoft_entityframeworkcore
- RecibirEquipoRequest
- api/client.ts
- Theory
- LocalFijo
- useAuth
- OrdenReparacion.ActualizarDatosTecnicos
- puntoios_application_common_results
- MotivoDeRechazoDeRespuesta
- reparaciones/api.ts
- GastoReacondicionamiento
- ResponderPresupuestoPortalHandlerTests
- ChecklistYFotosTests
- TestApi.CrearAsync
- LocalUnico
- CelularPublicoDto
- OrdenReparacion
- Cliente
- TestApi.cs
- UsuariosController.cs
- CodigoSeguimiento.Generar
- List
- LayerDependencyTests
- PuntoIOS.Domain.Auditoria
- Error
- Resultado
- PortalEndpointTests.cs
- equipo.ts
- IClassFixture
- vitest
- Task
- Guid
- usuarios-page.test.tsx
- EntityTypeBuilder
- login-form.tsx
- CambioDeCampo
- DatosTecnicosEndpointTests.OrdenAsync
- PuntoIosDbContext
- RegistrarUsuarioHandler.HandleAsync
- useAuth
- MigrationBuilder
- CrearVersionPresupuestoHandlerTests
- CatalogoPublicoEndpointTests
- selector-de-proveedor.tsx
- CambioDeCampo
- CelularEnVenta
- DirectorioFijo
- UsuarioFijo
- Cliente
- api/client.ts
- EntregarOrdenHandlerTests
- equipos/[id]/page.tsx
- Proveedor
- NotificacionesEnHandlersTests
- Session state (auto-saved — last known reality)
- DotEnv
- NotificadorDeReparaciones
- NotificacionesEndpointTests.El_flujo_de_una_reparacion_avisa_a_quien_corresponde_y_nunca_a_quien_hizo_la_accion
- catalogo-publico.tsx
- DependencyInjection.AddInfrastructure
- IReadOnlyDictionary
- ResponderPresupuestoHandlerTests
- auth-provider.tsx
- EncabezadosDelPortalAttribute
- celular-detalle.test.tsx
- FotoCelular
- PagedResult
- equipos/[id]/page.tsx
- MaquinaDeEstadosTests
- FotoOrden
- CurrentUser
- RecibirEquipoHandlerTests
- microsoft_entityframeworkcore
- CostosDeCelularTests
- AccionDeEstado
- CelularDto
- backend
- InlineData
- AyudasPortal.CrearClienteAsync
- DispositivoRepoEnMemoria
- Rol
- NotificadorDeReparacionesTests
- CelularEnVentaTests
- ChecklistYFotosEndpointTests
- Notificacion
- DispositivoHandlersTests
- PageRequest
- CifradoConDataProtection
- OrdenReparacion.Recibir
- IReadOnlyDictionary
- RegistroAuditoria
- EliminarPresupuestoHandlerTests
- ActualizarUsuarioHandler.cs
- ResponderPresupuestoPortalHandler.HandleAsync
- AuditoriaRepoEnMemoria
- orden-detalle.test.tsx
- LimitesDelCatalogoPublico.PorIp
- EstadosDeReparacion
- PuntoIOS.Domain.Celulares
- next
- ControlDeIntentosTests
- ICurrentUserAccessor
- package.json
- CrearClienteHandlerTests
- Usar Punto iOS desde internet con el backend en la PC
- NotificacionTests
- Usuario.Registrar
- devDependencies
- PostgresFixture
- Encargo para OpenCode — S23.3 Portal del cliente (Fase 8b)
- Permiso
- FormatoDeImagen.Detectar
- PortalDtos.cs
- EstadosDeCelular
- scripts
- ConsultarPortalHandler.HandleAsync
- CatalogosDeCelular.cs
- @playwright/test
- eslint.config.mjs
- vitest.config.mts
- @testing-library/jest-dom

## God Nodes (most connected - your core abstractions)
1. `OrdenReparacion` - 112 edges
2. `OrdenReparacionDto` - 96 edges
3. `VersionDePresupuesto` - 71 edges
4. `OrdenDetalle()` - 71 edges
5. `CelularEnVenta` - 67 edges
6. `CambioDeCampo` - 60 edges
7. `PuntoIosDbContext` - 58 edges
8. `PuntoIOS.Domain.Identidad` - 58 edges
9. `PuntoIOS.Domain.Auditoria` - 56 edges
10. `useAuth()` - 55 edges

## Surprising Connections (you probably didn't know these)
- `Contexto que tenés que leer primero` --references--> `ResponderPresupuestoPortalHandler`  [INFERRED]
  docs/planes/S23.3-portal-del-cliente.md → backend/src/PuntoIOS.Application/Features/Portal/ResponderPresupuesto/ResponderPresupuestoPortalHandler.cs
- `Problemas conocidos` --references--> `CatalogoPublico()`  [INFERRED]
  docs/USO-REMOTO.md → frontend/src/features/catalogo/catalogo-publico.tsx
- `Fase 7 — Portal de seguimiento y notificaciones → Hito A` --references--> `NotificacionesInternas`  [INFERRED]
  docs/ROADMAP.md → backend/src/PuntoIOS.Infrastructure/Persistence/Migrations/20261126162337_NotificacionesInternas.Designer.cs
- `Fase 7 — Portal de seguimiento y notificaciones → Hito A` --references--> `RolesGestionYAdmin2`  [INFERRED]
  docs/ROADMAP.md → backend/src/PuntoIOS.Infrastructure/Persistence/Migrations/20261126172524_RolesGestionYAdmin2.Designer.cs
- `Fase 7 — Portal de seguimiento y notificaciones → Hito A` --references--> `SolicitudesDeAcceso`  [INFERRED]
  docs/ROADMAP.md → backend/src/PuntoIOS.Infrastructure/Persistence/Migrations/20261128180900_SolicitudesDeAcceso.Designer.cs

## Import Cycles
- None detected.

## Communities (162 total, 50 thin omitted)

### Community 0 - "Punto iOS — Software Design Document (SDD)"
Cohesion: 0.09
Nodes (21): 10. Notificaciones internas, 11. PWA y offline, 12. API, 13. Seguridad y auditoría, 14. Pruebas, 15. Diseño visual, 16. Observabilidad, 17. Definition of Done por slice (+13 more)

### Community 1 - "PuntoIOS.ArchitectureTests.csproj"
Cohesion: 0.06
Nodes (34): net10.0, Microsoft.EntityFrameworkCore.Design (10.0.14), net10.0, Microsoft.NET.Sdk, net10.0, Microsoft.NET.Sdk, net10.0, Microsoft.EntityFrameworkCore.Design (10.0.14) (+26 more)

### Community 2 - "3. Fases"
Cohesion: 0.08
Nodes (24): CobroYGarantiaDeEntrega, 1. Ciclo de cada slice, 2. Hitos de uso real, 3. Fases, 4. Flujos E2E mínimos (Playwright), 5. Definition of Done, 6. Estrategia Git, Fase 10 — Accesorios, repuestos e inventario (+16 more)

### Community 5 - "Dispositivo.Registrar"
Cohesion: 0.12
Nodes (14): Dispositivo, Almacenamiento, ClienteId, Color, CreadoEn, CreadoPorUsuarioId, Id, ImeiSerie (+6 more)

### Community 6 - "use-remote-checks.ts"
Cohesion: 0.17
Nodes (14): EstadoPage(), metadata, REMOTE_CHECKS, RemoteCheckId, Row, RowState, StatusBoard(), subscribeToConnection() (+6 more)

### Community 7 - "portal-seguimiento.tsx"
Cohesion: 0.05
Nodes (74): decodificar(), metadata, Portal(), SeguimientoRoute(), AVISO_RECHAZO_30_DIAS, avisoDePlazoDevolucion(), avisoDePlazoListo(), avisoDePlazoVencido() (+66 more)

### Community 8 - "Instrucciones para Codex / Claude Code — Punto iOS"
Cohesion: 0.50
Nodes (3): Instrucciones para Codex / Claude Code — Punto iOS, Primer encargo, Reglas de trabajo

### Community 9 - "Punto iOS"
Cohesion: 0.25
Nodes (7): Cómo ejecutar, Documentación, Estado, Estructura, Pruebas, Punto iOS, Requisitos

### Community 10 - "VersionDePresupuesto"
Cohesion: 0.07
Nodes (20): VersionDePresupuesto, CreadoEn, CreadoPorUsuarioId, EliminadaEn, EliminadaPorUsuarioId, EnviadaEn, EnviadaPorUsuarioId, EstaEliminada (+12 more)

### Community 11 - "postgres"
Cohesion: 0.11
Nodes (18): POSTGRES_DB, POSTGRES_PASSWORD, POSTGRES_USER, interval, retries, test, timeout, container_name (+10 more)

### Community 13 - "compilerOptions"
Cohesion: 0.11
Nodes (18): compilerOptions, allowJs, esModuleInterop, incremental, isolatedModules, jsx, lib, module (+10 more)

### Community 14 - "http"
Cohesion: 0.20
Nodes (9): ASPNETCORE_ENVIRONMENT, applicationUrl, commandName, dotnetRunMessages, environmentVariables, launchBrowser, profiles, http (+1 more)

### Community 15 - "celular-detalle.tsx"
Cohesion: 0.05
Nodes (83): ACCESORIOS, actualizarCelular(), agregarGastoDeCelular(), cambiarCostoDeCompra(), cambiarEstadoDeCelular(), Celular, CelularDuplicado, CelularResumen (+75 more)

### Community 16 - "PuntoIosDbContext"
Cohesion: 0.08
Nodes (21): DesignTimeDbContextFactory, InicializadorBaseDeDatos, PuntoIosDbContext, Auditoria, CelularesEnVenta, Clientes, Dispositivos, FotosCelular (+13 more)

### Community 19 - "ServiceCollectionExtensions.cs"
Cohesion: 0.05
Nodes (12): PuntoIOS.Application.Features.Reparaciones.CrearVersionPresupuesto, PuntoIOS.Application.Features.Portal.ResponderPresupuesto, PuntoIOS.Application.Features.Reparaciones.ResponderPresupuesto, PuntoIOS.Application.Features.Reparaciones.EntregarOrden, PuntoIOS.Application.Features.Identidad.EliminarUsuario, PuntoIOS.Application.Features.Reparaciones.CambiarEstado, PuntoIOS.Application.Features.Reparaciones.EnviarPresupuesto, PuntoIOS.Api.Seguridad (+4 more)

### Community 22 - "seguimiento-cliente.tsx"
Cohesion: 0.19
Nodes (19): formatoFecha, Props, SeguimientoCliente(), conToken(), enviarPorWhatsapp(), generar(), ver(), ana (+11 more)

### Community 23 - "SolicitudAcceso"
Cohesion: 0.05
Nodes (30): DescartarSolicitudAccesoCommand, DescartarSolicitudAccesoHandler, EstadoIdentificacion, Autorizado, Desactivado, NoRegistrado, IdentificarUsuarioHandler, ResultadoIdentificacion (+22 more)

### Community 25 - "CancellationToken"
Cohesion: 0.10
Nodes (9): ImeiDto, IProveedorRepositorio, ProveedorRepositorio, UsuarioRepositorio, ConRol, UsuarioRepositorioEnMemoria, ConActividad, Guardados (+1 more)

### Community 28 - "RecibirEquipoRequest"
Cohesion: 0.13
Nodes (5): Program, OrdenResumenDto, ReparacionesEndpointTests, TestApi, Servicios

### Community 29 - "api/client.ts"
Cohesion: 0.07
Nodes (45): Cliente, Coincidencia, crearCliente(), DatosCliente, EquipoNuevo, NuevoCliente, Pagina, TAMANO_PAGINA (+37 more)

### Community 30 - "Theory"
Cohesion: 0.13
Nodes (6): AutorizacionTests, Endpoints, VersionDePresupuestoTests, ItemsInvalidos, ManoDeObraConDatosDeRepuesto, RepuestosInvalidos

### Community 31 - "LocalFijo"
Cohesion: 0.21
Nodes (7): ActualizarCelularCommand, AgregarGastoCommand, CambiarCostoCompraCommand, CostosCelularHandlersTests, UsuarioConPermisos, LocalFijo, LocalId

### Community 32 - "useAuth"
Cohesion: 0.06
Nodes (53): NotificacionesRoute(), contarNoLeidas(), enlaceSeguro(), formatearHoraRelativa(), listarNotificaciones(), marcarLeida(), marcarTodasLeidas(), MESES (+45 more)

### Community 34 - "puntoios_application_common_results"
Cohesion: 0.10
Nodes (10): FiltroDeOrdenes, PlazoDeRetiro, PuntoIOS.Application.Features.Reparaciones.ListarVersionesPresupuesto, PuntoIOS.Application.Features.Reparaciones.Puertos, PuntoIOS.Application.Features.Reparaciones.VerDesbloqueo, PuntoIOS.Application.Features.Celulares.RevelarImei, PuntoIOS.Application.Features.Reparaciones.RecibirEquipo, PuntoIOS.Application.Features.Reparaciones.Fotos (+2 more)

### Community 35 - "MotivoDeRechazoDeRespuesta"
Cohesion: 0.09
Nodes (15): BitacoraDelPortalConLogger, IBitacoraDelPortal, MotivoDeRechazoDeRespuesta, Bloqueado, CodigoConFormatoInvalido, CodigoInexistente, Cupo, FueraDeEsperandoAprobacion (+7 more)

### Community 36 - "reparaciones/api.ts"
Cohesion: 0.04
Nodes (107): actualizarDatosTecnicos(), AVISO_FECHA_ESTIMADA, CALIDADES_SUGERIDAS, cancelarOrden(), Checklist, CHECKLIST_CATALOGO, crearVersionPresupuesto(), DatosTecnicos (+99 more)

### Community 37 - "GastoReacondicionamiento"
Cohesion: 0.13
Nodes (10): GastoReacondicionamientoDto, GastoReacondicionamiento, CelularId, Concepto, CreadoEn, CreadoPorUsuarioId, Id, LocalId (+2 more)

### Community 39 - "ChecklistYFotosTests"
Cohesion: 0.21
Nodes (3): AlmacenEnMemoria, Archivos, ChecklistYFotosTests

### Community 40 - "TestApi.CrearAsync"
Cohesion: 0.08
Nodes (12): ActualizarClienteRequest, CrearClienteRequest, EquipoNuevoRequest, ActualizarDispositivoRequest, ActualizarUsuarioRequest, RegistrarUsuarioRequest, UsuarioActualDto, ClientesEndpointTests (+4 more)

### Community 41 - "LocalUnico"
Cohesion: 0.10
Nodes (13): ILocalActual, LocalId, Local, Id, Nombre, LocalesDeSistema, LocalUnico, LocalId (+5 more)

### Community 42 - "CelularPublicoDto"
Cohesion: 0.15
Nodes (8): CelularPublicoDto, EstadoFisicoPublicoDto, ListarCatalogoPublicoHandler, ObtenerCelularPublicoHandler, ObtenerFotoPublicaHandler, CelularPublicado, ICatalogoPublicoRepositorio, CatalogoPublicoRepositorio

### Community 43 - "OrdenReparacion"
Cohesion: 0.05
Nodes (37): OrdenReparacion, ChecklistItems, ClienteId, ComponentesAfectados, CreadoEn, CreadoPorUsuarioId, DesbloqueoCifrado, DesbloqueoTipo (+29 more)

### Community 44 - "Cliente"
Cohesion: 0.10
Nodes (18): ClienteResumenDto, Cliente, Apellido, CodigoSeguimientoCifrado, CodigoSeguimientoGeneradoEn, CodigoSeguimientoHuella, CreadoEn, CreadoPorUsuarioId (+10 more)

### Community 45 - "TestApi.cs"
Cohesion: 0.06
Nodes (12): FirebaseClaims, ICurrentUserAccessor, ErroresDeProveedores, PuntoIOS.Application.Features.Proveedores.BuscarProveedores, PuntoIOS.Application.Features.Identidad.IdentificarUsuario, PuntoIOS.Application.Features.Proveedores.Puertos, PuntoIOS.Application.Common.Security, PuntoIOS.Application.Features.Proveedores.CrearProveedor (+4 more)

### Community 46 - "UsuariosController.cs"
Cohesion: 0.04
Nodes (20): ConsultaPortalRequest, RespuestaPresupuestoPortalRequest, HoraDeLectura, AssemblyMarker, PuntoIOS.Application.Features.Identidad.ListarSolicitudesAcceso, PuntoIOS.Api.CatalogoPublico, PuntoIOS.UnitTests.Identidad, PuntoIOS.Infrastructure (+12 more)

### Community 47 - "CodigoSeguimiento.Generar"
Cohesion: 0.15
Nodes (3): CodigoSeguimiento, CodigoSeguimientoTests, SeguimientoClienteHandlersTests

### Community 48 - "List"
Cohesion: 0.20
Nodes (8): CrearVersionPresupuestoRequest, ItemPresupuestoRequest, ItemPresupuestoDto, OrdenReparacionDto, VersionDePresupuestoDto, PresupuestoEndpointTests, AyudasProveedores, ResponderPresupuestoEndpointTests

### Community 50 - "PuntoIOS.Domain.Auditoria"
Cohesion: 0.07
Nodes (23): HistorialDeAuditoria, IAuditoriaRepositorio, PuntoIOS.UnitTests.Clientes, PuntoIOS.Application.Features.Clientes.ActualizarCliente, PuntoIOS.Application.Features.Dispositivos.HistorialDispositivo, PuntoIOS.Application.Features.Dispositivos.CrearDispositivo, PuntoIOS.Application.Features.Dispositivos, PuntoIOS.UnitTests.Notificaciones (+15 more)

### Community 51 - "Error"
Cohesion: 0.13
Nodes (5): EmailValidator, CatalogoPublicoErrores, CelularValidacion, ClienteValidacion, PuntoIOS.Application.Common.Validation

### Community 52 - "Resultado"
Cohesion: 0.08
Nodes (5): IAlmacenDeArchivos, ArchivoDeFotoCelular, ArchivoDeFoto, ArmadorDeOrdenes, AlmacenEnDisco

### Community 53 - "PortalEndpointTests.cs"
Cohesion: 0.18
Nodes (7): Permisos, RolesDeSistema, PuntoIOS.Application.Features.Portal.ConsultarPortal, PuntoIOS.Api.Controllers, PuntoIOS.IntegrationTests, PuntoIOS.Domain.Identidad, PuntoIOS.Application.Features.Reparaciones

### Community 54 - "equipo.ts"
Cohesion: 0.15
Nodes (29): DatosParaMetadatos, BotonWhatsApp(), IconoWhatsApp(), FichaPublica(), DatosDeNombre, detalleCorto(), ESCALA_DE_ESTADO, formatearPrecio() (+21 more)

### Community 55 - "IClassFixture"
Cohesion: 0.15
Nodes (5): CrearProveedorRequest, ProveedorDto, HealthEndpointTests, MigracionFlujoSimplificadoTests, ProveedoresEndpointTests

### Community 56 - "vitest"
Cohesion: 0.04
Nodes (35): mocks, equipos, equipoDeEjemplo(), json(), FOTOS_SIN_DEMORA, Handler, iphone, mocks (+27 more)

### Community 57 - "Task"
Cohesion: 0.05
Nodes (22): PortadaDeCelular, RolDto, IDestinatariosDeNotificaciones, CelularRepositorio, DispositivoRepositorio, DestinatariosDeNotificaciones, OrdenReparacionRepositorio, RolRepositorio (+14 more)

### Community 58 - "Guid"
Cohesion: 0.08
Nodes (16): CatalogoPublicoController, ClientesController, DispositivosController, MeController, NotificacionesController, ProveedoresController, ReparacionesController, TipoReparacionDto (+8 more)

### Community 59 - "usuarios-page.test.tsx"
Cohesion: 0.14
Nodes (13): dueno, exEmpleado, GESTION, Handler, json(), me(), mocks, pagina() (+5 more)

### Community 60 - "EntityTypeBuilder"
Cohesion: 0.11
Nodes (12): RegistroAuditoriaConfiguration, CelularEnVentaConfiguration, FotoCelularConfiguration, DispositivoConfiguration, LocalConfiguration, PermisoConfiguration, RolPermisoConfiguration, SolicitudAccesoConfiguration (+4 more)

### Community 61 - "login-form.tsx"
Cohesion: 0.13
Nodes (17): IngresarPage(), BackLink(), OjoAbierto(), OjoCerrado(), PasswordInput(), Props, describeAuthError(), LoginForm() (+9 more)

### Community 64 - "PuntoIosDbContext"
Cohesion: 0.16
Nodes (5): CrearDispositivoRequest, NoRealizarRequest, TerminarRequest, AccionesDeEstadoEndpointTests, AyudasOrdenes

### Community 66 - "RegistrarUsuarioHandler.HandleAsync"
Cohesion: 0.09
Nodes (12): ActualizarUsuarioCommand, ActualizarUsuarioHandler, EliminarUsuarioHandler, ListarRolesHandler, ListarUsuariosHandler, IRolRepositorio, IUsuarioRepositorio, RegistrarUsuarioCommand (+4 more)

### Community 67 - "useAuth"
Cohesion: 0.06
Nodes (44): CelularRoute(), Detalle(), CelularesRoute(), ClienteRoute(), Detalle(), ClientesRoute(), PanelPage(), Detalle() (+36 more)

### Community 68 - "MigrationBuilder"
Cohesion: 0.05
Nodes (19): InicialIdentidad, ClientesYLocales, AuditoriaYEdicionClientes, DispositivosDeClientes, CodigoSeguimientoClientes, ChecklistYFotosDeOrdenes, PermisoCambiarEstado, DatosTecnicosDeOrden (+11 more)

### Community 69 - "CrearVersionPresupuestoHandlerTests"
Cohesion: 0.33
Nodes (3): CrearVersionPresupuestoCommand, ItemPresupuestoInput, CrearVersionPresupuestoHandlerTests

### Community 70 - "CatalogoPublicoEndpointTests"
Cohesion: 0.21
Nodes (3): AgregarGastoRequest, CambiarCostoCompraRequest, CatalogoPublicoEndpointTests

### Community 71 - "selector-de-proveedor.tsx"
Cohesion: 0.24
Nodes (15): buscarProveedores(), crearProveedor(), esProveedor(), limpiarNombreDeProveedor(), normalizarNombreDeProveedor(), Proveedor, ESPERA_SUGERENCIAS_MS, mensajeDeErrorAlAgregar() (+7 more)

### Community 72 - "CambioDeCampo"
Cohesion: 0.13
Nodes (5): CostosCelularDto, FichaDeCelular, DispositivoValidacion, EnvioDePresupuesto, CambioDeCampo

### Community 73 - "CelularEnVenta"
Cohesion: 0.08
Nodes (22): CelularDuplicadoDto, CelularEnVenta, Accesorios, AdmiteCambiosDeCostos, Almacenamiento, Color, CostoCompra, CreadoEn (+14 more)

### Community 75 - "UsuarioFijo"
Cohesion: 0.19
Nodes (6): CambiarEstadoCelularCommand, DatosCelularPedido, ListarCelularesHandler, CrearCelularCommand, CelularesHandlersTests, UsuarioFijo

### Community 76 - "Cliente"
Cohesion: 0.14
Nodes (5): ActualizarClienteCommand, BuscarClientesHandler, ObtenerClienteHandler, IClienteRepositorio, ClienteRepositorio

### Community 77 - "api/client.ts"
Cohesion: 0.11
Nodes (32): actualizarUsuario(), CambioUsuario, crearUsuario(), descartarSolicitud(), eliminarUsuario(), listarRoles(), listarSolicitudes(), listarUsuarios() (+24 more)

### Community 79 - "equipos/[id]/page.tsx"
Cohesion: 0.17
Nodes (17): datosParaMetadatos(), Detalle(), EquipoPage(), generateMetadata(), METADATOS_GENERICOS, VIDA_SIN_DATOS, EquipoPublico, obtenerEquipo() (+9 more)

### Community 80 - "Proveedor"
Cohesion: 0.11
Nodes (16): BuscarProveedoresHandler, CrearProveedorCommand, Proveedor, CreadoEn, CreadoPorUsuarioId, Id, LocalId, Nombre (+8 more)

### Community 81 - "NotificacionesEnHandlersTests"
Cohesion: 0.18
Nodes (6): DirectorioFijo, RelojFijo, Ahora, DestinatariosEnMemoria, Usuarios, NotificacionesEnHandlersTests

### Community 82 - "Session state (auto-saved — last known reality)"
Cohesion: 0.40
Nodes (4): Recent commits, Resume, Session state (auto-saved — last known reality), Uncommitted changes

### Community 84 - "NotificadorDeReparaciones"
Cohesion: 0.11
Nodes (12): NotificadorDeReparaciones, Notificacion, CreadaEn, Enlace, EntidadId, Id, LeidaEn, LocalId (+4 more)

### Community 85 - "NotificacionesEndpointTests.El_flujo_de_una_reparacion_avisa_a_quien_corresponde_y_nunca_a_quien_hizo_la_accion"
Cohesion: 0.22
Nodes (3): EntregarOrdenRequest, NotificacionesEndpointTests, Personal

### Community 86 - "catalogo-publico.tsx"
Cohesion: 0.15
Nodes (23): obtenerCatalogo(), BarraDeFiltros(), CatalogoPublico(), CatalogoVacio(), Estado, esApple(), esIphone(), nombreDelEquipo() (+15 more)

### Community 90 - "IReadOnlyDictionary"
Cohesion: 0.13
Nodes (12): ProblemaConReintento, ResultadoExtensions, Error, Resultado, Error, EsExitoso, Valor, TipoError (+4 more)

### Community 92 - "auth-provider.tsx"
Cohesion: 0.12
Nodes (17): dependencies, firebase@^13.2.0, next@16.4.5, react@19.3.0, body, display, metadata, RootLayout() (+9 more)

### Community 94 - "celular-detalle.test.tsx"
Cohesion: 0.15
Nodes (10): base, costos, Extra, json(), me(), mocks, pagina(), pesos() (+2 more)

### Community 95 - "FotoCelular"
Cohesion: 0.10
Nodes (13): FotoCelular, CelularId, CreadoEn, CreadoPorUsuarioId, EliminadaEn, EliminadaPorUsuarioId, EstaEliminada, Id (+5 more)

### Community 97 - "equipos/[id]/page.tsx"
Cohesion: 0.39
Nodes (5): CatalogoPage(), metadata, EncabezadoPublico(), linkDeWhatsAppGeneral(), PiePublico()

### Community 99 - "FotoOrden"
Cohesion: 0.14
Nodes (12): FotoOrden, CreadoEn, CreadoPorUsuarioId, EliminadaEn, EliminadaPorUsuarioId, EstaEliminada, Id, LocalId (+4 more)

### Community 100 - "CurrentUser"
Cohesion: 0.20
Nodes (6): HttpContextCurrentUserAccessor, UsuarioLocalClaims, CurrentUser, ObtenerUsuarioActualHandler, FakeAccessor, ObtenerUsuarioActualHandlerTests

### Community 101 - "RecibirEquipoHandlerTests"
Cohesion: 0.20
Nodes (6): ICifradoDeDatos, RecibirEquipoCommand, DesbloqueoDto, CifradoDePrueba, RecibirEquipoHandlerTests, Invalidos

### Community 102 - "microsoft_entityframeworkcore"
Cohesion: 0.14
Nodes (3): NotificacionConfiguration, PuntoIOS.Infrastructure.Persistence.Configurations, PuntoIOS.Infrastructure.Persistence

### Community 104 - "AccionDeEstado"
Cohesion: 0.15
Nodes (11): AccionDeEstado, AprobarPresupuesto, Cancelar, EmpezarDiagnostico, Entregar, EnviarPresupuesto, NoRealizar, RechazarPresupuesto (+3 more)

### Community 105 - "CelularDto"
Cohesion: 0.15
Nodes (7): ReordenarFotosRequest, CelularDto, CelularResumenDto, FotoCelularDto, ImeiCelularDto, CelularesEndpointTests, CostosCelularesEndpointTests

### Community 106 - "backend"
Cohesion: 0.07
Nodes (34): defaults, name, runs-on, steps, timeout-minutes, concurrency, cancel-in-progress, group (+26 more)

### Community 108 - "AyudasPortal.CrearClienteAsync"
Cohesion: 0.11
Nodes (11): RecibirEquipoRequest, ResponderPresupuestoRequest, PortalDto, ConcurrenciaDeOrdenesEndpointTests, EliminarPresupuestoEndpointTests, AyudasPortal, PortalEndpointTests, PortalLimitesEndpointTests (+3 more)

### Community 109 - "DispositivoRepoEnMemoria"
Cohesion: 0.15
Nodes (9): ClienteRepoEnMemoria, Clientes, Guardados, DispositivoRepoEnMemoria, Dispositivos, Guardados, ListarOrdenesHandlerTests, OrdenesDePrueba (+1 more)

### Community 110 - "Rol"
Cohesion: 0.15
Nodes (9): Rol, Descripcion, EsDeSistema, Id, Nombre, Permisos, RolPermiso, PermisoCodigo (+1 more)

### Community 113 - "ChecklistYFotosEndpointTests"
Cohesion: 0.38
Nodes (3): ChecklistRequest, FotoDto, ChecklistYFotosEndpointTests

### Community 114 - "Notificacion"
Cohesion: 0.10
Nodes (12): ContarNotificacionesNoLeidasHandler, ListarNotificacionesHandler, MarcarTodasLeidasHandler, NotificacionDto, NotificacionesMarcadasDto, NotificacionesNoLeidasDto, INotificacionRepositorio, NotificacionRepositorio (+4 more)

### Community 115 - "DispositivoHandlersTests"
Cohesion: 0.35
Nodes (3): ActualizarDispositivoCommand, CrearDispositivoCommand, DispositivoHandlersTests

### Community 116 - "PageRequest"
Cohesion: 0.13
Nodes (10): PagedResult, TotalPages, PageRequest, Page, PageSize, Skip, PagedResultTests, PageRequestTests (+2 more)

### Community 118 - "OrdenReparacion.Recibir"
Cohesion: 0.18
Nodes (5): ChecklistIngreso, ItemChecklist, ItemsDeChecklist, ItemDePresupuesto, TiposDeItemPresupuesto

### Community 119 - "IReadOnlyDictionary"
Cohesion: 0.21
Nodes (6): IDirectorioDeUsuarios, UsuarioResumen, ChecklistDto, MetodosDePago, OpcionesDeGarantia, DirectorioDeUsuarios

### Community 120 - "RegistroAuditoria"
Cohesion: 0.14
Nodes (12): AccionesAuditadas, EntidadesAuditadas, RegistroAuditoria, Accion, Cambios, Entidad, EntidadId, Fecha (+4 more)

### Community 122 - "ActualizarUsuarioHandler.cs"
Cohesion: 0.20
Nodes (5): PuntoIOS.Application.Common.Results, PuntoIOS.Application.Features.Clientes.Puertos, PuntoIOS.Application.Features.Clientes.BuscarClientes, PuntoIOS.Application.Features.Identidad.ActualizarUsuario, PuntoIOS.Application.Features.Clientes.ObtenerCliente

### Community 123 - "ResponderPresupuestoPortalHandler.HandleAsync"
Cohesion: 0.09
Nodes (16): ArmadorDelPortal, ConsultarPortalHandler, Desenlace, Aplicada, FueraDeEsperandoAprobacion, OrdenInexistente, PresupuestoDesactualizado, PresupuestoYaRespondido (+8 more)

### Community 124 - "AuditoriaRepoEnMemoria"
Cohesion: 0.32
Nodes (4): ActualizarDatosTecnicosCommand, AuditoriaRepoEnMemoria, Registros, ActualizarDatosTecnicosHandlerTests

### Community 125 - "orden-detalle.test.tsx"
Cohesion: 0.19
Nodes (13): json(), me(), mocks, montoEnPantalla(), orden, PERMISOS_ESTADO, stubApi(), stubCambioDeEstado() (+5 more)

### Community 126 - "LimitesDelCatalogoPublico.PorIp"
Cohesion: 0.14
Nodes (5): CatalogoPublicoOptions, ConsultasPorMinutoPorIp, FotosPorMinutoPorIp, LimitesDelCatalogoPublico, ServiceCollectionExtensions

### Community 128 - "EstadosDeReparacion"
Cohesion: 0.22
Nodes (4): TiposDeNotificacion, EstadosDeReparacion, TiposDeDesbloqueo, TiposDeReparacion

### Community 129 - "PuntoIOS.Domain.Celulares"
Cohesion: 0.12
Nodes (15): ActualizarCelularRequest, CambiarEstadoCelularRequest, CrearCelularRequest, PuntoIOS.Application.Features.CatalogoPublico.Puertos, PuntoIOS.Application.Features.Celulares.CrearCelular, PuntoIOS.UnitTests.Celulares, PuntoIOS.Application.Features.Celulares.Puertos, PuntoIOS.Domain.Celulares (+7 more)

### Community 130 - "next"
Cohesion: 0.09
Nodes (22): nextConfig, ReparacionesRoute(), metadata, SeguimientoIngresarPage(), buscarClientes(), IngresarCodigo(), mocks, formatearFecha() (+14 more)

### Community 131 - "ControlDeIntentosTests"
Cohesion: 0.06
Nodes (27): PostgresReadyCheck, PortalOptions, ConsultasPorMinutoPorCodigo, ConsultasPorMinutoPorIp, IntentosInvalidosParaBloquear, DecisionDelControl, Permitir, IControlDeIntentosDelPortal (+19 more)

### Community 132 - "ICurrentUserAccessor"
Cohesion: 0.13
Nodes (50): CelularesController, ActualizarCelularHandler, CambiarEstadoCelularHandler, HistorialCelularHandler, ObtenerCelularHandler, AgregarGastoHandler, CambiarCostoCompraHandler, EliminarGastoHandler (+42 more)

### Community 133 - "package.json"
Cohesion: 0.17
Nodes (11): react-dom@19.3.0, tailwindcss@^4, @types/node@^24.19.2, @types/react@^19, name, private, version, react-dom (+3 more)

### Community 135 - "Usar Punto iOS desde internet con el backend en la PC"
Cohesion: 0.33
Nodes (5): Cada vez que se quiera usar, Configuración que esto requiere, Dirección del backend, Problemas conocidos, Usar Punto iOS desde internet con el backend en la PC

### Community 140 - "Usuario.Registrar"
Cohesion: 0.10
Nodes (15): EliminarUsuarioCommand, Usuario, Activo, CreadoEn, Email, FirebaseUid, Id, Nombre (+7 more)

### Community 141 - "devDependencies"
Cohesion: 0.18
Nodes (11): devDependencies, jsdom@^30.1.3, @tailwindcss/turbopack@^4, @testing-library/react@^16.3.3, @types/react-dom@^19, typescript@^5, vitest@^5.1.0, jsdom (+3 more)

### Community 143 - "Encargo para OpenCode — S23.3 Portal del cliente (Fase 8b)"
Cohesion: 0.22
Nodes (8): Al terminar, Backend, Contexto que tenés que leer primero, Encargo para OpenCode — S23.3 Portal del cliente (Fase 8b), Frontend (portal del cliente), Qué construir, Reglas, Verificación (corré todo y anotá los resultados reales)

### Community 144 - "Permiso"
Cohesion: 0.50
Nodes (3): Permiso, Codigo, Descripcion

### Community 145 - "FormatoDeImagen.Detectar"
Cohesion: 0.25
Nodes (3): FormatoDeImagen, PuntoIOS.Application.Common.Archivos, PuntoIOS.Infrastructure.Archivos

### Community 146 - "PortalDtos.cs"
Cohesion: 0.31
Nodes (6): EquipoPortalDto, EstadosDePresupuestoPortal, ItemPresupuestoPortalDto, MotivosDeDevolucionDelPortal, PresupuestoPortalDto, ReparacionPortalDto

### Community 148 - "scripts"
Cohesion: 0.25
Nodes (8): scripts, build, dev, lint, start, test, test:e2e, typecheck

### Community 154 - "CatalogosDeCelular.cs"
Cohesion: 0.29
Nodes (3): AccesoriosDeCelular, EstadosFisicos, MaquinaDeEstadosDeCelular

### Community 155 - "@playwright/test"
Cohesion: 0.29
Nodes (3): CORS, @playwright/test@^1.64.1, @playwright/test

### Community 159 - "eslint.config.mjs"
Cohesion: 0.33
Nodes (5): eslintConfig, eslint@^9, eslint-config-next@16.4.5, eslint, eslint-config-next

## Knowledge Gaps
- **338 isolated node(s):** `Aplicada`, `Repetida`, `OrdenInexistente`, `SinPresupuestoVigente`, `PresupuestoDesactualizado` (+333 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 953 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **50 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `Fase 8 — Celulares y catálogo` connect `LocalUnico` to `3. Fases`, `MigrationBuilder`, `CatalogoPublicoEndpointTests`, `CelularPublicoDto`, `EstadosDeCelular`, `catalogo-publico.tsx`?**
  _High betweenness centrality (0.237) - this node is a cross-community bridge._
- **What connects `Aplicada`, `Repetida`, `OrdenInexistente` to the rest of the system?**
  _338 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `Punto iOS — Software Design Document (SDD)` be split into smaller, more focused modules?**
  _Cohesion score 0.09090909090909091 - nodes in this community are weakly interconnected._
- **Why does `CatalogoPublico()` connect `catalogo-publico.tsx` to `equipos/[id]/page.tsx`, `Usar Punto iOS desde internet con el backend en la PC`, `LocalUnico`, `equipo.ts`, `vitest`?**
  _High betweenness centrality (0.232) - this node is a cross-community bridge._
- **Should `PuntoIOS.ArchitectureTests.csproj` be split into smaller, more focused modules?**
  _Cohesion score 0.06387921022067364 - nodes in this community are weakly interconnected._
- **Why does `react` connect `useAuth` to `useAuth`, `next`, `reparaciones/api.ts`, `package.json`, `use-remote-checks.ts`, `portal-seguimiento.tsx`, `selector-de-proveedor.tsx`, `api/client.ts`, `equipos/[id]/page.tsx`, `celular-detalle.tsx`, `api/client.ts`, `catalogo-publico.tsx`, `equipo.ts`, `seguimiento-cliente.tsx`, `vitest`, `auth-provider.tsx`, `login-form.tsx`?**
  _High betweenness centrality (0.121) - this node is a cross-community bridge._
- **Should `3. Fases` be split into smaller, more focused modules?**
  _Cohesion score 0.08307692307692308 - nodes in this community are weakly interconnected._