# Graph Report - Punto iOS  (2026-11-29)

## Corpus Check
- 437 files · ~218,655 words
- Verdict: corpus is large enough that graph structure adds value.
- Unclassified: 10 file(s) not represented in the graph (top: (none) 5, .css 2, .example 1)

## Summary
- 4169 nodes · 15199 edges · 157 communities (112 shown, 45 thin omitted)
- Extraction: 92% EXTRACTED · 8% INFERRED · 0% AMBIGUOUS · INFERRED: 1288 edges (avg confidence: 0.84)
- Token cost: 0 input · 0 output

## Graph Freshness
- Built from commit: `4f31cf42`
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
- ControlDeIntentosTests
- postgres
- CLAUDE.md
- compilerOptions
- http
- celular-detalle.tsx
- PuntoIosDbContext
- PuntoIOS.Application/AssemblyMarker.cs
- PuntoIOS.Domain/AssemblyMarker.cs
- ServiceCollectionExtensions.cs
- NotificacionesInternas
- seguimiento-cliente.tsx
- SolicitudAcceso
- ConsultarPortalHandlerTests
- CelularPublicoDto
- Fact
- microsoft_entityframeworkcore
- ReparacionesEndpointTests.OrdenesDeDosTecnicosAsync
- api/client.ts
- FormatoDeImagen.Detectar
- IOrdenReparacionRepositorio
- useAuth
- IClassFixture
- puntoios_application_common_results
- MotivoDeRechazoDeRespuesta
- reparaciones/api.ts
- GastoReacondicionamiento
- ResponderPresupuestoPortalHandlerTests
- ChecklistYFotosTests
- TestApi.CrearAsync
- LocalUnico
- HttpClient
- OrdenReparacion
- Cliente
- TestApi.cs
- PuntoIOS.Domain.Identidad
- Dispositivo
- List
- LayerDependencyTests
- puntoios_domain_clientes
- RegistrarUsuarioHandler.HandleAsync
- ObtenerFotoHandler.HandleAsync
- PortalEndpointTests.cs
- equipo.ts
- ControlDeIntentosTests.cs
- vitest
- IReadOnlyList
- Guid
- usuarios-page.test.tsx
- EntityTypeBuilder
- login-form.tsx
- VersionDePresupuesto
- DatosTecnicosEndpointTests.OrdenAsync
- NotificacionesEndpointTests
- ServiceCollectionExtensions.AddCasosDeUso
- GestionDeUsuariosTests
- RequireAuth
- MigrationBuilder
- CrearVersionPresupuestoHandlerTests
- CatalogoPublicoEndpointTests
- selector-de-proveedor.tsx
- Resultado
- CelularEnVenta
- DirectorioFijo
- LocalFijo
- NotificadorDeReparaciones
- useAuth
- EntregarOrdenHandlerTests
- catalogo/api.ts
- Proveedor
- NotificacionesEnHandlersTests
- Session state (auto-saved — last known reality)
- DotEnv
- tarjeta-equipo.tsx
- FakesNotificaciones.cs
- catalogo-publico.tsx
- DependencyInjection.AddInfrastructure
- IReadOnlyDictionary
- ResponderPresupuestoHandlerTests
- ControlDeIntentosEnMemoria
- EncabezadosDelPortalAttribute
- CrearClienteHandlerTests
- FotoCelular
- Task
- equipos/[id]/page.tsx
- OrdenReparacion.CambiarEstado
- FotoOrden
- DispositivosController.cs
- RecibirEquipoHandlerTests
- microsoft_entityframeworkcore
- CostosDeCelularTests
- DecisionDelControl
- CelularDto
- backend
- Theory
- AyudasPortal.CrearClienteAsync
- DispositivoRepoEnMemoria
- Usuario
- NotificadorDeReparacionesTests
- CelularEnVentaTests
- ProveedoresTests.cs
- Notificacion
- TimeSpan
- PagedResult
- CifradoConDataProtection
- RecibirEquipoHandler.ValidarDatos
- RegistroAuditoria
- CurrentUser
- ResponderPresupuestoPortalHandler.HandleAsync
- IdentificarUsuarioHandler.HandleAsync
- orden-detalle.test.tsx
- LimitesDelCatalogoPublico.PorIp
- scripts
- PuntoIOS.Domain.Celulares
- EstadoDeIp
- ICurrentUserAccessor
- devDependencies
- Rol
- Usar Punto iOS desde internet con el backend en la PC
- DependencyInjection.cs
- Rol
- package.json
- PageRequest
- UsuarioLocalClaims.AsociarAsync
- Usuario.Registrar
- PortalDtos.cs
- Desenlace
- ConsultarPortalHandler.HandleAsync
- @playwright/test
- PostgresFixture
- eslint.config.mjs
- dependencies
- EmailValidator.cs
- vitest.config.mts
- @testing-library/jest-dom

