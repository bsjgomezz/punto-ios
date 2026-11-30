# Graph Report - Punto iOS  (2026-11-30)

## Corpus Check
- 491 files · ~260,996 words
- Verdict: corpus is large enough that graph structure adds value.
- Unclassified: 12 file(s) not represented in the graph (top: (none) 5, .css 4, .example 1)

## Summary
- 4669 nodes · 17205 edges · 170 communities (125 shown, 45 thin omitted)
- Extraction: 91% EXTRACTED · 9% INFERRED · 0% AMBIGUOUS · INFERRED: 1517 edges (avg confidence: 0.84)
- Token cost: 0 input · 0 output

## Graph Freshness
- Built from commit: `fe955bdf`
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
- TestApi.cs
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
- Fact
- detalle-equipo-publico.tsx
- CelularPublicado
- OrdenReparacion
- Cliente
- ProveedoresTests.cs
- puntoios_domain_identidad
- CodigoSeguimiento.Generar
- OrdenReparacionDto
- RolDto
- PuntoIOS.Domain.Reparaciones
- EmailValidator.cs
- ObtenerFotoHandler.HandleAsync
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
- TestApi.CrearAsync
- HttpClient
- GestionDeUsuariosTests
- useAuth
- MigrationBuilder
- CrearVersionPresupuestoHandlerTests
- CatalogoPublicoEndpointTests
- selector-de-proveedor.tsx
- CambioDeCampo
- CelularEnVenta
- DirectorioFijo
- UsuarioFijo
- portal-seguimiento.tsx
- RegistroAuditoria
- EntregarOrdenHandlerTests
- app/page.tsx
- Proveedor
- NotificacionesEnHandlersTests
- Session state (auto-saved — last known reality)
- DotEnv
- NotificadorDeReparaciones
- CuentaCliente
- catalogo-publico.tsx
- DependencyInjection.AddInfrastructure
- IReadOnlyDictionary
- IdentidadConfiguraciones.cs
- react
- EncabezadosDelPortalAttribute
- celular-detalle.test.tsx
- FotoCelular
- Cliente
- portal-seguimiento.test.tsx
- MaquinaDeEstadosTests
- FotoOrden
- CurrentUser
- RecibirEquipoHandlerTests
- Proveedor.Registrar
- CostosDeCelularTests
- equipos/[id]/page.tsx
- CelularDto
- backend
- InlineData
- AyudasPortal.CrearClienteAsync
- DispositivoRepoEnMemoria
- Rol
- NotificadorDeReparacionesTests
- CelularEnVentaTests
- ChecklistYFotosEndpointTests
- Task
- portal/api.test.ts
- Theory
- CifradoConDataProtection
- OrdenReparacion.Recibir
- layout.tsx
- PortalController.ResponderPresupuesto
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
- package.json
- Usuario.Registrar
- Usar Punto iOS desde internet con el backend en la PC
- NotificacionTests
- DatosTecnicosEndpointTests.OrdenAsync
- Usuario.Registrar
- Permiso
- CuentaClienteRepositorioEnMemoria
- Encargo para OpenCode — S23.3 Portal del cliente (Fase 8b)
- S23.3 — Reporte de ejecución: Portal del cliente (Fase 8b)
- catalogo-publico.test.tsx
- PortalDtos.cs
- Theory
- Usuario
- OrdenesDePrueba.En
- DateTimeOffset
- GestionDeRoles
- CatalogosDeCelular.cs
- ObtenerSesionHandler.HandleAsync
- FormatoDeImagen.Detectar
- Desenlace
- CancellationToken
- PortalSeguimiento
- GrupoPermisosDto
- RolPermiso

## God Nodes (most connected - your core abstractions)
1. `OrdenReparacion` - 110 edges
2. `OrdenReparacionDto` - 96 edges
3. `VersionDePresupuesto` - 71 edges
4. `OrdenDetalle()` - 71 edges
5. `CambioDeCampo` - 65 edges
6. `CelularEnVenta` - 65 edges
7. `PuntoIosDbContext` - 62 edges
8. `PuntoIOS.Domain.Auditoria` - 61 edges
9. `useAuth()` - 61 edges
10. `PuntoIOS.Domain.Identidad` - 57 edges

## Surprising Connections (you probably didn't know these)
- `Contexto que tenés que leer primero` --references--> `ResponderPresupuestoPortalHandler`  [INFERRED]
  docs/planes/S23.3-portal-del-cliente.md → backend/src/PuntoIOS.Application/Features/Portal/ResponderPresupuesto/ResponderPresupuestoPortalHandler.cs
- `Problemas conocidos` --references--> `CatalogoPublico()`  [INFERRED]
  docs/USO-REMOTO.md → frontend/src/features/catalogo/catalogo-publico.tsx
- `Frontend` --references--> `RequirePersonal()`  [INFERRED]
  docs/planes/F8c-cuentas-roles-tienda.md → frontend/src/features/auth/require-personal.tsx
- `Hecho` --references--> `RolesController`  [INFERRED]
  docs/planes/PROGRESO-OPENCODE.md → backend/src/PuntoIOS.Api/Controllers/RolesController.cs
