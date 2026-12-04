# Graph Report - Punto iOS  (2026-12-03)

## Corpus Check
- 540 files · ~299,610 words
- Verdict: corpus is large enough that graph structure adds value.
- Unclassified: 12 file(s) not represented in the graph (top: (none) 5, .css 4, .example 1)

## Summary
- 5183 nodes · 19199 edges · 177 communities (124 shown, 53 thin omitted)
- Extraction: 91% EXTRACTED · 9% INFERRED · 0% AMBIGUOUS · INFERRED: 1718 edges (avg confidence: 0.85)
- Token cost: 0 input · 0 output

## Graph Freshness
- Built from commit: `25590bb7`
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
- Program.cs
- seguimiento-cliente.tsx
- VersionDePresupuesto
- usuarios-page.tsx
- Task
- BitacoraDelPortalConLogger
- microsoft_entityframeworkcore
- RecibirEquipoRequest
- api/client.ts
- CuentaCliente.Crear
- cuenta/api.ts
- List
- ResponderPresupuestoHandlerTests
- puntoios_application_common_results
- VincularReparacionesHandler
- reparaciones/api.ts
- GastoReacondicionamiento
- ConsultarPortalHandlerTests
- MiCuentaController
- Fact
- Resultado
- NotificacionRepoEnMemoria
- OrdenReparacion
- Cliente
- microsoft_aspnetcore_mvc
- Error
- PagedResult
- JsonElement
- LayerDependencyTests
- PuntoIOS.Domain.Reparaciones
- EmailValidator.cs
- PuntoIOS.Domain.Cuentas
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
- CuentasClienteEndpointTests.Pasar_a_personal_crea_el_usuario_vinculado_la_cuenta_se_conserva_y_se_audita
- HttpClient
- ServiceCollectionExtensions.AddCasosDeUso
- FirebaseClaims.Leer
- useAuth
- DateTimeOffset
- CrearVersionPresupuestoHandlerTests
- CatalogoPublicoEndpointTests
- IdentificarUsuarioHandlerTests
- PostgresFixture
- MiCuentaHandlersTests
- seguimiento/page.tsx
- UsuarioFijo
- celulares-page.test.tsx
- RegistroAuditoria
- EntregarOrdenHandlerTests
- PagedResult
- Proveedor
- LocalFijo
- Session state (auto-saved — last known reality)
- DotEnv
- VincularReparacionesHandler.HandleAsync
- Usuario
- catalogo-publico.tsx
- DependencyInjection.AddInfrastructure
- ProblemaConReintento
- DateTimeOffset
- notificaciones-page.tsx
- EncabezadosDelPortalAttribute
- NotificadorDeReparaciones
- FotoCelular
- CuentaClienteRepositorio.GuardarCambiosAsync
- RolRepositorioEnMemoria
- MaquinaDeEstadosTests
- FotoOrden
- ChecklistYFotosTests
- UsuariosController.cs
- MotivoDeDescarteWeb
- VersionDePresupuestoTests
- EliminarUsuarioHandlerTests
- CelularDto
- backend
- Theory
- AyudasPortal.CrearClienteAsync
- GrupoPermisosDto
- Rol
- NotificadorDeReparacionesTests
- CelularEnVenta
- MiCuentaEndpointTests
- Notificacion
- SolicitarReparacionWebHandler.HandleAsync
- IAlmacenDeArchivos.cs
- EntregarOrdenEndpointTests
- S23.4/S23.5 — Reporte de ejecución: Pedido web y plazo vencido (Fase 8b)
- PerfilDeCuentaClienteTests
- ILocalActual
- CostosCelularesEndpointTests
- PageRequest
- DatosTecnicosEndpointTests.OrdenAsync
- Dispositivo.Registrar
- orden-detalle.test.tsx
- LimitesDelCatalogoPublico.PorIp
- CrearClienteHandlerTests
- PuntoIOS.Domain.Celulares
- ICurrentUserAccessor
- ControlDeIntentosTests
- ProveedorDto
- package.json
- EliminarPresupuestoHandlerTests
- Usar Punto iOS desde internet con el backend en la PC
- ActualizarClienteHandlerTests
- DispositivoRepoEnMemoria
- VigilanteDePlazosDeRetiro
- ActualizarDatosTecnicosHandlerTests
- IdentificarUsuarioHandler.HandleAsync
- Permiso
- CuentaCliente
- Encargo para OpenCode — S23.3 Portal del cliente (Fase 8b)
- S23.3 — Reporte de ejecución: Portal del cliente (Fase 8b)
- EstadosDeReparacion
- IDirectorioDeUsuarios.ListarActivosConPermisoAsync
- cliente-detalle.test.tsx
- Usuario.Registrar
- clientes-page.test.tsx
- ObtenerSesionHandler.HandleAsync
- TipoError
- IReadOnlyDictionary
- EstadosDeCelular
- login-form.tsx
- CurrentUser
- CancellationToken
- RolPermiso
- DependencyInjection.cs
- ResponderPresupuestoPortalHandler.HandleAsync
- ListarOrdenesHandlerTests

## God Nodes (most connected - your core abstractions)
1. `OrdenReparacion` - 114 edges
2. `OrdenReparacionDto` - 97 edges
3. `CambioDeCampo` - 74 edges
4. `OrdenDetalle()` - 73 edges
5. `PuntoIOS.Domain.Auditoria` - 71 edges
6. `PuntoIosDbContext` - 67 edges
7. `CuentaCliente` - 66 edges
8. `CelularEnVenta` - 65 edges
9. `useAuth()` - 63 edges
10. `PuntoIOS.Infrastructure.Persistence` - 62 edges

