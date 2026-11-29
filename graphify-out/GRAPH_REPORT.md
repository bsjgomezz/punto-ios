# Graph Report - Punto iOS  (2026-11-29)

## Corpus Check
- 409 files · ~207,889 words
- Verdict: corpus is large enough that graph structure adds value.
- Unclassified: 9 file(s) not represented in the graph (top: (none) 5, .example 1, .ico 1)

## Summary
- 3952 nodes · 14513 edges · 143 communities (99 shown, 44 thin omitted)
- Extraction: 91% EXTRACTED · 9% INFERRED · 0% AMBIGUOUS · INFERRED: 1262 edges (avg confidence: 0.84)
- Token cost: 0 input · 0 output

## Graph Freshness
- Built from commit: `699b1f44`
- Run `git rev-parse HEAD` and compare to check if the graph is stale.
- Run `graphify update .` after code changes (no API cost).

## Community Hubs (Navigation)
- Punto iOS — Software Design Document (SDD)
- PuntoIOS.ArchitectureTests.csproj
- 3. Fases
- 0001-decisiones-iniciales.md
- OrdenReparacionDto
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
- SolicitudAcceso
- ConsultarPortalHandlerTests
- Fact
- Fact
- microsoft_entityframeworkcore
- ReparacionesEndpointTests.OrdenesDeDosTecnicosAsync
- api/client.ts
- CodigoSeguimiento.Generar
- IOrdenReparacionRepositorio
- useAuth
- Proveedor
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
- DependencyInjection.cs
- PuntoIOS.Domain.Identidad
- Cliente
- List
- LayerDependencyTests
- puntoios_domain_clientes
- LocalFijo
- ObtenerFotoHandler.HandleAsync
- PortalEndpointTests.cs
- HttpClient
- ControlDeIntentosTests.cs
- NotificadorDeReparaciones
- Task
- Guid
- usuarios-page.test.tsx
- EntityTypeBuilder
- login-form.tsx
- VersionDePresupuesto
- DatosTecnicosEndpointTests.OrdenAsync
- NotificacionesEndpointTests
- ServiceCollectionExtensions.AddCasosDeUso
- GestionDeUsuariosTests
- vitest
- MigrationBuilder
- CrearVersionPresupuestoHandlerTests
- ArmadorDeOrdenes.CompletasAsync
- selector-de-proveedor.tsx
- Resultado
- CelularEnVenta
- DirectorioFijo
- CelularesHandlersTests
- ClienteRepoEnMemoria
- react
- EntregarOrdenHandlerTests
- EliminarPresupuestoHandlerTests
- Desenlace
- NotificacionesEnHandlersTests
- Session state (auto-saved — last known reality)
- DotEnv
- reparaciones-page.tsx
- ChecklistYFotosEndpointTests
- Notificacion
- DependencyInjection.AddInfrastructure
- IReadOnlyDictionary
- ResponderPresupuestoHandlerTests
- celular-detalle.test.tsx
- EncabezadosDelPortalAttribute
- CrearClienteHandlerTests
- FotoCelular
- PagedResult
- OrdenReparacion.CambiarEstado
- FotoOrden
- IClassFixture
- RecibirEquipoHandlerTests
- NotificadorDeReparaciones.cs
- CostosDeCelularTests
- SeguimientoClienteHandlersTests
- CelularDto
- backend
- Theory
- AyudasPortal.CrearClienteAsync
- CrearCelularCommand
- Usuario.Registrar
- NotificadorDeReparacionesTests
- CelularEnVentaTests
- ProveedoresTests.cs
- INotificacionRepositorio
- IdentificarUsuarioHandler.cs
- CatalogosDeCelular.cs
- CifradoConDataProtection
- ChecklistIngreso.cs
- RegistroAuditoria
- ResponderPresupuestoPortalHandler.HandleAsync
- CurrentUser
- orden-detalle.test.tsx
- scripts
- CelularesController.cs
- ICurrentUserAccessor
- auth-provider.tsx
- Usar Punto iOS desde internet con el backend en la PC