- `Problemas / decisiones que tomé / preguntas para Claude` --references--> `GestionDeRoles`  [INFERRED]
  docs/planes/PROGRESO-OPENCODE.md → backend/src/PuntoIOS.Infrastructure/Persistence/Migrations/20261130031355_GestionDeRoles.Designer.cs

## Import Cycles
- None detected.

## Communities (170 total, 45 thin omitted)

### Community 0 - "Punto iOS — Software Design Document (SDD)"
Cohesion: 0.10
Nodes (20): 10. Notificaciones internas, 11. PWA y offline, 12. API, 13. Seguridad y auditoría, 14. Pruebas, 15. Diseño visual, 16. Observabilidad, 17. Definition of Done por slice (+12 more)

### Community 1 - "PuntoIOS.ArchitectureTests.csproj"
Cohesion: 0.06
Nodes (34): net10.0, Microsoft.EntityFrameworkCore.Design (10.0.14), net10.0, Microsoft.NET.Sdk, net10.0, Microsoft.NET.Sdk, net10.0, Microsoft.EntityFrameworkCore.Design (10.0.14) (+26 more)

### Community 2 - "3. Fases"
Cohesion: 0.08
Nodes (24): ProveedoresYDetalleDeRepuestos, 1. Ciclo de cada slice, 2. Hitos de uso real, 3. Fases, 4. Flujos E2E mínimos (Playwright), 5. Definition of Done, 6. Estrategia Git, Fase 10 — Accesorios, repuestos e inventario (+16 more)

### Community 4 - "apiGet"
Cohesion: 0.08
Nodes (39): 3. Roles y permisos, nombreDePermiso(), NOMBRES_DE_PERMISO, actualizarRol(), cantidadUsuariosDe(), crearRol(), DatosActualizacionRol, DatosRol (+31 more)

### Community 5 - "Dispositivo.Registrar"
Cohesion: 0.12
Nodes (14): Dispositivo, Almacenamiento, ClienteId, Color, CreadoEn, CreadoPorUsuarioId, Id, ImeiSerie (+6 more)

### Community 6 - "use-remote-checks.ts"
Cohesion: 0.17
Nodes (14): EstadoPage(), metadata, REMOTE_CHECKS, RemoteCheckId, Row, RowState, StatusBoard(), subscribeToConnection() (+6 more)

### Community 7 - "portal/api.ts"
Cohesion: 0.11
Nodes (21): AVISO_RECHAZO_30_DIAS, CODIGOS_PARA_ACTUALIZAR, consultarPortal(), consultasEnVuelo, enlaceDeRepuestoMasBarato(), EquipoPortal, errorDeCorte(), esperarConCorte() (+13 more)

### Community 8 - "Instrucciones para Codex / Claude Code — Punto iOS"
Cohesion: 0.50
Nodes (3): Instrucciones para Codex / Claude Code — Punto iOS, Primer encargo, Reglas de trabajo

### Community 9 - "Punto iOS"
Cohesion: 0.25
Nodes (7): Cómo ejecutar, Documentación, Estado, Estructura, Pruebas, Punto iOS, Requisitos

### Community 10 - "api/client.ts"
Cohesion: 0.10
Nodes (32): MENSAJE_ROL_MODIFICADO, fallo(), actualizarUsuario(), CambioUsuario, crearUsuario(), CuentaCliente, eliminarUsuario(), listarCuentasCliente() (+24 more)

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
Cohesion: 0.05
Nodes (32): ILocalActual, LocalId, Local, Id, Nombre, LocalesDeSistema, AuditoriaRepositorio, DesignTimeDbContextFactory (+24 more)

### Community 19 - "ServiceCollectionExtensions.cs"
Cohesion: 0.04
Nodes (14): ConsultaPortalRequest, RespuestaPresupuestoPortalRequest, Politicas, AssemblyMarker, PuntoIOS.Api.CatalogoPublico, PuntoIOS.Application.Features.Identidad.ListarPermisos, PuntoIOS.Infrastructure, PuntoIOS.Application.Features.Identidad.ActualizarRol (+6 more)

### Community 22 - "seguimiento-cliente.tsx"
Cohesion: 0.19
Nodes (19): formatoFecha, Props, SeguimientoCliente(), conToken(), enviarPorWhatsapp(), generar(), ver(), ana (+11 more)

### Community 23 - "IdentificarUsuarioHandler.HandleAsync"
Cohesion: 0.25
Nodes (9): EstadoIdentificacion, Autorizado, Desactivado, NoRegistrado, IdentificarUsuarioHandler, ResultadoIdentificacion, Desactivado, NoRegistrado (+1 more)

### Community 25 - "IReadOnlyList"
Cohesion: 0.03
Nodes (41): PortadaDeCelular, HistorialDispositivoHandler, ObtenerDispositivoHandler, IDispositivoRepositorio, IDirectorioDeUsuarios, UsuarioResumen, IDestinatariosDeNotificaciones, ChecklistDto (+33 more)

### Community 28 - "TestApi"
Cohesion: 0.22
Nodes (3): Program, TestApi, Servicios

### Community 29 - "api/client.ts"
Cohesion: 0.06
Nodes (46): ClienteRoute(), Detalle(), actualizarCliente(), Cliente, Coincidencia, crearCliente(), DatosCliente, EquipoNuevo (+38 more)