## God Nodes (most connected - your core abstractions)
1. `OrdenReparacion` - 87 edges
2. `PuntoIosDbContext` - 72 edges
3. `OrdenReparacionDto` - 68 edges
4. `CelularEnVenta` - 67 edges
5. `OrdenDetalle()` - 62 edges
6. `useAuth()` - 55 edges
7. `PuntoIOS.Domain.Auditoria` - 51 edges
8. `PuntoIOS.Domain.Identidad` - 48 edges
9. `CambioDeCampo` - 46 edges
10. `react` - 46 edges

## Surprising Connections (you probably didn't know these)
- `Problemas conocidos` --references--> `CatalogoPublico()`  [INFERRED]
  docs/USO-REMOTO.md → frontend/src/features/catalogo/catalogo-publico.tsx
- `Fase 6 — Reparación, entrega y garantía` --references--> `entregar()`  [INFERRED]
  docs/ROADMAP.md → frontend/src/features/reparaciones/orden-detalle.tsx
- `Fase 7 — Portal de seguimiento y notificaciones → Hito A` --references--> `SolicitudesDeAcceso`  [INFERRED]
  docs/ROADMAP.md → backend/src/PuntoIOS.Infrastructure/Persistence/Migrations/20261128180900_SolicitudesDeAcceso.Designer.cs
- `Fase 7 — Portal de seguimiento y notificaciones → Hito A` --references--> `entregar()`  [INFERRED]
  docs/ROADMAP.md → frontend/src/features/reparaciones/orden-detalle.tsx
- `Fase 8 — Celulares y catálogo` --references--> `ILocalActual`  [INFERRED]
  docs/ROADMAP.md → backend/src/PuntoIOS.Application/Common/Multilocal/ILocalActual.cs

## Import Cycles
- None detected.

## Communities (157 total, 45 thin omitted)

### Community 0 - "Punto iOS — Software Design Document (SDD)"
Cohesion: 0.09
Nodes (21): 10. Notificaciones internas, 11. PWA y offline, 12. API, 13. Seguridad y auditoría, 14. Pruebas, 15. Diseño visual, 16. Observabilidad, 17. Definition of Done por slice (+13 more)

### Community 1 - "PuntoIOS.ArchitectureTests.csproj"
Cohesion: 0.06
Nodes (34): net10.0, Microsoft.EntityFrameworkCore.Design (10.0.14), net10.0, Microsoft.NET.Sdk, net10.0, Microsoft.NET.Sdk, net10.0, Microsoft.EntityFrameworkCore.Design (10.0.14) (+26 more)

### Community 2 - "3. Fases"
Cohesion: 0.11
Nodes (18): 1. Ciclo de cada slice, 2. Hitos de uso real, 3. Fases, 4. Flujos E2E mínimos (Playwright), 5. Definition of Done, 6. Estrategia Git, Fase 10 — Accesorios, repuestos e inventario, Fase 11 — Finanzas → Hito C (+10 more)

### Community 5 - "Dispositivo.Registrar"
Cohesion: 0.11
Nodes (14): Dispositivo, Almacenamiento, ClienteId, Color, CreadoEn, CreadoPorUsuarioId, Id, ImeiSerie (+6 more)

### Community 6 - "use-remote-checks.ts"
Cohesion: 0.16
Nodes (14): EstadoPage(), metadata, REMOTE_CHECKS, RemoteCheckId, Row, RowState, StatusBoard(), subscribeToConnection() (+6 more)

### Community 7 - "portal-seguimiento.tsx"
Cohesion: 0.06
Nodes (54): decodificar(), metadata, Portal(), SeguimientoRoute(), CODIGOS_PARA_ACTUALIZAR, consultarPortal(), consultasEnVuelo, convieneActualizarTrasResponder() (+46 more)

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

### Community 15 - "celular-detalle.tsx"
Cohesion: 0.04
Nodes (93): ACCESORIOS, actualizarCelular(), agregarGastoDeCelular(), cambiarCostoDeCompra(), cambiarEstadoDeCelular(), Celular, CelularDuplicado, CelularResumen (+85 more)

### Community 16 - "PuntoIosDbContext"
Cohesion: 0.08
Nodes (20): DesignTimeDbContextFactory, PuntoIosDbContext, Auditoria, CelularesEnVenta, Clientes, Dispositivos, FotosCelular, FotosOrden (+12 more)

### Community 19 - "ServiceCollectionExtensions.cs"
Cohesion: 0.04
Nodes (10): ConsultaPortalRequest, RespuestaPresupuestoPortalRequest, PuntoIOS.Application.Common.Results, PuntoIOS.Api.CatalogoPublico, PuntoIOS.Application.Features.CatalogoPublico, PuntoIOS.Api.Seguridad, PuntoIOS.Application.Features.Clientes.ObtenerCliente, PuntoIOS.Application.Features.Identidad.ListarRoles (+2 more)

### Community 20 - "NotificacionesInternas"
Cohesion: 0.15
Nodes (4): NotificacionesInternas, RolesGestionYAdmin2, ProveedoresYDetalleDeRepuestos, Fase 7 — Portal de seguimiento y notificaciones → Hito A

