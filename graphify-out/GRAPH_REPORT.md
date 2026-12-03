# Graph Report - Punto iOS  (2026-11-30)

## Corpus Check
- 515 files · ~279,654 words
- Verdict: corpus is large enough that graph structure adds value.
- Unclassified: 12 file(s) not represented in the graph (top: (none) 5, .css 4, .example 1)

## Summary
- 4886 nodes · 17994 edges · 177 communities (121 shown, 56 thin omitted)
- Extraction: 91% EXTRACTED · 9% INFERRED · 0% AMBIGUOUS · INFERRED: 1603 edges (avg confidence: 0.84)
- Token cost: 0 input · 0 output

## Graph Freshness
- Built from commit: `4608f1c3`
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
- portal-seguimiento.tsx
- Instrucciones para Codex / Claude Code — Punto iOS
- Punto iOS
- ResponderPresupuestoPortalHandlerTests
- postgres
- CLAUDE.md
- compilerOptions
- http
- celular-detalle.tsx
- PuntoIosDbContext
- PuntoIOS.Application/AssemblyMarker.cs
- PuntoIOS.Domain/AssemblyMarker.cs
- ServiceCollectionExtensions.cs
- TestApi.cs
- seguimiento-cliente.tsx
- VersionDePresupuesto
- usuarios-page.tsx
- Task
- BitacoraDelPortalConLogger
- microsoft_entityframeworkcore
- RecibirEquipoRequest
- api/client.ts
- ObtenerSesionHandlerTests
- CelularPublicoDto
- List
- ResponderPresupuestoHandlerTests
- puntoios_application_common_results
- ResponderPresupuestoPortalHandler.HandleAsync
- reparaciones/api.ts
- GastoReacondicionamiento
- ConsultarPortalHandlerTests
- Stream
- Fact
- Resultado
- ListarNotificacionesHandler.HandleAsync
- OrdenReparacion
- Cliente
- CifradoConDataProtection
- celular-detalle.test.tsx
- PagedResult
- RecibirEquipoRequest
- LayerDependencyTests
- PuntoIOS.Domain.Reparaciones
- EmailValidator.cs
- PuntoIosDbContext.cs
- PortalEndpointTests.cs
- equipo.ts
- IClassFixture
- vitest
- solicitar-reparacion-form.tsx
- Guid
- usuarios-page.test.tsx
- EntityTypeBuilder
- RequirePersonal
- CambioDeCampo
- Task
- HttpClient
- TestApi.cs
- auth-provider.tsx
- DateTimeOffset
- CrearVersionPresupuestoHandlerTests
- CatalogoPublicoEndpointTests
- IdentificarUsuarioHandlerTests
- PostgresFixture
- CelularEnVenta
- seguimiento/page.tsx
- UsuarioFijo
- celulares-page.test.tsx
- RegistroAuditoria
- EntregarOrdenHandlerTests
- PageRequest
- Proveedor
- LocalFijo
- Session state (auto-saved — last known reality)
- DotEnv
- DecisionDelControl
- Usuario
- catalogo-publico.tsx
- DependencyInjection.AddInfrastructure
- TipoError
- EstadoDeIp
- notificaciones-page.tsx
- EncabezadosDelPortalAttribute
- DateTimeOffset
- FotoCelular
- IRolRepositorio.GuardarCambiosAsync
- Roles.Tecnico
- MaquinaDeEstadosTests
- FotoOrden
- nueva-orden-form.test.tsx
- BuscarClientesHandler.cs
- MotivoDeDescarteWeb
- CostosDeCelularTests
- EliminarUsuarioHandlerTests
- CelularDto
- backend
- Theory
- AyudasPortal.CrearClienteAsync
- GrupoPermisosDto
- Rol
- NotificadorDeReparacionesTests
- CelularEnVentaTests
- selector-de-proveedor.tsx
- Notificacion
- reparaciones-page.test.tsx
- IAlmacenDeArchivos.cs
- EntregarOrdenEndpointTests
- S23.4/S23.5 — Reporte de ejecución: Pedido web y plazo vencido (Fase 8b)
- PostgresReadyCheck
- ILocalActual
- ListarUsuariosHandler.cs
- DispositivoHandlersTests
- DatosTecnicosEndpointTests.OrdenAsync
- Entrega.cs
- orden-detalle.test.tsx
- LimitesDelCatalogoPublico.PorIp
- CrearClienteHandlerTests
- PuntoIOS.Domain.Celulares
- ICurrentUserAccessor
- ControlDeIntentosTests
- LimitesDePedidosWeb.PorIp
- package.json
- Usar Punto iOS desde internet con el backend en la PC
- DispositivoRepoEnMemoria
- VigilanteDePlazosDeRetiro
- IdentificarUsuarioHandler.HandleAsync
- Permiso
- CuentaCliente
- Encargo para OpenCode — S23.3 Portal del cliente (Fase 8b)
- S23.3 — Reporte de ejecución: Portal del cliente (Fase 8b)
- Usuario.Registrar
- OrdenesDePrueba.En
- CatalogosDeCelular.cs
- react
- CurrentUser
- CancellationToken
- RolPermiso
- SolicitudWeb
- DependencyInjection.cs
- Proveedor.Registrar
- scripts
- ConsultarPortalHandler.HandleAsync
- Desenlace
- ListarOrdenesHandlerTests