### Community 31 - "Notificacion"
Cohesion: 0.10
Nodes (14): ListarNotificacionesHandler, Notificacion, CreadaEn, Enlace, EntidadId, Id, LeidaEn, LocalId (+6 more)

### Community 32 - "List"
Cohesion: 0.17
Nodes (8): CrearProveedorRequest, ItemPresupuestoRequest, ProveedorDto, ItemPresupuestoDto, VersionDePresupuestoDto, PresupuestoEndpointTests, AyudasProveedores, ProveedoresEndpointTests

### Community 33 - "LocalFijo"
Cohesion: 0.25
Nodes (8): ActualizarCelularCommand, DatosCelularPedido, AgregarGastoCommand, CambiarCostoCompraCommand, CostosCelularHandlersTests, UsuarioConPermisos, LocalFijo, LocalId

### Community 34 - "puntoios_application_common_results"
Cohesion: 0.08
Nodes (28): HistorialDeAuditoria, ValidadorDeRol, FiltroDeOrdenes, PuntoIOS.Application.Features.Reparaciones.ListarVersionesPresupuesto, PuntoIOS.Application.Features.Reparaciones.Puertos, PuntoIOS.Application.Features.Clientes.ActualizarCliente, PuntoIOS.Application.Features.Dispositivos.HistorialDispositivo, PuntoIOS.Application.Features.Reparaciones.VerDesbloqueo (+20 more)

### Community 35 - "MotivoDeRechazoDeRespuesta"
Cohesion: 0.09
Nodes (15): BitacoraDelPortalConLogger, IBitacoraDelPortal, MotivoDeRechazoDeRespuesta, Bloqueado, CodigoConFormatoInvalido, CodigoInexistente, Cupo, FueraDeEsperandoAprobacion (+7 more)

### Community 36 - "reparaciones/api.ts"
Cohesion: 0.03
Nodes (131): actualizarDatosTecnicos(), AVISO_FECHA_ESTIMADA, CALIDADES_SUGERIDAS, cancelarOrden(), Checklist, CHECKLIST_CATALOGO, crearVersionPresupuesto(), DatosTecnicos (+123 more)

### Community 37 - "GastoReacondicionamiento"
Cohesion: 0.13
Nodes (8): GastoReacondicionamiento, CelularId, Concepto, CreadoEn, CreadoPorUsuarioId, Id, LocalId, Monto

### Community 39 - "ChecklistYFotosTests"
Cohesion: 0.18
Nodes (3): AlmacenEnMemoria, Archivos, ChecklistYFotosTests

### Community 40 - "Fact"
Cohesion: 0.09
Nodes (8): CrearUsuarioDesdeCuentaRequest, CuentaClienteDto, UsuarioActualDto, CuentasClienteEndpointTests, MeEndpointTests, SesionDtoPruebas, SesionEndpointTests, DatosTecnicosTests

### Community 41 - "detalle-equipo-publico.tsx"
Cohesion: 0.20
Nodes (18): EquipoPublico, BotonWhatsApp(), IconoWhatsApp(), CatalogoVacio(), Estado, FichaPublica(), detalleCorto(), formatearPrecio() (+10 more)

### Community 42 - "CelularPublicado"
Cohesion: 0.30
Nodes (3): CelularPublicado, ICatalogoPublicoRepositorio, CatalogoPublicoRepositorio

### Community 43 - "OrdenReparacion"
Cohesion: 0.05
Nodes (37): OrdenReparacion, ChecklistItems, ClienteId, ComponentesAfectados, CreadoEn, CreadoPorUsuarioId, DesbloqueoCifrado, DesbloqueoTipo (+29 more)

### Community 44 - "Cliente"
Cohesion: 0.11
Nodes (16): Cliente, Apellido, CodigoSeguimientoCifrado, CodigoSeguimientoGeneradoEn, CodigoSeguimientoHuella, CreadoEn, CreadoPorUsuarioId, Direccion (+8 more)

### Community 45 - "ProveedoresTests.cs"
Cohesion: 0.14
Nodes (9): ICurrentUserAccessor, PuntoIOS.Application.Features.Proveedores.BuscarProveedores, PuntoIOS.Application.Features.Proveedores.Puertos, PuntoIOS.Application.Common.Security, PuntoIOS.Application.Features.Proveedores.CrearProveedor, PuntoIOS.Application.Features.Identidad.ObtenerUsuarioActual, PuntoIOS.UnitTests.Proveedores, PuntoIOS.Application.Features.Proveedores (+1 more)

### Community 46 - "puntoios_domain_identidad"
Cohesion: 0.05
Nodes (17): ListarUsuariosHandler, OpcionesOrden, OrdenCuentasCliente, PuntoIOS.Application.Features.Identidad.ObtenerSesion, PuntoIOS.Application.Common.Results, PuntoIOS.Application.Features.Identidad.ListarCuentasCliente, PuntoIOS.Domain.Cuentas, PuntoIOS.Application.Features.Clientes.Puertos (+9 more)

### Community 47 - "CodigoSeguimiento.Generar"
Cohesion: 0.15
Nodes (3): CodigoSeguimiento, CodigoSeguimientoTests, SeguimientoClienteHandlersTests