### Community 22 - "seguimiento-cliente.tsx"
Cohesion: 0.18
Nodes (20): formatoFecha, Props, SeguimientoCliente(), conToken(), enviarPorWhatsapp(), generar(), ver(), ana (+12 more)

### Community 23 - "SolicitudAcceso"
Cohesion: 0.07
Nodes (20): DescartarSolicitudAccesoCommand, DescartarSolicitudAccesoHandler, ListarSolicitudesAccesoHandler, ISolicitudAccesoRepositorio, SolicitudAccesoDto, SolicitudAcceso, CreadaEn, Email (+12 more)

### Community 24 - "ConsultarPortalHandlerTests"
Cohesion: 0.09
Nodes (5): ConsultarPortalCommand, CodigoSeguimiento, CodigoSeguimientoTests, SeguimientoClienteHandlersTests, ConsultarPortalHandlerTests

### Community 25 - "CelularPublicoDto"
Cohesion: 0.19
Nodes (7): CelularPublicoDto, EstadoFisicoPublicoDto, ListarCatalogoPublicoHandler, ObtenerCelularPublicoHandler, CelularPublicado, ICatalogoPublicoRepositorio, CatalogoPublicoRepositorio

### Community 28 - "ReparacionesEndpointTests.OrdenesDeDosTecnicosAsync"
Cohesion: 0.13
Nodes (7): CrearDispositivoRequest, ChecklistRequest, EntregarOrdenRequest, RecibirEquipoRequest, OrdenResumenDto, ChecklistYFotosEndpointTests, ReparacionesEndpointTests

### Community 29 - "api/client.ts"
Cohesion: 0.08
Nodes (36): Cliente, Coincidencia, crearCliente(), DatosCliente, EquipoNuevo, NuevoCliente, TAMANO_PAGINA, Aviso (+28 more)

### Community 30 - "FormatoDeImagen.Detectar"
Cohesion: 0.25
Nodes (3): FormatoDeImagen, PuntoIOS.Application.Common.Archivos, PuntoIOS.Infrastructure.Archivos

### Community 31 - "IOrdenReparacionRepositorio"
Cohesion: 0.20
Nodes (18): HistorialClienteHandler, ListarDispositivosHandler, ArmadorDelPortal, ResponderPresupuestoPortalHandler, ActualizarDatosTecnicosHandler, CambiarEstadoOrdenHandler, HistorialOrdenHandler, ListarOrdenesHandler (+10 more)

### Community 32 - "useAuth"
Cohesion: 0.06
Nodes (52): contarNoLeidas(), enlaceSeguro(), formatearHoraRelativa(), listarNotificaciones(), marcarLeida(), marcarTodasLeidas(), MESES, Notificacion (+44 more)

### Community 33 - "IClassFixture"
Cohesion: 0.16
Nodes (5): CrearProveedorRequest, ProveedorDto, HealthEndpointTests, ProveedoresEndpointTests, SeguimientoClienteEndpointTests

### Community 34 - "puntoios_application_common_results"
Cohesion: 0.12
Nodes (13): HistorialDeAuditoria, PuntoIOS.Application.Features.Reparaciones.ListarVersionesPresupuesto, PuntoIOS.Application.Features.Reparaciones.Puertos, PuntoIOS.Application.Features.Reparaciones.ConsultarOrdenes, PuntoIOS.Application.Features.Reparaciones.VerDesbloqueo, PuntoIOS.Application.Features.Celulares.Puertos, PuntoIOS.Application.Features.Celulares.RevelarImei, PuntoIOS.Application.Features.Reparaciones.EntregarOrden (+5 more)

### Community 35 - "MotivoDeRechazoDeRespuesta"
Cohesion: 0.10
Nodes (14): BitacoraDelPortalConLogger, IBitacoraDelPortal, MotivoDeRechazoDeRespuesta, Bloqueado, CodigoConFormatoInvalido, CodigoInexistente, Cupo, FueraDeEsperandoAprobacion (+6 more)

### Community 36 - "reparaciones/api.ts"
Cohesion: 0.04
Nodes (107): actualizarDatosTecnicos(), AVISO_FECHA_ESTIMADA, CALIDADES_SUGERIDAS, cambiarEstadoDeOrden(), Checklist, CHECKLIST_CATALOGO, crearVersionPresupuesto(), DatosTecnicos (+99 more)

### Community 37 - "GastoReacondicionamiento"
Cohesion: 0.13
Nodes (9): GastoReacondicionamientoDto, GastoReacondicionamiento, CelularId, Concepto, CreadoEn, CreadoPorUsuarioId, Id, LocalId (+1 more)

### Community 40 - "TestApi.CrearAsync"
Cohesion: 0.07
Nodes (12): CrearCelularRequest, ActualizarClienteRequest, CrearClienteRequest, EquipoNuevoRequest, ActualizarDispositivoRequest, ActualizarUsuarioRequest, RegistrarUsuarioRequest, UsuarioActualDto (+4 more)

### Community 41 - "LocalUnico"
Cohesion: 0.17
Nodes (10): ILocalActual, LocalId, Local, Id, Nombre, LocalesDeSistema, LocalUnico, LocalId (+2 more)

