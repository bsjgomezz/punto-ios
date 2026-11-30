# Graph Report - Punto iOS  (2026-11-30)

## Corpus Check
- 514 files · ~279,692 words
- Verdict: corpus is large enough that graph structure adds value.
- Unclassified: 12 file(s) not represented in the graph (top: (none) 5, .css 4, .example 1)

## Summary
- 4884 nodes · 17990 edges · 197 communities (134 shown, 63 thin omitted)
- Extraction: 91% EXTRACTED · 9% INFERRED · 0% AMBIGUOUS · INFERRED: 1603 edges (avg confidence: 0.84)
- Token cost: 0 input · 0 output

## Graph Freshness
- Built from commit: `6cb3fa44`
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
- use-sesion.ts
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
- equipo.ts
- IReadOnlyList
- BitacoraDelPortalConLogger
- microsoft_entityframeworkcore
- RecibirEquipoRequest
- useAuth
- ObtenerSesionHandlerTests
- AccionDeEstado
- List
- LocalFijo
- puntoios_application_common_results
- ResponderPresupuestoPortalHandler.HandleAsync
- reparaciones/api.ts
- GastoReacondicionamiento
- ConsultarPortalHandlerTests
- ChecklistYFotosTests
- OrdenReparacion.ActualizarDatosTecnicos
- Resultado
- Guid
- OrdenReparacion
- Cliente
- CifradoConDataProtection
- celular-detalle.test.tsx
- Fact
- RecibirEquipoRequest
- LayerDependencyTests
- PuntoIOS.Domain.Reparaciones
- EmailValidator.cs
- puntoios_application_common_pagination
- PortalEndpointTests.cs
- equipo.ts
- IClassFixture
- catalogo-publico.test.tsx
- solicitar-reparacion-form.tsx
- Guid
- usuarios-page.test.tsx
- EntityTypeBuilder
- vitest
- CambioDeCampo
- Task
- HttpClient
- MotivoDeRechazoDeRespuesta
- auth-provider.tsx
- DateTimeOffset
- CrearVersionPresupuestoHandlerTests
- CatalogoPublicoEndpointTests
- Theory
- CelularDto
- CelularEnVenta
- DirectorioFijo
- UsuarioFijo
- portal-seguimiento.tsx
- CambioDeCampo
- EntregarOrdenHandlerTests
- Cliente
- Proveedor
- NotificacionesEnHandlersTests
- Session state (auto-saved — last known reality)
- DotEnv
- DecisionDelControl
- catalogo-publico.tsx
- DependencyInjection.AddInfrastructure
- ProblemaConReintento
- EstadoDeIp
- notificaciones-page.tsx
- EncabezadosDelPortalAttribute
- ArmadorDeOrdenes.CompletasAsync
- FotoCelular
- ICuentaClienteRepositorio
- portal-seguimiento.test.tsx
- MaquinaDeEstadosTests
- FotoOrden
- PuntoIosDbContext.cs
- RecibirEquipoHandlerTests
- MotivoDeDescarteWeb
- CostosDeCelularTests
- ControlDeIntentosEnMemoria
- CelularDto
- backend
- InlineData
- AyudasPortal.CrearClienteAsync
- BitacoraEnMemoria
- Rol
- NotificadorDeReparacionesTests
- CelularEnVentaTests
- selector-de-proveedor.tsx
- NotificacionRepoEnMemoria
- portal/api.test.ts
- equipos/[id]/page.tsx
- EntregarOrdenEndpointTests
- S23.4/S23.5 — Reporte de ejecución: Pedido web y plazo vencido (Fase 8b)
- PostgresReadyCheck
- ILocalActual
- EliminarPresupuestoHandlerTests
- DispositivoHandlersTests
- DatosTecnicosEndpointTests.OrdenAsync
- AuditoriaRepoEnMemoria
- orden-detalle.test.tsx
- LimitesDelCatalogoPublico.PorIp
- CrearClienteHandlerTests
- PuntoIOS.Domain.Celulares
- ICurrentUserAccessor
- ControlDeIntentosTests
- LimitesDePedidosWeb.PorIp
- devDependencies
- RolesController.cs
- Usar Punto iOS desde internet con el backend en la PC
- NotificacionTests
- DispositivoRepoEnMemoria
- VigilanteDePlazosDeRetiro
- TestApi
- IdentificarUsuarioHandler.HandleAsync
- Permiso
- CuentaCliente
- Encargo para OpenCode — S23.3 Portal del cliente (Fase 8b)
- S23.3 — Reporte de ejecución: Portal del cliente (Fase 8b)
- EliminarVersionDePresupuestoTests.Version
- IDirectorioDeUsuarios.ListarActivosConPermisoAsync
- ArgumentException
- Usuario.Registrar
- OrdenesDePrueba.En
- PagedResult
- Cliente.Registrar
- CatalogosDeCelular.cs
- ICuentaClienteRepositorio
- PatronDesbloqueo
- CurrentUser
- CancellationToken
- PortalSeguimiento
- PortalOptions
- RolPermiso
- SolicitudWeb
- DependencyInjection.cs
- EstadosDeReparacion
- ProveedorDto
- PermisoConfiguration
- scripts
- ICuentaClienteRepositorio.GuardarCambiosAsync
- package.json
- ReparacionPortalDto
- Desenlace
- ListarOrdenesHandlerTests
- @playwright/test
- eslint.config.mjs
- dependencies
- vitest.config.mts
- @testing-library/jest-dom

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
- `S23.5 — Plazo de retiro vencido` --references--> `VigilanteDePlazosDeRetiro`  [INFERRED]
  docs/planes/S23.4-S23.5-reporte.md → backend/src/PuntoIOS.Api/Plazos/VigilanteDePlazosDeRetiro.cs