## Surprising Connections (you probably didn't know these)
- `Decisiones` --references--> `IAlmacenDeArchivos`  [INFERRED]
  docs/planes/S23.8-perfil-del-cliente.md → backend/src/PuntoIOS.Application/Common/Archivos/IAlmacenDeArchivos.cs
- `Contexto que tenés que leer primero` --references--> `ResponderPresupuestoPortalHandler`  [INFERRED]
  docs/planes/S23.3-portal-del-cliente.md → backend/src/PuntoIOS.Application/Features/Portal/ResponderPresupuesto/ResponderPresupuestoPortalHandler.cs
- `Decisiones y desvíos` --references--> `ApiError`  [INFERRED]
  docs/planes/S23.4-S23.5-reporte.md → frontend/src/lib/api/client.ts
- `S23.5 — Plazo de retiro vencido` --references--> `VigilanteDePlazosDeRetiro`  [INFERRED]
  docs/planes/S23.4-S23.5-reporte.md → backend/src/PuntoIOS.Api/Plazos/VigilanteDePlazosDeRetiro.cs
- `Problemas conocidos` --references--> `CatalogoPublico()`  [INFERRED]
  docs/USO-REMOTO.md → frontend/src/features/catalogo/catalogo-publico.tsx

## Import Cycles
- None detected.

## Communities (177 total, 53 thin omitted)

### Community 0 - "Punto iOS — Software Design Document (SDD)"
Cohesion: 0.10
Nodes (20): 10. Notificaciones internas, 11. PWA y offline, 12. API, 13. Seguridad y auditoría, 14. Pruebas, 15. Diseño visual, 16. Observabilidad, 17. Definition of Done por slice (+12 more)

### Community 1 - "PuntoIOS.ArchitectureTests.csproj"
Cohesion: 0.06
Nodes (34): net10.0, Microsoft.EntityFrameworkCore.Design (10.0.14), net10.0, Microsoft.NET.Sdk, net10.0, Microsoft.NET.Sdk, net10.0, Microsoft.EntityFrameworkCore.Design (10.0.14) (+26 more)

### Community 2 - "3. Fases"
Cohesion: 0.09
Nodes (19): CobroYGarantiaDeEntrega, 1. Ciclo de cada slice, 2. Hitos de uso real, 3. Fases, 4. Flujos E2E mínimos (Playwright), 5. Definition of Done, 6. Estrategia Git, Fase 10 — Accesorios, repuestos e inventario (+11 more)

### Community 4 - "apiGet"
Cohesion: 0.07
Nodes (45): buscarProveedores(), crearProveedor(), esProveedor(), limpiarNombreDeProveedor(), normalizarNombreDeProveedor(), Proveedor, ESPERA_SUGERENCIAS_MS, mensajeDeErrorAlAgregar() (+37 more)

### Community 5 - "Dispositivo.Registrar"
Cohesion: 0.12
Nodes (14): Dispositivo, Almacenamiento, ClienteId, Color, CreadoEn, CreadoPorUsuarioId, Id, ImeiSerie (+6 more)

### Community 6 - "use-remote-checks.ts"
Cohesion: 0.16
Nodes (14): EstadoPage(), metadata, REMOTE_CHECKS, RemoteCheckId, Row, RowState, StatusBoard(), subscribeToConnection() (+6 more)

### Community 7 - "portal-seguimiento.tsx"
Cohesion: 0.05
Nodes (73): Desvíos del plan, decodificar(), metadata, Portal(), SeguimientoRoute(), AVISO_RECHAZO_30_DIAS, avisoDePlazoDevolucion(), avisoDePlazoListo() (+65 more)

### Community 8 - "Instrucciones para Codex / Claude Code — Punto iOS"
Cohesion: 0.50
Nodes (3): Instrucciones para Codex / Claude Code — Punto iOS, Primer encargo, Reglas de trabajo

### Community 9 - "Punto iOS"
Cohesion: 0.25
Nodes (7): Cómo ejecutar, Documentación, Estado, Estructura, Pruebas, Punto iOS, Requisitos

### Community 10 - "ResponderPresupuestoPortalHandlerTests"
Cohesion: 0.11
Nodes (6): ChecklistIngreso, ItemChecklist, ItemsDeChecklist, ItemDePresupuesto, TiposDeItemPresupuesto, ResponderPresupuestoPortalHandlerTests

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
Nodes (89): ACCESORIOS, actualizarCelular(), agregarGastoDeCelular(), cambiarCostoDeCompra(), cambiarEstadoDeCelular(), Celular, CelularDuplicado, CelularResumen (+81 more)

### Community 16 - "PuntoIosDbContext"
Cohesion: 0.08
Nodes (20): DesignTimeDbContextFactory, PuntoIosDbContext, Auditoria, CelularesEnVenta, Clientes, CuentasCliente, Dispositivos, FotosCelular (+12 more)

### Community 19 - "ServiceCollectionExtensions.cs"
Cohesion: 0.04
Nodes (15): RespuestaPresupuestoCuentaRequest, VincularRequest, NoRealizarRequest, TerminarRequest, PuntoIOS.Application.Features.MiCuenta.ConsultarMisReparaciones, PuntoIOS.Application.Features.MiCuenta.ListarProvincias, PuntoIOS.Application.Features.Reparaciones.ConsultarOrdenes, PuntoIOS.Application.Features.MiCuenta.ObtenerPerfil (+7 more)