### Community 48 - "OrdenReparacionDto"
Cohesion: 0.15
Nodes (5): OrdenReparacionDto, OrdenResumenDto, EntregarOrdenEndpointTests, ReparacionesEndpointTests, ResponderPresupuestoEndpointTests

### Community 49 - "RolDto"
Cohesion: 0.17
Nodes (6): ActualizarRolRequest, CrearRolRequest, RolDto, LayerDependencyTests, RolesEndpointTests, PuntoIOS.ArchitectureTests

### Community 50 - "PuntoIOS.Domain.Reparaciones"
Cohesion: 0.06
Nodes (20): PlazoDeRetiro, DependencyInjection, PuntoIOS.Application.Features.Reparaciones.CrearVersionPresupuesto, PuntoIOS.Application.Features.Portal.ResponderPresupuesto, PuntoIOS.UnitTests.Clientes, PuntoIOS.Application.Features.Reparaciones.ResponderPresupuesto, PuntoIOS.Application.Features.Portal.ConsultarPortal, PuntoIOS.Application.Features.Reparaciones.EntregarOrden (+12 more)

### Community 52 - "ObtenerFotoHandler.HandleAsync"
Cohesion: 0.20
Nodes (4): IAlmacenDeArchivos, ArchivoDeFotoCelular, ArchivoDeFoto, AlmacenEnDisco

### Community 53 - "PortalEndpointTests.cs"
Cohesion: 0.13
Nodes (7): RolesDeSistema, PuntoIOS.Infrastructure.Persistence, PuntoIOS.Api.Controllers, PuntoIOS.IntegrationTests, PuntoIOS.Application.Features.Identidad, PuntoIOS.Domain.Identidad, PuntoIOS.Application.Features.Reparaciones

### Community 54 - "equipo.ts"
Cohesion: 0.18
Nodes (19): DatosDeNombre, esApple(), ESCALA_DE_ESTADO, esIphone(), formatoPrecio, mensajeDeBateria(), NivelDeBateria, nivelDeBateria() (+11 more)

### Community 55 - "IClassFixture"
Cohesion: 0.13
Nodes (6): HealthEndpointTests, MigracionCuentasDeClienteTests, MigracionFlujoSimplificadoTests, MigracionGestionDeRolesTests, SeguimientoClienteEndpointTests, SeguridadCuentasClienteTests

### Community 56 - "vitest"
Cohesion: 0.03
Nodes (47): metadata, SeguimientoIngresarPage(), completar(), completarRegistro(), mocks, mocks, Handler, iphone (+39 more)

### Community 58 - "Guid"
Cohesion: 0.07
Nodes (18): CatalogoPublicoController, CelularesController, ClientesController, DispositivosController, MeController, NotificacionesController, ProveedoresController, ReparacionesController (+10 more)

### Community 59 - "usuarios-page.test.tsx"
Cohesion: 0.14
Nodes (13): cuentaAna, cuentaBeto, dueno, exEmpleado, GESTION, Handler, json(), me() (+5 more)

### Community 60 - "EntityTypeBuilder"
Cohesion: 0.11
Nodes (14): RegistroAuditoriaConfiguration, CelularEnVentaConfiguration, GastoReacondicionamientoConfiguration, ClienteConfiguration, DispositivoConfiguration, LocalConfiguration, PermisoConfiguration, RolConfiguration (+6 more)

### Community 61 - "login-form.tsx"
Cohesion: 0.07
Nodes (37): Backend, 3bis. Cuentas de cliente (Fase 8c, S23.6), metadata, MiCuentaPage(), OjoAbierto(), OjoCerrado(), PasswordInput(), Props (+29 more)

### Community 63 - "TestApi.CrearAsync"
Cohesion: 0.11
Nodes (11): ActualizarClienteRequest, CrearClienteRequest, EquipoNuevoRequest, ActualizarDispositivoRequest, ActualizarUsuarioRequest, RegistrarUsuarioRequest, DispositivoDto, UsuarioDto (+3 more)

### Community 64 - "HttpClient"
Cohesion: 0.10
Nodes (9): CrearDispositivoRequest, CrearVersionPresupuestoRequest, EntregarOrdenRequest, NoRealizarRequest, TerminarRequest, AccionesDeEstadoEndpointTests, AyudasOrdenes, NotificacionesEndpointTests (+1 more)

### Community 66 - "GestionDeUsuariosTests"
Cohesion: 0.25
Nodes (5): ActualizarUsuarioCommand, ActualizarUsuarioHandler, RegistrarUsuarioCommand, GestionDeUsuariosTests, UsuarioActualFijo

### Community 67 - "useAuth"
Cohesion: 0.04
Nodes (85): nextConfig, IngresarPage(), PanelPage(), BackLink(), AuthContext, AuthContextValue, AuthStatus, Boot (+77 more)

### Community 68 - "MigrationBuilder"
Cohesion: 0.05
Nodes (21): InicialIdentidad, ClientesYLocales, AuditoriaYEdicionClientes, DispositivosDeClientes, CodigoSeguimientoClientes, ChecklistYFotosDeOrdenes, PermisoCambiarEstado, DatosTecnicosDeOrden (+13 more)