- `Decisiones y desvíos` --references--> `ApiError`  [INFERRED]
  docs/planes/S23.4-S23.5-reporte.md → frontend/src/lib/api/client.ts
- `Contexto que tenés que leer primero` --references--> `ResponderPresupuestoPortalHandler`  [INFERRED]
  docs/planes/S23.3-portal-del-cliente.md → backend/src/PuntoIOS.Application/Features/Portal/ResponderPresupuesto/ResponderPresupuestoPortalHandler.cs
- `Problemas conocidos` --references--> `CatalogoPublico()`  [INFERRED]
  docs/USO-REMOTO.md → frontend/src/features/catalogo/catalogo-publico.tsx
- `Hecho` --references--> `VigilanteDePlazosDeRetiro`  [INFERRED]
  docs/planes/PROGRESO-OPENCODE.md → backend/src/PuntoIOS.Api/Plazos/VigilanteDePlazosDeRetiro.cs

## Import Cycles
- None detected.

## Communities (197 total, 63 thin omitted)

### Community 0 - "Punto iOS — Software Design Document (SDD)"
Cohesion: 0.10
Nodes (20): 10. Notificaciones internas, 11. PWA y offline, 12. API, 13. Seguridad y auditoría, 14. Pruebas, 15. Diseño visual, 16. Observabilidad, 17. Definition of Done por slice (+12 more)

### Community 1 - "PuntoIOS.ArchitectureTests.csproj"
Cohesion: 0.06
Nodes (34): net10.0, Microsoft.EntityFrameworkCore.Design (10.0.14), net10.0, Microsoft.NET.Sdk, net10.0, Microsoft.NET.Sdk, net10.0, Microsoft.EntityFrameworkCore.Design (10.0.14) (+26 more)

### Community 2 - "3. Fases"
Cohesion: 0.08
Nodes (20): GestionDeRoles, 1. Ciclo de cada slice, 2. Hitos de uso real, 3. Fases, 4. Flujos E2E mínimos (Playwright), 5. Definition of Done, 6. Estrategia Git, Fase 10 — Accesorios, repuestos e inventario (+12 more)

### Community 4 - "apiGet"
Cohesion: 0.08
Nodes (39): UsuarioLocalClaims, Etapa B — S23.7 Gestión de roles y permisos, Backend, 3. Roles y permisos, actualizarRol(), cantidadUsuariosDe(), crearRol(), DatosActualizacionRol (+31 more)

### Community 5 - "Dispositivo.Registrar"
Cohesion: 0.12
Nodes (14): Dispositivo, Almacenamiento, ClienteId, Color, CreadoEn, CreadoPorUsuarioId, Id, ImeiSerie (+6 more)

### Community 6 - "use-remote-checks.ts"
Cohesion: 0.17
Nodes (14): EstadoPage(), metadata, REMOTE_CHECKS, RemoteCheckId, Row, RowState, StatusBoard(), subscribeToConnection() (+6 more)

### Community 7 - "portal/api.ts"
Cohesion: 0.12
Nodes (20): AVISO_RECHAZO_30_DIAS, CODIGOS_PARA_ACTUALIZAR, consultarPortal(), consultasEnVuelo, enlaceDeRepuestoMasBarato(), EquipoPortal, errorDeCorte(), esperarConCorte() (+12 more)

### Community 8 - "Instrucciones para Codex / Claude Code — Punto iOS"
Cohesion: 0.50
Nodes (3): Instrucciones para Codex / Claude Code — Punto iOS, Primer encargo, Reglas de trabajo

### Community 9 - "Punto iOS"
Cohesion: 0.25
Nodes (7): Cómo ejecutar, Documentación, Estado, Estructura, Pruebas, Punto iOS, Requisitos

### Community 10 - "use-sesion.ts"
Cohesion: 0.07
Nodes (33): FormularioIngreso(), IngresarPage(), Parametros, OjoAbierto(), OjoCerrado(), PasswordInput(), Props, describeAuthError() (+25 more)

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
Nodes (79): ACCESORIOS, actualizarCelular(), agregarGastoDeCelular(), cambiarCostoDeCompra(), cambiarEstadoDeCelular(), Celular, CelularDuplicado, CelularResumen (+71 more)

### Community 16 - "PuntoIosDbContext"
Cohesion: 0.06
Nodes (28): CatalogoPublicoController, CelularPublicoDto, EstadoFisicoPublicoDto, ListarCatalogoPublicoHandler, ObtenerCelularPublicoHandler, ObtenerFotoPublicaHandler, CelularPublicado, ICatalogoPublicoRepositorio (+20 more)

### Community 19 - "ServiceCollectionExtensions.cs"
Cohesion: 0.03
Nodes (17): ActualizarClienteRequest, SolicitarReparacionRequest, ConsultaPortalRequest, RespuestaPresupuestoPortalRequest, NoRealizarRequest, TerminarRequest, PuntoIOS.Application.Features.Reparaciones.ConsultarOrdenes, PuntoIOS.Api.Plazos (+9 more)

### Community 20 - "TestApi.cs"
Cohesion: 0.09
Nodes (7): CrearProveedorRequest, PuntoIOS.Application.Features.Proveedores.BuscarProveedores, PuntoIOS.Application.Features.Proveedores.Puertos, PuntoIOS.Application.Features.Proveedores.CrearProveedor, PuntoIOS.UnitTests.Proveedores, PuntoIOS.Application.Features.Proveedores, PuntoIOS.Domain.Proveedores

### Community 22 - "seguimiento-cliente.tsx"
Cohesion: 0.19
Nodes (19): formatoFecha, Props, SeguimientoCliente(), conToken(), enviarPorWhatsapp(), generar(), ver(), ana (+11 more)