### Community 20 - "Program.cs"
Cohesion: 0.06
Nodes (8): ErroresDeProveedores, PuntoIOS.Application.Features.Proveedores.BuscarProveedores, PuntoIOS.Application.Features.Proveedores.Puertos, PuntoIOS.Application.Features.Proveedores.CrearProveedor, PuntoIOS.UnitTests.Proveedores, PuntoIOS.Application.Features.Proveedores, PuntoIOS.Domain.Proveedores, PuntoIOS.Api.Extensions

### Community 22 - "seguimiento-cliente.tsx"
Cohesion: 0.19
Nodes (19): formatoFecha, Props, SeguimientoCliente(), conToken(), enviarPorWhatsapp(), generar(), ver(), ana (+11 more)

### Community 23 - "VersionDePresupuesto"
Cohesion: 0.07
Nodes (20): VersionDePresupuesto, CreadoEn, CreadoPorUsuarioId, EliminadaEn, EliminadaPorUsuarioId, EnviadaEn, EnviadaPorUsuarioId, EstaEliminada (+12 more)

### Community 24 - "usuarios-page.tsx"
Cohesion: 0.09
Nodes (31): UsuariosRoute(), actualizarUsuario(), CambioUsuario, crearUsuario(), CuentaCliente, eliminarUsuario(), listarCuentasCliente(), listarRoles() (+23 more)

### Community 25 - "Task"
Cohesion: 0.04
Nodes (19): CelularPublicado, ActualizarRolCommand, IDestinatariosDeNotificaciones, ListarFotosHandler, ListarVersionesPresupuestoHandler, IOrdenReparacionRepositorio, RecibirEquipoCommand, CatalogoPublicoRepositorio (+11 more)

### Community 26 - "BitacoraDelPortalConLogger"
Cohesion: 0.10
Nodes (15): BitacoraDelPortalConLogger, IBitacoraDelPortal, MotivoDeRechazoDeRespuesta, Bloqueado, CodigoConFormatoInvalido, CodigoInexistente, Cupo, FueraDeEsperandoAprobacion (+7 more)

### Community 29 - "api/client.ts"
Cohesion: 0.08
Nodes (35): Coincidencia, crearCliente(), DatosCliente, EquipoNuevo, NuevoCliente, RegistroHistorial, TAMANO_PAGINA, Aviso (+27 more)

### Community 31 - "cuenta/api.ts"
Cohesion: 0.04
Nodes (86): API (todas con política `sesion-valida`, prefijo `/api/v1/mi-cuenta`), Decisiones, Diseño de `/mi-cuenta` (frontend), Modelo (Domain `CuentaCliente`, columnas nuevas, todas nullable), S23.8 — Perfil del cliente (contrato y diseño), metadata, MiCuentaPage(), CAMPO_POR_CODIGO (+78 more)

### Community 32 - "List"
Cohesion: 0.20
Nodes (9): CrearVersionPresupuestoRequest, ItemPresupuestoRequest, ResponderPresupuestoRequest, ItemPresupuestoDto, OrdenReparacionDto, VersionDePresupuestoDto, PresupuestoEndpointTests, AyudasProveedores (+1 more)

### Community 34 - "puntoios_application_common_results"
Cohesion: 0.08
Nodes (26): HistorialDeAuditoria, PuntoIOS.Application.Features.Reparaciones.ListarVersionesPresupuesto, PuntoIOS.Application.Features.Reparaciones.Puertos, PuntoIOS.Application.Features.Portal.ResponderPresupuesto, PuntoIOS.Application.Features.Clientes.ActualizarCliente, PuntoIOS.Application.Features.Dispositivos.HistorialDispositivo, PuntoIOS.Application.Features.Reparaciones.VerDesbloqueo, PuntoIOS.Application.Features.Celulares.Puertos (+18 more)

### Community 35 - "VincularReparacionesHandler"
Cohesion: 0.14
Nodes (6): VincularReparacionesHandler, ConsultarPortalHandler, BitacoraEnMemoria, Rechazos, Respuestas, Validas

### Community 36 - "reparaciones/api.ts"
Cohesion: 0.03
Nodes (129): actualizarDatosTecnicos(), AVISO_FECHA_ESTIMADA, CALIDADES_SUGERIDAS, cancelarOrden(), Checklist, CHECKLIST_CATALOGO, crearVersionPresupuesto(), DatosTecnicos (+121 more)

### Community 37 - "GastoReacondicionamiento"
Cohesion: 0.10
Nodes (10): GastoReacondicionamiento, CelularId, Concepto, CreadoEn, CreadoPorUsuarioId, Id, LocalId, Monto (+2 more)

### Community 39 - "MiCuentaController"
Cohesion: 0.07
Nodes (11): MiCuentaController, ArchivoDeFotoCelular, CuentaDelCliente, ArchivoDeFotoDePerfil, ReglasDeFotoDePerfil, ObtenerPerfilHandler, PerfilDto, ResponderPresupuestoDesdeCuentaCommand (+3 more)

### Community 40 - "Fact"
Cohesion: 0.06
Nodes (9): UsuarioActualDto, HealthEndpointTests, MeEndpointTests, SesionDtoPruebas, SesionEndpointTests, CatalogoPublicoTests, ObtenerSesionHandlerTests, NotificacionTests (+1 more)

### Community 41 - "Resultado"
Cohesion: 0.08
Nodes (12): ActualizarClienteCommand, ClienteResumenDto, ClienteValidacion, CodigoSeguimientoDto, DispositivoDto, ImeiDto, DispositivoValidacion, ListarDispositivosHandler (+4 more)