## God Nodes (most connected - your core abstractions)
1. `OrdenReparacion` - 87 edges
2. `PuntoIosDbContext` - 73 edges
3. `OrdenReparacionDto` - 68 edges
4. `CelularEnVenta` - 67 edges
5. `OrdenDetalle()` - 62 edges
6. `useAuth()` - 53 edges
7. `PuntoIOS.Domain.Auditoria` - 51 edges
8. `PuntoIOS.Domain.Identidad` - 49 edges
9. `CambioDeCampo` - 46 edges
10. `PuntoIOS.Infrastructure.Persistence.Migrations` - 45 edges

## Surprising Connections (you probably didn't know these)
- `Fase 7 — Portal de seguimiento y notificaciones → Hito A` --references--> `entregar()`  [INFERRED]
  docs/ROADMAP.md → frontend/src/features/reparaciones/orden-detalle.tsx
- `Fase 6 — Reparación, entrega y garantía` --references--> `CobroYGarantiaDeEntrega`  [INFERRED]
  docs/ROADMAP.md → backend/src/PuntoIOS.Infrastructure/Persistence/Migrations/20261112190315_CobroYGarantiaDeEntrega.Designer.cs
- `Fase 8 — Celulares y catálogo` --references--> `CostosDeCelular`  [INFERRED]
  docs/ROADMAP.md → backend/src/PuntoIOS.Infrastructure/Persistence/Migrations/20261129143803_CostosDeCelular.Designer.cs
- `Fase 8 — Celulares y catálogo` --references--> `EstadoFisicoSellado`  [INFERRED]
  docs/ROADMAP.md → backend/src/PuntoIOS.Infrastructure/Persistence/Migrations/20261129151840_EstadoFisicoSellado.Designer.cs
- `Fase 8 — Celulares y catálogo` --references--> `FotosOrdenablesYQuitarFotosDeOrden`  [INFERRED]
  docs/ROADMAP.md → backend/src/PuntoIOS.Infrastructure/Persistence/Migrations/20261129160617_FotosOrdenablesYQuitarFotosDeOrden.Designer.cs

## Import Cycles
- None detected.

## Communities (143 total, 44 thin omitted)

### Community 0 - "Punto iOS — Software Design Document (SDD)"
Cohesion: 0.09
Nodes (21): 10. Notificaciones internas, 11. PWA y offline, 12. API, 13. Seguridad y auditoría, 14. Pruebas, 15. Diseño visual, 16. Observabilidad, 17. Definition of Done por slice (+13 more)

### Community 1 - "PuntoIOS.ArchitectureTests.csproj"
Cohesion: 0.06
Nodes (34): net10.0, Microsoft.EntityFrameworkCore.Design (10.0.14), net10.0, Microsoft.NET.Sdk, net10.0, Microsoft.NET.Sdk, net10.0, Microsoft.EntityFrameworkCore.Design (10.0.14) (+26 more)

### Community 2 - "3. Fases"
Cohesion: 0.11
Nodes (17): 1. Ciclo de cada slice, 2. Hitos de uso real, 3. Fases, 4. Flujos E2E mínimos (Playwright), 5. Definition of Done, 6. Estrategia Git, Fase 10 — Accesorios, repuestos e inventario, Fase 11 — Finanzas → Hito C (+9 more)

### Community 4 - "OrdenReparacionDto"
Cohesion: 0.20
Nodes (4): OrdenReparacionDto, EntregarOrdenEndpointTests, AyudasProveedores, ResponderPresupuestoEndpointTests

### Community 5 - "Dispositivo.Registrar"
Cohesion: 0.09
Nodes (16): EmailValidator, Dispositivo, Almacenamiento, ClienteId, Color, CreadoEn, CreadoPorUsuarioId, Id (+8 more)

### Community 6 - "use-remote-checks.ts"
Cohesion: 0.17
Nodes (14): Home(), REMOTE_CHECKS, RemoteCheckId, Row, RowState, StatusBoard(), subscribeToConnection(), useOnline() (+6 more)

### Community 7 - "portal-seguimiento.tsx"
Cohesion: 0.06
Nodes (56): decodificar(), metadata, Portal(), SeguimientoRoute(), pesos(), CODIGOS_PARA_ACTUALIZAR, consultarPortal(), consultasEnVuelo (+48 more)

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