### Community 23 - "VersionDePresupuesto"
Cohesion: 0.10
Nodes (20): ResponderPresupuestoCommand, VersionDePresupuesto, CreadoEn, CreadoPorUsuarioId, EliminadaEn, EliminadaPorUsuarioId, EnviadaEn, EnviadaPorUsuarioId (+12 more)

### Community 24 - "equipo.ts"
Cohesion: 0.17
Nodes (19): DatosDeNombre, esApple(), ESCALA_DE_ESTADO, esIphone(), formatoPrecio, mensajeDeBateria(), NivelDeBateria, nivelDeBateria() (+11 more)

### Community 25 - "IReadOnlyList"
Cohesion: 0.05
Nodes (19): PortadaDeCelular, UsuarioActualDto, IDestinatariosDeNotificaciones, Permisos, MetodosDePago, OpcionesDeGarantia, DispositivoRepositorio, DestinatariosDeNotificaciones (+11 more)

### Community 29 - "useAuth"
Cohesion: 0.03
Nodes (119): BackLink(), AuthContext, AuthContextValue, AuthStatus, Boot, boot(), useAuth(), RequireAuth() (+111 more)

### Community 31 - "AccionDeEstado"
Cohesion: 0.15
Nodes (11): AccionDeEstado, AprobarPresupuesto, Cancelar, EmpezarDiagnostico, Entregar, EnviarPresupuesto, NoRealizar, RechazarPresupuesto (+3 more)

### Community 32 - "List"
Cohesion: 0.21
Nodes (8): ItemPresupuestoRequest, ResponderPresupuestoRequest, ItemPresupuestoDto, OrdenReparacionDto, VersionDePresupuestoDto, PresupuestoEndpointTests, AyudasProveedores, ResponderPresupuestoEndpointTests

### Community 33 - "LocalFijo"
Cohesion: 0.25
Nodes (8): ActualizarCelularCommand, DatosCelularPedido, AgregarGastoCommand, CambiarCostoCompraCommand, CostosCelularHandlersTests, UsuarioConPermisos, LocalFijo, LocalId

### Community 34 - "puntoios_application_common_results"
Cohesion: 0.10
Nodes (22): ValidadorDeRol, PuntoIOS.Application.Common.Results, PuntoIOS.Application.Features.Reparaciones.ListarVersionesPresupuesto, PuntoIOS.Application.Features.Reparaciones.Puertos, PuntoIOS.Application.Features.Dispositivos.HistorialDispositivo, PuntoIOS.Application.Features.Reparaciones.VerDesbloqueo, PuntoIOS.Application.Features.Celulares.Puertos, PuntoIOS.Application.Features.Celulares.RevelarImei (+14 more)

### Community 35 - "ResponderPresupuestoPortalHandler.HandleAsync"
Cohesion: 0.18
Nodes (4): ArmadorDelPortal, ConsultarPortalHandler, ResponderPresupuestoPortalCommand, ResponderPresupuestoPortalHandler

### Community 36 - "reparaciones/api.ts"
Cohesion: 0.04
Nodes (121): actualizarDatosTecnicos(), AVISO_FECHA_ESTIMADA, CALIDADES_SUGERIDAS, cancelarOrden(), Checklist, CHECKLIST_CATALOGO, crearVersionPresupuesto(), DatosTecnicos (+113 more)

### Community 37 - "GastoReacondicionamiento"
Cohesion: 0.07
Nodes (17): GastoReacondicionamientoDto, GastoReacondicionamiento, CelularId, Concepto, CreadoEn, CreadoPorUsuarioId, Id, LocalId (+9 more)

### Community 38 - "ConsultarPortalHandlerTests"
Cohesion: 0.05
Nodes (12): ConsultarPortalCommand, EquipoPortalDto, CodigoSeguimiento, ChecklistIngreso, ItemChecklist, ItemsDeChecklist, ItemDePresupuesto, TiposDeItemPresupuesto (+4 more)

### Community 39 - "ChecklistYFotosTests"
Cohesion: 0.17
Nodes (3): AlmacenEnMemoria, Archivos, ChecklistYFotosTests

### Community 41 - "Resultado"
Cohesion: 0.10
Nodes (7): ICifradoDeDatos, ICurrentUserAccessor, IClienteRepositorio, CodigoSeguimientoDto, DispositivoValidacion, EnvioDePresupuesto, PedidoWebDto

### Community 42 - "Guid"
Cohesion: 0.09
Nodes (3): ActualizarClienteCommand, EliminarRolCommand, CuentaClienteDto

### Community 43 - "OrdenReparacion"
Cohesion: 0.05
Nodes (40): NotificadorDeReparaciones, OrdenReparacion, ChecklistItems, ClienteId, ComponentesAfectados, CreadoEn, CreadoPorUsuarioId, DesbloqueoCifrado (+32 more)

### Community 44 - "Cliente"
Cohesion: 0.12
Nodes (16): Cliente, Apellido, CodigoSeguimientoCifrado, CodigoSeguimientoGeneradoEn, CodigoSeguimientoHuella, CreadoEn, CreadoPorUsuarioId, Direccion (+8 more)

### Community 45 - "CifradoConDataProtection"
Cohesion: 0.20
Nodes (3): CifradoConDataProtection, Politicas, PuntoIOS.Api.Seguridad

### Community 46 - "celular-detalle.test.tsx"
Cohesion: 0.15
Nodes (10): base, costos, Extra, json(), me(), mocks, pagina(), pesos() (+2 more)

### Community 47 - "Fact"
Cohesion: 0.08
Nodes (12): CrearClienteRequest, EquipoNuevoRequest, ActualizarDispositivoRequest, ActualizarRolRequest, RegistrarUsuarioRequest, ImeiDto, AccionesDeEstadoEndpointTests, ClientesEndpointTests (+4 more)

