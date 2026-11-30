# Graph Report - Punto iOS  (2026-11-30)

## Corpus Check
- 492 files · ~262,385 words
- Verdict: corpus is large enough that graph structure adds value.
- Unclassified: 12 file(s) not represented in the graph (top: (none) 5, .css 4, .example 1)

## Summary
- 4670 nodes · 17242 edges · 205 communities (132 shown, 73 thin omitted)
- Extraction: 91% EXTRACTED · 9% INFERRED · 0% AMBIGUOUS · INFERRED: 1539 edges (avg confidence: 0.84)
- Token cost: 0 input · 0 output

## Graph Freshness
- Built from commit: `274db326`
- Run `git rev-parse HEAD` and compare to check if the graph is stale.
- Run `graphify update .` after code changes (no API cost).

## Community Hubs (Navigation)
- Punto iOS — Software Design Document (SDD)
- PuntoIOS.ArchitectureTests.csproj
- 3. Fases
- 0001-decisiones-iniciales.md
- apiGet
- Dispositivo.Registrar
- use-remote-checks.ts
- portal/api.ts
- Instrucciones para Codex / Claude Code — Punto iOS
- Punto iOS
- api/client.ts
- postgres
- CLAUDE.md
- compilerOptions
- http
- celular-detalle.tsx
- PuntoIosDbContext
- PuntoIOS.Application/AssemblyMarker.cs
- PuntoIOS.Domain/AssemblyMarker.cs
- ServiceCollectionExtensions.cs
- DependencyInjection.cs
- seguimiento-cliente.tsx
- IdentificarUsuarioHandler.HandleAsync
- ConsultarPortalHandlerTests
- IReadOnlyList
- Fact
- microsoft_entityframeworkcore
- TestApi
- api/client.ts
- ObtenerSesionHandlerTests
- Notificacion
- List
- LocalFijo
- puntoios_application_common_results
- MotivoDeRechazoDeRespuesta
- reparaciones/api.ts
- GastoReacondicionamiento
- ResponderPresupuestoPortalHandlerTests
- ChecklistYFotosTests
- OrdenReparacion.ActualizarDatosTecnicos
- Dispositivo
- CelularPublicado
- OrdenReparacion
- Cliente
- ProveedoresTests.cs
- BuscarClientesHandler.cs
- CodigoSeguimiento.Generar
- OrdenReparacionDto
- LayerDependencyTests
- PuntoIOS.Domain.Reparaciones
- EmailValidator.cs
- IReadOnlyDictionary
- PortalEndpointTests.cs
- equipo.ts
- IClassFixture
- vitest
- ResponderPresupuestoHandlerTests
- Guid
- usuarios-page.test.tsx
- EntityTypeBuilder
- login-form.tsx
- CambioDeCampo
- Fact
- HttpClient
- ServiceCollectionExtensions.AddCasosDeUso
- GestionDeUsuariosTests
- useAuth
- MigrationBuilder
- CrearVersionPresupuestoHandlerTests
- CatalogoPublicoEndpointTests
- Fase 8 — Celulares y catálogo
- CambioDeCampo
- CelularEnVenta
- DirectorioFijo
- UsuarioFijo
- portal-seguimiento.tsx
- RegistroAuditoria
- EntregarOrdenHandlerTests
- useSesion
- Proveedor
- NotificacionesEnHandlersTests
- Session state (auto-saved — last known reality)
- DotEnv
- NotificadorDeReparaciones
- CuentaCliente.Crear
- catalogo-publico.tsx
- DependencyInjection.AddInfrastructure
- ProblemaConReintento
- PuntoIosDbContext.cs
- notificaciones-page.tsx
- EncabezadosDelPortalAttribute
- celular-detalle.test.tsx
- FotoCelular
- PagedResult
- portal-seguimiento.test.tsx
- MaquinaDeEstadosTests
- FotoOrden
- CurrentUser
- RecibirEquipoHandlerTests
- CrearProveedorHandlerTests
- CostosDeCelularTests
- IdentificarUsuarioHandler
- CelularDto
- backend
- InlineData
- AyudasPortal.CrearClienteAsync
- AutorizacionTests
- Rol
- NotificadorDeReparacionesTests
- CelularEnVentaTests
- ChecklistYFotosEndpointTests
- NotificacionRepoEnMemoria
- portal/api.test.ts
- Theory
- CifradoConDataProtection
- OrdenReparacion.Recibir
- layout.tsx
- ILocalActual
- EliminarPresupuestoHandlerTests
- DispositivoHandlersTests
- ResponderPresupuestoPortalHandler.HandleAsync
- AuditoriaRepoEnMemoria
- orden-detalle.test.tsx
- LimitesDelCatalogoPublico.PorIp
- CrearClienteHandlerTests
- PuntoIOS.Domain.Celulares
- ICurrentUserAccessor
- ControlDeIntentosTests
- ICurrentUserAccessor
- devDependencies
- Usuario.Registrar
- Usar Punto iOS desde internet con el backend en la PC
- NotificacionTests
- DatosTecnicosEndpointTests.OrdenAsync
- Usuario.Registrar
- Permiso
- CuentaCliente
- ResponderPresupuestoPortalHandler
- S23.3 — Reporte de ejecución: Portal del cliente (Fase 8b)
- EliminarVersionDePresupuestoTests.Version
- ArmadorDelPortal
- ArgumentException
- Usuario
- OrdenesDePrueba.En
- DateTimeOffset
- GestionDeRoles
- CatalogosDeCelular.cs
- ObtenerSesionHandler.HandleAsync
- FormatoDeImagen.Detectar
- RolRepositorioEnMemoria
- CancellationToken
- PortalSeguimiento
- GrupoPermisosDto
- RolPermiso
- DispositivosEndpointTests
- package.json
- SeguimientoClienteHandlersTests
- AuditoriaRepoEnMemoria
- scripts
- celulares-page.test.tsx
- cliente-detalle.test.tsx
- clientes-page.test.tsx
- TipoError
- @playwright/test
- nueva-orden-form.test.tsx
- eslint.config.mjs
- dependencies
- seguimiento/page.tsx
- seguimiento-cliente.test.tsx
- ICuentaClienteRepositorio.GuardarCambiosAsync
- vitest.config.mts
- AuditoriaDeRol.Registrar
- OpcionesOrden
- SesionDtoPruebas.LeerAsync
- @testing-library/jest-dom