### Community 42 - "HttpClient"
Cohesion: 0.17
Nodes (4): Program, CambiarEstadoEndpointTests, TestApi, Servicios

### Community 43 - "OrdenReparacion"
Cohesion: 0.04
Nodes (42): OrdenReparacion, ChecklistItems, ClienteId, ComponentesAfectados, CreadoEn, CreadoPorUsuarioId, DesbloqueoCifrado, DesbloqueoTipo (+34 more)

### Community 44 - "Cliente"
Cohesion: 0.10
Nodes (17): Cliente, Apellido, CodigoSeguimientoCifrado, CodigoSeguimientoGeneradoEn, CodigoSeguimientoHuella, CreadoEn, CreadoPorUsuarioId, Direccion (+9 more)

### Community 45 - "TestApi.cs"
Cohesion: 0.06
Nodes (9): FirebaseClaims, ICurrentUserAccessor, TiposDeNotificacion, EstadosDeReparacion, TiposDeDesbloqueo, TiposDeReparacion, PuntoIOS.Application.Features.Identidad.IdentificarUsuario, PuntoIOS.Application.Common.Security (+1 more)

### Community 46 - "PuntoIOS.Domain.Identidad"
Cohesion: 0.07
Nodes (15): Permiso, Codigo, Descripcion, Permisos, RolesDeSistema, PuntoIOS.Application.Features.Identidad.ListarSolicitudesAcceso, PuntoIOS.UnitTests.Identidad, PuntoIOS.Application.Features.Identidad.ActualizarUsuario (+7 more)

### Community 47 - "Dispositivo"
Cohesion: 0.12
Nodes (5): ClienteResumenDto, DispositivoDto, DispositivoValidacion, ObtenerDispositivoHandler, DispositivoRepositorio

### Community 48 - "List"
Cohesion: 0.19
Nodes (8): CrearVersionPresupuestoRequest, ItemPresupuestoRequest, ItemPresupuestoDto, OrdenReparacionDto, VersionDePresupuestoDto, PresupuestoEndpointTests, AyudasProveedores, ResponderPresupuestoEndpointTests

### Community 50 - "puntoios_domain_clientes"
Cohesion: 0.07
Nodes (19): PuntoIOS.Application.Features.Reparaciones.CrearVersionPresupuesto, PuntoIOS.Application.Features.Portal.ResponderPresupuesto, PuntoIOS.UnitTests.Clientes, PuntoIOS.Application.Features.Clientes.ActualizarCliente, PuntoIOS.Application.Features.Reparaciones.ResponderPresupuesto, PuntoIOS.UnitTests.Notificaciones, PuntoIOS.Application.Features.Reparaciones.RecibirEquipo, PuntoIOS.Application.Features.Reparaciones.ActualizarDatosTecnicos (+11 more)

### Community 51 - "RegistrarUsuarioHandler.HandleAsync"
Cohesion: 0.16
Nodes (6): ActualizarUsuarioHandler, ListarRolesHandler, ListarUsuariosHandler, IRolRepositorio, IUsuarioRepositorio, UsuarioDto

### Community 52 - "ObtenerFotoHandler.HandleAsync"
Cohesion: 0.18
Nodes (6): IAlmacenDeArchivos, ArchivoDeFotoCelular, ArchivoDeFoto, AlmacenEnDisco, AlmacenEnMemoria, Archivos

### Community 53 - "PortalEndpointTests.cs"
Cohesion: 0.18
Nodes (8): PuntoIOS.Application.Features.Clientes.Puertos, PuntoIOS.Application.Features.Clientes.BuscarClientes, PuntoIOS.Infrastructure.Persistence, PuntoIOS.Application.Features.Portal.ConsultarPortal, PuntoIOS.Api.Controllers, PuntoIOS.IntegrationTests, PuntoIOS.Application.Features.Identidad.ObtenerUsuarioActual, PuntoIOS.Application.Features.Reparaciones

### Community 54 - "equipo.ts"
Cohesion: 0.15
Nodes (28): DatosParaMetadatos, Estado, FichaPublica(), DatosDeNombre, detalleCorto(), esApple(), ESCALA_DE_ESTADO, esIphone() (+20 more)

### Community 55 - "ControlDeIntentosTests.cs"
Cohesion: 0.20
Nodes (6): PortalOptions, ConsultasPorMinutoPorCodigo, ConsultasPorMinutoPorIp, IntentosInvalidosParaBloquear, PuntoIOS.Application.Features.Portal, PuntoIOS.Infrastructure.Portal

### Community 56 - "vitest"
Cohesion: 0.04
Nodes (32): metadata, SeguimientoIngresarPage(), mocks, mocks, Handler, iphone, mocks, mocks (+24 more)

### Community 57 - "IReadOnlyList"
Cohesion: 0.06
Nodes (13): PortadaDeCelular, IDirectorioDeUsuarios, UsuarioResumen, IDestinatariosDeNotificaciones, ChecklistDto, AccesoriosDeCelular, EstadosFisicos, MaquinaDeEstadosDeCelular (+5 more)