### Community 15 - "celular-detalle.tsx"
Cohesion: 0.05
Nodes (84): CelularesRoute(), ACCESORIOS, actualizarCelular(), agregarGastoDeCelular(), cambiarCostoDeCompra(), cambiarEstadoDeCelular(), Celular, CelularDuplicado (+76 more)

### Community 16 - "PuntoIosDbContext"
Cohesion: 0.08
Nodes (21): DesignTimeDbContextFactory, InicializadorBaseDeDatos, PuntoIosDbContext, Auditoria, CelularesEnVenta, Clientes, Dispositivos, FotosCelular (+13 more)

### Community 19 - "ServiceCollectionExtensions.cs"
Cohesion: 0.05
Nodes (4): ActualizarClienteRequest, PuntoIOS.Api.Seguridad, PuntoIOS.Application.Features.Reparaciones.Fotos, PuntoIOS.Application.Features.Clientes.SeguimientoCliente

### Community 20 - "DateTimeOffset"
Cohesion: 0.14
Nodes (4): FotoDto, OrdenesDeReparacion, CobroYGarantiaDeEntrega, PuntoIosDbContextModelSnapshot

### Community 22 - "seguimiento-cliente.tsx"
Cohesion: 0.19
Nodes (19): formatoFecha, Props, SeguimientoCliente(), conToken(), enviarPorWhatsapp(), generar(), ver(), ana (+11 more)

### Community 23 - "SolicitudAcceso"
Cohesion: 0.05
Nodes (27): ActualizarUsuarioHandler, DescartarSolicitudAccesoCommand, DescartarSolicitudAccesoHandler, EliminarUsuarioHandler, IdentificarUsuarioHandler, UsuarioAutorizado, ListarSolicitudesAccesoHandler, IRolRepositorio (+19 more)

### Community 26 - "Fact"
Cohesion: 0.15
Nodes (4): ActualizarDatosTecnicosCommand, HealthEndpointTests, IdentificarUsuarioHandlerTests, ActualizarDatosTecnicosHandlerTests

### Community 28 - "ReparacionesEndpointTests.OrdenesDeDosTecnicosAsync"
Cohesion: 0.22
Nodes (3): RecibirEquipoRequest, OrdenResumenDto, ReparacionesEndpointTests

### Community 29 - "api/client.ts"
Cohesion: 0.06
Nodes (51): ClienteRoute(), Detalle(), Cliente, Coincidencia, crearCliente(), DatosCliente, EquipoNuevo, historialDeCliente() (+43 more)

### Community 31 - "IOrdenReparacionRepositorio"
Cohesion: 0.20
Nodes (16): HistorialClienteHandler, ArmadorDelPortal, ActualizarDatosTecnicosHandler, CambiarEstadoOrdenHandler, HistorialOrdenHandler, ListarOrdenesHandler, ListarTecnicosHandler, ObtenerOrdenHandler (+8 more)

### Community 32 - "useAuth"
Cohesion: 0.06
Nodes (54): useAuth(), SessionBar(), contarNoLeidas(), enlaceSeguro(), formatearHoraRelativa(), listarNotificaciones(), marcarLeida(), marcarTodasLeidas() (+46 more)

### Community 33 - "Proveedor"
Cohesion: 0.06
Nodes (28): CrearProveedorRequest, BuscarProveedoresHandler, CrearProveedorCommand, ErroresDeProveedores, ProveedorDto, Rol, Descripcion, EsDeSistema (+20 more)

### Community 34 - "puntoios_application_common_results"
Cohesion: 0.09
Nodes (23): ICurrentUserAccessor, HistorialDeAuditoria, PuntoIOS.Application.Features.Reparaciones.ListarVersionesPresupuesto, PuntoIOS.Application.Features.Reparaciones.Puertos, PuntoIOS.Application.Features.Clientes.ActualizarCliente, PuntoIOS.Application.Features.Dispositivos.HistorialDispositivo, PuntoIOS.Application.Features.Reparaciones.VerDesbloqueo, PuntoIOS.Application.Features.Celulares.Puertos (+15 more)

### Community 35 - "MotivoDeRechazoDeRespuesta"
Cohesion: 0.08
Nodes (15): BitacoraDelPortalConLogger, ConsultarPortalHandler, IBitacoraDelPortal, MotivoDeRechazoDeRespuesta, Bloqueado, CodigoConFormatoInvalido, CodigoInexistente, Cupo (+7 more)

