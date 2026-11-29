# Graph Report - Punto iOS  (2026-11-29)

## Corpus Check
- 437 files · ~218,086 words
- Verdict: corpus is large enough that graph structure adds value.
- Unclassified: 10 file(s) not represented in the graph (top: (none) 5, .css 2, .example 1)

## Summary
- 4168 nodes · 15198 edges · 156 communities (121 shown, 35 thin omitted)
- Extraction: 92% EXTRACTED · 8% INFERRED · 0% AMBIGUOUS · INFERRED: 1288 edges (avg confidence: 0.84)
- Token cost: 0 input · 0 output

## Graph Freshness
- Built from commit: `8dc5f218`
- Run `git rev-parse HEAD` and compare to check if the graph is stale.
- Run `graphify update .` after code changes (no API cost).

## Community Hubs (Navigation)
- Punto iOS — Software Design Document (SDD)
- PuntoIOS.ArchitectureTests.csproj
- 3. Fases
- 0001-decisiones-iniciales.md
- HttpClient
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
- DateTimeOffset
- seguimiento-cliente.tsx
- CancellationToken
- ConsultarPortalHandlerTests
- Guid
- Fact
- microsoft_entityframeworkcore
- ReparacionesEndpointTests.OrdenesDeDosTecnicosAsync
- api/client.ts
- FormatoDeImagen.Detectar
- IOrdenReparacionRepositorio
- useAuth
- ProveedorDto
- puntoios_application_common_results
- MotivoDeRechazoDeRespuesta
- reparaciones/api.ts
- GastoReacondicionamiento
- ResponderPresupuestoPortalHandlerTests
- ChecklistYFotosTests
- TestApi.CrearAsync
- LocalUnico
- LocalFijo
- OrdenReparacion
- Cliente
- TestApi.cs
- PuntoIOS.Domain.Identidad
- Dispositivo
- List
- LayerDependencyTests
- puntoios_domain_clientes
- LocalFijo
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
- useAuth
- MigrationBuilder
- CrearVersionPresupuestoHandlerTests
- CatalogoPublicoEndpointTests
- selector-de-proveedor.tsx
- Resultado
- CelularEnVenta
- DirectorioFijo
- CelularesHandlersTests
- ClienteRepoEnMemoria
- react
- EntregarOrdenHandlerTests
- EliminarPresupuestoHandlerTests
- Proveedor
- NotificacionesEnHandlersTests
- Session state (auto-saved — last known reality)
- DotEnv
- seguimiento/page.tsx
- ChecklistYFotosEndpointTests
- catalogo-publico.tsx
- DependencyInjection.AddInfrastructure
- IReadOnlyDictionary
- ResponderPresupuestoHandlerTests
- celular-detalle.test.tsx
- EncabezadosDelPortalAttribute
- CrearClienteHandlerTests
- FotoCelular
- Task
- equipos/[id]/page.tsx
- OrdenReparacion.CambiarEstado
- FotoOrden
- IClassFixture
- RecibirEquipoHandlerTests
- microsoft_entityframeworkcore
- CostosDeCelularTests
- campana-notificaciones.test.tsx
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
- auth-provider.tsx
- CatalogosDeCelular.cs
- CifradoConDataProtection
- RecibirEquipoHandler.ValidarDatos
- RegistroAuditoria
- SolicitudAcceso
- ResponderPresupuestoPortalHandler.HandleAsync
- CurrentUser
- orden-detalle.test.tsx
- LimitesDelCatalogoPublico.PorIp
- scripts
- CelularesController.cs
- EstadoDeIp
- ICurrentUserAccessor
- auth-provider.tsx
- Rol
- Usar Punto iOS desde internet con el backend en la PC
- DependencyInjection.cs
- Rol
- ClienteRepositorio.cs
- PageRequest
- Usuario.NormalizarEmail
- Usuario.Registrar
- PortalDtos.cs
- SolicitudAccesoRepositorioEnMemoria
- cliente-detalle.test.tsx
- clientes-page.test.tsx
- PostgresFixture
- nueva-orden-form.test.tsx
- reparaciones-page.test.tsx
- EmailValidator.cs
- TrabajoRealizadoDeOrden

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
- `Fase 8 — Celulares y catálogo` --references--> `CatalogoPublicoTests`  [INFERRED]
  docs/ROADMAP.md → backend/tests/PuntoIOS.UnitTests/Celulares/CatalogoPublicoTests.cs
- `Fase 6 — Reparación, entrega y garantía` --references--> `entregar()`  [INFERRED]
  docs/ROADMAP.md → frontend/src/features/reparaciones/orden-detalle.tsx
- `Fase 7 — Portal de seguimiento y notificaciones → Hito A` --references--> `entregar()`  [INFERRED]
  docs/ROADMAP.md → frontend/src/features/reparaciones/orden-detalle.tsx