### Community 69 - "CrearVersionPresupuestoHandlerTests"
Cohesion: 0.33
Nodes (3): CrearVersionPresupuestoCommand, ItemPresupuestoInput, CrearVersionPresupuestoHandlerTests

### Community 70 - "CatalogoPublicoEndpointTests"
Cohesion: 0.15
Nodes (7): AgregarGastoRequest, CambiarCostoCompraRequest, CelularPublicoDto, EstadoFisicoPublicoDto, CatalogoPublicoEndpointTests, CatalogoPublicoTests, Fase 8 — Celulares y catálogo

### Community 71 - "selector-de-proveedor.tsx"
Cohesion: 0.24
Nodes (15): buscarProveedores(), crearProveedor(), esProveedor(), limpiarNombreDeProveedor(), normalizarNombreDeProveedor(), Proveedor, ESPERA_SUGERENCIAS_MS, mensajeDeErrorAlAgregar() (+7 more)

### Community 72 - "CambioDeCampo"
Cohesion: 0.06
Nodes (11): FichaDeCelular, CelularValidacion, ClienteResumenDto, ClienteValidacion, CodigoSeguimientoDto, ImeiDto, DispositivoValidacion, AuditoriaDeRol (+3 more)

### Community 73 - "CelularEnVenta"
Cohesion: 0.08
Nodes (22): CelularDuplicadoDto, CelularEnVenta, Accesorios, AdmiteCambiosDeCostos, Almacenamiento, Color, CostoCompra, CreadoEn (+14 more)

### Community 75 - "UsuarioFijo"
Cohesion: 0.20
Nodes (5): CambiarEstadoCelularCommand, ListarCelularesHandler, CrearCelularCommand, CelularesHandlersTests, UsuarioFijo

### Community 76 - "portal-seguimiento.tsx"
Cohesion: 0.16
Nodes (20): TEXTO_RECHAZO_CLIENTE, TEXTO_SIN_SOLUCION, textoDeEstadoParaCliente(), AccionesRespuesta, AvisosDeDevolucion(), BloquePresupuesto(), ConfirmacionRespuesta(), Contenido() (+12 more)

### Community 77 - "RegistroAuditoria"
Cohesion: 0.14
Nodes (13): AccionesAuditadas, EntidadesAuditadas, RegistroAuditoria, Accion, Cambios, Entidad, EntidadId, Fecha (+5 more)

### Community 79 - "app/page.tsx"
Cohesion: 0.43
Nodes (4): CatalogoPage(), metadata, linkDeWhatsAppGeneral(), PiePublico()

### Community 80 - "Proveedor"
Cohesion: 0.11
Nodes (15): BuscarProveedoresHandler, IProveedorRepositorio, Proveedor, CreadoEn, CreadoPorUsuarioId, Id, LocalId, Nombre (+7 more)

### Community 81 - "NotificacionesEnHandlersTests"
Cohesion: 0.22
Nodes (4): DirectorioFijo, RelojFijo, Ahora, NotificacionesEnHandlersTests

### Community 82 - "Session state (auto-saved — last known reality)"
Cohesion: 0.40
Nodes (4): Recent commits, Resume, Session state (auto-saved — last known reality), Uncommitted changes

### Community 85 - "CuentaCliente"
Cohesion: 0.16
Nodes (9): CuentaCliente, CreadaEn, Email, EmailVerificado, FirebaseUid, Id, Nombre, UltimoIngresoEn (+1 more)

### Community 86 - "catalogo-publico.tsx"
Cohesion: 0.19
Nodes (18): BarraDeFiltros(), CatalogoPublico(), Estado, nombreDelEquipo(), textoDeCantidad(), capacidadEnGb(), compararTexto(), filtrarEquipos() (+10 more)

### Community 88 - "DependencyInjection.AddInfrastructure"
Cohesion: 0.07
Nodes (6): ObtenerFotoPublicaHandler, ObtenerFotoCelularHandler, CrearUsuarioDesdeCuentaHandler, ObtenerSesionHandler, RegistrarUsuarioHandler, ObtenerFotoHandler

### Community 90 - "IReadOnlyDictionary"
Cohesion: 0.12
Nodes (13): ProblemaConReintento, ResultadoExtensions, Error, Resultado, Error, EsExitoso, Valor, TipoError (+5 more)

### Community 91 - "IdentidadConfiguraciones.cs"
Cohesion: 0.14
Nodes (7): ContarNotificacionesNoLeidasHandler, HoraDeLectura, PuntoIOS.Infrastructure.Persistence.Configurations, PuntoIOS.Application.Features.Notificaciones.Puertos, PuntoIOS.Application.Features.Notificaciones.ConsultarNotificaciones, PuntoIOS.Application.Features.Notificaciones.MarcarLeidas, PuntoIOS.Domain.Notificaciones

### Community 92 - "react"
Cohesion: 0.10
Nodes (19): Etapa A — S23.6 Separar clientes y personal, Frontend, Pruebas mínimas, CelularRoute(), Detalle(), CelularesRoute(), ClientesRoute(), NotificacionesRoute() (+11 more)

### Community 94 - "celular-detalle.test.tsx"
Cohesion: 0.15
Nodes (10): base, costos, Extra, json(), me(), mocks, pagina(), pesos() (+2 more)