### Community 48 - "RecibirEquipoRequest"
Cohesion: 0.34
Nodes (4): ChecklistRequest, RecibirEquipoRequest, FotoDto, ChecklistYFotosEndpointTests

### Community 50 - "PuntoIOS.Domain.Reparaciones"
Cohesion: 0.10
Nodes (17): EstadosDePresupuestoPortal, MotivosDeDevolucionDelPortal, PuntoIOS.Application.Features.Reparaciones.CrearVersionPresupuesto, PuntoIOS.UnitTests.Clientes, PuntoIOS.Application.Features.Reparaciones.ResponderPresupuesto, PuntoIOS.Application.Features.Reparaciones.EntregarOrden, PuntoIOS.Application.Features.Reparaciones.NotificarPlazosVencidos, PuntoIOS.UnitTests.Notificaciones (+9 more)

### Community 51 - "EmailValidator.cs"
Cohesion: 0.29
Nodes (3): EmailValidator, ClienteValidacion, PuntoIOS.Application.Common.Validation

### Community 52 - "puntoios_application_common_pagination"
Cohesion: 0.07
Nodes (15): BuscarClientesHandler, ObtenerClienteHandler, PuntoIOS.Application.Features.Identidad.ObtenerSesion, PuntoIOS.Application.Features.Identidad.ListarCuentasCliente, PuntoIOS.Domain.Cuentas, PuntoIOS.Application.Features.Clientes.Puertos, PuntoIOS.Application.Features.Clientes.BuscarClientes, PuntoIOS.UnitTests.Identidad (+7 more)

### Community 53 - "PortalEndpointTests.cs"
Cohesion: 0.14
Nodes (7): RolesDeSistema, PuntoIOS.Infrastructure.Persistence, PuntoIOS.Api.Controllers, PuntoIOS.IntegrationTests, PuntoIOS.Application.Features.Identidad, PuntoIOS.Domain.Identidad, PuntoIOS.Application.Features.Reparaciones

### Community 54 - "equipo.ts"
Cohesion: 0.18
Nodes (22): DatosParaMetadatos, datosParaMetadatos(), EquipoPublico, urlDeFoto(), BotonWhatsApp(), IconoWhatsApp(), Estado, FichaPublica() (+14 more)

### Community 55 - "IClassFixture"
Cohesion: 0.11
Nodes (7): MigracionCuentasDeClienteTests, MigracionFlujoSimplificadoTests, MigracionGestionDeRolesTests, MigracionPedidosWebYPlazoVencidoTests, PedidosWebEndpointTests, Solicitud, SeguridadCuentasClienteTests

### Community 56 - "catalogo-publico.test.tsx"
Cohesion: 0.33
Nodes (3): equipos, equipoDeEjemplo(), json()

### Community 57 - "solicitar-reparacion-form.tsx"
Cohesion: 0.15
Nodes (12): Campo, CAMPOS_DEL_BACKEND, CODIGOS_DE_CAMPO, Datos, Errores, erroresDelBackend(), mensajeDeLimite(), enviar() (+4 more)

### Community 58 - "Guid"
Cohesion: 0.08
Nodes (15): CelularesController, ClientesController, DispositivosController, MeController, PedidosWebController, PortalController, ProveedoresController, ReparacionesController (+7 more)

### Community 59 - "usuarios-page.test.tsx"
Cohesion: 0.14
Nodes (13): cuentaAna, cuentaBeto, dueno, exEmpleado, GESTION, Handler, json(), me() (+5 more)

### Community 60 - "EntityTypeBuilder"
Cohesion: 0.12
Nodes (13): RegistroAuditoriaConfiguration, CelularEnVentaConfiguration, GastoReacondicionamientoConfiguration, DispositivoConfiguration, LocalConfiguration, CuentaClienteConfiguration, RolConfiguration, UsuarioConfiguration (+5 more)

### Community 61 - "vitest"
Cohesion: 0.03
Nodes (67): Desvíos y decisiones tomadas, Etapa A — S23.6 Separar clientes y personal, Fase 8c — Reporte de ejecución A (S23.6) + B (S23.7), Preguntas abiertas para Claude, Pruebas ejecutadas (resultados reales), Qué se hizo, 0. Reglas de trabajo (OBLIGATORIAS, leer antes de empezar), Backend (+59 more)

### Community 63 - "Task"
Cohesion: 0.08
Nodes (10): CrearUsuarioDesdeCuentaRequest, AutorizacionTests, Endpoints, CuentasClienteEndpointTests, HealthEndpointTests, MeEndpointTests, PostgresFixture, ConnectionString (+2 more)

### Community 64 - "HttpClient"
Cohesion: 0.12
Nodes (6): CrearDispositivoRequest, CrearVersionPresupuestoRequest, EntregarOrdenRequest, AyudasOrdenes, NotificacionesEndpointTests, Personal

### Community 66 - "MotivoDeRechazoDeRespuesta"
Cohesion: 0.13
Nodes (13): MotivoDeRechazoDeRespuesta, Bloqueado, CodigoConFormatoInvalido, CodigoInexistente, Cupo, FueraDeEsperandoAprobacion, OrdenInexistente, PresupuestoDesactualizado (+5 more)

### Community 67 - "auth-provider.tsx"
Cohesion: 0.06
Nodes (28): nextConfig, body, display, metadata, RootLayout(), viewport, PanelPage(), metadata (+20 more)

### Community 68 - "DateTimeOffset"
Cohesion: 0.05
Nodes (26): InicialIdentidad, ClientesYLocales, AuditoriaYEdicionClientes, DispositivosDeClientes, CodigoSeguimientoClientes, OrdenesDeReparacion, ChecklistYFotosDeOrdenes, PermisoCambiarEstado (+18 more)