## God Nodes (most connected - your core abstractions)
1. `OrdenReparacion` - 120 edges
2. `OrdenReparacionDto` - 97 edges
3. `OrdenDetalle()` - 73 edges
4. `PuntoIosDbContext` - 68 edges
5. `CelularEnVenta` - 65 edges
6. `CambioDeCampo` - 64 edges
7. `PuntoIOS.Domain.Identidad` - 64 edges
8. `useAuth()` - 63 edges
9. `PuntoIOS.Domain.Auditoria` - 61 edges
10. `PuntoIOS.Infrastructure.Persistence` - 60 edges

## Surprising Connections (you probably didn't know these)
- `Decisiones y desvíos` --references--> `ApiError`  [INFERRED]
  docs/planes/S23.4-S23.5-reporte.md → frontend/src/lib/api/client.ts
- `S23.5 — Plazo de retiro vencido` --references--> `VigilanteDePlazosDeRetiro`  [INFERRED]
  docs/planes/S23.4-S23.5-reporte.md → backend/src/PuntoIOS.Api/Plazos/VigilanteDePlazosDeRetiro.cs
- `Contexto que tenés que leer primero` --references--> `ResponderPresupuestoPortalHandler`  [INFERRED]
  docs/planes/S23.3-portal-del-cliente.md → backend/src/PuntoIOS.Application/Features/Portal/ResponderPresupuesto/ResponderPresupuestoPortalHandler.cs
- `Frontend` --references--> `RequirePersonal()`  [INFERRED]
  docs/planes/F8c-cuentas-roles-tienda.md → frontend/src/features/auth/require-personal.tsx
- `Problemas conocidos` --references--> `CatalogoPublico()`  [INFERRED]
  docs/USO-REMOTO.md → frontend/src/features/catalogo/catalogo-publico.tsx

## Import Cycles
- None detected.

## Communities (177 total, 56 thin omitted)

### Community 0 - "Punto iOS — Software Design Document (SDD)"
Cohesion: 0.10
Nodes (20): 10. Notificaciones internas, 11. PWA y offline, 12. API, 13. Seguridad y auditoría, 14. Pruebas, 15. Diseño visual, 16. Observabilidad, 17. Definition of Done por slice (+12 more)

### Community 1 - "PuntoIOS.ArchitectureTests.csproj"
Cohesion: 0.06
Nodes (34): net10.0, Microsoft.EntityFrameworkCore.Design (10.0.14), net10.0, Microsoft.NET.Sdk, net10.0, Microsoft.NET.Sdk, net10.0, Microsoft.EntityFrameworkCore.Design (10.0.14) (+26 more)

### Community 2 - "3. Fases"
Cohesion: 0.10
Nodes (21): 1. Ciclo de cada slice, 2. Hitos de uso real, 3. Fases, 4. Flujos E2E mínimos (Playwright), 5. Definition of Done, 6. Estrategia Git, Fase 10 — Accesorios, repuestos e inventario, Fase 11 — Finanzas → Hito C (+13 more)

### Community 4 - "apiGet"
Cohesion: 0.08
Nodes (41): Etapa B — S23.7 Gestión de roles y permisos, 3. Roles y permisos, actualizarRol(), cantidadUsuariosDe(), crearRol(), DatosActualizacionRol, DatosRol, eliminarRol() (+33 more)

### Community 5 - "Dispositivo.Registrar"
Cohesion: 0.11
Nodes (14): Dispositivo, Almacenamiento, ClienteId, Color, CreadoEn, CreadoPorUsuarioId, Id, ImeiSerie (+6 more)

### Community 6 - "use-remote-checks.ts"
Cohesion: 0.16
Nodes (15): EstadoPage(), metadata, REMOTE_CHECKS, RemoteCheckId, Row, RowState, StatusBoard(), subscribeToConnection() (+7 more)

### Community 7 - "portal-seguimiento.tsx"
Cohesion: 0.05
Nodes (74): decodificar(), metadata, Portal(), SeguimientoRoute(), AVISO_RECHAZO_30_DIAS, avisoDePlazoDevolucion(), avisoDePlazoListo(), avisoDePlazoVencido() (+66 more)

### Community 8 - "Instrucciones para Codex / Claude Code — Punto iOS"
Cohesion: 0.50
Nodes (3): Instrucciones para Codex / Claude Code — Punto iOS, Primer encargo, Reglas de trabajo

### Community 9 - "Punto iOS"
Cohesion: 0.25
Nodes (7): Cómo ejecutar, Documentación, Estado, Estructura, Pruebas, Punto iOS, Requisitos

### Community 10 - "ResponderPresupuestoPortalHandlerTests"
Cohesion: 0.13
Nodes (5): ChecklistIngreso, ItemChecklist, ItemsDeChecklist, ItemDePresupuesto, ResponderPresupuestoPortalHandlerTests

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
Cohesion: 0.07
Nodes (22): ProveedorDto, DesignTimeDbContextFactory, PuntoIosDbContext, Auditoria, CelularesEnVenta, Clientes, CuentasCliente, Dispositivos (+14 more)

### Community 19 - "ServiceCollectionExtensions.cs"
Cohesion: 0.03
Nodes (15): SolicitarReparacionRequest, ConsultaPortalRequest, RespuestaPresupuestoPortalRequest, NoRealizarRequest, TerminarRequest, Program, PuntoIOS.Application.Features.Identidad.ListarCuentasCliente, PuntoIOS.Api.Plazos (+7 more)