- `Fase 8 — Celulares y catálogo` --references--> `ILocalActual`  [INFERRED]
  docs/ROADMAP.md → backend/src/PuntoIOS.Application/Common/Multilocal/ILocalActual.cs

## Import Cycles
- None detected.

## Communities (156 total, 35 thin omitted)

### Community 0 - "Punto iOS — Software Design Document (SDD)"
Cohesion: 0.09
Nodes (21): 10. Notificaciones internas, 11. PWA y offline, 12. API, 13. Seguridad y auditoría, 14. Pruebas, 15. Diseño visual, 16. Observabilidad, 17. Definition of Done por slice (+13 more)

### Community 1 - "PuntoIOS.ArchitectureTests.csproj"
Cohesion: 0.06
Nodes (34): net10.0, Microsoft.EntityFrameworkCore.Design (10.0.14), net10.0, Microsoft.NET.Sdk, net10.0, Microsoft.NET.Sdk, net10.0, Microsoft.EntityFrameworkCore.Design (10.0.14) (+26 more)

### Community 2 - "3. Fases"
Cohesion: 0.10
Nodes (19): CobroYGarantiaDeEntrega, 1. Ciclo de cada slice, 2. Hitos de uso real, 3. Fases, 4. Flujos E2E mínimos (Playwright), 5. Definition of Done, 6. Estrategia Git, Fase 10 — Accesorios, repuestos e inventario (+11 more)

### Community 4 - "HttpClient"
Cohesion: 0.17
Nodes (3): CambiarEstadoRequest, CambiarEstadoEndpointTests, EntregarOrdenEndpointTests

### Community 5 - "Dispositivo.Registrar"
Cohesion: 0.11
Nodes (14): Dispositivo, Almacenamiento, ClienteId, Color, CreadoEn, CreadoPorUsuarioId, Id, ImeiSerie (+6 more)

### Community 6 - "use-remote-checks.ts"
Cohesion: 0.17
Nodes (14): EstadoPage(), metadata, REMOTE_CHECKS, RemoteCheckId, Row, RowState, StatusBoard(), subscribeToConnection() (+6 more)

### Community 7 - "portal-seguimiento.tsx"
Cohesion: 0.06
Nodes (58): decodificar(), metadata, Portal(), SeguimientoRoute(), CODIGOS_PARA_ACTUALIZAR, consultarPortal(), consultasEnVuelo, convieneActualizarTrasResponder() (+50 more)

### Community 8 - "Instrucciones para Codex / Claude Code — Punto iOS"
Cohesion: 0.50
Nodes (3): Instrucciones para Codex / Claude Code — Punto iOS, Primer encargo, Reglas de trabajo

### Community 9 - "Punto iOS"
Cohesion: 0.25
Nodes (7): Cómo ejecutar, Documentación, Estado, Estructura, Pruebas, Punto iOS, Requisitos

### Community 10 - "ControlDeIntentosTests"
Cohesion: 0.08
Nodes (19): PostgresReadyCheck, PortalOptions, ConsultasPorMinutoPorCodigo, ConsultasPorMinutoPorIp, IntentosInvalidosParaBloquear, DecisionDelControl, Permitir, IControlDeIntentosDelPortal (+11 more)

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
Nodes (81): ACCESORIOS, actualizarCelular(), agregarGastoDeCelular(), cambiarCostoDeCompra(), cambiarEstadoDeCelular(), Celular, CelularDuplicado, CelularResumen (+73 more)

### Community 16 - "PuntoIosDbContext"
Cohesion: 0.08
Nodes (20): DesignTimeDbContextFactory, PuntoIosDbContext, Auditoria, CelularesEnVenta, Clientes, Dispositivos, FotosCelular, FotosOrden (+12 more)

### Community 19 - "ServiceCollectionExtensions.cs"
Cohesion: 0.05
Nodes (5): ActualizarClienteRequest, CrearClienteRequest, EquipoNuevoRequest, PuntoIOS.Api.Seguridad, PuntoIOS.Application.Features.Reparaciones.Fotos

### Community 20 - "DateTimeOffset"
Cohesion: 0.16
Nodes (3): FotoDto, CelularesEnVenta, PuntoIosDbContextModelSnapshot

### Community 22 - "seguimiento-cliente.tsx"
Cohesion: 0.18
Nodes (20): formatoFecha, Props, SeguimientoCliente(), conToken(), enviarPorWhatsapp(), generar(), ver(), ana (+12 more)

### Community 23 - "CancellationToken"
Cohesion: 0.05
Nodes (17): ActualizarUsuarioHandler, DescartarSolicitudAccesoHandler, ListarRolesHandler, IRolRepositorio, ISolicitudAccesoRepositorio, IUsuarioRepositorio, RegistrarUsuarioHandler, UsuarioDto (+9 more)