### Community 69 - "CrearVersionPresupuestoHandlerTests"
Cohesion: 0.33
Nodes (3): CrearVersionPresupuestoCommand, ItemPresupuestoInput, CrearVersionPresupuestoHandlerTests

### Community 70 - "CatalogoPublicoEndpointTests"
Cohesion: 0.18
Nodes (5): AgregarGastoRequest, CambiarCostoCompraRequest, CambiarEstadoCelularRequest, CrearCelularRequest, CatalogoPublicoEndpointTests

### Community 71 - "Theory"
Cohesion: 0.10
Nodes (5): EstadosDeCelular, CatalogoPublicoTests, CuentaClienteTests, ProveedorTests, RespuestaDePresupuestoTests

### Community 72 - "CelularDto"
Cohesion: 0.08
Nodes (8): CatalogoPublicoErrores, CostosCelularDto, FichaDeCelular, ImeiCelularDto, CelularValidacion, ListarFotosCelularHandler, ErroresDeProveedores, SolicitarReparacionWebCommand

### Community 73 - "CelularEnVenta"
Cohesion: 0.07
Nodes (23): CelularDuplicadoDto, FiltroDeCelulares, CelularEnVenta, Accesorios, AdmiteCambiosDeCostos, Almacenamiento, Color, CostoCompra (+15 more)

### Community 75 - "UsuarioFijo"
Cohesion: 0.19
Nodes (5): CambiarEstadoCelularCommand, ListarCelularesHandler, CrearCelularCommand, CelularesHandlersTests, UsuarioFijo

### Community 76 - "portal-seguimiento.tsx"
Cohesion: 0.16
Nodes (20): MENSAJE_CODIGO_INVALIDO, TEXTO_RECHAZO_CLIENTE, textoDeEstadoParaCliente(), AccionesRespuesta, AvisosDeDevolucion(), BloquePresupuesto(), ConfirmacionRespuesta(), Contenido() (+12 more)

### Community 77 - "CambioDeCampo"
Cohesion: 0.09
Nodes (17): HistorialDeAuditoria, RegistroHistorialDto, IAuditoriaRepositorio, HistorialClienteHandler, AccionesAuditadas, CambioDeCampo, EntidadesAuditadas, RegistroAuditoria (+9 more)

### Community 79 - "Cliente"
Cohesion: 0.18
Nodes (4): ClienteRepositorio, ClienteRepoEnMemoria, Clientes, Guardados

### Community 80 - "Proveedor"
Cohesion: 0.11
Nodes (15): BuscarProveedoresHandler, IProveedorRepositorio, Proveedor, CreadoEn, CreadoPorUsuarioId, Id, LocalId, Nombre (+7 more)

### Community 81 - "NotificacionesEnHandlersTests"
Cohesion: 0.22
Nodes (4): DirectorioFijo, RelojFijo, Ahora, NotificacionesEnHandlersTests

### Community 82 - "Session state (auto-saved — last known reality)"
Cohesion: 0.40
Nodes (4): Recent commits, Resume, Session state (auto-saved — last known reality), Uncommitted changes

### Community 84 - "DecisionDelControl"
Cohesion: 0.20
Nodes (8): DecisionDelControl, Permitir, IControlDeIntentosDelPortal, MotivoDeRechazo, Bloqueado, Cupo, Formato, Inexistente

### Community 86 - "catalogo-publico.tsx"
Cohesion: 0.18
Nodes (19): BarraDeFiltros(), CatalogoPublico(), CatalogoVacio(), Estado, nombreDelEquipo(), textoDeCantidad(), capacidadEnGb(), compararTexto() (+11 more)

### Community 88 - "DependencyInjection.AddInfrastructure"
Cohesion: 0.07
Nodes (8): FormatoDeImagen, IAlmacenDeArchivos, ArchivoDeFotoCelular, ArchivoDeFoto, AlmacenEnDisco, DependencyInjection, PuntoIOS.Application.Common.Archivos, PuntoIOS.Infrastructure.Archivos

### Community 91 - "EstadoDeIp"
Cohesion: 0.18
Nodes (8): EstadoDeCodigo, Cupo, EstadoDeIp, BloqueadaHasta, Cupo, Fallas, UltimaFalla, VentanaFija

### Community 92 - "notificaciones-page.tsx"
Cohesion: 0.06
Nodes (52): contarNoLeidas(), enlaceSeguro(), formatearHoraRelativa(), listarNotificaciones(), marcarLeida(), marcarTodasLeidas(), MESES, Notificacion (+44 more)

### Community 94 - "ArmadorDeOrdenes.CompletasAsync"
Cohesion: 0.18
Nodes (4): ClienteResumenDto, ArmadorDeOrdenes, ChecklistDto, PlazoDeRetiro

### Community 95 - "FotoCelular"
Cohesion: 0.09
Nodes (14): FotoCelular, CelularId, CreadoEn, CreadoPorUsuarioId, EliminadaEn, EliminadaPorUsuarioId, EstaEliminada, Id (+6 more)

### Community 96 - "ICuentaClienteRepositorio"
Cohesion: 0.21
Nodes (7): ListarCuentasClienteHandler, ObtenerSesionHandler, ICuentaClienteRepositorio, OpcionesOrden, OrdenCuentasCliente, CuentaClienteRepositorio, SinPersonal

### Community 97 - "portal-seguimiento.test.tsx"
Cohesion: 0.13
Nodes (13): Desvíos del plan, formatearMontoPortal(), PortalData, ReparacionPortal, activa, cerrada, datos, errorJson() (+5 more)

### Community 99 - "FotoOrden"
Cohesion: 0.12
Nodes (12): FotoOrden, CreadoEn, CreadoPorUsuarioId, EliminadaEn, EliminadaPorUsuarioId, EstaEliminada, Id, LocalId (+4 more)