### Community 20 - "TestApi.cs"
Cohesion: 0.10
Nodes (12): CrearProveedorRequest, ErroresDeProveedores, TiposDeNotificacion, EstadosDeReparacion, TiposDeDesbloqueo, TiposDeReparacion, PuntoIOS.Application.Features.Proveedores.BuscarProveedores, PuntoIOS.Application.Features.Proveedores.Puertos (+4 more)

### Community 22 - "seguimiento-cliente.tsx"
Cohesion: 0.19
Nodes (19): formatoFecha, Props, SeguimientoCliente(), conToken(), enviarPorWhatsapp(), generar(), ver(), ana (+11 more)

### Community 23 - "VersionDePresupuesto"
Cohesion: 0.05
Nodes (25): VersionDePresupuesto, CreadoEn, CreadoPorUsuarioId, EliminadaEn, EliminadaPorUsuarioId, EnviadaEn, EnviadaPorUsuarioId, EstaEliminada (+17 more)

### Community 24 - "usuarios-page.tsx"
Cohesion: 0.11
Nodes (30): Pagina, actualizarUsuario(), CambioUsuario, crearUsuario(), CuentaCliente, eliminarUsuario(), listarCuentasCliente(), listarRoles() (+22 more)

### Community 25 - "Task"
Cohesion: 0.04
Nodes (22): PortadaDeCelular, ActualizarRolCommand, IDirectorioDeUsuarios, UsuarioResumen, IDestinatariosDeNotificaciones, INotificacionRepositorio, Permisos, DirectorioDeUsuarios (+14 more)

### Community 26 - "BitacoraDelPortalConLogger"
Cohesion: 0.09
Nodes (15): BitacoraDelPortalConLogger, IBitacoraDelPortal, MotivoDeRechazoDeRespuesta, Bloqueado, CodigoConFormatoInvalido, CodigoInexistente, Cupo, FueraDeEsperandoAprobacion (+7 more)

### Community 28 - "RecibirEquipoRequest"
Cohesion: 0.15
Nodes (4): OrdenResumenDto, ReparacionesEndpointTests, TestApi, Servicios

### Community 29 - "api/client.ts"
Cohesion: 0.06
Nodes (54): actualizarCliente(), CambioDeCampo, Cliente, Coincidencia, crearCliente(), DatosCliente, EquipoNuevo, historialDeCliente() (+46 more)

### Community 30 - "ObtenerSesionHandlerTests"
Cohesion: 0.15
Nodes (5): ClienteRepoEnMemoria, Clientes, Guardados, CuentaClienteTests, ObtenerSesionHandlerTests

### Community 31 - "CelularPublicoDto"
Cohesion: 0.22
Nodes (7): CelularPublicoDto, EstadoFisicoPublicoDto, ListarCatalogoPublicoHandler, ObtenerCelularPublicoHandler, CelularPublicado, ICatalogoPublicoRepositorio, CatalogoPublicoRepositorio

### Community 32 - "List"
Cohesion: 0.19
Nodes (8): ItemPresupuestoRequest, ChecklistDto, ItemPresupuestoDto, OrdenReparacionDto, VersionDePresupuestoDto, PresupuestoEndpointTests, AyudasProveedores, ResponderPresupuestoEndpointTests

### Community 34 - "puntoios_application_common_results"
Cohesion: 0.07
Nodes (30): HistorialDeAuditoria, ValidadorDeRol, HoraDeLectura, PuntoIOS.Application.Common.Results, PuntoIOS.Application.Features.Clientes.ActualizarCliente, PuntoIOS.Application.Features.Dispositivos.HistorialDispositivo, PuntoIOS.Application.Features.Reparaciones.VerDesbloqueo, PuntoIOS.Application.Features.Celulares.Puertos (+22 more)

### Community 35 - "ResponderPresupuestoPortalHandler.HandleAsync"
Cohesion: 0.15
Nodes (6): ResponderPresupuestoPortalCommand, ResponderPresupuestoPortalHandler, BitacoraEnMemoria, Rechazos, Respuestas, Validas

### Community 36 - "reparaciones/api.ts"
Cohesion: 0.04
Nodes (120): actualizarDatosTecnicos(), AVISO_FECHA_ESTIMADA, CALIDADES_SUGERIDAS, cancelarOrden(), Checklist, CHECKLIST_CATALOGO, crearVersionPresupuesto(), DatosTecnicos (+112 more)

### Community 37 - "GastoReacondicionamiento"
Cohesion: 0.11
Nodes (14): GastoReacondicionamiento, CelularId, Concepto, CreadoEn, CreadoPorUsuarioId, Id, LocalId, Monto (+6 more)

### Community 38 - "ConsultarPortalHandlerTests"
Cohesion: 0.08
Nodes (4): CodigoSeguimiento, CodigoSeguimientoTests, SeguimientoClienteHandlersTests, ConsultarPortalHandlerTests

### Community 39 - "Stream"
Cohesion: 0.23
Nodes (6): IAlmacenDeArchivos, ArchivoDeFotoCelular, ArchivoDeFoto, AlmacenEnDisco, AlmacenEnMemoria, Archivos