### Community 42 - "NotificacionRepoEnMemoria"
Cohesion: 0.10
Nodes (12): ContarNotificacionesNoLeidasHandler, ListarNotificacionesHandler, MarcarTodasLeidasHandler, NotificacionDto, NotificacionesMarcadasDto, NotificacionesNoLeidasDto, INotificacionRepositorio, NotificacionRepositorio (+4 more)

### Community 43 - "OrdenReparacion"
Cohesion: 0.05
Nodes (39): OrdenReparacion, ChecklistItems, ClienteId, ComponentesAfectados, CreadoEn, CreadoPorUsuarioId, DesbloqueoCifrado, DesbloqueoTipo (+31 more)

### Community 44 - "Cliente"
Cohesion: 0.11
Nodes (16): Cliente, Apellido, CodigoSeguimientoCifrado, CodigoSeguimientoGeneradoEn, CodigoSeguimientoHuella, CreadoEn, CreadoPorUsuarioId, Direccion (+8 more)

### Community 45 - "microsoft_aspnetcore_mvc"
Cohesion: 0.05
Nodes (20): SolicitarReparacionRequest, ConsultaPortalRequest, RespuestaPresupuestoPortalRequest, CifradoConDataProtection, Politicas, HoraDeLectura, PuntoIOS.Api.Plazos, PuntoIOS.Api.CatalogoPublico (+12 more)

### Community 46 - "Error"
Cohesion: 0.08
Nodes (12): CelularDto, CostosCelularDto, FichaDeCelular, GastoReacondicionamientoDto, CelularValidacion, DatosCelularPedido, CelularRepoEnMemoria, Bloqueos (+4 more)

### Community 47 - "PagedResult"
Cohesion: 0.08
Nodes (14): ActualizarClienteRequest, CrearClienteRequest, EquipoNuevoRequest, ActualizarDispositivoRequest, CrearDispositivoRequest, ActualizarRolRequest, ActualizarUsuarioRequest, RegistrarUsuarioRequest (+6 more)

### Community 48 - "JsonElement"
Cohesion: 0.17
Nodes (5): ChecklistRequest, FotoDto, ChecklistYFotosEndpointTests, PedidosWebEndpointTests, Solicitud

### Community 50 - "PuntoIOS.Domain.Reparaciones"
Cohesion: 0.07
Nodes (23): EstadosDePresupuestoPortal, MotivosDeDevolucionDelPortal, NotificarPlazosVencidosHandler, Notificadores, PuntoIOS.Application.Features.Reparaciones.CrearVersionPresupuesto, PuntoIOS.UnitTests.Clientes, PuntoIOS.Application.Features.Reparaciones.ResponderPresupuesto, PuntoIOS.Application.Features.Portal.ConsultarPortal (+15 more)

### Community 52 - "PuntoIOS.Domain.Cuentas"
Cohesion: 0.09
Nodes (9): OpcionesOrden, OrdenCuentasCliente, CamposDelPerfil, PuntoIOS.Application.Features.Identidad.ObtenerSesion, PuntoIOS.Infrastructure.Persistence.Configurations, PuntoIOS.Application.Features.MiCuenta, PuntoIOS.Domain.Cuentas, PuntoIOS.UnitTests.Identidad (+1 more)

### Community 53 - "PortalEndpointTests.cs"
Cohesion: 0.11
Nodes (9): ListarUsuariosHandler, RolesDeSistema, PuntoIOS.Infrastructure.Persistence, PuntoIOS.Api.Controllers, PuntoIOS.IntegrationTests, PuntoIOS.Application.Features.Identidad, PuntoIOS.Application.Features.Identidad.ListarUsuarios, PuntoIOS.Domain.Identidad (+1 more)

### Community 54 - "equipo.ts"
Cohesion: 0.09
Nodes (51): DatosParaMetadatos, datosParaMetadatos(), generateMetadata(), METADATOS_GENERICOS, VIDA_SIN_DATOS, EquipoPublico, obtenerCatalogo(), obtenerEquipo() (+43 more)

### Community 55 - "IClassFixture"
Cohesion: 0.12
Nodes (9): ProvinciaDelCatalogo, Provincias, Catalogo, MigracionCuentasDeClienteTests, MigracionFlujoSimplificadoTests, MigracionGestionDeRolesTests, MigracionPedidosWebYPlazoVencidoTests, SeguimientoClienteEndpointTests (+1 more)

### Community 56 - "vitest"
Cohesion: 0.06
Nodes (25): mocks, mocks, mocks, mocks, mocks, equipos, equipoDeEjemplo(), json() (+17 more)

### Community 57 - "solicitar-reparacion-form.tsx"
Cohesion: 0.09
Nodes (23): Detalle(), EquipoPage(), CatalogoPage(), metadata, metadata, RepararPage(), EncabezadoPublico(), mocks (+15 more)

### Community 58 - "Guid"
Cohesion: 0.07
Nodes (12): DispositivosController, MeController, NotificacionesController, PortalController, ProveedoresController, ReparacionesController, TipoReparacionDto, RolesController (+4 more)

### Community 59 - "usuarios-page.test.tsx"
Cohesion: 0.14
Nodes (13): cuentaAna, cuentaBeto, dueno, exEmpleado, GESTION, Handler, json(), me() (+5 more)

### Community 60 - "EntityTypeBuilder"
Cohesion: 0.12
Nodes (13): CelularEnVentaConfiguration, FotoCelularConfiguration, GastoReacondicionamientoConfiguration, ClienteConfiguration, DispositivoConfiguration, LocalConfiguration, PermisoConfiguration, RolPermisoConfiguration (+5 more)