## God Nodes (most connected - your core abstractions)
1. `OrdenReparacion` - 110 edges
2. `OrdenReparacionDto` - 96 edges
3. `VersionDePresupuesto` - 71 edges
4. `OrdenDetalle()` - 71 edges
5. `PuntoIOS.Domain.Identidad` - 69 edges
6. `PuntoIosDbContext` - 68 edges
7. `CambioDeCampo` - 65 edges
8. `CelularEnVenta` - 65 edges
9. `PuntoIOS.Domain.Auditoria` - 63 edges
10. `useAuth()` - 61 edges

## Surprising Connections (you probably didn't know these)
- `Pruebas mínimas` --references--> `RequirePersonal()`  [INFERRED]
  docs/planes/F8c-cuentas-roles-tienda.md → frontend/src/features/auth/require-personal.tsx
- `Frontend` --references--> `RequirePersonal()`  [INFERRED]
  docs/planes/F8c-cuentas-roles-tienda.md → frontend/src/features/auth/require-personal.tsx
- `Problemas conocidos` --references--> `CatalogoPublico()`  [INFERRED]
  docs/USO-REMOTO.md → frontend/src/features/catalogo/catalogo-publico.tsx
- `Backend` --references--> `IdentificarUsuarioHandler`  [INFERRED]
  docs/planes/F8c-cuentas-roles-tienda.md → backend/src/PuntoIOS.Application/Features/Identidad/IdentificarUsuario/IdentificarUsuarioHandler.cs
- `Etapa A — S23.6 Separar clientes y personal` --references--> `ICuentaClienteRepositorio`  [INFERRED]
  docs/planes/F8c-AB-reporte.md → backend/src/PuntoIOS.Application/Features/Identidad/Puertos/ICuentaClienteRepositorio.cs

## Import Cycles
- None detected.

## Communities (205 total, 73 thin omitted)

### Community 0 - "Punto iOS — Software Design Document (SDD)"
Cohesion: 0.10
Nodes (20): 10. Notificaciones internas, 11. PWA y offline, 12. API, 13. Seguridad y auditoría, 14. Pruebas, 15. Diseño visual, 16. Observabilidad, 17. Definition of Done por slice (+12 more)

### Community 1 - "PuntoIOS.ArchitectureTests.csproj"
Cohesion: 0.06
Nodes (34): net10.0, Microsoft.EntityFrameworkCore.Design (10.0.14), net10.0, Microsoft.NET.Sdk, net10.0, Microsoft.NET.Sdk, net10.0, Microsoft.EntityFrameworkCore.Design (10.0.14) (+26 more)

### Community 2 - "3. Fases"
Cohesion: 0.08
Nodes (24): NotificacionesInternas, 1. Ciclo de cada slice, 2. Hitos de uso real, 3. Fases, 4. Flujos E2E mínimos (Playwright), 5. Definition of Done, 6. Estrategia Git, Fase 10 — Accesorios, repuestos e inventario (+16 more)

### Community 4 - "apiGet"
Cohesion: 0.08
Nodes (39): nombreDePermiso(), NOMBRES_DE_PERMISO, actualizarRol(), cantidadUsuariosDe(), crearRol(), DatosActualizacionRol, DatosRol, eliminarRol() (+31 more)

### Community 5 - "Dispositivo.Registrar"
Cohesion: 0.12
Nodes (14): Dispositivo, Almacenamiento, ClienteId, Color, CreadoEn, CreadoPorUsuarioId, Id, ImeiSerie (+6 more)

### Community 6 - "use-remote-checks.ts"
Cohesion: 0.17
Nodes (14): EstadoPage(), metadata, REMOTE_CHECKS, RemoteCheckId, Row, RowState, StatusBoard(), subscribeToConnection() (+6 more)

### Community 7 - "portal/api.ts"
Cohesion: 0.12
Nodes (18): CODIGOS_PARA_ACTUALIZAR, consultasEnVuelo, enlaceDeRepuestoMasBarato(), errorDeCorte(), esperarConCorte(), EstadoPresupuestoPortal, formatoFechaPlazo, formatoMontoPortal (+10 more)

### Community 8 - "Instrucciones para Codex / Claude Code — Punto iOS"
Cohesion: 0.50
Nodes (3): Instrucciones para Codex / Claude Code — Punto iOS, Primer encargo, Reglas de trabajo

### Community 9 - "Punto iOS"
Cohesion: 0.25
Nodes (7): Cómo ejecutar, Documentación, Estado, Estructura, Pruebas, Punto iOS, Requisitos

### Community 10 - "api/client.ts"
Cohesion: 0.07
Nodes (53): UsuariosRoute(), Pagina, buscarProveedores(), crearProveedor(), esProveedor(), limpiarNombreDeProveedor(), normalizarNombreDeProveedor(), Proveedor (+45 more)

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
Cohesion: 0.06
Nodes (79): CelularRoute(), Detalle(), ACCESORIOS, actualizarCelular(), agregarGastoDeCelular(), cambiarCostoDeCompra(), cambiarEstadoDeCelular(), Celular (+71 more)