### Community 40 - "Fact"
Cohesion: 0.14
Nodes (5): ActualizarDatosTecnicosCommand, HealthEndpointTests, CatalogoPublicoTests, ActualizarDatosTecnicosHandlerTests, DatosTecnicosTests

### Community 41 - "Resultado"
Cohesion: 0.05
Nodes (15): ICifradoDeDatos, CatalogoPublicoErrores, FichaDeCelular, CelularValidacion, ListarFotosCelularHandler, ClienteValidacion, CodigoSeguimientoDto, DispositivoValidacion (+7 more)

### Community 42 - "ListarNotificacionesHandler.HandleAsync"
Cohesion: 0.21
Nodes (6): ContarNotificacionesNoLeidasHandler, ListarNotificacionesHandler, NotificacionesMarcadasDto, NotificacionesNoLeidasDto, ConsultarYMarcarNotificacionesTests, PuntoIOS.Application.Features.Notificaciones.ConsultarNotificaciones

### Community 43 - "OrdenReparacion"
Cohesion: 0.05
Nodes (39): OrdenReparacion, ChecklistItems, ClienteId, ComponentesAfectados, CreadoEn, CreadoPorUsuarioId, DesbloqueoCifrado, DesbloqueoTipo (+31 more)

### Community 44 - "Cliente"
Cohesion: 0.10
Nodes (18): ActualizarClienteCommand, Cliente, Apellido, CodigoSeguimientoCifrado, CodigoSeguimientoGeneradoEn, CodigoSeguimientoHuella, CreadoEn, CreadoPorUsuarioId (+10 more)

### Community 45 - "CifradoConDataProtection"
Cohesion: 0.20
Nodes (3): CifradoConDataProtection, Politicas, PuntoIOS.Api.Seguridad

### Community 46 - "celular-detalle.test.tsx"
Cohesion: 0.15
Nodes (10): base, costos, Extra, json(), me(), mocks, pagina(), pesos() (+2 more)

### Community 47 - "PagedResult"
Cohesion: 0.11
Nodes (13): CrearCelularRequest, ActualizarClienteRequest, CrearClienteRequest, EquipoNuevoRequest, ActualizarDispositivoRequest, CrearDispositivoRequest, ActualizarUsuarioRequest, DispositivoDto (+5 more)

### Community 48 - "RecibirEquipoRequest"
Cohesion: 0.38
Nodes (3): ChecklistRequest, FotoDto, ChecklistYFotosEndpointTests

### Community 50 - "PuntoIOS.Domain.Reparaciones"
Cohesion: 0.08
Nodes (22): TiposDeItemPresupuesto, PuntoIOS.Application.Features.Reparaciones.CrearVersionPresupuesto, PuntoIOS.Application.Features.Reparaciones.ListarVersionesPresupuesto, PuntoIOS.Application.Features.Reparaciones.Puertos, PuntoIOS.Application.Features.Portal.ResponderPresupuesto, PuntoIOS.UnitTests.Clientes, PuntoIOS.Application.Features.Reparaciones.ConsultarOrdenes, PuntoIOS.Application.Features.Reparaciones.ResponderPresupuesto (+14 more)

### Community 52 - "PuntoIosDbContext.cs"
Cohesion: 0.10
Nodes (12): CrearRolRequest, OpcionesOrden, OrdenCuentasCliente, PuntoIOS.Application.Features.Identidad.ObtenerSesion, PuntoIOS.Domain.Cuentas, PuntoIOS.UnitTests.Identidad, PuntoIOS.Application.Features.Identidad.ListarPermisos, PuntoIOS.Application.Features.Identidad.ActualizarRol (+4 more)

### Community 53 - "PortalEndpointTests.cs"
Cohesion: 0.18
Nodes (6): RolesDeSistema, PuntoIOS.Api.Controllers, PuntoIOS.IntegrationTests, PuntoIOS.Application.Features.Identidad, PuntoIOS.Domain.Identidad, PuntoIOS.Application.Features.Reparaciones

### Community 54 - "equipo.ts"
Cohesion: 0.10
Nodes (50): DatosParaMetadatos, datosParaMetadatos(), Detalle(), EquipoPage(), generateMetadata(), METADATOS_GENERICOS, VIDA_SIN_DATOS, EquipoPublico (+42 more)

### Community 55 - "IClassFixture"
Cohesion: 0.11
Nodes (8): MigracionCuentasDeClienteTests, MigracionFlujoSimplificadoTests, MigracionGestionDeRolesTests, MigracionPedidosWebYPlazoVencidoTests, PedidosWebEndpointTests, Solicitud, SeguimientoClienteEndpointTests, SeguridadCuentasClienteTests

### Community 56 - "vitest"
Cohesion: 0.04
Nodes (27): completar(), completarRegistro(), mocks, mocks, mocks, mocks, equipos, equipoDeEjemplo() (+19 more)

### Community 57 - "solicitar-reparacion-form.tsx"
Cohesion: 0.09
Nodes (21): metadata, MiCuentaPage(), CatalogoPage(), metadata, metadata, RepararPage(), linkDeWhatsAppGeneral(), PiePublico() (+13 more)

### Community 58 - "Guid"
Cohesion: 0.06
Nodes (18): CatalogoPublicoController, CelularesController, ClientesController, DispositivosController, MeController, NotificacionesController, PedidosWebController, PortalController (+10 more)