### Community 58 - "Guid"
Cohesion: 0.08
Nodes (12): CatalogoPublicoController, DispositivosController, MeController, ProveedoresController, TipoReparacionDto, RolesController, UsuariosController, ActualizarClienteCommand (+4 more)

### Community 59 - "usuarios-page.test.tsx"
Cohesion: 0.14
Nodes (13): dueno, exEmpleado, GESTION, Handler, json(), me(), mocks, pagina() (+5 more)

### Community 60 - "EntityTypeBuilder"
Cohesion: 0.11
Nodes (13): CelularEnVentaConfiguration, FotoCelularConfiguration, GastoReacondicionamientoConfiguration, DispositivoConfiguration, LocalConfiguration, PermisoConfiguration, RolPermisoConfiguration, SolicitudAccesoConfiguration (+5 more)

### Community 61 - "login-form.tsx"
Cohesion: 0.14
Nodes (16): IngresarPage(), OjoAbierto(), OjoCerrado(), PasswordInput(), Props, describeAuthError(), LoginForm(), onGoogle() (+8 more)

### Community 62 - "VersionDePresupuesto"
Cohesion: 0.07
Nodes (23): ItemDePresupuesto, TiposDeItemPresupuesto, VersionDePresupuesto, CreadoEn, CreadoPorUsuarioId, EliminadaEn, EliminadaPorUsuarioId, EstaEliminada (+15 more)

### Community 65 - "ServiceCollectionExtensions.AddCasosDeUso"
Cohesion: 0.04
Nodes (3): ClientesController, ReparacionesController, ListarFotosHandler

### Community 66 - "GestionDeUsuariosTests"
Cohesion: 0.20
Nodes (6): ActualizarUsuarioCommand, RegistrarUsuarioCommand, RegistrarUsuarioHandler, RolRepositorio, RolRepositorioEnMemoria, GestionDeUsuariosTests

### Community 67 - "RequireAuth"
Cohesion: 0.11
Nodes (17): CelularRoute(), Detalle(), CelularesRoute(), ClienteRoute(), Detalle(), ClientesRoute(), NotificacionesRoute(), Detalle() (+9 more)

### Community 68 - "MigrationBuilder"
Cohesion: 0.05
Nodes (23): FotoDto, InicialIdentidad, ClientesYLocales, AuditoriaYEdicionClientes, DispositivosDeClientes, CodigoSeguimientoClientes, OrdenesDeReparacion, ChecklistYFotosDeOrdenes (+15 more)

### Community 69 - "CrearVersionPresupuestoHandlerTests"
Cohesion: 0.36
Nodes (3): CrearVersionPresupuestoCommand, ItemPresupuestoInput, CrearVersionPresupuestoHandlerTests

### Community 70 - "CatalogoPublicoEndpointTests"
Cohesion: 0.19
Nodes (4): AgregarGastoRequest, CambiarCostoCompraRequest, CambiarEstadoCelularRequest, CatalogoPublicoEndpointTests

### Community 71 - "selector-de-proveedor.tsx"
Cohesion: 0.24
Nodes (15): buscarProveedores(), crearProveedor(), esProveedor(), limpiarNombreDeProveedor(), normalizarNombreDeProveedor(), Proveedor, ESPERA_SUGERENCIAS_MS, mensajeDeErrorAlAgregar() (+7 more)

### Community 72 - "Resultado"
Cohesion: 0.08
Nodes (12): CatalogoPublicoErrores, CelularDto, CostosCelularDto, FichaDeCelular, FotoCelularDto, ImeiCelularDto, CelularValidacion, ClienteValidacion (+4 more)

### Community 73 - "CelularEnVenta"
Cohesion: 0.07
Nodes (23): CelularDuplicadoDto, CelularEnVenta, Accesorios, AdmiteCambiosDeCostos, Almacenamiento, Color, CostoCompra, CreadoEn (+15 more)

### Community 75 - "LocalFijo"
Cohesion: 0.09
Nodes (16): ActualizarCelularCommand, CambiarEstadoCelularCommand, DatosCelularPedido, ListarCelularesHandler, AgregarGastoCommand, CambiarCostoCompraCommand, CrearCelularCommand, ActualizarDispositivoCommand (+8 more)

### Community 77 - "useAuth"
Cohesion: 0.04
Nodes (86): nextConfig, body, display, metadata, RootLayout(), viewport, PanelPage(), BackLink() (+78 more)

### Community 78 - "EntregarOrdenHandlerTests"
Cohesion: 0.38
Nodes (3): EntregarOrdenCommand, EntregarOrdenHandlerTests, OrigenesEntregables

### Community 79 - "catalogo/api.ts"
Cohesion: 0.18
Nodes (9): EquipoPublico, obtenerCatalogo(), obtenerEquipo(), RUTA_CATALOGO, equipos, equipoDeEjemplo(), json(), apiGetPublico() (+1 more)