### Community 36 - "reparaciones/api.ts"
Cohesion: 0.04
Nodes (101): Fase 6 — Reparación, entrega y garantía, actualizarDatosTecnicos(), AVISO_FECHA_ESTIMADA, CALIDADES_SUGERIDAS, cambiarEstadoDeOrden(), Checklist, CHECKLIST_CATALOGO, crearVersionPresupuesto() (+93 more)

### Community 37 - "GastoReacondicionamiento"
Cohesion: 0.11
Nodes (15): GastoReacondicionamientoDto, GastoReacondicionamiento, CelularId, Concepto, CreadoEn, CreadoPorUsuarioId, Id, LocalId (+7 more)

### Community 39 - "ChecklistYFotosTests"
Cohesion: 0.22
Nodes (4): ObtenerFotoHandler, AlmacenEnMemoria, Archivos, ChecklistYFotosTests

### Community 40 - "TestApi.CrearAsync"
Cohesion: 0.11
Nodes (5): ActualizarUsuarioRequest, RegistrarUsuarioRequest, UsuarioActualDto, MeEndpointTests, UsuariosEndpointTests

### Community 41 - "LocalUnico"
Cohesion: 0.17
Nodes (10): ILocalActual, LocalId, Local, Id, Nombre, LocalesDeSistema, LocalUnico, LocalId (+2 more)

### Community 42 - "LocalFijo"
Cohesion: 0.26
Nodes (7): ActualizarCelularCommand, AgregarGastoCommand, CambiarCostoCompraCommand, CostosCelularHandlersTests, UsuarioConPermisos, LocalFijo, LocalId

### Community 43 - "OrdenReparacion"
Cohesion: 0.05
Nodes (34): OrdenReparacion, ChecklistItems, ClienteId, ComponentesAfectados, CreadoEn, CreadoPorUsuarioId, DesbloqueoCifrado, DesbloqueoTipo (+26 more)

### Community 44 - "Cliente"
Cohesion: 0.11
Nodes (16): Cliente, Apellido, CodigoSeguimientoCifrado, CodigoSeguimientoGeneradoEn, CodigoSeguimientoHuella, CreadoEn, CreadoPorUsuarioId, Direccion (+8 more)

### Community 45 - "DependencyInjection.cs"
Cohesion: 0.12
Nodes (3): AssemblyMarker, PuntoIOS.Infrastructure, PuntoIOS.Api.Extensions

### Community 46 - "PuntoIOS.Domain.Identidad"
Cohesion: 0.05
Nodes (23): RolesController, ListarRolesHandler, Permiso, Codigo, Descripcion, Permisos, RolesDeSistema, PuntoIOS.Application.Common.Results (+15 more)

### Community 47 - "Cliente"
Cohesion: 0.06
Nodes (10): PortalController, PortadaDeCelular, BuscarClientesHandler, ObtenerClienteHandler, IClienteRepositorio, ConsultarPortalCommand, MetodosDePago, OpcionesDeGarantia (+2 more)

### Community 48 - "List"
Cohesion: 0.36
Nodes (5): CrearVersionPresupuestoRequest, ItemPresupuestoRequest, ItemPresupuestoDto, VersionDePresupuestoDto, PresupuestoEndpointTests

### Community 50 - "puntoios_domain_clientes"
Cohesion: 0.09
Nodes (18): EstadosDePresupuestoPortal, PuntoIOS.Application.Features.Reparaciones.CrearVersionPresupuesto, PuntoIOS.Application.Features.Portal.ResponderPresupuesto, PuntoIOS.UnitTests.Clientes, PuntoIOS.Application.Features.Reparaciones.ConsultarOrdenes, PuntoIOS.Application.Features.Reparaciones.ResponderPresupuesto, PuntoIOS.Application.Features.Portal.ConsultarPortal, PuntoIOS.Application.Features.Reparaciones.EntregarOrden (+10 more)

### Community 51 - "LocalFijo"
Cohesion: 0.35
Nodes (3): ActualizarDispositivoCommand, CrearDispositivoCommand, DispositivoHandlersTests