### Community 16 - "PuntoIosDbContext"
Cohesion: 0.08
Nodes (21): DesignTimeDbContextFactory, InicializadorBaseDeDatos, PuntoIosDbContext, Auditoria, CelularesEnVenta, Clientes, CuentasCliente, Dispositivos (+13 more)

### Community 19 - "ServiceCollectionExtensions.cs"
Cohesion: 0.03
Nodes (23): ConsultaPortalRequest, RespuestaPresupuestoPortalRequest, Politicas, ListarUsuariosHandler, PuntoIOS.Application.Features.Identidad.ObtenerSesion, PuntoIOS.Application.Features.Identidad.ListarCuentasCliente, PuntoIOS.Domain.Cuentas, PuntoIOS.Api.CatalogoPublico (+15 more)

### Community 20 - "DependencyInjection.cs"
Cohesion: 0.07
Nodes (4): AssemblyMarker, PuntoIOS.Application.Features.Identidad.IdentificarUsuario, PuntoIOS.Infrastructure, PuntoIOS.Api.Extensions

### Community 22 - "seguimiento-cliente.tsx"
Cohesion: 0.29
Nodes (14): formatoFecha, Props, SeguimientoCliente(), conToken(), enviarPorWhatsapp(), generar(), ver(), CodigoSeguimiento (+6 more)

### Community 23 - "IdentificarUsuarioHandler.HandleAsync"
Cohesion: 0.24
Nodes (8): EstadoIdentificacion, Autorizado, Desactivado, NoRegistrado, ResultadoIdentificacion, Desactivado, NoRegistrado, UsuarioAutorizado

### Community 25 - "IReadOnlyList"
Cohesion: 0.04
Nodes (35): BuscarClientesHandler, IClienteRepositorio, IDestinatariosDeNotificaciones, ArmadorDeOrdenes, VersionDePresupuesto, CreadoEn, CreadoPorUsuarioId, EliminadaEn (+27 more)

### Community 28 - "TestApi"
Cohesion: 0.22
Nodes (3): Program, TestApi, Servicios

### Community 29 - "api/client.ts"
Cohesion: 0.05
Nodes (66): ClienteRoute(), Detalle(), actualizarCliente(), CambioDeCampo, Cliente, Coincidencia, crearCliente(), DatosCliente (+58 more)

### Community 31 - "Notificacion"
Cohesion: 0.13
Nodes (12): Notificacion, CreadaEn, Enlace, EntidadId, Id, LeidaEn, LocalId, Texto (+4 more)

### Community 32 - "List"
Cohesion: 0.19
Nodes (9): CrearProveedorRequest, CrearVersionPresupuestoRequest, ItemPresupuestoRequest, ResponderPresupuestoRequest, ProveedorDto, ItemPresupuestoDto, VersionDePresupuestoDto, PresupuestoEndpointTests (+1 more)

### Community 33 - "LocalFijo"
Cohesion: 0.23
Nodes (8): ActualizarCelularCommand, DatosCelularPedido, AgregarGastoCommand, CambiarCostoCompraCommand, CostosCelularHandlersTests, UsuarioConPermisos, LocalFijo, LocalId

### Community 34 - "puntoios_application_common_results"
Cohesion: 0.07
Nodes (27): ValidadorDeRol, FiltroDeOrdenes, PuntoIOS.Application.Common.Results, PuntoIOS.Application.Features.Reparaciones.ListarVersionesPresupuesto, PuntoIOS.Application.Features.Reparaciones.Puertos, PuntoIOS.Application.Features.Clientes.ActualizarCliente, PuntoIOS.Application.Features.Dispositivos.HistorialDispositivo, PuntoIOS.Application.Features.Reparaciones.ConsultarOrdenes (+19 more)

### Community 35 - "MotivoDeRechazoDeRespuesta"
Cohesion: 0.09
Nodes (15): BitacoraDelPortalConLogger, IBitacoraDelPortal, MotivoDeRechazoDeRespuesta, Bloqueado, CodigoConFormatoInvalido, CodigoInexistente, Cupo, FueraDeEsperandoAprobacion (+7 more)

### Community 36 - "reparaciones/api.ts"
Cohesion: 0.04
Nodes (102): actualizarDatosTecnicos(), AVISO_FECHA_ESTIMADA, CALIDADES_SUGERIDAS, cancelarOrden(), Checklist, CHECKLIST_CATALOGO, crearVersionPresupuesto(), DatosTecnicos (+94 more)

### Community 37 - "GastoReacondicionamiento"
Cohesion: 0.10
Nodes (15): GastoReacondicionamientoDto, GastoReacondicionamiento, CelularId, Concepto, CreadoEn, CreadoPorUsuarioId, Id, LocalId (+7 more)

### Community 39 - "ChecklistYFotosTests"
Cohesion: 0.18
Nodes (3): AlmacenEnMemoria, Archivos, ChecklistYFotosTests

### Community 41 - "Dispositivo"
Cohesion: 0.13
Nodes (7): ClienteResumenDto, DispositivoDto, DispositivoValidacion, ListarDispositivosHandler, ObtenerDispositivoHandler, IDispositivoRepositorio, DispositivoRepositorio

### Community 42 - "CelularPublicado"
Cohesion: 0.19
Nodes (7): CelularPublicoDto, EstadoFisicoPublicoDto, ListarCatalogoPublicoHandler, ObtenerCelularPublicoHandler, CelularPublicado, ICatalogoPublicoRepositorio, CatalogoPublicoRepositorio