### Community 24 - "ConsultarPortalHandlerTests"
Cohesion: 0.09
Nodes (4): CodigoSeguimiento, CodigoSeguimientoTests, SeguimientoClienteHandlersTests, ConsultarPortalHandlerTests

### Community 25 - "Guid"
Cohesion: 0.08
Nodes (8): ListarCatalogoPublicoHandler, ObtenerCelularPublicoHandler, CelularPublicado, ICatalogoPublicoRepositorio, ActualizarClienteCommand, DescartarSolicitudAccesoCommand, CatalogoPublicoRepositorio, CelularRepositorio

### Community 26 - "Fact"
Cohesion: 0.13
Nodes (3): HealthEndpointTests, IdentificarUsuarioHandlerTests, DatosTecnicosTests

### Community 28 - "ReparacionesEndpointTests.OrdenesDeDosTecnicosAsync"
Cohesion: 0.22
Nodes (3): EntregarOrdenRequest, OrdenResumenDto, ReparacionesEndpointTests

### Community 29 - "api/client.ts"
Cohesion: 0.10
Nodes (28): Coincidencia, DatosCliente, EquipoNuevo, NuevoCliente, TAMANO_PAGINA, Aviso, ClienteForm(), enviar() (+20 more)

### Community 30 - "FormatoDeImagen.Detectar"
Cohesion: 0.25
Nodes (3): FormatoDeImagen, PuntoIOS.Application.Common.Archivos, PuntoIOS.Infrastructure.Archivos

### Community 31 - "IOrdenReparacionRepositorio"
Cohesion: 0.19
Nodes (18): HistorialClienteHandler, ListarDispositivosHandler, ArmadorDelPortal, ActualizarDatosTecnicosHandler, CambiarEstadoOrdenHandler, HistorialOrdenHandler, ListarOrdenesHandler, ListarTecnicosHandler (+10 more)

### Community 32 - "useAuth"
Cohesion: 0.11
Nodes (37): contarNoLeidas(), enlaceSeguro(), formatearHoraRelativa(), listarNotificaciones(), marcarLeida(), marcarTodasLeidas(), MESES, Notificacion (+29 more)

### Community 33 - "ProveedorDto"
Cohesion: 0.13
Nodes (8): CrearProveedorRequest, BuscarProveedoresHandler, CrearProveedorCommand, ProveedorDto, ProveedoresEndpointTests, BuscarProveedoresHandlerTests, CrearProveedorHandlerTests, ProveedorTests

### Community 34 - "puntoios_application_common_results"
Cohesion: 0.09
Nodes (22): IAuditoriaRepositorio, PuntoIOS.Application.Features.Clientes.ActualizarCliente, PuntoIOS.Application.Features.Dispositivos.HistorialDispositivo, PuntoIOS.Application.Features.Reparaciones.VerDesbloqueo, PuntoIOS.Application.Features.Celulares.Puertos, PuntoIOS.Domain.Celulares, PuntoIOS.Application.Features.Celulares.RevelarImei, PuntoIOS.Application.Features.Dispositivos.CrearDispositivo (+14 more)

### Community 35 - "MotivoDeRechazoDeRespuesta"
Cohesion: 0.08
Nodes (15): BitacoraDelPortalConLogger, ConsultarPortalHandler, IBitacoraDelPortal, MotivoDeRechazoDeRespuesta, Bloqueado, CodigoConFormatoInvalido, CodigoInexistente, Cupo (+7 more)

### Community 36 - "reparaciones/api.ts"
Cohesion: 0.04
Nodes (98): Dispositivo, actualizarDatosTecnicos(), AVISO_FECHA_ESTIMADA, CALIDADES_SUGERIDAS, cambiarEstadoDeOrden(), Checklist, CHECKLIST_CATALOGO, crearVersionPresupuesto() (+90 more)

### Community 37 - "GastoReacondicionamiento"
Cohesion: 0.11
Nodes (14): GastoReacondicionamiento, CelularId, Concepto, CreadoEn, CreadoPorUsuarioId, Id, LocalId, Monto (+6 more)

### Community 39 - "ChecklistYFotosTests"
Cohesion: 0.22
Nodes (4): ObtenerFotoHandler, AlmacenEnMemoria, Archivos, ChecklistYFotosTests

### Community 40 - "TestApi.CrearAsync"
Cohesion: 0.09
Nodes (6): ActualizarUsuarioRequest, RegistrarUsuarioRequest, UsuarioActualDto, ClientesEndpointTests, MeEndpointTests, UsuariosEndpointTests

### Community 41 - "LocalUnico"
Cohesion: 0.17
Nodes (10): ILocalActual, LocalId, Local, Id, Nombre, LocalesDeSistema, LocalUnico, LocalId (+2 more)

### Community 42 - "LocalFijo"
Cohesion: 0.21
Nodes (7): ActualizarCelularCommand, AgregarGastoCommand, CambiarCostoCompraCommand, CostosCelularHandlersTests, UsuarioConPermisos, LocalFijo, LocalId