### Community 59 - "usuarios-page.test.tsx"
Cohesion: 0.14
Nodes (13): cuentaAna, cuentaBeto, dueno, exEmpleado, GESTION, Handler, json(), me() (+5 more)

### Community 60 - "EntityTypeBuilder"
Cohesion: 0.10
Nodes (15): FotoCelularConfiguration, GastoReacondicionamientoConfiguration, ClienteConfiguration, DispositivoConfiguration, LocalConfiguration, CuentaClienteConfiguration, PermisoConfiguration, RolConfiguration (+7 more)

### Community 61 - "RequirePersonal"
Cohesion: 0.04
Nodes (59): Desvíos y decisiones tomadas, Etapa A — S23.6 Separar clientes y personal, Fase 8c — Reporte de ejecución A (S23.6) + B (S23.7), Preguntas abiertas para Claude, Pruebas ejecutadas (resultados reales), Qué se hizo, Backend, Etapa A — S23.6 Separar clientes y personal (+51 more)

### Community 63 - "Task"
Cohesion: 0.08
Nodes (10): ActualizarRolRequest, CrearUsuarioDesdeCuentaRequest, RegistrarUsuarioRequest, UsuarioActualDto, RolDto, CuentasClienteEndpointTests, MeEndpointTests, RolesEndpointTests (+2 more)

### Community 64 - "HttpClient"
Cohesion: 0.10
Nodes (5): EntregarOrdenRequest, AccionesDeEstadoEndpointTests, AyudasOrdenes, NotificacionesEndpointTests, Personal

### Community 67 - "auth-provider.tsx"
Cohesion: 0.08
Nodes (37): nextConfig, body, display, metadata, RootLayout(), viewport, PanelPage(), AuthContext (+29 more)

### Community 68 - "DateTimeOffset"
Cohesion: 0.04
Nodes (24): InicialIdentidad, ClientesYLocales, AuditoriaYEdicionClientes, CodigoSeguimientoClientes, OrdenesDeReparacion, ChecklistYFotosDeOrdenes, PermisoCambiarEstado, DatosTecnicosDeOrden (+16 more)

### Community 69 - "CrearVersionPresupuestoHandlerTests"
Cohesion: 0.35
Nodes (3): CrearVersionPresupuestoCommand, ItemPresupuestoInput, CrearVersionPresupuestoHandlerTests

### Community 70 - "CatalogoPublicoEndpointTests"
Cohesion: 0.19
Nodes (4): AgregarGastoRequest, CambiarCostoCompraRequest, CambiarEstadoCelularRequest, CatalogoPublicoEndpointTests

### Community 73 - "CelularEnVenta"
Cohesion: 0.07
Nodes (23): CelularDuplicadoDto, CelularEnVenta, Accesorios, AdmiteCambiosDeCostos, Almacenamiento, Color, CostoCompra, CreadoEn (+15 more)

### Community 74 - "seguimiento/page.tsx"
Cohesion: 0.36
Nodes (4): metadata, SeguimientoIngresarPage(), IngresarCodigo(), mocks

### Community 75 - "UsuarioFijo"
Cohesion: 0.12
Nodes (10): ActualizarCelularCommand, CambiarEstadoCelularCommand, DatosCelularPedido, ListarCelularesHandler, AgregarGastoCommand, CambiarCostoCompraCommand, CrearCelularCommand, CelularesHandlersTests (+2 more)

### Community 76 - "celulares-page.test.tsx"
Cohesion: 0.25
Nodes (3): Handler, iphone, mocks

### Community 77 - "RegistroAuditoria"
Cohesion: 0.14
Nodes (12): AccionesAuditadas, EntidadesAuditadas, RegistroAuditoria, Accion, Cambios, Entidad, EntidadId, Fecha (+4 more)

### Community 79 - "PageRequest"
Cohesion: 0.11
Nodes (7): RegistroHistorialDto, IAuditoriaRepositorio, FiltroDeCelulares, BuscarClientesHandler, ObtenerClienteHandler, IClienteRepositorio, ClienteRepositorio

### Community 80 - "Proveedor"
Cohesion: 0.14
Nodes (13): IProveedorRepositorio, Proveedor, CreadoEn, CreadoPorUsuarioId, Id, LocalId, Nombre, NombreNormalizado (+5 more)

### Community 81 - "LocalFijo"
Cohesion: 0.06
Nodes (24): CrearRolCommand, EliminarRolCommand, RecibirEquipoCommand, DesbloqueoDto, AuditoriaRepoEnMemoria, Registros, DirectorioFijo, LocalFijo (+16 more)

### Community 82 - "Session state (auto-saved — last known reality)"
Cohesion: 0.40
Nodes (4): Recent commits, Resume, Session state (auto-saved — last known reality), Uncommitted changes

### Community 84 - "DecisionDelControl"
Cohesion: 0.20
Nodes (8): DecisionDelControl, Permitir, IControlDeIntentosDelPortal, MotivoDeRechazo, Bloqueado, Cupo, Formato, Inexistente

### Community 85 - "Usuario"
Cohesion: 0.12
Nodes (10): Usuario, Activo, CreadoEn, Email, FirebaseUid, Id, Nombre, Rol (+2 more)

### Community 86 - "catalogo-publico.tsx"
Cohesion: 0.18
Nodes (18): BarraDeFiltros(), CatalogoPublico(), CatalogoVacio(), Estado, textoDeCantidad(), capacidadEnGb(), compararTexto(), filtrarEquipos() (+10 more)