### Community 43 - "OrdenReparacion"
Cohesion: 0.05
Nodes (37): OrdenReparacion, ChecklistItems, ClienteId, ComponentesAfectados, CreadoEn, CreadoPorUsuarioId, DesbloqueoCifrado, DesbloqueoTipo (+29 more)

### Community 44 - "Cliente"
Cohesion: 0.11
Nodes (16): Cliente, Apellido, CodigoSeguimientoCifrado, CodigoSeguimientoGeneradoEn, CodigoSeguimientoHuella, CreadoEn, CreadoPorUsuarioId, Direccion (+8 more)

### Community 45 - "ProveedoresTests.cs"
Cohesion: 0.09
Nodes (11): HoraDeLectura, PuntoIOS.Application.Features.Proveedores.BuscarProveedores, PuntoIOS.Application.Features.Notificaciones.Puertos, PuntoIOS.Application.Features.Proveedores.Puertos, PuntoIOS.Application.Features.Notificaciones.ConsultarNotificaciones, PuntoIOS.Application.Features.Proveedores.CrearProveedor, PuntoIOS.UnitTests.Proveedores, PuntoIOS.Application.Features.Proveedores (+3 more)

### Community 46 - "BuscarClientesHandler.cs"
Cohesion: 0.33
Nodes (3): PuntoIOS.Application.Features.Clientes.Puertos, PuntoIOS.Application.Features.Clientes.BuscarClientes, PuntoIOS.Application.Features.Clientes.ObtenerCliente

### Community 47 - "CodigoSeguimiento.Generar"
Cohesion: 0.23
Nodes (3): ConsultarPortalCommand, CodigoSeguimiento, CodigoSeguimientoTests

### Community 48 - "OrdenReparacionDto"
Cohesion: 0.13
Nodes (6): OrdenReparacionDto, OrdenResumenDto, EntregarOrdenEndpointTests, AyudasProveedores, ReparacionesEndpointTests, ResponderPresupuestoEndpointTests

### Community 50 - "PuntoIOS.Domain.Reparaciones"
Cohesion: 0.07
Nodes (21): EstadosDePresupuestoPortal, MotivosDeDevolucionDelPortal, PlazoDeRetiro, PuntoIOS.Application.Features.Reparaciones.CrearVersionPresupuesto, PuntoIOS.Application.Features.Portal.ResponderPresupuesto, PuntoIOS.UnitTests.Clientes, PuntoIOS.Application.Features.Reparaciones.ResponderPresupuesto, PuntoIOS.Application.Features.Portal.ConsultarPortal (+13 more)

### Community 52 - "IReadOnlyDictionary"
Cohesion: 0.14
Nodes (8): PortadaDeCelular, IDirectorioDeUsuarios, UsuarioResumen, ChecklistDto, Permisos, MetodosDePago, OpcionesDeGarantia, DirectorioDeUsuarios

### Community 53 - "PortalEndpointTests.cs"
Cohesion: 0.15
Nodes (8): HistorialDeAuditoria, RolesDeSistema, PuntoIOS.Api.Controllers, PuntoIOS.IntegrationTests, PuntoIOS.Application.Features.Identidad, PuntoIOS.Application.Features.Auditoria, PuntoIOS.Domain.Identidad, PuntoIOS.Application.Features.Reparaciones

### Community 54 - "equipo.ts"
Cohesion: 0.10
Nodes (47): DatosParaMetadatos, datosParaMetadatos(), Detalle(), generateMetadata(), METADATOS_GENERICOS, VIDA_SIN_DATOS, EquipoPublico, obtenerEquipo() (+39 more)

### Community 55 - "IClassFixture"
Cohesion: 0.16
Nodes (5): HealthEndpointTests, MigracionCuentasDeClienteTests, MigracionFlujoSimplificadoTests, MigracionGestionDeRolesTests, SeguridadCuentasClienteTests

### Community 56 - "vitest"
Cohesion: 0.06
Nodes (23): mocks, mocks, mocks, mocks, equipos, equipoDeEjemplo(), json(), FOTOS_SIN_DEMORA (+15 more)

### Community 58 - "Guid"
Cohesion: 0.07
Nodes (17): CatalogoPublicoController, DispositivosController, MeController, NotificacionesController, PortalController, ProveedoresController, ReparacionesController, TipoReparacionDto (+9 more)

### Community 59 - "usuarios-page.test.tsx"
Cohesion: 0.14
Nodes (13): cuentaAna, cuentaBeto, dueno, exEmpleado, GESTION, Handler, json(), me() (+5 more)

### Community 60 - "EntityTypeBuilder"
Cohesion: 0.10
Nodes (15): CelularEnVentaConfiguration, FotoCelularConfiguration, GastoReacondicionamientoConfiguration, ClienteConfiguration, DispositivoConfiguration, LocalConfiguration, CuentaClienteConfiguration, PermisoConfiguration (+7 more)

### Community 61 - "login-form.tsx"
Cohesion: 0.07
Nodes (35): 3bis. Cuentas de cliente (Fase 8c, S23.6), FormularioIngreso(), IngresarPage(), Parametros, OjoAbierto(), OjoCerrado(), PasswordInput(), Props (+27 more)

### Community 62 - "CambioDeCampo"
Cohesion: 0.14
Nodes (7): CambiarEstadoOrdenCommand, TiposDeNotificacion, ItemsDeChecklist, EstadosDeReparacion, TiposDeDesbloqueo, TiposDeReparacion, CambiarEstadoOrdenHandlerTests

### Community 63 - "Fact"
Cohesion: 0.07
Nodes (15): CrearCelularRequest, ActualizarClienteRequest, CrearClienteRequest, EquipoNuevoRequest, ActualizarRolRequest, CrearUsuarioDesdeCuentaRequest, RegistrarUsuarioRequest, CuentaClienteDto (+7 more)