### Community 80 - "Proveedor"
Cohesion: 0.10
Nodes (16): BuscarProveedoresHandler, IProveedorRepositorio, Proveedor, CreadoEn, CreadoPorUsuarioId, Id, LocalId, Nombre (+8 more)

### Community 81 - "NotificacionesEnHandlersTests"
Cohesion: 0.12
Nodes (9): AuditoriaRepoEnMemoria, Registros, DirectorioFijo, RelojFijo, Ahora, DestinatariosEnMemoria, Usuarios, NotificacionesEnHandlersTests (+1 more)

### Community 82 - "Session state (auto-saved — last known reality)"
Cohesion: 0.40
Nodes (4): Recent commits, Resume, Session state (auto-saved — last known reality), Uncommitted changes

### Community 84 - "tarjeta-equipo.tsx"
Cohesion: 0.23
Nodes (11): urlDeFoto(), BotonWhatsApp(), IconoWhatsApp(), textoAlternativoDeFoto(), Galeria(), irA(), sinMovimiento(), DatoDeBateria() (+3 more)

### Community 85 - "FakesNotificaciones.cs"
Cohesion: 0.19
Nodes (5): HoraDeLectura, PuntoIOS.Application.Features.Notificaciones.Puertos, PuntoIOS.Application.Features.Notificaciones.ConsultarNotificaciones, PuntoIOS.Application.Features.Notificaciones.MarcarLeidas, PuntoIOS.Domain.Notificaciones

### Community 86 - "catalogo-publico.tsx"
Cohesion: 0.17
Nodes (20): BarraDeFiltros(), CatalogoPublico(), CatalogoVacio(), Estado, linkDeWhatsAppGeneral(), textoDeCantidad(), titularDelCatalogo(), capacidadEnGb() (+12 more)

### Community 90 - "IReadOnlyDictionary"
Cohesion: 0.13
Nodes (12): ProblemaConReintento, ResultadoExtensions, Error, Resultado, Error, EsExitoso, Valor, TipoError (+4 more)

### Community 92 - "ControlDeIntentosEnMemoria"
Cohesion: 0.23
Nodes (4): ControlDeIntentosEnMemoria, EntradasEnMemoria, Entrada, Descartada

### Community 95 - "FotoCelular"
Cohesion: 0.09
Nodes (13): FotoCelular, CelularId, CreadoEn, CreadoPorUsuarioId, EliminadaEn, EliminadaPorUsuarioId, EstaEliminada, Id (+5 more)

### Community 96 - "Task"
Cohesion: 0.05
Nodes (20): RegistroHistorialDto, IAuditoriaRepositorio, FiltroDeCelulares, BuscarClientesHandler, ObtenerClienteHandler, IClienteRepositorio, CelularRepositorio, ClienteRepositorio (+12 more)

### Community 97 - "equipos/[id]/page.tsx"
Cohesion: 0.23
Nodes (11): datosParaMetadatos(), Detalle(), EquipoPage(), generateMetadata(), METADATOS_GENERICOS, VIDA_SIN_DATOS, CatalogoPage(), metadata (+3 more)

### Community 98 - "OrdenReparacion.CambiarEstado"
Cohesion: 0.13
Nodes (4): CambiarEstadoOrdenCommand, MaquinaDeEstados, CambiarEstadoOrdenHandlerTests, MaquinaDeEstadosTests

### Community 99 - "FotoOrden"
Cohesion: 0.12
Nodes (12): FotoOrden, CreadoEn, CreadoPorUsuarioId, EliminadaEn, EliminadaPorUsuarioId, EstaEliminada, Id, LocalId (+4 more)

### Community 100 - "DispositivosController.cs"
Cohesion: 0.24
Nodes (7): PuntoIOS.Application.Features.Dispositivos.HistorialDispositivo, PuntoIOS.Application.Features.Dispositivos.CrearDispositivo, PuntoIOS.Application.Features.Dispositivos, PuntoIOS.Application.Features.Dispositivos.ActualizarDispositivo, PuntoIOS.Application.Features.Dispositivos.ListarDispositivos, PuntoIOS.Application.Features.Dispositivos.RevelarImei, PuntoIOS.Application.Features.Dispositivos.ObtenerDispositivo

### Community 101 - "RecibirEquipoHandlerTests"
Cohesion: 0.18
Nodes (5): ICifradoDeDatos, DesbloqueoDto, CifradoDePrueba, RecibirEquipoHandlerTests, Invalidos

### Community 104 - "DecisionDelControl"
Cohesion: 0.22
Nodes (8): DecisionDelControl, Permitir, MotivoDeRechazo, Bloqueado, Cupo, Formato, Inexistente, PuntoIOS.Application.Features.Portal.Puertos

### Community 105 - "CelularDto"
Cohesion: 0.15
Nodes (5): ActualizarCelularRequest, ReordenarFotosRequest, CelularResumenDto, CelularesEndpointTests, CostosCelularesEndpointTests

### Community 106 - "backend"
Cohesion: 0.07
Nodes (34): defaults, name, runs-on, steps, timeout-minutes, concurrency, cancel-in-progress, group (+26 more)