### Community 43 - "OrdenReparacion"
Cohesion: 0.05
Nodes (34): OrdenReparacion, ChecklistItems, ClienteId, ComponentesAfectados, CreadoEn, CreadoPorUsuarioId, DesbloqueoCifrado, DesbloqueoTipo (+26 more)

### Community 44 - "Cliente"
Cohesion: 0.11
Nodes (16): Cliente, Apellido, CodigoSeguimientoCifrado, CodigoSeguimientoGeneradoEn, CodigoSeguimientoHuella, CreadoEn, CreadoPorUsuarioId, Direccion (+8 more)

### Community 45 - "TestApi.cs"
Cohesion: 0.07
Nodes (5): FirebaseClaims, TiposDeNotificacion, PuntoIOS.Application.Features.Identidad.IdentificarUsuario, PuntoIOS.Api.Authentication, PuntoIOS.Api.Extensions

### Community 46 - "PuntoIOS.Domain.Identidad"
Cohesion: 0.06
Nodes (16): ListarUsuariosHandler, Permiso, Codigo, Descripcion, Permisos, RolesDeSistema, PuntoIOS.Application.Features.Identidad.ListarSolicitudesAcceso, PuntoIOS.UnitTests.Identidad (+8 more)

### Community 47 - "Dispositivo"
Cohesion: 0.14
Nodes (4): PortalController, ConsultarPortalCommand, ResponderPresupuestoPortalCommand, DispositivoRepositorio

### Community 48 - "List"
Cohesion: 0.20
Nodes (8): CrearVersionPresupuestoRequest, ItemPresupuestoRequest, ItemPresupuestoDto, OrdenReparacionDto, VersionDePresupuestoDto, PresupuestoEndpointTests, AyudasProveedores, ResponderPresupuestoEndpointTests

### Community 50 - "puntoios_domain_clientes"
Cohesion: 0.09
Nodes (20): ICurrentUserAccessor, TiposDeItemPresupuesto, PuntoIOS.Application.Features.Reparaciones.CrearVersionPresupuesto, PuntoIOS.Application.Features.Reparaciones.ListarVersionesPresupuesto, PuntoIOS.Application.Features.Reparaciones.Puertos, PuntoIOS.Application.Features.Portal.ResponderPresupuesto, PuntoIOS.UnitTests.Clientes, PuntoIOS.Application.Features.Reparaciones.ResponderPresupuesto (+12 more)

### Community 51 - "LocalFijo"
Cohesion: 0.35
Nodes (3): ActualizarDispositivoCommand, CrearDispositivoCommand, DispositivoHandlersTests

### Community 52 - "ObtenerFotoHandler.HandleAsync"
Cohesion: 0.21
Nodes (4): IAlmacenDeArchivos, ArchivoDeFotoCelular, ArchivoDeFoto, AlmacenEnDisco

### Community 53 - "PortalEndpointTests.cs"
Cohesion: 0.22
Nodes (6): PuntoIOS.Infrastructure.Persistence, PuntoIOS.Application.Features.Portal.ConsultarPortal, PuntoIOS.Api.Controllers, PuntoIOS.IntegrationTests, PuntoIOS.Application.Features.Identidad.ObtenerUsuarioActual, PuntoIOS.Application.Features.Reparaciones

### Community 54 - "equipo.ts"
Cohesion: 0.12
Nodes (41): DatosParaMetadatos, datosParaMetadatos(), EquipoPublico, urlDeFoto(), BotonWhatsApp(), IconoWhatsApp(), Estado, FichaPublica() (+33 more)

### Community 55 - "ControlDeIntentosTests.cs"
Cohesion: 0.38
Nodes (3): PuntoIOS.Application.Features.Portal.Puertos, PuntoIOS.Application.Features.Portal, PuntoIOS.Infrastructure.Portal

### Community 56 - "vitest"
Cohesion: 0.07
Nodes (18): completar(), completarRegistro(), mocks, mocks, mocks, mocks, equipos, equipoDeEjemplo() (+10 more)

### Community 57 - "IReadOnlyList"
Cohesion: 0.04
Nodes (21): PortadaDeCelular, ListarSolicitudesAccesoHandler, IDirectorioDeUsuarios, UsuarioResumen, SolicitudAccesoDto, RolDto, IDestinatariosDeNotificaciones, ChecklistDto (+13 more)

### Community 58 - "Guid"
Cohesion: 0.08
Nodes (12): CatalogoPublicoController, DispositivosController, MeController, ProveedoresController, ReparacionesController, TipoReparacionDto, RolesController, UsuariosController (+4 more)

### Community 59 - "usuarios-page.test.tsx"
Cohesion: 0.14
Nodes (13): dueno, exEmpleado, GESTION, Handler, json(), me(), mocks, pagina() (+5 more)