### Community 64 - "HttpClient"
Cohesion: 0.11
Nodes (6): NoRealizarRequest, TerminarRequest, AccionesDeEstadoEndpointTests, AyudasOrdenes, NotificacionesEndpointTests, Personal

### Community 66 - "GestionDeUsuariosTests"
Cohesion: 0.27
Nodes (4): ActualizarUsuarioCommand, RegistrarUsuarioCommand, GestionDeUsuariosTests, UsuarioActualFijo

### Community 67 - "useAuth"
Cohesion: 0.06
Nodes (53): nextConfig, CelularesRoute(), ClientesRoute(), PanelPage(), Detalle(), OrdenRoute(), ReparacionesRoute(), RolesRoute() (+45 more)

### Community 68 - "MigrationBuilder"
Cohesion: 0.07
Nodes (12): InicialIdentidad, ClientesYLocales, AuditoriaYEdicionClientes, DispositivosDeClientes, CodigoSeguimientoClientes, PermisoCambiarEstado, DatosTecnicosDeOrden, VersionesPresupuesto (+4 more)

### Community 69 - "CrearVersionPresupuestoHandlerTests"
Cohesion: 0.33
Nodes (3): CrearVersionPresupuestoCommand, ItemPresupuestoInput, CrearVersionPresupuestoHandlerTests

### Community 71 - "Fase 8 — Celulares y catálogo"
Cohesion: 0.11
Nodes (6): CelularesEnVenta, CostosDeCelular, EstadoFisicoSellado, FotosOrdenablesYQuitarFotosDeOrden, CatalogoPublicoTests, Fase 8 — Celulares y catálogo

### Community 72 - "CambioDeCampo"
Cohesion: 0.06
Nodes (11): CatalogoPublicoErrores, FichaDeCelular, ImeiCelularDto, CelularValidacion, ActualizarClienteCommand, ClienteValidacion, CodigoSeguimientoDto, CrearUsuarioDesdeCuentaCommand (+3 more)

### Community 73 - "CelularEnVenta"
Cohesion: 0.08
Nodes (22): CelularDuplicadoDto, CelularEnVenta, Accesorios, AdmiteCambiosDeCostos, Almacenamiento, Color, CostoCompra, CreadoEn (+14 more)

### Community 75 - "UsuarioFijo"
Cohesion: 0.20
Nodes (5): CambiarEstadoCelularCommand, ListarCelularesHandler, CrearCelularCommand, CelularesHandlersTests, UsuarioFijo

### Community 76 - "portal-seguimiento.tsx"
Cohesion: 0.14
Nodes (25): AVISO_RECHAZO_30_DIAS, avisoDePlazoDevolucion(), avisoDePlazoListo(), avisoDePlazoVencido(), EquipoPortal, formatearFechaPlazo(), textoDeEstadoParaCliente(), AccionesRespuesta (+17 more)

### Community 77 - "RegistroAuditoria"
Cohesion: 0.12
Nodes (13): AccionesAuditadas, EntidadesAuditadas, RegistroAuditoria, Accion, Cambios, Entidad, EntidadId, Fecha (+5 more)

### Community 79 - "useSesion"
Cohesion: 0.15
Nodes (15): Backend, Etapa A — S23.6 Separar clientes y personal, Frontend, Pruebas mínimas, EquipoPage(), metadata, MiCuentaPage(), CatalogoPage() (+7 more)

### Community 80 - "Proveedor"
Cohesion: 0.10
Nodes (16): BuscarProveedoresHandler, ErroresDeProveedores, IProveedorRepositorio, Proveedor, CreadoEn, CreadoPorUsuarioId, Id, LocalId (+8 more)

### Community 81 - "NotificacionesEnHandlersTests"
Cohesion: 0.22
Nodes (4): DirectorioFijo, RelojFijo, Ahora, NotificacionesEnHandlersTests

### Community 82 - "Session state (auto-saved — last known reality)"
Cohesion: 0.40
Nodes (4): Recent commits, Resume, Session state (auto-saved — last known reality), Uncommitted changes

### Community 86 - "catalogo-publico.tsx"
Cohesion: 0.15
Nodes (21): obtenerCatalogo(), BotonWhatsApp(), IconoWhatsApp(), BarraDeFiltros(), CatalogoPublico(), CatalogoVacio(), Estado, textoDeCantidad() (+13 more)

### Community 88 - "DependencyInjection.AddInfrastructure"
Cohesion: 0.08
Nodes (4): ObtenerFotoPublicaHandler, ObtenerFotoCelularHandler, ObtenerFotoHandler, DependencyInjection

### Community 92 - "notificaciones-page.tsx"
Cohesion: 0.06
Nodes (53): NotificacionesRoute(), contarNoLeidas(), enlaceSeguro(), formatearHoraRelativa(), listarNotificaciones(), marcarLeida(), marcarTodasLeidas(), MESES (+45 more)

### Community 94 - "celular-detalle.test.tsx"
Cohesion: 0.15
Nodes (10): base, costos, Extra, json(), me(), mocks, pagina(), pesos() (+2 more)

### Community 95 - "FotoCelular"
Cohesion: 0.10
Nodes (13): FotoCelular, CelularId, CreadoEn, CreadoPorUsuarioId, EliminadaEn, EliminadaPorUsuarioId, EstaEliminada, Id (+5 more)

### Community 96 - "PagedResult"
Cohesion: 0.12
Nodes (6): ActualizarUsuarioRequest, RegistroHistorialDto, IAuditoriaRepositorio, FiltroDeCelulares, ImeiDto, ListarCuentasClienteHandler