### Community 90 - "TipoError"
Cohesion: 0.14
Nodes (9): ProblemaConReintento, ResultadoExtensions, Error, TipoError, Conflicto, DemasiadasSolicitudes, EntidadNoProcesable, NoEncontrado (+1 more)

### Community 91 - "EstadoDeIp"
Cohesion: 0.11
Nodes (12): ControlDeIntentosEnMemoria, EntradasEnMemoria, Entrada, Descartada, EstadoDeCodigo, Cupo, EstadoDeIp, BloqueadaHasta (+4 more)

### Community 92 - "notificaciones-page.tsx"
Cohesion: 0.06
Nodes (52): contarNoLeidas(), enlaceSeguro(), formatearHoraRelativa(), listarNotificaciones(), marcarLeida(), marcarTodasLeidas(), MESES, Notificacion (+44 more)

### Community 94 - "DateTimeOffset"
Cohesion: 0.13
Nodes (4): NotificadorDeReparaciones, PlazoDeRetiro, DispositivosDeClientes, PuntoIosDbContextModelSnapshot

### Community 95 - "FotoCelular"
Cohesion: 0.10
Nodes (13): FotoCelular, CelularId, CreadoEn, CreadoPorUsuarioId, EliminadaEn, EliminadaPorUsuarioId, EstaEliminada, Id (+5 more)

### Community 98 - "MaquinaDeEstadosTests"
Cohesion: 0.08
Nodes (13): AccionDeEstado, AprobarPresupuesto, Cancelar, EmpezarDiagnostico, Entregar, EnviarPresupuesto, NoRealizar, RechazarPresupuesto (+5 more)

### Community 99 - "FotoOrden"
Cohesion: 0.12
Nodes (12): FotoOrden, CreadoEn, CreadoPorUsuarioId, EliminadaEn, EliminadaPorUsuarioId, EstaEliminada, Id, LocalId (+4 more)

### Community 100 - "nueva-orden-form.test.tsx"
Cohesion: 0.33
Nodes (5): ana, iphone, json(), mocks, stubApi()

### Community 101 - "BuscarClientesHandler.cs"
Cohesion: 0.33
Nodes (3): PuntoIOS.Application.Features.Clientes.Puertos, PuntoIOS.Application.Features.Clientes.BuscarClientes, PuntoIOS.Application.Features.Clientes.ObtenerCliente

### Community 102 - "MotivoDeDescarteWeb"
Cohesion: 0.26
Nodes (7): BitacoraDePedidosWebConLogger, IBitacoraDePedidosWeb, MotivoDeDescarteWeb, MuyRapido, SitioWeb, BitacoraEnMemoria, Descartados

### Community 105 - "CelularDto"
Cohesion: 0.14
Nodes (10): ActualizarCelularRequest, ReordenarFotosRequest, CelularDto, CelularResumenDto, CostosCelularDto, FotoCelularDto, GastoReacondicionamientoDto, ImeiCelularDto (+2 more)

### Community 106 - "backend"
Cohesion: 0.07
Nodes (34): defaults, name, runs-on, steps, timeout-minutes, concurrency, cancel-in-progress, group (+26 more)

### Community 107 - "Theory"
Cohesion: 0.07
Nodes (10): PageRequest, Page, PageSize, Skip, EstadosDeCelular, AutorizacionTests, Endpoints, NotificacionTests (+2 more)

### Community 108 - "AyudasPortal.CrearClienteAsync"
Cohesion: 0.11
Nodes (12): CrearVersionPresupuestoRequest, RecibirEquipoRequest, ResponderPresupuestoRequest, PortalDto, ConcurrenciaDeOrdenesEndpointTests, EliminarPresupuestoEndpointTests, AyudasPortal, PortalEndpointTests (+4 more)

### Community 109 - "GrupoPermisosDto"
Cohesion: 0.60
Nodes (3): GrupoPermisosDto, ListarPermisosHandler, PermisoDto

### Community 110 - "Rol"
Cohesion: 0.10
Nodes (15): Rol, Descripcion, EsAdministrador, EsDeSistema, Id, Nombre, NombreNormalizado, Permisos (+7 more)

### Community 113 - "selector-de-proveedor.tsx"
Cohesion: 0.24
Nodes (15): buscarProveedores(), crearProveedor(), esProveedor(), limpiarNombreDeProveedor(), normalizarNombreDeProveedor(), Proveedor, ESPERA_SUGERENCIAS_MS, mensajeDeErrorAlAgregar() (+7 more)

### Community 114 - "Notificacion"
Cohesion: 0.12
Nodes (12): Notificacion, CreadaEn, Enlace, EntidadId, Id, LeidaEn, LocalId, Texto (+4 more)

### Community 115 - "reparaciones-page.test.tsx"
Cohesion: 0.47
Nodes (4): json(), me(), mocks, stubApi()

### Community 116 - "IAlmacenDeArchivos.cs"
Cohesion: 0.40
Nodes (3): FormatoDeImagen, PuntoIOS.Application.Common.Archivos, PuntoIOS.Infrastructure.Archivos