### Community 52 - "ObtenerFotoHandler.HandleAsync"
Cohesion: 0.16
Nodes (7): FormatoDeImagen, IAlmacenDeArchivos, ArchivoDeFotoCelular, ArchivoDeFoto, AlmacenEnDisco, PuntoIOS.Application.Common.Archivos, PuntoIOS.Infrastructure.Archivos

### Community 53 - "PortalEndpointTests.cs"
Cohesion: 0.19
Nodes (3): PuntoIOS.Api.Controllers, PuntoIOS.IntegrationTests, PuntoIOS.Application.Features.Reparaciones

### Community 54 - "HttpClient"
Cohesion: 0.18
Nodes (3): EntregarOrdenRequest, CambiarEstadoEndpointTests, ConcurrenciaDeOrdenesEndpointTests

### Community 55 - "ControlDeIntentosTests.cs"
Cohesion: 0.47
Nodes (3): PuntoIOS.Application.Features.Portal.Puertos, PuntoIOS.Application.Features.Portal, PuntoIOS.Infrastructure.Portal

### Community 57 - "Task"
Cohesion: 0.04
Nodes (25): IDirectorioDeUsuarios, UsuarioResumen, IDestinatariosDeNotificaciones, IProveedorRepositorio, DirectorioDeUsuarios, CelularRepositorio, DestinatariosDeNotificaciones, OrdenReparacionRepositorio (+17 more)

### Community 58 - "Guid"
Cohesion: 0.08
Nodes (13): ClientesController, MeController, NotificacionesController, ProveedoresController, TipoReparacionDto, UsuariosController, ActualizarClienteCommand, ClienteDto (+5 more)

### Community 59 - "usuarios-page.test.tsx"
Cohesion: 0.14
Nodes (13): dueno, exEmpleado, GESTION, Handler, json(), me(), mocks, pagina() (+5 more)

### Community 60 - "EntityTypeBuilder"
Cohesion: 0.09
Nodes (17): CelularEnVentaConfiguration, FotoCelularConfiguration, GastoReacondicionamientoConfiguration, ClienteConfiguration, DispositivoConfiguration, LocalConfiguration, PermisoConfiguration, RolConfiguration (+9 more)

### Community 61 - "login-form.tsx"
Cohesion: 0.14
Nodes (17): IngresarPage(), BackLink(), OjoAbierto(), OjoCerrado(), PasswordInput(), Props, describeAuthError(), LoginForm() (+9 more)

### Community 62 - "VersionDePresupuesto"
Cohesion: 0.06
Nodes (25): ItemPresupuestoPortalDto, PresupuestoPortalDto, ItemDePresupuesto, TiposDeItemPresupuesto, VersionDePresupuesto, CreadoEn, CreadoPorUsuarioId, EliminadaEn (+17 more)

### Community 64 - "NotificacionesEndpointTests"
Cohesion: 0.13
Nodes (6): CambiarEstadoRequest, Program, NotificacionesEndpointTests, Personal, TestApi, Servicios

### Community 65 - "ServiceCollectionExtensions.AddCasosDeUso"
Cohesion: 0.05
Nodes (3): ReparacionesController, ServiceCollectionExtensions, ListarFotosHandler

### Community 66 - "GestionDeUsuariosTests"
Cohesion: 0.23
Nodes (5): ActualizarUsuarioCommand, RegistrarUsuarioCommand, RolRepositorio, RolRepositorioEnMemoria, GestionDeUsuariosTests

### Community 67 - "vitest"
Cohesion: 0.04
Nodes (37): CelularRoute(), Detalle(), ClientesRoute(), NotificacionesRoute(), PanelPage(), Detalle(), OrdenRoute(), ReparacionesRoute() (+29 more)

### Community 68 - "MigrationBuilder"
Cohesion: 0.05
Nodes (22): InicialIdentidad, ClientesYLocales, AuditoriaYEdicionClientes, DispositivosDeClientes, CodigoSeguimientoClientes, ChecklistYFotosDeOrdenes, PermisoCambiarEstado, DatosTecnicosDeOrden (+14 more)

### Community 69 - "CrearVersionPresupuestoHandlerTests"
Cohesion: 0.36
Nodes (3): CrearVersionPresupuestoCommand, ItemPresupuestoInput, CrearVersionPresupuestoHandlerTests