### Community 60 - "EntityTypeBuilder"
Cohesion: 0.11
Nodes (14): CelularEnVentaConfiguration, FotoCelularConfiguration, GastoReacondicionamientoConfiguration, ClienteConfiguration, DispositivoConfiguration, LocalConfiguration, PermisoConfiguration, RolPermisoConfiguration (+6 more)

### Community 61 - "login-form.tsx"
Cohesion: 0.20
Nodes (12): OjoAbierto(), OjoCerrado(), PasswordInput(), Props, describeAuthError(), LoginForm(), onGoogle(), onSubmit() (+4 more)

### Community 62 - "VersionDePresupuesto"
Cohesion: 0.06
Nodes (24): ItemDePresupuesto, VersionDePresupuesto, CreadoEn, CreadoPorUsuarioId, EliminadaEn, EliminadaPorUsuarioId, EstaEliminada, Id (+16 more)

### Community 64 - "NotificacionesEndpointTests"
Cohesion: 0.14
Nodes (5): Program, NotificacionesEndpointTests, Personal, TestApi, Servicios

### Community 66 - "GestionDeUsuariosTests"
Cohesion: 0.30
Nodes (3): ActualizarUsuarioCommand, RegistrarUsuarioCommand, GestionDeUsuariosTests

### Community 67 - "useAuth"
Cohesion: 0.05
Nodes (63): nextConfig, CelularRoute(), Detalle(), CelularesRoute(), ClienteRoute(), Detalle(), ClientesRoute(), IngresarPage() (+55 more)

### Community 68 - "MigrationBuilder"
Cohesion: 0.06
Nodes (20): InicialIdentidad, ClientesYLocales, AuditoriaYEdicionClientes, DispositivosDeClientes, CodigoSeguimientoClientes, OrdenesDeReparacion, ChecklistYFotosDeOrdenes, PermisoCambiarEstado (+12 more)

### Community 69 - "CrearVersionPresupuestoHandlerTests"
Cohesion: 0.36
Nodes (3): CrearVersionPresupuestoCommand, ItemPresupuestoInput, CrearVersionPresupuestoHandlerTests

### Community 70 - "CatalogoPublicoEndpointTests"
Cohesion: 0.15
Nodes (8): AgregarGastoRequest, CambiarCostoCompraRequest, CambiarEstadoCelularRequest, CrearCelularRequest, CelularPublicoDto, EstadoFisicoPublicoDto, CatalogoPublicoEndpointTests, Fase 8 — Celulares y catálogo

### Community 71 - "selector-de-proveedor.tsx"
Cohesion: 0.24
Nodes (15): buscarProveedores(), crearProveedor(), esProveedor(), limpiarNombreDeProveedor(), normalizarNombreDeProveedor(), Proveedor, ESPERA_SUGERENCIAS_MS, mensajeDeErrorAlAgregar() (+7 more)

### Community 72 - "Resultado"
Cohesion: 0.07
Nodes (15): CatalogoPublicoErrores, FichaDeCelular, ImeiCelularDto, CelularValidacion, DatosCelularPedido, ClienteResumenDto, ClienteValidacion, CodigoSeguimientoDto (+7 more)

### Community 73 - "CelularEnVenta"
Cohesion: 0.08
Nodes (22): CelularDuplicadoDto, CelularEnVenta, Accesorios, AdmiteCambiosDeCostos, Almacenamiento, Color, CostoCompra, CreadoEn (+14 more)

### Community 75 - "CelularesHandlersTests"
Cohesion: 0.19
Nodes (5): CambiarEstadoCelularCommand, ListarCelularesHandler, CrearCelularCommand, CelularesHandlersTests, UsuarioFijo

### Community 77 - "react"
Cohesion: 0.08
Nodes (43): AvisoEmailSinVerificar(), enviar(), describirErrorDeEnvio(), emailSinVerificar(), Envio, ServerIdentity(), State, UsuarioActual (+35 more)

### Community 78 - "EntregarOrdenHandlerTests"
Cohesion: 0.38
Nodes (3): EntregarOrdenCommand, EntregarOrdenHandlerTests, OrigenesEntregables

### Community 79 - "EliminarPresupuestoHandlerTests"
Cohesion: 0.31
Nodes (3): DestinatariosEnMemoria, Usuarios, EliminarPresupuestoHandlerTests

### Community 80 - "Proveedor"
Cohesion: 0.12
Nodes (13): IProveedorRepositorio, Proveedor, CreadoEn, CreadoPorUsuarioId, Id, LocalId, Nombre, NombreNormalizado (+5 more)

### Community 81 - "NotificacionesEnHandlersTests"
Cohesion: 0.21
Nodes (4): DirectorioFijo, RelojFijo, Ahora, NotificacionesEnHandlersTests