### Community 107 - "Theory"
Cohesion: 0.06
Nodes (9): CrearProveedorCommand, EstadosDeCelular, AutorizacionTests, Endpoints, SolicitudAccesoTests, NotificacionTests, CrearProveedorHandlerTests, ProveedorTests (+1 more)

### Community 108 - "AyudasPortal.CrearClienteAsync"
Cohesion: 0.12
Nodes (11): ResponderPresupuestoRequest, PortalDto, CambioDeCampo, ConcurrenciaDeOrdenesEndpointTests, EliminarPresupuestoEndpointTests, AyudasPortal, PortalEndpointTests, PortalLimitesEndpointTests (+3 more)

### Community 109 - "DispositivoRepoEnMemoria"
Cohesion: 0.15
Nodes (10): ActualizarDatosTecnicosCommand, FiltroDeOrdenes, ClienteRepoEnMemoria, Clientes, Guardados, DispositivoRepoEnMemoria, Dispositivos, Guardados (+2 more)

### Community 110 - "Usuario"
Cohesion: 0.15
Nodes (10): Usuario, Activo, CreadoEn, Email, FirebaseUid, Id, Nombre, Rol (+2 more)

### Community 113 - "ProveedoresTests.cs"
Cohesion: 0.18
Nodes (5): PuntoIOS.Application.Features.Proveedores.BuscarProveedores, PuntoIOS.Application.Features.Proveedores.Puertos, PuntoIOS.Application.Features.Proveedores.CrearProveedor, PuntoIOS.Application.Features.Proveedores, PuntoIOS.Domain.Proveedores

### Community 114 - "Notificacion"
Cohesion: 0.07
Nodes (23): NotificacionesController, ContarNotificacionesNoLeidasHandler, ListarNotificacionesHandler, NotificacionDto, NotificacionesMarcadasDto, NotificacionesNoLeidasDto, INotificacionRepositorio, Notificacion (+15 more)

### Community 116 - "PagedResult"
Cohesion: 0.22
Nodes (5): PagedResult, TotalPages, PagedResultTests, PuntoIOS.Application.Common.Pagination, PuntoIOS.UnitTests

### Community 118 - "RecibirEquipoHandler.ValidarDatos"
Cohesion: 0.25
Nodes (4): RecibirEquipoCommand, ChecklistIngreso, ItemChecklist, ItemsDeChecklist

### Community 120 - "RegistroAuditoria"
Cohesion: 0.13
Nodes (13): AccionesAuditadas, EntidadesAuditadas, RegistroAuditoria, Accion, Cambios, Entidad, EntidadId, Fecha (+5 more)

### Community 122 - "CurrentUser"
Cohesion: 0.53
Nodes (4): CurrentUser, ObtenerUsuarioActualHandler, FakeAccessor, ObtenerUsuarioActualHandlerTests

### Community 123 - "ResponderPresupuestoPortalHandler.HandleAsync"
Cohesion: 0.09
Nodes (7): ConsultarPortalHandler, IControlDeIntentosDelPortal, ResponderPresupuestoPortalCommand, BitacoraEnMemoria, Rechazos, Respuestas, Validas

### Community 124 - "IdentificarUsuarioHandler.HandleAsync"
Cohesion: 0.23
Nodes (9): EstadoIdentificacion, Autorizado, Desactivado, NoRegistrado, IdentificarUsuarioHandler, ResultadoIdentificacion, Desactivado, NoRegistrado (+1 more)

### Community 125 - "orden-detalle.test.tsx"
Cohesion: 0.24
Nodes (12): json(), me(), mocks, orden, PERMISOS_ESTADO, stubApi(), stubCambioDeEstado(), stubDatosTecnicos() (+4 more)

### Community 126 - "LimitesDelCatalogoPublico.PorIp"
Cohesion: 0.14
Nodes (5): CatalogoPublicoOptions, ConsultasPorMinutoPorIp, FotosPorMinutoPorIp, LimitesDelCatalogoPublico, ServiceCollectionExtensions

### Community 128 - "scripts"
Cohesion: 0.25
Nodes (8): scripts, build, dev, lint, start, test, test:e2e, typecheck

### Community 129 - "PuntoIOS.Domain.Celulares"
Cohesion: 0.18
Nodes (10): PuntoIOS.Application.Features.CatalogoPublico.Puertos, PuntoIOS.Application.Features.Celulares.CrearCelular, PuntoIOS.UnitTests.Celulares, PuntoIOS.Domain.Celulares, PuntoIOS.Application.Features.Celulares, PuntoIOS.Application.Features.Celulares.Fotos, PuntoIOS.Application.Features.Celulares.ActualizarCelular, PuntoIOS.Application.Features.Celulares.CambiarEstado (+2 more)

### Community 131 - "EstadoDeIp"
Cohesion: 0.18
Nodes (8): EstadoDeCodigo, Cupo, EstadoDeIp, BloqueadaHasta, Cupo, Fallas, UltimaFalla, VentanaFija