### Community 97 - "portal-seguimiento.test.tsx"
Cohesion: 0.13
Nodes (13): Desvíos del plan, formatearMontoPortal(), PortalData, ReparacionPortal, activa, cerrada, datos, errorJson() (+5 more)

### Community 98 - "MaquinaDeEstadosTests"
Cohesion: 0.09
Nodes (13): AccionDeEstado, AprobarPresupuesto, Cancelar, EmpezarDiagnostico, Entregar, EnviarPresupuesto, NoRealizar, RechazarPresupuesto (+5 more)

### Community 99 - "FotoOrden"
Cohesion: 0.14
Nodes (12): FotoOrden, CreadoEn, CreadoPorUsuarioId, EliminadaEn, EliminadaPorUsuarioId, EstaEliminada, Id, LocalId (+4 more)

### Community 100 - "CurrentUser"
Cohesion: 0.09
Nodes (15): FirebaseClaims, HttpContextCurrentUserAccessor, PagedResult, TotalPages, CurrentUser, ICurrentUserAccessor, ObtenerUsuarioActualHandler, FakeAccessor (+7 more)

### Community 101 - "RecibirEquipoHandlerTests"
Cohesion: 0.18
Nodes (6): ICifradoDeDatos, RecibirEquipoCommand, DesbloqueoDto, CifradoDePrueba, RecibirEquipoHandlerTests, Invalidos

### Community 104 - "IdentificarUsuarioHandler"
Cohesion: 0.12
Nodes (14): UsuarioLocalClaims, IdentificarUsuarioHandler, Etapa A — S23.6 Separar clientes y personal, Etapa B — S23.7 Gestión de roles y permisos, Qué se hizo, 0. Reglas de trabajo (OBLIGATORIAS, leer antes de empezar), Backend, Encargo para OpenCode — Fase 8c: cuentas de cliente, roles y tienda (+6 more)

### Community 105 - "CelularDto"
Cohesion: 0.16
Nodes (7): ReordenarFotosRequest, CelularDto, CelularResumenDto, CostosCelularDto, FotoCelularDto, CelularesEndpointTests, CostosCelularesEndpointTests

### Community 106 - "backend"
Cohesion: 0.07
Nodes (34): defaults, name, runs-on, steps, timeout-minutes, concurrency, cancel-in-progress, group (+26 more)

### Community 108 - "AyudasPortal.CrearClienteAsync"
Cohesion: 0.11
Nodes (11): EntregarOrdenRequest, RecibirEquipoRequest, PortalDto, ConcurrenciaDeOrdenesEndpointTests, EliminarPresupuestoEndpointTests, AyudasPortal, PortalEndpointTests, PortalLimitesEndpointTests (+3 more)

### Community 109 - "AutorizacionTests"
Cohesion: 0.16
Nodes (4): AutorizacionTests, Endpoints, PostgresFixture, ConnectionString

### Community 110 - "Rol"
Cohesion: 0.12
Nodes (9): Rol, Descripcion, EsAdministrador, EsDeSistema, Id, Nombre, NombreNormalizado, Permisos (+1 more)

### Community 113 - "ChecklistYFotosEndpointTests"
Cohesion: 0.38
Nodes (3): ChecklistRequest, FotoDto, ChecklistYFotosEndpointTests

### Community 114 - "NotificacionRepoEnMemoria"
Cohesion: 0.11
Nodes (11): ContarNotificacionesNoLeidasHandler, ListarNotificacionesHandler, NotificacionDto, NotificacionesMarcadasDto, NotificacionesNoLeidasDto, INotificacionRepositorio, NotificacionRepositorio, ConsultarYMarcarNotificacionesTests (+3 more)

### Community 115 - "portal/api.test.ts"
Cohesion: 0.20
Nodes (13): consultarPortal(), convieneActualizarTrasResponder(), esCodigoInvalido(), esCodigoInvalidoAlResponder(), mensajeDeErrorDelPortal(), mensajeDeErrorDeRespuesta(), mensajeDeLimite(), responderPresupuestoPortal() (+5 more)

### Community 116 - "Theory"
Cohesion: 0.08
Nodes (8): PageRequest, Page, PageSize, Skip, EstadosDeCelular, PageRequestTests, ProveedorTests, RespuestaDePresupuestoTests

### Community 118 - "OrdenReparacion.Recibir"
Cohesion: 0.16
Nodes (4): ChecklistIngreso, ItemChecklist, ItemDePresupuesto, TiposDeItemPresupuesto

### Community 119 - "layout.tsx"
Cohesion: 0.17
Nodes (13): body, display, metadata, RootLayout(), viewport, AuthContext, AuthContextValue, AuthProvider() (+5 more)

### Community 120 - "ILocalActual"
Cohesion: 0.17
Nodes (10): ILocalActual, LocalId, Local, Id, Nombre, LocalesDeSistema, LocalUnico, LocalId (+2 more)

### Community 122 - "DispositivoHandlersTests"
Cohesion: 0.35
Nodes (3): ActualizarDispositivoCommand, CrearDispositivoCommand, DispositivoHandlersTests

### Community 123 - "ResponderPresupuestoPortalHandler.HandleAsync"
Cohesion: 0.11
Nodes (5): ConsultarPortalHandler, BitacoraEnMemoria, Rechazos, Respuestas, Validas

### Community 124 - "AuditoriaRepoEnMemoria"
Cohesion: 0.15
Nodes (9): ActualizarDatosTecnicosCommand, ClienteRepoEnMemoria, Clientes, Guardados, DispositivoRepoEnMemoria, Dispositivos, Guardados, ActualizarDatosTecnicosHandlerTests (+1 more)