### Community 70 - "ArmadorDeOrdenes.CompletasAsync"
Cohesion: 0.31
Nodes (3): ClienteResumenDto, ArmadorDeOrdenes, ChecklistDto

### Community 71 - "selector-de-proveedor.tsx"
Cohesion: 0.24
Nodes (15): buscarProveedores(), crearProveedor(), esProveedor(), limpiarNombreDeProveedor(), normalizarNombreDeProveedor(), Proveedor, ESPERA_SUGERENCIAS_MS, mensajeDeErrorAlAgregar() (+7 more)

### Community 72 - "Resultado"
Cohesion: 0.07
Nodes (7): CostosCelularDto, FichaDeCelular, CelularValidacion, ClienteValidacion, CodigoSeguimientoDto, DispositivoValidacion, CambioDeCampo

### Community 73 - "CelularEnVenta"
Cohesion: 0.08
Nodes (22): CelularDuplicadoDto, CelularEnVenta, Accesorios, AdmiteCambiosDeCostos, Almacenamiento, Color, CostoCompra, CreadoEn (+14 more)

### Community 75 - "CelularesHandlersTests"
Cohesion: 0.25
Nodes (4): CambiarEstadoCelularCommand, ListarCelularesHandler, CelularesHandlersTests, UsuarioFijo

### Community 76 - "ClienteRepoEnMemoria"
Cohesion: 0.21
Nodes (8): FiltroDeOrdenes, ClienteRepoEnMemoria, Clientes, Guardados, DispositivoRepoEnMemoria, Dispositivos, Guardados, ListarOrdenesHandlerTests

### Community 77 - "react"
Cohesion: 0.07
Nodes (48): AvisoEmailSinVerificar(), enviar(), describirErrorDeEnvio(), emailSinVerificar(), Envio, ServerIdentity(), State, mocks (+40 more)

### Community 78 - "EntregarOrdenHandlerTests"
Cohesion: 0.12
Nodes (7): EntregarOrdenCommand, AutorizacionTests, Endpoints, PostgresFixture, ConnectionString, EntregarOrdenHandlerTests, OrigenesEntregables

### Community 80 - "Desenlace"
Cohesion: 0.25
Nodes (8): Desenlace, Aplicada, FueraDeEsperandoAprobacion, OrdenInexistente, PresupuestoDesactualizado, PresupuestoYaRespondido, Repetida, SinPresupuestoVigente

### Community 81 - "NotificacionesEnHandlersTests"
Cohesion: 0.21
Nodes (4): DirectorioFijo, RelojFijo, Ahora, NotificacionesEnHandlersTests

### Community 82 - "Session state (auto-saved — last known reality)"
Cohesion: 0.40
Nodes (4): Recent commits, Resume, Session state (auto-saved — last known reality), Uncommitted changes

### Community 84 - "reparaciones-page.tsx"
Cohesion: 0.08
Nodes (23): nextConfig, metadata, SeguimientoIngresarPage(), buscarClientes(), IngresarCodigo(), mocks, listarOrdenes(), listarTecnicos() (+15 more)

### Community 86 - "Notificacion"
Cohesion: 0.14
Nodes (11): Notificacion, CreadaEn, Enlace, EntidadId, Id, LeidaEn, LocalId, Texto (+3 more)

### Community 90 - "IReadOnlyDictionary"
Cohesion: 0.13
Nodes (12): ProblemaConReintento, ResultadoExtensions, Error, Resultado, Error, EsExitoso, Valor, TipoError (+4 more)

### Community 92 - "celular-detalle.test.tsx"
Cohesion: 0.16
Nodes (9): base, costos, Extra, json(), me(), mocks, pagina(), stubApi() (+1 more)

### Community 94 - "CrearClienteHandlerTests"
Cohesion: 0.28
Nodes (3): CrearClienteHandlerTests, AuditoriaRepoEnMemoria, Registros

### Community 95 - "FotoCelular"
Cohesion: 0.10
Nodes (13): FotoCelular, CelularId, CreadoEn, CreadoPorUsuarioId, EliminadaEn, EliminadaPorUsuarioId, EstaEliminada, Id (+5 more)