### Community 61 - "RequirePersonal"
Cohesion: 0.04
Nodes (57): UsuarioLocalClaims, Desvíos y decisiones tomadas, Etapa A — S23.6 Separar clientes y personal, Etapa B — S23.7 Gestión de roles y permisos, Fase 8c — Reporte de ejecución A (S23.6) + B (S23.7), Preguntas abiertas para Claude, Pruebas ejecutadas (resultados reales), Qué se hizo (+49 more)

### Community 62 - "CambioDeCampo"
Cohesion: 0.32
Nodes (3): CambiarEstadoOrdenCommand, CambioDeCampo, CambiarEstadoOrdenHandlerTests

### Community 63 - "CuentasClienteEndpointTests.Pasar_a_personal_crea_el_usuario_vinculado_la_cuenta_se_conserva_y_se_audita"
Cohesion: 0.36
Nodes (3): CrearUsuarioDesdeCuentaRequest, CuentaClienteDto, CuentasClienteEndpointTests

### Community 64 - "HttpClient"
Cohesion: 0.13
Nodes (4): AccionesDeEstadoEndpointTests, AyudasOrdenes, NotificacionesEndpointTests, Personal

### Community 66 - "FirebaseClaims.Leer"
Cohesion: 0.14
Nodes (4): FirebaseClaims, HttpContextCurrentUserAccessor, PuntoIOS.Application.Features.Identidad.IdentificarUsuario, PuntoIOS.Api.Authentication

### Community 67 - "useAuth"
Cohesion: 0.04
Nodes (76): nextConfig, CelularesRoute(), body, display, metadata, RootLayout(), viewport, PanelPage() (+68 more)

### Community 68 - "DateTimeOffset"
Cohesion: 0.05
Nodes (25): ReparacionPortalDto, DispositivosDeClientes, OrdenesDeReparacion, ChecklistYFotosDeOrdenes, PermisoCambiarEstado, DatosTecnicosDeOrden, VersionesPresupuesto, RespuestaPresupuesto (+17 more)

### Community 69 - "CrearVersionPresupuestoHandlerTests"
Cohesion: 0.35
Nodes (3): CrearVersionPresupuestoCommand, ItemPresupuestoInput, CrearVersionPresupuestoHandlerTests

### Community 70 - "CatalogoPublicoEndpointTests"
Cohesion: 0.21
Nodes (3): CelularPublicoDto, EstadoFisicoPublicoDto, CatalogoPublicoEndpointTests

### Community 73 - "MiCuentaHandlersTests"
Cohesion: 0.14
Nodes (5): ActualizarPerfilCommand, ObtenerFotoDePerfilHandler, ListarProvinciasHandler, ProvinciaDto, MiCuentaHandlersTests

### Community 74 - "seguimiento/page.tsx"
Cohesion: 0.36
Nodes (4): metadata, SeguimientoIngresarPage(), IngresarCodigo(), mocks

### Community 75 - "UsuarioFijo"
Cohesion: 0.11
Nodes (12): ActualizarCelularCommand, CambiarEstadoCelularCommand, ListarCelularesHandler, AgregarGastoCommand, CambiarCostoCompraCommand, CrearCelularCommand, CelularesHandlersTests, CostosCelularHandlersTests (+4 more)

### Community 76 - "celulares-page.test.tsx"
Cohesion: 0.25
Nodes (3): Handler, iphone, mocks

### Community 77 - "RegistroAuditoria"
Cohesion: 0.12
Nodes (13): AccionesAuditadas, EntidadesAuditadas, RegistroAuditoria, Accion, Cambios, Entidad, EntidadId, Fecha (+5 more)

### Community 79 - "PagedResult"
Cohesion: 0.10
Nodes (7): RegistroHistorialDto, IAuditoriaRepositorio, FiltroDeCelulares, ListarCuentasClienteHandler, CelularRepositorio, CuentaClienteRepositorio, SinPersonal

### Community 80 - "Proveedor"
Cohesion: 0.09
Nodes (17): BuscarProveedoresHandler, CrearProveedorCommand, IProveedorRepositorio, Proveedor, CreadoEn, CreadoPorUsuarioId, Id, LocalId (+9 more)

### Community 81 - "LocalFijo"
Cohesion: 0.11
Nodes (15): ActualizarDispositivoCommand, CrearDispositivoCommand, DispositivoHandlersTests, AuditoriaRepoEnMemoria, Registros, DirectorioFijo, LocalFijo, LocalId (+7 more)

### Community 82 - "Session state (auto-saved — last known reality)"
Cohesion: 0.40
Nodes (4): Recent commits, Resume, Session state (auto-saved — last known reality), Uncommitted changes

### Community 84 - "VincularReparacionesHandler.HandleAsync"
Cohesion: 0.12
Nodes (6): VincularReparacionesCommand, ConsultarPortalCommand, IControlDeIntentosDelPortal, CodigoSeguimiento, CodigoSeguimientoTests, SeguimientoClienteHandlersTests

### Community 85 - "Usuario"
Cohesion: 0.12
Nodes (11): Usuario, Activo, CreadoEn, Email, FirebaseUid, Id, Nombre, Rol (+3 more)

### Community 86 - "catalogo-publico.tsx"
Cohesion: 0.18
Nodes (19): BarraDeFiltros(), CatalogoPublico(), CatalogoVacio(), Estado, nombreDelEquipo(), textoDeCantidad(), capacidadEnGb(), compararTexto() (+11 more)

### Community 88 - "DependencyInjection.AddInfrastructure"
Cohesion: 0.08
Nodes (14): IAlmacenDeArchivos, ObtenerSesionHandler, ICuentaClienteRepositorio, ActualizarPerfilHandler, ConsultarMisReparacionesHandler, DesvincularReparacionesHandler, CambiarFotoDePerfilHandler, QuitarFotoDePerfilHandler (+6 more)