### Community 125 - "orden-detalle.test.tsx"
Cohesion: 0.19
Nodes (13): json(), me(), mocks, montoEnPantalla(), orden, PERMISOS_ESTADO, stubApi(), stubCambioDeEstado() (+5 more)

### Community 126 - "LimitesDelCatalogoPublico.PorIp"
Cohesion: 0.13
Nodes (8): CatalogoPublicoOptions, ConsultasPorMinutoPorIp, FotosPorMinutoPorIp, LimitesDelCatalogoPublico, ServiceCollectionExtensions, LimitesDeSesion, SesionOptions, ConsultasPorMinutoPorIp

### Community 129 - "PuntoIOS.Domain.Celulares"
Cohesion: 0.12
Nodes (15): ActualizarCelularRequest, AgregarGastoRequest, CambiarCostoCompraRequest, CambiarEstadoCelularRequest, PuntoIOS.Application.Features.CatalogoPublico.Puertos, PuntoIOS.Application.Features.Celulares.CrearCelular, PuntoIOS.UnitTests.Celulares, PuntoIOS.Domain.Celulares (+7 more)

### Community 130 - "ICurrentUserAccessor"
Cohesion: 0.19
Nodes (33): CelularesController, ActualizarCelularHandler, CambiarEstadoCelularHandler, HistorialCelularHandler, ObtenerCelularHandler, AgregarGastoHandler, CambiarCostoCompraHandler, EliminarGastoHandler (+25 more)

### Community 131 - "ControlDeIntentosTests"
Cohesion: 0.06
Nodes (27): PostgresReadyCheck, PortalOptions, ConsultasPorMinutoPorCodigo, ConsultasPorMinutoPorIp, IntentosInvalidosParaBloquear, DecisionDelControl, Permitir, IControlDeIntentosDelPortal (+19 more)

### Community 132 - "ICurrentUserAccessor"
Cohesion: 0.21
Nodes (18): HistorialClienteHandler, HistorialDispositivoHandler, ActualizarDatosTecnicosHandler, CambiarEstadoOrdenHandler, HistorialOrdenHandler, ListarOrdenesHandler, ListarTecnicosHandler, ObtenerOrdenHandler (+10 more)

### Community 133 - "devDependencies"
Cohesion: 0.18
Nodes (11): devDependencies, @tailwindcss/turbopack@^4, @testing-library/react@^16.3.3, @types/node@^24.19.2, @types/react@^19, typescript@^5, vitest@^5.1.0, @tailwindcss/turbopack (+3 more)

### Community 134 - "Usuario.Registrar"
Cohesion: 0.52
Nodes (3): EliminarUsuarioCommand, EliminarUsuarioHandler, EliminarUsuarioHandlerTests

### Community 135 - "Usar Punto iOS desde internet con el backend en la PC"
Cohesion: 0.33
Nodes (5): Cada vez que se quiera usar, Configuración que esto requiere, Dirección del backend, Problemas conocidos, Usar Punto iOS desde internet con el backend en la PC

### Community 141 - "Permiso"
Cohesion: 0.50
Nodes (3): Permiso, Codigo, Descripcion

### Community 142 - "CuentaCliente"
Cohesion: 0.11
Nodes (17): ObtenerSesionHandler, ICuentaClienteRepositorio, CuentaCliente, CreadaEn, Email, EmailVerificado, FirebaseUid, Id (+9 more)

### Community 143 - "ResponderPresupuestoPortalHandler"
Cohesion: 0.11
Nodes (17): Desenlace, Aplicada, FueraDeEsperandoAprobacion, OrdenInexistente, PresupuestoDesactualizado, PresupuestoYaRespondido, Repetida, SinPresupuestoVigente (+9 more)

### Community 144 - "S23.3 — Reporte de ejecución: Portal del cliente (Fase 8b)"
Cohesion: 0.15
Nodes (12): Alcance implementado, Archivos cambiados, Backend, Backend, Documentación / herramientas, Frontend, Frontend, Grafo (+4 more)

### Community 146 - "ArmadorDelPortal"
Cohesion: 0.40
Nodes (3): ArmadorDelPortal, ItemPresupuestoPortalDto, PresupuestoPortalDto

### Community 147 - "ArgumentException"
Cohesion: 0.16
Nodes (4): VersionDePresupuestoTests, ItemsInvalidos, ManoDeObraConDatosDeRepuesto, RepuestosInvalidos

### Community 148 - "Usuario"
Cohesion: 0.14
Nodes (10): Usuario, Activo, CreadoEn, Email, FirebaseUid, Id, Nombre, Rol (+2 more)

### Community 150 - "DateTimeOffset"
Cohesion: 0.09
Nodes (10): ReparacionPortalDto, OrdenesDeReparacion, ChecklistYFotosDeOrdenes, RespuestaPresupuesto, CobroYGarantiaDeEntrega, SolicitudesDeAcceso, FlujoSimplificadoDeReparaciones, CuentasDeCliente (+2 more)

### Community 152 - "GestionDeRoles"
Cohesion: 0.12
Nodes (11): GestionDeRoles, Desvíos y decisiones tomadas, Fase 8c — Reporte de ejecución A (S23.6) + B (S23.7), Preguntas abiertas para Claude, Pruebas ejecutadas (resultados reales), Estado de pruebas, Falta, Hecho (+3 more)

### Community 154 - "CatalogosDeCelular.cs"
Cohesion: 0.29
Nodes (3): AccesoriosDeCelular, EstadosFisicos, MaquinaDeEstadosDeCelular