### Community 101 - "RecibirEquipoHandlerTests"
Cohesion: 0.22
Nodes (5): RecibirEquipoCommand, DesbloqueoDto, CifradoDePrueba, RecibirEquipoHandlerTests, Invalidos

### Community 102 - "MotivoDeDescarteWeb"
Cohesion: 0.26
Nodes (7): BitacoraDePedidosWebConLogger, IBitacoraDePedidosWeb, MotivoDeDescarteWeb, MuyRapido, SitioWeb, BitacoraEnMemoria, Descartados

### Community 104 - "ControlDeIntentosEnMemoria"
Cohesion: 0.24
Nodes (4): ControlDeIntentosEnMemoria, EntradasEnMemoria, Entrada, Descartada

### Community 105 - "CelularDto"
Cohesion: 0.16
Nodes (7): ActualizarCelularRequest, ReordenarFotosRequest, CelularDto, CelularResumenDto, FotoCelularDto, CelularesEndpointTests, CostosCelularesEndpointTests

### Community 106 - "backend"
Cohesion: 0.07
Nodes (34): defaults, name, runs-on, steps, timeout-minutes, concurrency, cancel-in-progress, group (+26 more)

### Community 108 - "AyudasPortal.CrearClienteAsync"
Cohesion: 0.12
Nodes (9): PortalDto, ConcurrenciaDeOrdenesEndpointTests, EliminarPresupuestoEndpointTests, AyudasPortal, PortalEndpointTests, PortalLimitesEndpointTests, AyudasRespuestaPortal, ResponderPresupuestoPortalEndpointTests (+1 more)

### Community 109 - "BitacoraEnMemoria"
Cohesion: 0.20
Nodes (4): BitacoraEnMemoria, Rechazos, Respuestas, Validas

### Community 110 - "Rol"
Cohesion: 0.05
Nodes (36): CrearRolRequest, RolesController, ConflictoDeConcurrenciaException, ConflictoDeNombreDeRolException, Error, Resultado, Error, EsExitoso (+28 more)

### Community 113 - "selector-de-proveedor.tsx"
Cohesion: 0.24
Nodes (15): buscarProveedores(), crearProveedor(), esProveedor(), limpiarNombreDeProveedor(), normalizarNombreDeProveedor(), Proveedor, ESPERA_SUGERENCIAS_MS, mensajeDeErrorAlAgregar() (+7 more)

### Community 114 - "NotificacionRepoEnMemoria"
Cohesion: 0.06
Nodes (26): NotificacionesController, ContarNotificacionesNoLeidasHandler, ListarNotificacionesHandler, HoraDeLectura, MarcarNotificacionLeidaHandler, MarcarTodasLeidasHandler, NotificacionDto, NotificacionesMarcadasDto (+18 more)

### Community 115 - "portal/api.test.ts"
Cohesion: 0.21
Nodes (14): avisoDePlazoDevolucion(), avisoDePlazoListo(), avisoDePlazoVencido(), convieneActualizarTrasResponder(), esCodigoInvalido(), esCodigoInvalidoAlResponder(), formatearFechaPlazo(), mensajeDeErrorDelPortal() (+6 more)

### Community 116 - "equipos/[id]/page.tsx"
Cohesion: 0.13
Nodes (20): Detalle(), EquipoPage(), generateMetadata(), METADATOS_GENERICOS, VIDA_SIN_DATOS, CatalogoPage(), metadata, metadata (+12 more)

### Community 118 - "S23.4/S23.5 — Reporte de ejecución: Pedido web y plazo vencido (Fase 8b)"
Cohesion: 0.20
Nodes (9): Alcance implementado, Archivos principales, Decisiones y desvíos, Preguntas abiertas, Pruebas ejecutadas (resultados reales), Resultado, S23.4/S23.5 — Reporte de ejecución: Pedido web y plazo vencido (Fase 8b), S23.4 — Solicitud de reparación desde la web (+1 more)

### Community 120 - "ILocalActual"
Cohesion: 0.10
Nodes (13): ILocalActual, LocalId, Local, Id, Nombre, LocalesDeSistema, DesignTimeDbContextFactory, LocalUnico (+5 more)

### Community 122 - "DispositivoHandlersTests"
Cohesion: 0.35
Nodes (3): ActualizarDispositivoCommand, CrearDispositivoCommand, DispositivoHandlersTests

### Community 124 - "AuditoriaRepoEnMemoria"
Cohesion: 0.28
Nodes (4): ActualizarDatosTecnicosCommand, AuditoriaRepoEnMemoria, Registros, ActualizarDatosTecnicosHandlerTests

### Community 125 - "orden-detalle.test.tsx"
Cohesion: 0.13
Nodes (18): ESTADOS, formatearFecha(), OrdenResumen, ListaOrdenes(), ordenes, json(), me(), mocks (+10 more)

### Community 126 - "LimitesDelCatalogoPublico.PorIp"
Cohesion: 0.15
Nodes (7): CatalogoPublicoOptions, ConsultasPorMinutoPorIp, FotosPorMinutoPorIp, LimitesDelCatalogoPublico, LimitesDeSesion, SesionOptions, ConsultasPorMinutoPorIp

### Community 129 - "PuntoIOS.Domain.Celulares"
Cohesion: 0.08
Nodes (16): PuntoIOS.Application.Features.CatalogoPublico.Puertos, PuntoIOS.Application.Features.Clientes.ActualizarCliente, PuntoIOS.Application.Features.Celulares.CrearCelular, PuntoIOS.UnitTests.Celulares, PuntoIOS.Domain.Celulares, PuntoIOS.Application.Features.Dispositivos, PuntoIOS.Application.Features.Celulares, PuntoIOS.Application.Features.CatalogoPublico (+8 more)