### Community 82 - "Session state (auto-saved — last known reality)"
Cohesion: 0.40
Nodes (4): Recent commits, Resume, Session state (auto-saved — last known reality), Uncommitted changes

### Community 84 - "seguimiento/page.tsx"
Cohesion: 0.36
Nodes (4): metadata, SeguimientoIngresarPage(), IngresarCodigo(), mocks

### Community 85 - "ChecklistYFotosEndpointTests"
Cohesion: 0.35
Nodes (3): ChecklistRequest, RecibirEquipoRequest, ChecklistYFotosEndpointTests

### Community 86 - "catalogo-publico.tsx"
Cohesion: 0.18
Nodes (18): BarraDeFiltros(), CatalogoPublico(), CatalogoVacio(), Estado, textoDeCantidad(), capacidadEnGb(), compararTexto(), filtrarEquipos() (+10 more)

### Community 90 - "IReadOnlyDictionary"
Cohesion: 0.13
Nodes (12): ProblemaConReintento, ResultadoExtensions, Error, Resultado, Error, EsExitoso, Valor, TipoError (+4 more)

### Community 92 - "celular-detalle.test.tsx"
Cohesion: 0.15
Nodes (10): base, costos, Extra, json(), me(), mocks, pagina(), pesos() (+2 more)

### Community 94 - "CrearClienteHandlerTests"
Cohesion: 0.25
Nodes (4): CrearClienteHandlerTests, ClienteRepoEnMemoria, Clientes, Guardados

### Community 95 - "FotoCelular"
Cohesion: 0.10
Nodes (13): FotoCelular, CelularId, CreadoEn, CreadoPorUsuarioId, EliminadaEn, EliminadaPorUsuarioId, EstaEliminada, Id (+5 more)

### Community 96 - "Task"
Cohesion: 0.11
Nodes (5): HistorialDeAuditoria, RegistroHistorialDto, FiltroDeCelulares, IClienteRepositorio, ClienteRepositorio

### Community 97 - "equipos/[id]/page.tsx"
Cohesion: 0.17
Nodes (16): Detalle(), EquipoPage(), generateMetadata(), METADATOS_GENERICOS, VIDA_SIN_DATOS, CatalogoPage(), metadata, obtenerCatalogo() (+8 more)

### Community 98 - "OrdenReparacion.CambiarEstado"
Cohesion: 0.13
Nodes (4): CambiarEstadoOrdenCommand, MaquinaDeEstados, CambiarEstadoOrdenHandlerTests, MaquinaDeEstadosTests

### Community 99 - "FotoOrden"
Cohesion: 0.12
Nodes (12): FotoOrden, CreadoEn, CreadoPorUsuarioId, EliminadaEn, EliminadaPorUsuarioId, EstaEliminada, Id, LocalId (+4 more)

### Community 100 - "IClassFixture"
Cohesion: 0.20
Nodes (6): ActualizarDispositivoRequest, CrearDispositivoRequest, DispositivosEndpointTests, PortalLimitesEndpointTests, ResponderPresupuestoPortalLimitesEndpointTests, SeguimientoClienteEndpointTests

### Community 101 - "RecibirEquipoHandlerTests"
Cohesion: 0.16
Nodes (6): ICifradoDeDatos, RecibirEquipoCommand, DesbloqueoDto, CifradoDePrueba, RecibirEquipoHandlerTests, Invalidos

### Community 102 - "microsoft_entityframeworkcore"
Cohesion: 0.17
Nodes (3): PuntoIOS.Infrastructure.Persistence.Configurations, PuntoIOS.Application.Features.Notificaciones.Puertos, PuntoIOS.Domain.Notificaciones

### Community 104 - "campana-notificaciones.test.tsx"
Cohesion: 0.11
Nodes (15): ahora, json(), leida, Llamada, mocks, noLeida, pagina(), stubApi() (+7 more)

### Community 105 - "CelularDto"
Cohesion: 0.14
Nodes (9): ActualizarCelularRequest, ReordenarFotosRequest, CelularDto, CelularResumenDto, CostosCelularDto, FotoCelularDto, GastoReacondicionamientoDto, CelularesEndpointTests (+1 more)

### Community 106 - "backend"
Cohesion: 0.07
Nodes (34): defaults, name, runs-on, steps, timeout-minutes, concurrency, cancel-in-progress, group (+26 more)

### Community 107 - "Theory"
Cohesion: 0.10
Nodes (4): EstadosDeCelular, CatalogoPublicoTests, NotificacionTests, RegistrarEntregaTests

### Community 108 - "AyudasPortal.CrearClienteAsync"
Cohesion: 0.12
Nodes (9): ResponderPresupuestoRequest, PortalDto, CambioDeCampo, ConcurrenciaDeOrdenesEndpointTests, EliminarPresupuestoEndpointTests, AyudasPortal, PortalEndpointTests, AyudasRespuestaPortal (+1 more)