### Community 96 - "PagedResult"
Cohesion: 0.17
Nodes (3): RegistroHistorialDto, FiltroDeCelulares, ListarUsuariosHandler

### Community 98 - "OrdenReparacion.CambiarEstado"
Cohesion: 0.12
Nodes (4): CambiarEstadoOrdenCommand, MaquinaDeEstados, CambiarEstadoOrdenHandlerTests, MaquinaDeEstadosTests

### Community 99 - "FotoOrden"
Cohesion: 0.12
Nodes (12): FotoOrden, CreadoEn, CreadoPorUsuarioId, EliminadaEn, EliminadaPorUsuarioId, EstaEliminada, Id, LocalId (+4 more)

### Community 100 - "IClassFixture"
Cohesion: 0.12
Nodes (10): CrearClienteRequest, EquipoNuevoRequest, ActualizarDispositivoRequest, CrearDispositivoRequest, ImeiDto, ClientesEndpointTests, DispositivosEndpointTests, PortalLimitesEndpointTests (+2 more)

### Community 101 - "RecibirEquipoHandlerTests"
Cohesion: 0.17
Nodes (6): ICifradoDeDatos, RecibirEquipoCommand, DesbloqueoDto, CifradoDePrueba, RecibirEquipoHandlerTests, Invalidos

### Community 102 - "NotificadorDeReparaciones.cs"
Cohesion: 0.11
Nodes (10): HoraDeLectura, TiposDeNotificacion, EstadosDeReparacion, TiposDeDesbloqueo, TiposDeReparacion, PuntoIOS.Application.Features.Notificaciones.Puertos, PuntoIOS.Application.Features.Notificaciones.ConsultarNotificaciones, PuntoIOS.Application.Features.Notificaciones.MarcarLeidas (+2 more)

### Community 105 - "CelularDto"
Cohesion: 0.16
Nodes (7): ReordenarFotosRequest, CelularDto, CelularResumenDto, FotoCelularDto, ImeiCelularDto, CelularesEndpointTests, CostosCelularesEndpointTests

### Community 106 - "backend"
Cohesion: 0.07
Nodes (34): defaults, name, runs-on, steps, timeout-minutes, concurrency, cancel-in-progress, group (+26 more)

### Community 107 - "Theory"
Cohesion: 0.06
Nodes (10): PageRequest, Page, PageSize, Skip, EstadosDeCelular, SolicitudAccesoTests, NotificacionTests, PageRequestTests (+2 more)

### Community 108 - "AyudasPortal.CrearClienteAsync"
Cohesion: 0.13
Nodes (11): ConsultaPortalRequest, RespuestaPresupuestoPortalRequest, ResponderPresupuestoRequest, EquipoPortalDto, PortalDto, ReparacionPortalDto, EliminarPresupuestoEndpointTests, AyudasPortal (+3 more)

### Community 110 - "Usuario.Registrar"
Cohesion: 0.11
Nodes (14): EliminarUsuarioCommand, Usuario, Activo, CreadoEn, Email, FirebaseUid, Id, Nombre (+6 more)

### Community 113 - "ProveedoresTests.cs"
Cohesion: 0.18
Nodes (5): PuntoIOS.Application.Features.Proveedores.BuscarProveedores, PuntoIOS.Application.Features.Proveedores.Puertos, PuntoIOS.Application.Features.Proveedores.CrearProveedor, PuntoIOS.Application.Features.Proveedores, PuntoIOS.Domain.Proveedores

### Community 114 - "INotificacionRepositorio"
Cohesion: 0.10
Nodes (11): ContarNotificacionesNoLeidasHandler, ListarNotificacionesHandler, NotificacionDto, NotificacionesMarcadasDto, NotificacionesNoLeidasDto, INotificacionRepositorio, NotificacionRepositorio, ConsultarYMarcarNotificacionesTests (+3 more)

### Community 115 - "IdentificarUsuarioHandler.cs"
Cohesion: 0.29
Nodes (7): EstadoIdentificacion, Autorizado, Desactivado, NoRegistrado, ResultadoIdentificacion, Desactivado, NoRegistrado

### Community 116 - "CatalogosDeCelular.cs"
Cohesion: 0.29
Nodes (3): AccesoriosDeCelular, EstadosFisicos, MaquinaDeEstadosDeCelular