### Community 91 - "DateTimeOffset"
Cohesion: 0.06
Nodes (21): SolicitudWebDto, PlazoDeRetiro, SolicitudWeb, Apellido, CreadaEn, Marca, Modelo, Nombre (+13 more)

### Community 92 - "notificaciones-page.tsx"
Cohesion: 0.06
Nodes (52): contarNoLeidas(), enlaceSeguro(), formatearHoraRelativa(), listarNotificaciones(), marcarLeida(), marcarTodasLeidas(), MESES, Notificacion (+44 more)

### Community 95 - "FotoCelular"
Cohesion: 0.10
Nodes (13): FotoCelular, CelularId, CreadoEn, CreadoPorUsuarioId, EliminadaEn, EliminadaPorUsuarioId, EstaEliminada, Id (+5 more)

### Community 96 - "CuentaClienteRepositorio.GuardarCambiosAsync"
Cohesion: 0.31
Nodes (4): ConflictoDeClienteVinculadoException, ConflictoDeConcurrenciaException, ConflictoDeNombreDeRolException, ConflictoDeCuentaException

### Community 97 - "RolRepositorioEnMemoria"
Cohesion: 0.13
Nodes (9): RolConfiguration, Roles, RolRepositorioEnMemoria, CantidadesDeUsuarios, FallaPorConcurrencia, FallaPorNombreDuplicado, Guardados, Roles (+1 more)

### Community 98 - "MaquinaDeEstadosTests"
Cohesion: 0.08
Nodes (13): AccionDeEstado, AprobarPresupuesto, Cancelar, EmpezarDiagnostico, Entregar, EnviarPresupuesto, NoRealizar, RechazarPresupuesto (+5 more)

### Community 99 - "FotoOrden"
Cohesion: 0.14
Nodes (12): FotoOrden, CreadoEn, CreadoPorUsuarioId, EliminadaEn, EliminadaPorUsuarioId, EstaEliminada, Id, LocalId (+4 more)

### Community 101 - "UsuariosController.cs"
Cohesion: 0.09
Nodes (10): ValidadorDeRol, PuntoIOS.Application.Common.Results, PuntoIOS.Application.Features.Identidad.ListarCuentasCliente, PuntoIOS.Application.Features.Clientes.Puertos, PuntoIOS.Application.Features.Clientes.BuscarClientes, PuntoIOS.Application.Features.Identidad.ActualizarUsuario, PuntoIOS.Application.Features.Identidad.RegistrarUsuario, PuntoIOS.Application.Features.Identidad.CrearUsuarioDesdeCuenta (+2 more)

### Community 102 - "MotivoDeDescarteWeb"
Cohesion: 0.23
Nodes (7): BitacoraDePedidosWebConLogger, IBitacoraDePedidosWeb, MotivoDeDescarteWeb, MuyRapido, SitioWeb, BitacoraEnMemoria, Descartados

### Community 103 - "VersionDePresupuestoTests"
Cohesion: 0.14
Nodes (6): AutorizacionTests, Endpoints, VersionDePresupuestoTests, ItemsInvalidos, ManoDeObraConDatosDeRepuesto, RepuestosInvalidos

### Community 105 - "CelularDto"
Cohesion: 0.24
Nodes (5): ReordenarFotosRequest, CelularResumenDto, FotoCelularDto, ImeiCelularDto, CelularesEndpointTests

### Community 106 - "backend"
Cohesion: 0.07
Nodes (34): defaults, name, runs-on, steps, timeout-minutes, concurrency, cancel-in-progress, group (+26 more)

### Community 108 - "AyudasPortal.CrearClienteAsync"
Cohesion: 0.11
Nodes (11): EntregarOrdenRequest, RecibirEquipoRequest, PortalDto, ConcurrenciaDeOrdenesEndpointTests, EliminarPresupuestoEndpointTests, AyudasPortal, PortalEndpointTests, PortalLimitesEndpointTests (+3 more)

### Community 109 - "GrupoPermisosDto"
Cohesion: 0.60
Nodes (3): GrupoPermisosDto, ListarPermisosHandler, PermisoDto

### Community 110 - "Rol"
Cohesion: 0.17
Nodes (9): Rol, Descripcion, EsAdministrador, EsDeSistema, Id, Nombre, NombreNormalizado, Permisos (+1 more)

### Community 112 - "CelularEnVenta"
Cohesion: 0.06
Nodes (24): CelularDuplicadoDto, CelularEnVenta, Accesorios, AdmiteCambiosDeCostos, Almacenamiento, Color, CostoCompra, CreadoEn (+16 more)

### Community 113 - "MiCuentaEndpointTests"
Cohesion: 0.17
Nodes (5): PerfilRequest, Program, MiCuentaEndpointTests, TestApi, Servicios

### Community 114 - "Notificacion"
Cohesion: 0.13
Nodes (12): Notificacion, CreadaEn, Enlace, EntidadId, Id, LeidaEn, LocalId, Texto (+4 more)

### Community 115 - "SolicitarReparacionWebHandler.HandleAsync"
Cohesion: 0.12
Nodes (7): PedidosWebController, BuscarClientesHandler, ObtenerClienteHandler, IClienteRepositorio, PedidoWebDto, SolicitarReparacionWebCommand, ClienteRepositorio

### Community 116 - "IAlmacenDeArchivos.cs"
Cohesion: 0.40
Nodes (3): FormatoDeImagen, PuntoIOS.Application.Common.Archivos, PuntoIOS.Infrastructure.Archivos