### Community 95 - "FotoCelular"
Cohesion: 0.09
Nodes (14): FotoCelular, CelularId, CreadoEn, CreadoPorUsuarioId, EliminadaEn, EliminadaPorUsuarioId, EstaEliminada, Id (+6 more)

### Community 96 - "Cliente"
Cohesion: 0.14
Nodes (4): BuscarClientesHandler, ObtenerClienteHandler, IClienteRepositorio, ClienteRepositorio

### Community 97 - "portal-seguimiento.test.tsx"
Cohesion: 0.13
Nodes (13): Desvíos del plan, formatearMontoPortal(), PortalData, ReparacionPortal, activa, cerrada, datos, errorJson() (+5 more)

### Community 98 - "MaquinaDeEstadosTests"
Cohesion: 0.08
Nodes (13): AccionDeEstado, AprobarPresupuesto, Cancelar, EmpezarDiagnostico, Entregar, EnviarPresupuesto, NoRealizar, RechazarPresupuesto (+5 more)

### Community 99 - "FotoOrden"
Cohesion: 0.14
Nodes (12): FotoOrden, CreadoEn, CreadoPorUsuarioId, EliminadaEn, EliminadaPorUsuarioId, EstaEliminada, Id, LocalId (+4 more)

### Community 100 - "CurrentUser"
Cohesion: 0.09
Nodes (16): FirebaseClaims, HttpContextCurrentUserAccessor, UsuarioLocalClaims, CurrentUser, ObtenerUsuarioActualHandler, FakeAccessor, ObtenerUsuarioActualHandlerTests, PuntoIOS.Application.Features.Identidad.IdentificarUsuario (+8 more)

### Community 101 - "RecibirEquipoHandlerTests"
Cohesion: 0.11
Nodes (9): ICifradoDeDatos, RecibirEquipoCommand, DesbloqueoDto, EstadosDeReparacion, TiposDeDesbloqueo, TiposDeReparacion, CifradoDePrueba, RecibirEquipoHandlerTests (+1 more)

### Community 102 - "Proveedor.Registrar"
Cohesion: 0.24
Nodes (3): CrearProveedorCommand, CrearProveedorHandlerTests, ProveedorTests

### Community 104 - "equipos/[id]/page.tsx"
Cohesion: 0.21
Nodes (14): DatosParaMetadatos, datosParaMetadatos(), Detalle(), EquipoPage(), generateMetadata(), METADATOS_GENERICOS, VIDA_SIN_DATOS, obtenerCatalogo() (+6 more)

### Community 105 - "CelularDto"
Cohesion: 0.13
Nodes (9): ReordenarFotosRequest, CelularDto, CelularResumenDto, CostosCelularDto, FotoCelularDto, GastoReacondicionamientoDto, ImeiCelularDto, CelularesEndpointTests (+1 more)

### Community 106 - "backend"
Cohesion: 0.07
Nodes (34): defaults, name, runs-on, steps, timeout-minutes, concurrency, cancel-in-progress, group (+26 more)

### Community 108 - "AyudasPortal.CrearClienteAsync"
Cohesion: 0.11
Nodes (11): RecibirEquipoRequest, ResponderPresupuestoRequest, PortalDto, ConcurrenciaDeOrdenesEndpointTests, EliminarPresupuestoEndpointTests, AyudasPortal, PortalEndpointTests, PortalLimitesEndpointTests (+3 more)

### Community 109 - "DispositivoRepoEnMemoria"
Cohesion: 0.33
Nodes (4): DispositivoRepoEnMemoria, Dispositivos, Guardados, ListarOrdenesHandlerTests

### Community 110 - "Rol"
Cohesion: 0.07
Nodes (24): ConflictoDeConcurrenciaException, ConflictoDeNombreDeRolException, ActualizarRolCommand, CrearRolCommand, EliminarRolCommand, ListarRolesHandler, IRolRepositorio, Rol (+16 more)

### Community 113 - "ChecklistYFotosEndpointTests"
Cohesion: 0.38
Nodes (3): ChecklistRequest, FotoDto, ChecklistYFotosEndpointTests

### Community 114 - "Task"
Cohesion: 0.05
Nodes (15): FiltroDeCelulares, NotificacionesMarcadasDto, NotificacionesNoLeidasDto, INotificacionRepositorio, CelularRepositorio, NotificacionRepositorio, CelularRepoEnMemoria, Bloqueos (+7 more)

### Community 115 - "portal/api.test.ts"
Cohesion: 0.21
Nodes (14): avisoDePlazoDevolucion(), avisoDePlazoListo(), avisoDePlazoVencido(), convieneActualizarTrasResponder(), esCodigoInvalido(), esCodigoInvalidoAlResponder(), formatearFechaPlazo(), mensajeDeErrorDelPortal() (+6 more)

### Community 116 - "Theory"
Cohesion: 0.07
Nodes (12): PagedResult, TotalPages, PageRequest, Page, PageSize, Skip, EstadosDeCelular, PagedResultTests (+4 more)

### Community 118 - "OrdenReparacion.Recibir"
Cohesion: 0.14
Nodes (5): ChecklistIngreso, ItemChecklist, ItemsDeChecklist, ItemDePresupuesto, TiposDeItemPresupuesto