### Community 109 - "DispositivoRepoEnMemoria"
Cohesion: 0.21
Nodes (7): ActualizarDatosTecnicosCommand, AuditoriaRepoEnMemoria, Registros, DispositivoRepoEnMemoria, Dispositivos, Guardados, ActualizarDatosTecnicosHandlerTests

### Community 110 - "Usuario"
Cohesion: 0.15
Nodes (10): Usuario, Activo, CreadoEn, Email, FirebaseUid, Id, Nombre, Rol (+2 more)

### Community 113 - "ProveedoresTests.cs"
Cohesion: 0.18
Nodes (5): PuntoIOS.Application.Features.Proveedores.BuscarProveedores, PuntoIOS.Application.Features.Proveedores.Puertos, PuntoIOS.Application.Features.Proveedores.CrearProveedor, PuntoIOS.Application.Features.Proveedores, PuntoIOS.Domain.Proveedores

### Community 114 - "Notificacion"
Cohesion: 0.05
Nodes (26): NotificacionesController, ContarNotificacionesNoLeidasHandler, ListarNotificacionesHandler, NotificacionDto, NotificacionesMarcadasDto, NotificacionesNoLeidasDto, NotificadorDeReparaciones, INotificacionRepositorio (+18 more)

### Community 115 - "auth-provider.tsx"
Cohesion: 0.17
Nodes (13): body, display, metadata, RootLayout(), viewport, AuthContext, AuthContextValue, AuthProvider() (+5 more)

### Community 116 - "CatalogosDeCelular.cs"
Cohesion: 0.29
Nodes (3): AccesoriosDeCelular, EstadosFisicos, MaquinaDeEstadosDeCelular

### Community 118 - "RecibirEquipoHandler.ValidarDatos"
Cohesion: 0.17
Nodes (6): ChecklistIngreso, ItemChecklist, ItemsDeChecklist, EstadosDeReparacion, TiposDeDesbloqueo, TiposDeReparacion

### Community 120 - "RegistroAuditoria"
Cohesion: 0.13
Nodes (13): AccionesAuditadas, EntidadesAuditadas, RegistroAuditoria, Accion, Cambios, Entidad, EntidadId, Fecha (+5 more)

### Community 122 - "SolicitudAcceso"
Cohesion: 0.16
Nodes (8): SolicitudAcceso, CreadaEn, Email, EmailVerificado, FirebaseUid, Id, Nombre, UltimaVezEn

### Community 123 - "ResponderPresupuestoPortalHandler.HandleAsync"
Cohesion: 0.11
Nodes (13): Desenlace, Aplicada, FueraDeEsperandoAprobacion, OrdenInexistente, PresupuestoDesactualizado, PresupuestoYaRespondido, Repetida, SinPresupuestoVigente (+5 more)

### Community 124 - "CurrentUser"
Cohesion: 0.07
Nodes (20): HttpContextCurrentUserAccessor, UsuarioLocalClaims, PagedResult, TotalPages, CurrentUser, EstadoIdentificacion, Autorizado, Desactivado (+12 more)

### Community 125 - "orden-detalle.test.tsx"
Cohesion: 0.22
Nodes (13): json(), me(), mocks, montoEnPantalla(), orden, PERMISOS_ESTADO, stubApi(), stubCambioDeEstado() (+5 more)

### Community 126 - "LimitesDelCatalogoPublico.PorIp"
Cohesion: 0.18
Nodes (4): CatalogoPublicoOptions, ConsultasPorMinutoPorIp, FotosPorMinutoPorIp, LimitesDelCatalogoPublico

### Community 128 - "scripts"
Cohesion: 0.25
Nodes (8): scripts, build, dev, lint, start, test, test:e2e, typecheck

### Community 129 - "CelularesController.cs"
Cohesion: 0.09
Nodes (15): ConsultaPortalRequest, RespuestaPresupuestoPortalRequest, HoraDeLectura, PuntoIOS.Application.Features.Celulares.CrearCelular, PuntoIOS.UnitTests.Celulares, PuntoIOS.Api.CatalogoPublico, PuntoIOS.Application.Features.Celulares, PuntoIOS.Application.Features.CatalogoPublico (+7 more)

### Community 131 - "EstadoDeIp"
Cohesion: 0.18
Nodes (8): EstadoDeCodigo, Cupo, EstadoDeIp, BloqueadaHasta, Cupo, Fallas, UltimaFalla, VentanaFija

### Community 132 - "ICurrentUserAccessor"
Cohesion: 0.19
Nodes (32): CelularesController, ObtenerFotoPublicaHandler, ActualizarCelularHandler, CambiarEstadoCelularHandler, HistorialCelularHandler, ObtenerCelularHandler, AgregarGastoHandler, CambiarCostoCompraHandler (+24 more)