### Community 118 - "S23.4/S23.5 — Reporte de ejecución: Pedido web y plazo vencido (Fase 8b)"
Cohesion: 0.20
Nodes (9): Alcance implementado, Archivos principales, Decisiones y desvíos, Preguntas abiertas, Pruebas ejecutadas (resultados reales), Resultado, S23.4/S23.5 — Reporte de ejecución: Pedido web y plazo vencido (Fase 8b), S23.4 — Solicitud de reparación desde la web (+1 more)

### Community 120 - "ILocalActual"
Cohesion: 0.17
Nodes (10): ILocalActual, LocalId, Local, Id, Nombre, LocalesDeSistema, LocalUnico, LocalId (+2 more)

### Community 121 - "CostosCelularesEndpointTests"
Cohesion: 0.24
Nodes (5): AgregarGastoRequest, CambiarCostoCompraRequest, CambiarEstadoCelularRequest, CrearCelularRequest, CostosCelularesEndpointTests

### Community 122 - "PageRequest"
Cohesion: 0.14
Nodes (10): PagedResult, TotalPages, PageRequest, Page, PageSize, Skip, PagedResultTests, PageRequestTests (+2 more)

### Community 124 - "Dispositivo.Registrar"
Cohesion: 0.20
Nodes (4): DesbloqueoDto, CifradoDePrueba, RecibirEquipoHandlerTests, Invalidos

### Community 125 - "orden-detalle.test.tsx"
Cohesion: 0.19
Nodes (13): json(), me(), mocks, montoEnPantalla(), orden, PERMISOS_ESTADO, stubApi(), stubCambioDeEstado() (+5 more)

### Community 126 - "LimitesDelCatalogoPublico.PorIp"
Cohesion: 0.07
Nodes (19): CatalogoPublicoOptions, ConsultasPorMinutoPorIp, FotosPorMinutoPorIp, LimitesDelCatalogoPublico, ServiceCollectionExtensions, LimitesDeMiCuenta, MiCuentaOptions, EscriturasPorMinutoPorIp (+11 more)

### Community 129 - "PuntoIOS.Domain.Celulares"
Cohesion: 0.12
Nodes (18): CatalogoPublicoController, ActualizarCelularRequest, CatalogoPublicoErrores, ListarCatalogoPublicoHandler, ObtenerCelularPublicoHandler, ObtenerFotoPublicaHandler, ICatalogoPublicoRepositorio, PuntoIOS.Application.Features.CatalogoPublico.Puertos (+10 more)

### Community 130 - "ICurrentUserAccessor"
Cohesion: 0.14
Nodes (44): CelularesController, ICifradoDeDatos, ActualizarCelularHandler, CambiarEstadoCelularHandler, HistorialCelularHandler, ObtenerCelularHandler, AgregarGastoHandler, CambiarCostoCompraHandler (+36 more)

### Community 131 - "ControlDeIntentosTests"
Cohesion: 0.08
Nodes (18): PostgresReadyCheck, PortalOptions, ConsultasPorMinutoPorCodigo, ConsultasPorMinutoPorIp, IntentosInvalidosParaBloquear, DecisionDelControl, Permitir, MotivoDeRechazo (+10 more)

### Community 132 - "ProveedorDto"
Cohesion: 0.28
Nodes (3): CrearProveedorRequest, ProveedorDto, ProveedoresEndpointTests

### Community 133 - "package.json"
Cohesion: 0.05
Nodes (46): CORS, eslintConfig, dependencies, firebase@^13.2.0, next@16.4.5, react@19.3.0, react-dom@19.3.0, devDependencies (+38 more)

### Community 135 - "Usar Punto iOS desde internet con el backend en la PC"
Cohesion: 0.33
Nodes (5): Cada vez que se quiera usar, Configuración que esto requiere, Dirección del backend, Problemas conocidos, Usar Punto iOS desde internet con el backend en la PC

### Community 137 - "DispositivoRepoEnMemoria"
Cohesion: 0.08
Nodes (15): ClienteRepoEnMemoria, Clientes, Guardados, DispositivoRepoEnMemoria, Dispositivos, Guardados, OrdenesDePrueba, PedidoWebTests (+7 more)

### Community 138 - "VigilanteDePlazosDeRetiro"
Cohesion: 0.08
Nodes (18): VigilanteDePlazosDeRetiro, FlujoSimplificadoDeReparaciones, PedidosWebDeReparacion, AvisoPlazoVencido, 0. Reglas de trabajo (las mismas de `docs/planes/F8c-cuentas-roles-tienda.md` §0), Backend, Backend, Encargo para OpenCode — S23.4 "Solicitá tu reparación" y S23.5 "Plazo vencido" (Fase 8b) (+10 more)

### Community 140 - "IdentificarUsuarioHandler.HandleAsync"
Cohesion: 0.17
Nodes (9): EstadoIdentificacion, Autorizado, Desactivado, NoRegistrado, IdentificarUsuarioHandler, ResultadoIdentificacion, Desactivado, NoRegistrado (+1 more)

### Community 141 - "Permiso"
Cohesion: 0.50
Nodes (3): Permiso, Codigo, Descripcion

### Community 142 - "CuentaCliente"
Cohesion: 0.08
Nodes (26): CuentaCliente, Apellido, ClienteId, CreadaEn, Email, EmailVerificado, EstaVinculada, FirebaseUid (+18 more)