### Community 132 - "ICurrentUserAccessor"
Cohesion: 0.19
Nodes (32): CelularesController, ObtenerFotoPublicaHandler, ActualizarCelularHandler, CambiarEstadoCelularHandler, HistorialCelularHandler, ObtenerCelularHandler, AgregarGastoHandler, CambiarCostoCompraHandler (+24 more)

### Community 133 - "devDependencies"
Cohesion: 0.18
Nodes (11): devDependencies, @tailwindcss/turbopack@^4, @testing-library/react@^16.3.3, @types/node@^24.19.2, @types/react@^19, typescript@^5, vitest@^5.1.0, @tailwindcss/turbopack (+3 more)

### Community 134 - "Rol"
Cohesion: 0.17
Nodes (9): Rol, Descripcion, EsDeSistema, Id, Nombre, Permisos, RolPermiso, PermisoCodigo (+1 more)

### Community 135 - "Usar Punto iOS desde internet con el backend en la PC"
Cohesion: 0.33
Nodes (5): Cada vez que se quiera usar, Configuración que esto requiere, Dirección del backend, Problemas conocidos, Usar Punto iOS desde internet con el backend en la PC

### Community 140 - "Rol"
Cohesion: 0.31
Nodes (3): RolConfiguration, Roles, UsuarioTests

### Community 142 - "package.json"
Cohesion: 0.20
Nodes (9): jsdom@^30.1.3, tailwindcss@^4, @types/react-dom@^19, name, private, version, jsdom, tailwindcss (+1 more)

### Community 143 - "PageRequest"
Cohesion: 0.29
Nodes (5): PageRequest, Page, PageSize, Skip, PageRequestTests

### Community 145 - "Usuario.Registrar"
Cohesion: 0.24
Nodes (4): EliminarUsuarioCommand, EliminarUsuarioHandler, InicializadorBaseDeDatos, EliminarUsuarioHandlerTests

### Community 146 - "PortalDtos.cs"
Cohesion: 0.36
Nodes (5): EquipoPortalDto, EstadosDePresupuestoPortal, ItemPresupuestoPortalDto, PresupuestoPortalDto, ReparacionPortalDto

### Community 148 - "Desenlace"
Cohesion: 0.25
Nodes (8): Desenlace, Aplicada, FueraDeEsperandoAprobacion, OrdenInexistente, PresupuestoDesactualizado, PresupuestoYaRespondido, Repetida, SinPresupuestoVigente

### Community 150 - "@playwright/test"
Cohesion: 0.29
Nodes (3): CORS, @playwright/test@^1.64.1, @playwright/test

### Community 152 - "eslint.config.mjs"
Cohesion: 0.33
Nodes (5): eslintConfig, eslint@^9, eslint-config-next@16.4.5, eslint, eslint-config-next

### Community 153 - "dependencies"
Cohesion: 0.33
Nodes (6): dependencies, firebase@^13.2.0, next@16.4.5, react@19.3.0, react-dom@19.3.0, react-dom

## Knowledge Gaps
- **323 isolated node(s):** `Microsoft.EntityFrameworkCore.Design (10.0.14)`, `Microsoft.EntityFrameworkCore.Design (10.0.14)`, `coverlet.collector (6.0.4)`, `Microsoft.NET.Test.Sdk (17.14.1)`, `xunit (2.9.3)` (+318 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 923 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **45 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `Fase 8 — Celulares y catálogo` connect `MigrationBuilder` to `3. Fases`, `CatalogoPublicoEndpointTests`, `LocalUnico`, `CelularEnVentaTests`, `catalogo-publico.tsx`, `CelularPublicoDto`?**
  _High betweenness centrality (0.253) - this node is a cross-community bridge._
- **What connects `Microsoft.EntityFrameworkCore.Design (10.0.14)`, `Microsoft.EntityFrameworkCore.Design (10.0.14)`, `coverlet.collector (6.0.4)` to the rest of the system?**
  _323 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `Punto iOS — Software Design Document (SDD)` be split into smaller, more focused modules?**
  _Cohesion score 0.09090909090909091 - nodes in this community are weakly interconnected._
- **Why does `CatalogoPublico()` connect `catalogo-publico.tsx` to `equipos/[id]/page.tsx`, `MigrationBuilder`, `Usar Punto iOS desde internet con el backend en la PC`, `catalogo/api.ts`, `tarjeta-equipo.tsx`?**
  _High betweenness centrality (0.249) - this node is a cross-community bridge._
- **Should `PuntoIOS.ArchitectureTests.csproj` be split into smaller, more focused modules?**
  _Cohesion score 0.06387921022067364 - nodes in this community are weakly interconnected._
- **Why does `CelularPublicoDto` connect `CelularPublicoDto` to `PuntoIOS.Domain.Celulares`, `MigrationBuilder`, `CatalogoPublicoEndpointTests`, `IReadOnlyList`, `Guid`?**
  _High betweenness centrality (0.114) - this node is a cross-community bridge._
- **Should `3. Fases` be split into smaller, more focused modules?**
  _Cohesion score 0.10526315789473684 - nodes in this community are weakly interconnected._