### Community 133 - "auth-provider.tsx"
Cohesion: 0.06
Nodes (38): CORS, eslintConfig, dependencies, firebase@^13.2.0, next@16.4.5, react@19.3.0, react-dom@19.3.0, devDependencies (+30 more)

### Community 134 - "Rol"
Cohesion: 0.17
Nodes (9): Rol, Descripcion, EsDeSistema, Id, Nombre, Permisos, RolPermiso, PermisoCodigo (+1 more)

### Community 135 - "Usar Punto iOS desde internet con el backend en la PC"
Cohesion: 0.33
Nodes (5): Cada vez que se quiera usar, Configuración que esto requiere, Dirección del backend, Problemas conocidos, Usar Punto iOS desde internet con el backend en la PC

### Community 136 - "DependencyInjection.cs"
Cohesion: 0.17
Nodes (3): AssemblyMarker, PuntoIOS.Application.Features.CatalogoPublico.Puertos, PuntoIOS.Infrastructure

### Community 140 - "Rol"
Cohesion: 0.29
Nodes (3): RolConfiguration, Roles, UsuarioTests

### Community 142 - "ClienteRepositorio.cs"
Cohesion: 0.20
Nodes (5): BuscarClientesHandler, PuntoIOS.Application.Common.Results, PuntoIOS.Application.Features.Clientes.Puertos, PuntoIOS.Application.Features.Clientes.BuscarClientes, PuntoIOS.Application.Features.Clientes.ObtenerCliente

### Community 143 - "PageRequest"
Cohesion: 0.29
Nodes (5): PageRequest, Page, PageSize, Skip, PageRequestTests

### Community 145 - "Usuario.Registrar"
Cohesion: 0.44
Nodes (3): EliminarUsuarioCommand, EliminarUsuarioHandler, EliminarUsuarioHandlerTests

### Community 146 - "PortalDtos.cs"
Cohesion: 0.36
Nodes (5): EquipoPortalDto, EstadosDePresupuestoPortal, ItemPresupuestoPortalDto, PresupuestoPortalDto, ReparacionPortalDto

### Community 148 - "SolicitudAccesoRepositorioEnMemoria"
Cohesion: 0.25
Nodes (6): SolicitudAccesoRepositorioEnMemoria, CantidadSimulada, EmailsRegistrados, Falla, Guardados, Solicitudes

### Community 149 - "cliente-detalle.test.tsx"
Cohesion: 0.25
Nodes (4): ana, Handler, historial, mocks

### Community 150 - "clientes-page.test.tsx"
Cohesion: 0.25
Nodes (3): ana, Handler, mocks

### Community 152 - "nueva-orden-form.test.tsx"
Cohesion: 0.33
Nodes (5): ana, iphone, json(), mocks, stubApi()

### Community 153 - "reparaciones-page.test.tsx"
Cohesion: 0.47
Nodes (4): json(), me(), mocks, stubApi()

## Knowledge Gaps
- **323 isolated node(s):** `ConsultasPorMinutoPorIp`, `FotosPorMinutoPorIp`, `Microsoft.EntityFrameworkCore.Design (10.0.14)`, `Microsoft.EntityFrameworkCore.Design (10.0.14)`, `coverlet.collector (6.0.4)` (+318 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 922 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **35 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `Fase 8 — Celulares y catálogo` connect `CatalogoPublicoEndpointTests` to `3. Fases`, `MigrationBuilder`, `LocalUnico`, `Theory`, `DateTimeOffset`, `catalogo-publico.tsx`?**
  _High betweenness centrality (0.222) - this node is a cross-community bridge._
- **What connects `ConsultasPorMinutoPorIp`, `FotosPorMinutoPorIp`, `Microsoft.EntityFrameworkCore.Design (10.0.14)` to the rest of the system?**
  _323 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `Punto iOS — Software Design Document (SDD)` be split into smaller, more focused modules?**
  _Cohesion score 0.09090909090909091 - nodes in this community are weakly interconnected._
- **Why does `CatalogoPublico()` connect `catalogo-publico.tsx` to `equipos/[id]/page.tsx`, `CatalogoPublicoEndpointTests`, `Usar Punto iOS desde internet con el backend en la PC`, `equipo.ts`, `vitest`?**
  _High betweenness centrality (0.218) - this node is a cross-community bridge._
- **Should `PuntoIOS.ArchitectureTests.csproj` be split into smaller, more focused modules?**
  _Cohesion score 0.06387921022067364 - nodes in this community are weakly interconnected._
- **Why does `CelularPublicoDto` connect `CatalogoPublicoEndpointTests` to `Guid`, `Guid`, `IReadOnlyList`?**
  _High betweenness centrality (0.094) - this node is a cross-community bridge._
- **Should `3. Fases` be split into smaller, more focused modules?**
  _Cohesion score 0.09523809523809523 - nodes in this community are weakly interconnected._