### Community 119 - "layout.tsx"
Cohesion: 0.25
Nodes (7): body, display, metadata, RootLayout(), viewport, AuthProvider(), boot()

### Community 120 - "PortalController.ResponderPresupuesto"
Cohesion: 0.31
Nodes (3): PortalController, ConsultarPortalCommand, ResponderPresupuestoPortalCommand

### Community 121 - "EliminarPresupuestoHandlerTests"
Cohesion: 0.31
Nodes (3): DestinatariosEnMemoria, Usuarios, EliminarPresupuestoHandlerTests

### Community 122 - "DispositivoHandlersTests"
Cohesion: 0.31
Nodes (4): ActualizarDispositivoCommand, CrearDispositivoCommand, ListarDispositivosHandler, DispositivoHandlersTests

### Community 123 - "ResponderPresupuestoPortalHandler.HandleAsync"
Cohesion: 0.11
Nodes (7): ArmadorDelPortal, ConsultarPortalHandler, ResponderPresupuestoPortalHandler, BitacoraEnMemoria, Rechazos, Respuestas, Validas

### Community 124 - "AuditoriaRepoEnMemoria"
Cohesion: 0.29
Nodes (5): ActualizarDatosTecnicosCommand, ClienteRepoEnMemoria, Clientes, Guardados, ActualizarDatosTecnicosHandlerTests

### Community 125 - "orden-detalle.test.tsx"
Cohesion: 0.19
Nodes (13): json(), me(), mocks, montoEnPantalla(), orden, PERMISOS_ESTADO, stubApi(), stubCambioDeEstado() (+5 more)

### Community 126 - "LimitesDelCatalogoPublico.PorIp"
Cohesion: 0.13
Nodes (8): CatalogoPublicoOptions, ConsultasPorMinutoPorIp, FotosPorMinutoPorIp, LimitesDelCatalogoPublico, ServiceCollectionExtensions, LimitesDeSesion, SesionOptions, ConsultasPorMinutoPorIp

### Community 129 - "PuntoIOS.Domain.Celulares"
Cohesion: 0.11
Nodes (17): ActualizarCelularRequest, CambiarEstadoCelularRequest, CrearCelularRequest, CatalogoPublicoErrores, ListarCatalogoPublicoHandler, ObtenerCelularPublicoHandler, PuntoIOS.Application.Features.CatalogoPublico.Puertos, PuntoIOS.Application.Features.Celulares.CrearCelular (+9 more)

### Community 130 - "ICurrentUserAccessor"
Cohesion: 0.19
Nodes (31): ActualizarCelularHandler, CambiarEstadoCelularHandler, HistorialCelularHandler, ObtenerCelularHandler, AgregarGastoHandler, CambiarCostoCompraHandler, EliminarGastoHandler, CrearCelularHandler (+23 more)

### Community 131 - "ControlDeIntentosTests"
Cohesion: 0.06
Nodes (27): PostgresReadyCheck, PortalOptions, ConsultasPorMinutoPorCodigo, ConsultasPorMinutoPorIp, IntentosInvalidosParaBloquear, DecisionDelControl, Permitir, IControlDeIntentosDelPortal (+19 more)

### Community 132 - "ICurrentUserAccessor"
Cohesion: 0.17
Nodes (17): ActualizarDatosTecnicosHandler, CambiarEstadoOrdenHandler, HistorialOrdenHandler, ListarOrdenesHandler, ListarTecnicosHandler, ObtenerOrdenHandler, CrearVersionPresupuestoHandler, EliminarPresupuestoHandler (+9 more)

### Community 133 - "package.json"
Cohesion: 0.05
Nodes (47): CORS, eslintConfig, dependencies, firebase@^13.2.0, next@16.4.5, react@19.3.0, react-dom@19.3.0, devDependencies (+39 more)

### Community 134 - "Usuario.Registrar"
Cohesion: 0.52
Nodes (3): EliminarUsuarioCommand, EliminarUsuarioHandler, EliminarUsuarioHandlerTests

### Community 135 - "Usar Punto iOS desde internet con el backend en la PC"
Cohesion: 0.33
Nodes (5): Cada vez que se quiera usar, Configuración que esto requiere, Dirección del backend, Problemas conocidos, Usar Punto iOS desde internet con el backend en la PC

### Community 141 - "Permiso"
Cohesion: 0.50
Nodes (3): Permiso, Codigo, Descripcion

### Community 142 - "CuentaClienteRepositorioEnMemoria"
Cohesion: 0.24
Nodes (6): CuentaClienteConfiguration, CuentaClienteRepositorioEnMemoria, Cuentas, FallaAlGuardar, Guardados, UidGanador

### Community 143 - "Encargo para OpenCode — S23.3 Portal del cliente (Fase 8b)"
Cohesion: 0.22
Nodes (8): Al terminar, Backend, Contexto que tenés que leer primero, Encargo para OpenCode — S23.3 Portal del cliente (Fase 8b), Frontend (portal del cliente), Qué construir, Reglas, Verificación (corré todo y anotá los resultados reales)