### Community 118 - "S23.4/S23.5 — Reporte de ejecución: Pedido web y plazo vencido (Fase 8b)"
Cohesion: 0.20
Nodes (9): Alcance implementado, Archivos principales, Decisiones y desvíos, Preguntas abiertas, Pruebas ejecutadas (resultados reales), Resultado, S23.4/S23.5 — Reporte de ejecución: Pedido web y plazo vencido (Fase 8b), S23.4 — Solicitud de reparación desde la web (+1 more)

### Community 120 - "ILocalActual"
Cohesion: 0.11
Nodes (12): ILocalActual, LocalId, Local, Id, Nombre, LocalesDeSistema, LocalUnico, LocalId (+4 more)

### Community 122 - "DispositivoHandlersTests"
Cohesion: 0.35
Nodes (3): ActualizarDispositivoCommand, CrearDispositivoCommand, DispositivoHandlersTests

### Community 125 - "orden-detalle.test.tsx"
Cohesion: 0.19
Nodes (13): json(), me(), mocks, montoEnPantalla(), orden, PERMISOS_ESTADO, stubApi(), stubCambioDeEstado() (+5 more)

### Community 126 - "LimitesDelCatalogoPublico.PorIp"
Cohesion: 0.13
Nodes (8): CatalogoPublicoOptions, ConsultasPorMinutoPorIp, FotosPorMinutoPorIp, LimitesDelCatalogoPublico, ServiceCollectionExtensions, LimitesDeSesion, SesionOptions, ConsultasPorMinutoPorIp

### Community 129 - "PuntoIOS.Domain.Celulares"
Cohesion: 0.17
Nodes (11): PuntoIOS.Application.Features.CatalogoPublico.Puertos, PuntoIOS.Application.Features.Celulares.CrearCelular, PuntoIOS.UnitTests.Celulares, PuntoIOS.Domain.Celulares, PuntoIOS.Application.Features.Celulares, PuntoIOS.Application.Features.CatalogoPublico, PuntoIOS.Application.Features.Celulares.Fotos, PuntoIOS.Application.Features.Celulares.ActualizarCelular (+3 more)

### Community 130 - "ICurrentUserAccessor"
Cohesion: 0.09
Nodes (59): ObtenerFotoPublicaHandler, ActualizarCelularHandler, CambiarEstadoCelularHandler, HistorialCelularHandler, ObtenerCelularHandler, AgregarGastoHandler, CambiarCostoCompraHandler, EliminarGastoHandler (+51 more)

### Community 131 - "ControlDeIntentosTests"
Cohesion: 0.24
Nodes (5): PortalOptions, ConsultasPorMinutoPorCodigo, ConsultasPorMinutoPorIp, IntentosInvalidosParaBloquear, ControlDeIntentosTests

### Community 132 - "LimitesDePedidosWeb.PorIp"
Cohesion: 0.19
Nodes (7): LimitesDePedidosWeb, PedidosWebOptions, PedidosPor10MinutosPorIp, PedidosPorDiaPorIp, PlazosDeRetiroOptions, Habilitado, IntervaloMinutos

### Community 133 - "package.json"
Cohesion: 0.06
Nodes (38): CORS, eslintConfig, dependencies, firebase@^13.2.0, next@16.4.5, react@19.3.0, react-dom@19.3.0, devDependencies (+30 more)

### Community 135 - "Usar Punto iOS desde internet con el backend en la PC"
Cohesion: 0.33
Nodes (5): Cada vez que se quiera usar, Configuración que esto requiere, Dirección del backend, Problemas conocidos, Usar Punto iOS desde internet con el backend en la PC

### Community 137 - "DispositivoRepoEnMemoria"
Cohesion: 0.10
Nodes (10): DispositivoRepoEnMemoria, Dispositivos, Guardados, PedidoWebTests, PlazosVencidosTests, Cierre, Estado de pruebas, Hecho (+2 more)

### Community 138 - "VigilanteDePlazosDeRetiro"
Cohesion: 0.09
Nodes (17): VigilanteDePlazosDeRetiro, PedidosWebDeReparacion, AvisoPlazoVencido, 0. Reglas de trabajo (las mismas de `docs/planes/F8c-cuentas-roles-tienda.md` §0), Backend, Backend, Encargo para OpenCode — S23.4 "Solicitá tu reparación" y S23.5 "Plazo vencido" (Fase 8b), Frontend (+9 more)

### Community 140 - "IdentificarUsuarioHandler.HandleAsync"
Cohesion: 0.17
Nodes (9): EstadoIdentificacion, Autorizado, Desactivado, NoRegistrado, IdentificarUsuarioHandler, ResultadoIdentificacion, Desactivado, NoRegistrado (+1 more)

### Community 141 - "Permiso"
Cohesion: 0.50
Nodes (3): Permiso, Codigo, Descripcion

### Community 142 - "CuentaCliente"
Cohesion: 0.08
Nodes (23): CuentaClienteDto, ListarCuentasClienteHandler, ConflictoDeCuentaException, ObtenerSesionHandler, Cliente, Personal, SesionDto, ICuentaClienteRepositorio (+15 more)

### Community 143 - "Encargo para OpenCode — S23.3 Portal del cliente (Fase 8b)"
Cohesion: 0.22
Nodes (8): Al terminar, Backend, Contexto que tenés que leer primero, Encargo para OpenCode — S23.3 Portal del cliente (Fase 8b), Frontend (portal del cliente), Qué construir, Reglas, Verificación (corré todo y anotá los resultados reales)