### Community 143 - "Encargo para OpenCode — S23.3 Portal del cliente (Fase 8b)"
Cohesion: 0.22
Nodes (8): Al terminar, Backend, Contexto que tenés que leer primero, Encargo para OpenCode — S23.3 Portal del cliente (Fase 8b), Frontend (portal del cliente), Qué construir, Reglas, Verificación (corré todo y anotá los resultados reales)

### Community 144 - "S23.3 — Reporte de ejecución: Portal del cliente (Fase 8b)"
Cohesion: 0.14
Nodes (13): Alcance implementado, Archivos cambiados, Backend, Backend, Campos nuevos del DTO público, Documentación / herramientas, Frontend, Frontend (+5 more)

### Community 145 - "EstadosDeReparacion"
Cohesion: 0.25
Nodes (4): TiposDeNotificacion, EstadosDeReparacion, TiposDeDesbloqueo, TiposDeReparacion

### Community 146 - "IDirectorioDeUsuarios.ListarActivosConPermisoAsync"
Cohesion: 0.36
Nodes (4): IDirectorioDeUsuarios, UsuarioResumen, ListarTecnicosHandler, DirectorioDeUsuarios

### Community 147 - "cliente-detalle.test.tsx"
Cohesion: 0.25
Nodes (4): ana, Handler, historial, mocks

### Community 148 - "Usuario.Registrar"
Cohesion: 0.30
Nodes (4): ActualizarUsuarioCommand, RegistrarUsuarioCommand, GestionDeUsuariosTests, UsuarioActualFijo

### Community 149 - "clientes-page.test.tsx"
Cohesion: 0.25
Nodes (3): ana, Handler, mocks

### Community 150 - "ObtenerSesionHandler.HandleAsync"
Cohesion: 0.43
Nodes (4): SesionController, Cliente, Personal, SesionDto

### Community 152 - "TipoError"
Cohesion: 0.29
Nodes (6): TipoError, Conflicto, DemasiadasSolicitudes, EntidadNoProcesable, NoEncontrado, Validacion

### Community 154 - "IReadOnlyDictionary"
Cohesion: 0.18
Nodes (8): PortadaDeCelular, ChecklistDto, AccesoriosDeCelular, EstadosFisicos, MaquinaDeEstadosDeCelular, Permisos, MetodosDePago, OpcionesDeGarantia

### Community 159 - "login-form.tsx"
Cohesion: 0.12
Nodes (21): FormularioIngreso(), IngresarPage(), Parametros, OjoAbierto(), OjoCerrado(), PasswordInput(), Props, describeAuthError() (+13 more)

### Community 160 - "CurrentUser"
Cohesion: 0.23
Nodes (7): CurrentUser, ICurrentUserAccessor, ObtenerUsuarioActualHandler, FakeAccessor, ObtenerUsuarioActualHandlerTests, PuntoIOS.Application.Common.Security, PuntoIOS.Application.Features.Identidad.ObtenerUsuarioActual

### Community 161 - "CancellationToken"
Cohesion: 0.05
Nodes (22): CrearRolRequest, Error, Resultado, Error, EsExitoso, Valor, ActualizarUsuarioHandler, CrearRolCommand (+14 more)

### Community 167 - "RolPermiso"
Cohesion: 0.50
Nodes (3): RolPermiso, PermisoCodigo, RolId

### Community 177 - "ResponderPresupuestoPortalHandler.HandleAsync"
Cohesion: 0.12
Nodes (14): ArmadorDelPortal, ItemPresupuestoPortalDto, PresupuestoPortalDto, ResponderPresupuestoPortalCommand, ResponderPresupuestoPortalHandler, DesenlaceDeRespuesta, Aplicada, FueraDeEsperandoAprobacion (+6 more)

## Knowledge Gaps
- **378 isolated node(s):** `EscriturasPorMinutoPorIp`, `Aplicada`, `Repetida`, `OrdenInexistente`, `SinPresupuestoVigente` (+373 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 1141 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **53 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `MiCuenta()` connect `cuenta/api.ts` to `useAuth`, `DateTimeOffset`, `RequirePersonal`?**
  _High betweenness centrality (0.177) - this node is a cross-community bridge._
- **What connects `EscriturasPorMinutoPorIp`, `Aplicada`, `Repetida` to the rest of the system?**
  _378 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `Punto iOS — Software Design Document (SDD)` be split into smaller, more focused modules?**
  _Cohesion score 0.09523809523809523 - nodes in this community are weakly interconnected._
- **Why does `Fase 8c — Cuentas de cliente, roles y tienda (pedido del dueño, 2026-11-29)` connect `DateTimeOffset` to `3. Fases`, `MiCuentaController`, `MiCuentaHandlersTests`, `AyudasPortal.CrearClienteAsync`, `ResponderPresupuestoPortalHandler.HandleAsync`, `MiCuentaEndpointTests`, `PerfilDeCuentaClienteTests`, `cuenta/api.ts`?**
  _High betweenness centrality (0.159) - this node is a cross-community bridge._
- **Should `PuntoIOS.ArchitectureTests.csproj` be split into smaller, more focused modules?**
  _Cohesion score 0.06387921022067364 - nodes in this community are weakly interconnected._
- **Why does `useAuth()` connect `useAuth` to `reparaciones/api.ts`, `apiGet`, `celular-detalle.tsx`, `notificaciones-page.tsx`, `RequirePersonal`, `seguimiento-cliente.tsx`, `usuarios-page.tsx`, `cuenta/api.ts`, `api/client.ts`, `login-form.tsx`?**
  _High betweenness centrality (0.126) - this node is a cross-community bridge._
- **Should `3. Fases` be split into smaller, more focused modules?**
  _Cohesion score 0.08695652173913043 - nodes in this community are weakly interconnected._