### Community 130 - "ICurrentUserAccessor"
Cohesion: 0.13
Nodes (50): ActualizarCelularHandler, CambiarEstadoCelularHandler, HistorialCelularHandler, ObtenerCelularHandler, AgregarGastoHandler, CambiarCostoCompraHandler, EliminarGastoHandler, CrearCelularHandler (+42 more)

### Community 132 - "LimitesDePedidosWeb.PorIp"
Cohesion: 0.24
Nodes (5): ServiceCollectionExtensions, LimitesDePedidosWeb, PedidosWebOptions, PedidosPor10MinutosPorIp, PedidosPorDiaPorIp

### Community 133 - "devDependencies"
Cohesion: 0.18
Nodes (11): devDependencies, @tailwindcss/turbopack@^4, @testing-library/react@^16.3.3, @types/node@^24.19.2, @types/react@^19, typescript@^5, vitest@^5.1.0, @tailwindcss/turbopack (+3 more)

### Community 134 - "RolesController.cs"
Cohesion: 0.36
Nodes (5): PuntoIOS.Application.Features.Identidad.ListarPermisos, PuntoIOS.Application.Features.Identidad.ActualizarRol, PuntoIOS.Application.Features.Identidad.EliminarRol, PuntoIOS.Application.Features.Identidad.CrearRol, PuntoIOS.Application.Features.Identidad.ListarRoles

### Community 135 - "Usar Punto iOS desde internet con el backend en la PC"
Cohesion: 0.33
Nodes (5): Cada vez que se quiera usar, Configuración que esto requiere, Dirección del backend, Problemas conocidos, Usar Punto iOS desde internet con el backend en la PC

### Community 137 - "DispositivoRepoEnMemoria"
Cohesion: 0.12
Nodes (10): DispositivoRepoEnMemoria, Dispositivos, Guardados, PedidoWebTests, PlazosVencidosTests, Cierre, Estado de pruebas, Hecho (+2 more)

### Community 138 - "VigilanteDePlazosDeRetiro"
Cohesion: 0.08
Nodes (19): PlazosDeRetiroOptions, Habilitado, IntervaloMinutos, VigilanteDePlazosDeRetiro, PedidosWebDeReparacion, 0. Reglas de trabajo (las mismas de `docs/planes/F8c-cuentas-roles-tienda.md` §0), Backend, Backend (+11 more)

### Community 139 - "TestApi"
Cohesion: 0.25
Nodes (3): Program, TestApi, Servicios

### Community 140 - "IdentificarUsuarioHandler.HandleAsync"
Cohesion: 0.18
Nodes (8): EstadoIdentificacion, Autorizado, Desactivado, NoRegistrado, ResultadoIdentificacion, Desactivado, NoRegistrado, PuntoIOS.Application.Features.Identidad.IdentificarUsuario

### Community 141 - "Permiso"
Cohesion: 0.50
Nodes (3): Permiso, Codigo, Descripcion

### Community 142 - "CuentaCliente"
Cohesion: 0.12
Nodes (13): CuentaCliente, CreadaEn, Email, EmailVerificado, FirebaseUid, Id, Nombre, UltimoIngresoEn (+5 more)

### Community 143 - "Encargo para OpenCode — S23.3 Portal del cliente (Fase 8b)"
Cohesion: 0.22
Nodes (8): Al terminar, Backend, Contexto que tenés que leer primero, Encargo para OpenCode — S23.3 Portal del cliente (Fase 8b), Frontend (portal del cliente), Qué construir, Reglas, Verificación (corré todo y anotá los resultados reales)

### Community 144 - "S23.3 — Reporte de ejecución: Portal del cliente (Fase 8b)"
Cohesion: 0.14
Nodes (13): Alcance implementado, Archivos cambiados, Backend, Backend, Campos nuevos del DTO público, Documentación / herramientas, Frontend, Frontend (+5 more)

### Community 146 - "IDirectorioDeUsuarios.ListarActivosConPermisoAsync"
Cohesion: 0.36
Nodes (4): IDirectorioDeUsuarios, UsuarioResumen, ListarTecnicosHandler, DirectorioDeUsuarios

### Community 147 - "ArgumentException"
Cohesion: 0.20
Nodes (4): VersionDePresupuestoTests, ItemsInvalidos, ManoDeObraConDatosDeRepuesto, RepuestosInvalidos

### Community 148 - "Usuario.Registrar"
Cohesion: 0.06
Nodes (24): ActualizarUsuarioCommand, EliminarUsuarioCommand, GrupoPermisosDto, ListarPermisosHandler, PermisoDto, RegistrarUsuarioCommand, Usuario, Activo (+16 more)

### Community 149 - "OrdenesDePrueba.En"
Cohesion: 0.33
Nodes (3): Notificadores, OrdenesDePrueba, EnviarPresupuestoHandlerTests

### Community 150 - "PagedResult"
Cohesion: 0.13
Nodes (10): PagedResult, TotalPages, PageRequest, Page, PageSize, Skip, PagedResultTests, PageRequestTests (+2 more)

### Community 154 - "CatalogosDeCelular.cs"
Cohesion: 0.29
Nodes (3): AccesoriosDeCelular, EstadosFisicos, MaquinaDeEstadosDeCelular

### Community 155 - "ICuentaClienteRepositorio"
Cohesion: 0.27
Nodes (3): Cliente, Personal, SesionDto

### Community 159 - "PatronDesbloqueo"
Cohesion: 0.43
Nodes (5): centro(), PatronDesbloqueo(), Props, PUNTOS, Editor()