### Community 144 - "S23.3 — Reporte de ejecución: Portal del cliente (Fase 8b)"
Cohesion: 0.14
Nodes (13): Alcance implementado, Archivos cambiados, Backend, Backend, Desvíos del plan, Documentación / herramientas, Frontend, Frontend (+5 more)

### Community 148 - "Usuario.Registrar"
Cohesion: 0.30
Nodes (4): ActualizarUsuarioCommand, RegistrarUsuarioCommand, GestionDeUsuariosTests, UsuarioActualFijo

### Community 154 - "CatalogosDeCelular.cs"
Cohesion: 0.29
Nodes (3): AccesoriosDeCelular, EstadosFisicos, MaquinaDeEstadosDeCelular

### Community 159 - "react"
Cohesion: 0.09
Nodes (24): FormularioIngreso(), IngresarPage(), Parametros, BackLink(), buscarClientes(), formatearFecha(), listarOrdenes(), listarTecnicos() (+16 more)

### Community 160 - "CurrentUser"
Cohesion: 0.06
Nodes (22): FirebaseClaims, HttpContextCurrentUserAccessor, UsuarioLocalClaims, PagedResult, TotalPages, CurrentUser, ICurrentUserAccessor, ObtenerUsuarioActualHandler (+14 more)

### Community 161 - "CancellationToken"
Cohesion: 0.08
Nodes (15): Resultado, Error, EsExitoso, Valor, ActualizarUsuarioHandler, CrearUsuarioDesdeCuentaCommand, EliminarUsuarioHandler, IUsuarioRepositorio (+7 more)

### Community 167 - "RolPermiso"
Cohesion: 0.50
Nodes (3): RolPermiso, PermisoCodigo, RolId

### Community 168 - "SolicitudWeb"
Cohesion: 0.18
Nodes (8): SolicitudWebDto, SolicitudWeb, Apellido, CreadaEn, Marca, Modelo, Nombre, Telefono

### Community 170 - "DependencyInjection.cs"
Cohesion: 0.10
Nodes (8): EstadosDePresupuestoPortal, MotivosDeDevolucionDelPortal, AssemblyMarker, PuntoIOS.Application.Features.Portal.ConsultarPortal, PuntoIOS.Infrastructure, PuntoIOS.Application.Features.Portal, PuntoIOS.Infrastructure.Portal, PuntoIOS.UnitTests.Portal

### Community 172 - "Proveedor.Registrar"
Cohesion: 0.18
Nodes (5): BuscarProveedoresHandler, CrearProveedorCommand, BuscarProveedoresHandlerTests, CrearProveedorHandlerTests, ProveedorTests

### Community 174 - "scripts"
Cohesion: 0.25
Nodes (8): scripts, build, dev, lint, start, test, test:e2e, typecheck

### Community 177 - "ConsultarPortalHandler.HandleAsync"
Cohesion: 0.18
Nodes (8): ArmadorDelPortal, ConsultarPortalCommand, ConsultarPortalHandler, EquipoPortalDto, ItemPresupuestoPortalDto, PresupuestoPortalDto, ReparacionPortalDto, Campos nuevos del DTO público

### Community 179 - "Desenlace"
Cohesion: 0.25
Nodes (8): Desenlace, Aplicada, FueraDeEsperandoAprobacion, OrdenInexistente, PresupuestoDesactualizado, PresupuestoYaRespondido, Repetida, SinPresupuestoVigente

## Knowledge Gaps
- **363 isolated node(s):** `Microsoft.EntityFrameworkCore.Design (10.0.14)`, `Microsoft.EntityFrameworkCore.Design (10.0.14)`, `coverlet.collector (6.0.4)`, `Microsoft.NET.Test.Sdk (17.14.1)`, `xunit (2.9.3)` (+358 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 1084 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **56 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `Desvíos y decisiones tomadas` connect `RequirePersonal` to `auth-provider.tsx`, `Usuario.Registrar`, `DateTimeOffset`?**
  _High betweenness centrality (0.123) - this node is a cross-community bridge._
- **What connects `Microsoft.EntityFrameworkCore.Design (10.0.14)`, `Microsoft.EntityFrameworkCore.Design (10.0.14)`, `coverlet.collector (6.0.4)` to the rest of the system?**
  _363 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `Punto iOS — Software Design Document (SDD)` be split into smaller, more focused modules?**
  _Cohesion score 0.09523809523809523 - nodes in this community are weakly interconnected._
- **Why does `useAuth()` connect `auth-provider.tsx` to `reparaciones/api.ts`, `apiGet`, `celular-detalle.tsx`, `RequirePersonal`, `seguimiento-cliente.tsx`, `usuarios-page.tsx`, `notificaciones-page.tsx`, `api/client.ts`, `react`?**
  _High betweenness centrality (0.088) - this node is a cross-community bridge._
- **Should `PuntoIOS.ArchitectureTests.csproj` be split into smaller, more focused modules?**
  _Cohesion score 0.06387921022067364 - nodes in this community are weakly interconnected._
- **Why does `Etapa A — S23.6 Separar clientes y personal` connect `RequirePersonal` to `IdentificarUsuarioHandler.HandleAsync`, `CuentaCliente`?**
  _High betweenness centrality (0.079) - this node is a cross-community bridge._
- **Should `3. Fases` be split into smaller, more focused modules?**
  _Cohesion score 0.09523809523809523 - nodes in this community are weakly interconnected._