### Community 155 - "ObtenerSesionHandler.HandleAsync"
Cohesion: 0.36
Nodes (3): Cliente, Personal, SesionDto

### Community 159 - "FormatoDeImagen.Detectar"
Cohesion: 0.25
Nodes (3): FormatoDeImagen, PuntoIOS.Application.Common.Archivos, PuntoIOS.Infrastructure.Archivos

### Community 160 - "RolRepositorioEnMemoria"
Cohesion: 0.22
Nodes (8): ConflictoDeConcurrenciaException, ConflictoDeNombreDeRolException, RolRepositorioEnMemoria, CantidadesDeUsuarios, FallaPorConcurrencia, FallaPorNombreDuplicado, Guardados, Roles

### Community 161 - "CancellationToken"
Cohesion: 0.05
Nodes (26): CrearRolRequest, IAlmacenDeArchivos, Error, Resultado, Error, EsExitoso, Valor, ArchivoDeFotoCelular (+18 more)

### Community 165 - "PortalSeguimiento"
Cohesion: 0.60
Nodes (4): decodificar(), metadata, Portal(), SeguimientoRoute()

### Community 166 - "GrupoPermisosDto"
Cohesion: 0.60
Nodes (3): GrupoPermisosDto, ListarPermisosHandler, PermisoDto

### Community 167 - "RolPermiso"
Cohesion: 0.50
Nodes (3): RolPermiso, PermisoCodigo, RolId

### Community 170 - "DispositivosEndpointTests"
Cohesion: 0.44
Nodes (3): ActualizarDispositivoRequest, CrearDispositivoRequest, DispositivosEndpointTests

### Community 171 - "package.json"
Cohesion: 0.20
Nodes (9): jsdom@^30.1.3, tailwindcss@^4, @types/react-dom@^19, name, private, version, jsdom, tailwindcss (+1 more)

### Community 173 - "AuditoriaRepoEnMemoria"
Cohesion: 0.39
Nodes (3): AuditoriaRepoEnMemoria, Registros, GestionDeRolesTests

### Community 174 - "scripts"
Cohesion: 0.25
Nodes (8): scripts, build, dev, lint, start, test, test:e2e, typecheck

### Community 175 - "celulares-page.test.tsx"
Cohesion: 0.25
Nodes (3): Handler, iphone, mocks

### Community 176 - "cliente-detalle.test.tsx"
Cohesion: 0.25
Nodes (4): ana, Handler, historial, mocks

### Community 177 - "clientes-page.test.tsx"
Cohesion: 0.25
Nodes (3): ana, Handler, mocks

### Community 178 - "TipoError"
Cohesion: 0.29
Nodes (6): TipoError, Conflicto, DemasiadasSolicitudes, EntidadNoProcesable, NoEncontrado, Validacion

### Community 179 - "@playwright/test"
Cohesion: 0.29
Nodes (3): CORS, @playwright/test@^1.64.1, @playwright/test

### Community 180 - "nueva-orden-form.test.tsx"
Cohesion: 0.33
Nodes (5): ana, iphone, json(), mocks, stubApi()

### Community 181 - "eslint.config.mjs"
Cohesion: 0.33
Nodes (5): eslintConfig, eslint@^9, eslint-config-next@16.4.5, eslint, eslint-config-next

### Community 182 - "dependencies"
Cohesion: 0.33
Nodes (6): dependencies, firebase@^13.2.0, next@16.4.5, react@19.3.0, react-dom@19.3.0, react-dom

### Community 183 - "seguimiento/page.tsx"
Cohesion: 0.47
Nodes (3): metadata, SeguimientoIngresarPage(), IngresarCodigo()

### Community 184 - "seguimiento-cliente.test.tsx"
Cohesion: 0.40
Nodes (5): ana, json(), mocks, respuestaCodigo, stubApi()

## Knowledge Gaps
- **348 isolated node(s):** `ConsultasPorMinutoPorIp`, `Validacion`, `NoEncontrado`, `Conflicto`, `EntidadNoProcesable` (+343 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 1027 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **73 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `Desvíos y decisiones tomadas` connect `GestionDeRoles` to `GestionDeUsuariosTests`, `useAuth`, `login-form.tsx`, `DateTimeOffset`?**
  _High betweenness centrality (0.145) - this node is a cross-community bridge._
- **What connects `ConsultasPorMinutoPorIp`, `Validacion`, `NoEncontrado` to the rest of the system?**
  _348 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `Punto iOS — Software Design Document (SDD)` be split into smaller, more focused modules?**
  _Cohesion score 0.09523809523809523 - nodes in this community are weakly interconnected._
- **Why does `RequirePersonal()` connect `useAuth` to `use-remote-checks.ts`, `IdentificarUsuarioHandler`, `api/client.ts`, `celular-detalle.tsx`, `useSesion`, `api/client.ts`, `GestionDeRoles`, `notificaciones-page.tsx`, `login-form.tsx`?**
  _High betweenness centrality (0.101) - this node is a cross-community bridge._
- **Should `PuntoIOS.ArchitectureTests.csproj` be split into smaller, more focused modules?**
  _Cohesion score 0.06387921022067364 - nodes in this community are weakly interconnected._
- **Why does `useAuth()` connect `useAuth` to `reparaciones/api.ts`, `apiGet`, `api/client.ts`, `celular-detalle.tsx`, `useSesion`, `login-form.tsx`, `seguimiento-cliente.tsx`, `layout.tsx`, `notificaciones-page.tsx`, `api/client.ts`?**
  _High betweenness centrality (0.098) - this node is a cross-community bridge._
- **Should `3. Fases` be split into smaller, more focused modules?**
  _Cohesion score 0.07671957671957672 - nodes in this community are weakly interconnected._