### Community 160 - "CurrentUser"
Cohesion: 0.14
Nodes (7): FirebaseClaims, HttpContextCurrentUserAccessor, CurrentUser, ObtenerUsuarioActualHandler, FakeAccessor, ObtenerUsuarioActualHandlerTests, PuntoIOS.Api.Authentication

### Community 161 - "CancellationToken"
Cohesion: 0.07
Nodes (17): ActualizarUsuarioRequest, UsuariosController, ActualizarUsuarioHandler, CrearUsuarioDesdeCuentaCommand, EliminarUsuarioHandler, IdentificarUsuarioHandler, UsuarioAutorizado, ListarUsuariosHandler (+9 more)

### Community 165 - "PortalSeguimiento"
Cohesion: 0.36
Nodes (5): decodificar(), metadata, Portal(), SeguimientoRoute(), PortalSeguimiento()

### Community 166 - "PortalOptions"
Cohesion: 0.33
Nodes (4): PortalOptions, ConsultasPorMinutoPorCodigo, ConsultasPorMinutoPorIp, IntentosInvalidosParaBloquear

### Community 167 - "RolPermiso"
Cohesion: 0.50
Nodes (3): RolPermiso, PermisoCodigo, RolId

### Community 168 - "SolicitudWeb"
Cohesion: 0.18
Nodes (8): SolicitudWebDto, SolicitudWeb, Apellido, CreadaEn, Marca, Modelo, Nombre, Telefono

### Community 170 - "DependencyInjection.cs"
Cohesion: 0.09
Nodes (8): AssemblyMarker, PuntoIOS.Application.Features.Portal.ResponderPresupuesto, PuntoIOS.Application.Features.Portal.ConsultarPortal, PuntoIOS.Infrastructure, PuntoIOS.Application.Features.Identidad.EliminarUsuario, PuntoIOS.Application.Features.Portal, PuntoIOS.Infrastructure.Portal, PuntoIOS.UnitTests.Portal

### Community 171 - "EstadosDeReparacion"
Cohesion: 0.29
Nodes (4): TiposDeNotificacion, EstadosDeReparacion, TiposDeDesbloqueo, TiposDeReparacion

### Community 172 - "ProveedorDto"
Cohesion: 0.25
Nodes (4): CrearProveedorCommand, ProveedorDto, ProveedoresEndpointTests, CrearProveedorHandlerTests

### Community 174 - "scripts"
Cohesion: 0.25
Nodes (8): scripts, build, dev, lint, start, test, test:e2e, typecheck

### Community 176 - "package.json"
Cohesion: 0.20
Nodes (9): jsdom@^30.1.3, tailwindcss@^4, @types/react-dom@^19, name, private, version, jsdom, tailwindcss (+1 more)

### Community 177 - "ReparacionPortalDto"
Cohesion: 0.67
Nodes (3): ItemPresupuestoPortalDto, PresupuestoPortalDto, ReparacionPortalDto

### Community 179 - "Desenlace"
Cohesion: 0.25
Nodes (8): Desenlace, Aplicada, FueraDeEsperandoAprobacion, OrdenInexistente, PresupuestoDesactualizado, PresupuestoYaRespondido, Repetida, SinPresupuestoVigente

### Community 182 - "@playwright/test"
Cohesion: 0.29
Nodes (3): CORS, @playwright/test@^1.64.1, @playwright/test

### Community 183 - "eslint.config.mjs"
Cohesion: 0.33
Nodes (5): eslintConfig, eslint@^9, eslint-config-next@16.4.5, eslint, eslint-config-next

### Community 184 - "dependencies"
Cohesion: 0.33
Nodes (6): dependencies, firebase@^13.2.0, next@16.4.5, react@19.3.0, react-dom@19.3.0, react-dom

## Knowledge Gaps
- **363 isolated node(s):** `Microsoft.EntityFrameworkCore.Design (10.0.14)`, `Microsoft.EntityFrameworkCore.Design (10.0.14)`, `coverlet.collector (6.0.4)`, `Microsoft.NET.Test.Sdk (17.14.1)`, `xunit (2.9.3)` (+358 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 1084 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **63 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `Desvíos y decisiones tomadas` connect `vitest` to `3. Fases`, `Usuario.Registrar`, `useAuth`, `DateTimeOffset`?**
  _High betweenness centrality (0.093) - this node is a cross-community bridge._
- **What connects `Microsoft.EntityFrameworkCore.Design (10.0.14)`, `Microsoft.EntityFrameworkCore.Design (10.0.14)`, `coverlet.collector (6.0.4)` to the rest of the system?**
  _363 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `Punto iOS — Software Design Document (SDD)` be split into smaller, more focused modules?**
  _Cohesion score 0.09523809523809523 - nodes in this community are weakly interconnected._
- **Why does `CatalogoPublico()` connect `catalogo-publico.tsx` to `Usar Punto iOS desde internet con el backend en la PC`, `equipos/[id]/page.tsx`, `equipo.ts`, `ILocalActual`, `equipo.ts`, `catalogo-publico.test.tsx`, `vitest`?**
  _High betweenness centrality (0.083) - this node is a cross-community bridge._
- **Should `PuntoIOS.ArchitectureTests.csproj` be split into smaller, more focused modules?**
  _Cohesion score 0.06387921022067364 - nodes in this community are weakly interconnected._
- **Why does `Fase 8 — Celulares y catálogo` connect `ILocalActual` to `3. Fases`, `DateTimeOffset`, `CatalogoPublicoEndpointTests`, `Theory`, `PuntoIosDbContext`, `catalogo-publico.tsx`?**
  _High betweenness centrality (0.081) - this node is a cross-community bridge._
- **Should `3. Fases` be split into smaller, more focused modules?**
  _Cohesion score 0.08333333333333333 - nodes in this community are weakly interconnected._