### Community 144 - "S23.3 — Reporte de ejecución: Portal del cliente (Fase 8b)"
Cohesion: 0.14
Nodes (13): Alcance implementado, Archivos cambiados, Backend, Backend, Campos nuevos del DTO público, Documentación / herramientas, Frontend, Frontend (+5 more)

### Community 145 - "catalogo-publico.test.tsx"
Cohesion: 0.27
Nodes (4): equipos, equipoDeEjemplo(), json(), FOTOS_SIN_DEMORA

### Community 146 - "PortalDtos.cs"
Cohesion: 0.31
Nodes (6): EquipoPortalDto, EstadosDePresupuestoPortal, ItemPresupuestoPortalDto, MotivosDeDevolucionDelPortal, PresupuestoPortalDto, ReparacionPortalDto

### Community 147 - "Theory"
Cohesion: 0.08
Nodes (9): AutorizacionTests, Endpoints, PostgresFixture, ConnectionString, EliminarVersionDePresupuestoTests, VersionDePresupuestoTests, ItemsInvalidos, ManoDeObraConDatosDeRepuesto (+1 more)

### Community 148 - "Usuario"
Cohesion: 0.15
Nodes (10): Usuario, Activo, CreadoEn, Email, FirebaseUid, Id, Nombre, Rol (+2 more)

### Community 150 - "DateTimeOffset"
Cohesion: 0.13
Nodes (3): OrdenesDeReparacion, CuentasDeCliente, PuntoIosDbContextModelSnapshot

### Community 152 - "GestionDeRoles"
Cohesion: 0.22
Nodes (7): GestionDeRoles, Estado de pruebas, Falta, Hecho, Problemas / decisiones que tomé / preguntas para Claude, Progreso OpenCode — Fase 8c, Fase 8c — Cuentas de cliente, roles y tienda (pedido del dueño, 2026-11-29)

### Community 154 - "CatalogosDeCelular.cs"
Cohesion: 0.40
Nodes (3): AccesoriosDeCelular, EstadosFisicos, MaquinaDeEstadosDeCelular

### Community 155 - "ObtenerSesionHandler.HandleAsync"
Cohesion: 0.28
Nodes (3): Cliente, Personal, SesionDto

### Community 159 - "FormatoDeImagen.Detectar"
Cohesion: 0.25
Nodes (3): FormatoDeImagen, PuntoIOS.Application.Common.Archivos, PuntoIOS.Infrastructure.Archivos

### Community 160 - "Desenlace"
Cohesion: 0.25
Nodes (8): Desenlace, Aplicada, FueraDeEsperandoAprobacion, OrdenInexistente, PresupuestoDesactualizado, PresupuestoYaRespondido, Repetida, SinPresupuestoVigente

### Community 161 - "CancellationToken"
Cohesion: 0.06
Nodes (14): RegistroHistorialDto, IAuditoriaRepositorio, ListarCuentasClienteHandler, ConflictoDeCuentaException, ICuentaClienteRepositorio, IUsuarioRepositorio, CuentaClienteRepositorio, SinPersonal (+6 more)

### Community 165 - "PortalSeguimiento"
Cohesion: 0.36
Nodes (5): decodificar(), metadata, Portal(), SeguimientoRoute(), PortalSeguimiento()

### Community 166 - "GrupoPermisosDto"
Cohesion: 0.60
Nodes (3): GrupoPermisosDto, ListarPermisosHandler, PermisoDto

### Community 167 - "RolPermiso"
Cohesion: 0.50
Nodes (3): RolPermiso, PermisoCodigo, RolId

## Knowledge Gaps
- **348 isolated node(s):** `Id`, `LocalId`, `Entidad`, `EntidadId`, `Accion` (+343 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 1021 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **45 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `CatalogoPublico()` connect `catalogo-publico.tsx` to `CatalogoPublicoEndpointTests`, `Usar Punto iOS desde internet con el backend en la PC`, `equipos/[id]/page.tsx`, `detalle-equipo-publico.tsx`, `app/page.tsx`, `catalogo-publico.test.tsx`, `equipo.ts`, `login-form.tsx`?**
  _High betweenness centrality (0.152) - this node is a cross-community bridge._
- **What connects `Id`, `LocalId`, `Entidad` to the rest of the system?**
  _348 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `Punto iOS — Software Design Document (SDD)` be split into smaller, more focused modules?**
  _Cohesion score 0.09523809523809523 - nodes in this community are weakly interconnected._
- **Why does `Fase 8 — Celulares y catálogo` connect `CatalogoPublicoEndpointTests` to `PuntoIosDbContext`, `3. Fases`, `MigrationBuilder`, `catalogo-publico.tsx`?**
  _High betweenness centrality (0.133) - this node is a cross-community bridge._
- **Should `PuntoIOS.ArchitectureTests.csproj` be split into smaller, more focused modules?**
  _Cohesion score 0.06387921022067364 - nodes in this community are weakly interconnected._
- **Why does `Backend` connect `login-form.tsx` to `IdentificarUsuarioHandler.HandleAsync`, `CuentaCliente`, `catalogo-publico.tsx`, `DateTimeOffset`, `react`?**
  _High betweenness centrality (0.105) - this node is a cross-community bridge._
- **Should `3. Fases` be split into smaller, more focused modules?**
  _Cohesion score 0.07977207977207977 - nodes in this community are weakly interconnected._