### Community 118 - "ChecklistIngreso.cs"
Cohesion: 0.50
Nodes (3): ChecklistIngreso, ItemChecklist, ItemsDeChecklist

### Community 120 - "RegistroAuditoria"
Cohesion: 0.13
Nodes (13): AccionesAuditadas, EntidadesAuditadas, RegistroAuditoria, Accion, Cambios, Entidad, EntidadId, Fecha (+5 more)

### Community 123 - "ResponderPresupuestoPortalHandler.HandleAsync"
Cohesion: 0.17
Nodes (6): ResponderPresupuestoPortalCommand, ResponderPresupuestoPortalHandler, BitacoraEnMemoria, Rechazos, Respuestas, Validas

### Community 124 - "CurrentUser"
Cohesion: 0.08
Nodes (14): FirebaseClaims, HttpContextCurrentUserAccessor, UsuarioLocalClaims, PagedResult, TotalPages, CurrentUser, ObtenerUsuarioActualHandler, FakeAccessor (+6 more)

### Community 125 - "orden-detalle.test.tsx"
Cohesion: 0.24
Nodes (12): json(), me(), mocks, orden, PERMISOS_ESTADO, stubApi(), stubCambioDeEstado(), stubDatosTecnicos() (+4 more)

### Community 128 - "scripts"
Cohesion: 0.25
Nodes (8): scripts, build, dev, lint, start, test, test:e2e, typecheck

### Community 129 - "CelularesController.cs"
Cohesion: 0.16
Nodes (14): ActualizarCelularRequest, AgregarGastoRequest, CambiarCostoCompraRequest, CambiarEstadoCelularRequest, CrearCelularRequest, PuntoIOS.Application.Features.Celulares.CrearCelular, PuntoIOS.UnitTests.Celulares, PuntoIOS.Domain.Celulares (+6 more)

### Community 132 - "ICurrentUserAccessor"
Cohesion: 0.17
Nodes (35): CelularesController, DispositivosController, IAuditoriaRepositorio, ActualizarCelularHandler, CambiarEstadoCelularHandler, HistorialCelularHandler, ObtenerCelularHandler, AgregarGastoHandler (+27 more)

### Community 133 - "auth-provider.tsx"
Cohesion: 0.04
Nodes (51): CORS, eslintConfig, dependencies, firebase@^13.2.0, next@16.4.5, react@19.3.0, react-dom@19.3.0, devDependencies (+43 more)

### Community 135 - "Usar Punto iOS desde internet con el backend en la PC"
Cohesion: 0.33
Nodes (5): Cada vez que se quiera usar, Configuración que esto requiere, Dirección del backend, Problemas conocidos, Usar Punto iOS desde internet con el backend en la PC

## Knowledge Gaps
- **321 isolated node(s):** `Id`, `LocalId`, `Entidad`, `EntidadId`, `Accion` (+316 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 873 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **44 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `entregar()` connect `reparaciones/api.ts` to `MigrationBuilder`?**
  _High betweenness centrality (0.294) - this node is a cross-community bridge._
- **What connects `Id`, `LocalId`, `Entidad` to the rest of the system?**
  _321 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `Punto iOS — Software Design Document (SDD)` be split into smaller, more focused modules?**
  _Cohesion score 0.09090909090909091 - nodes in this community are weakly interconnected._
- **Why does `Fase 7 — Portal de seguimiento y notificaciones → Hito A` connect `MigrationBuilder` to `3. Fases`, `reparaciones/api.ts`?**
  _High betweenness centrality (0.247) - this node is a cross-community bridge._
- **Should `PuntoIOS.ArchitectureTests.csproj` be split into smaller, more focused modules?**
  _Cohesion score 0.06387921022067364 - nodes in this community are weakly interconnected._
- **Why does `OrdenDetalle()` connect `reparaciones/api.ts` to `useAuth`, `vitest`, `portal-seguimiento.tsx`, `selector-de-proveedor.tsx`, `orden-detalle.test.tsx`, `login-form.tsx`?**
  _High betweenness centrality (0.198) - this node is a cross-community bridge._
- **Should `3. Fases` be split into smaller, more focused modules?**
  _Cohesion score 0.1111111111111111 - nodes in this community are weakly interconnected._