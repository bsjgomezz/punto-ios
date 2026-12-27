using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using PuntoIOS.Api.Authentication;
using PuntoIOS.Api.PedidosWeb;
using PuntoIOS.Api.Portal;
using PuntoIOS.Api.Seguridad;
using PuntoIOS.Application.Common.Security;
using PuntoIOS.Application.Features.Finanzas;
using PuntoIOS.Application.Features.Finanzas.Consultar;
using PuntoIOS.Application.Features.Finanzas.Efectivo;
using PuntoIOS.Application.Features.Finanzas.Gastos;
using PuntoIOS.Application.Features.Finanzas.Resumen;
using PuntoIOS.Application.Features.Finanzas.Ventas;
using PuntoIOS.Application.Features.Accesorios.ActualizarProducto;
using PuntoIOS.Application.Features.Accesorios.CambiarEstado;
using PuntoIOS.Application.Features.Accesorios.ConsultarProductos;
using PuntoIOS.Application.Features.Accesorios.CrearProducto;
using PuntoIOS.Application.Features.Accesorios.Fotos;
using PuntoIOS.Application.Features.Accesorios.Stock;
using PuntoIOS.Application.Features.Accesorios.Variantes;
using PuntoIOS.Application.Features.Canjes;
using PuntoIOS.Application.Features.Canjes.CrearSolicitud;
using PuntoIOS.Application.Features.Canjes.MisCanjes;
using PuntoIOS.Application.Features.Canjes.Modelos;
using PuntoIOS.Application.Features.Canjes.Panel;
using PuntoIOS.Application.Features.CatalogoPublico;
using PuntoIOS.Application.Features.Celulares.ActualizarCelular;
using PuntoIOS.Application.Features.Celulares.CambiarEstado;
using PuntoIOS.Application.Features.Celulares.ConsultarCelulares;
using PuntoIOS.Application.Features.Celulares.Costos;
using PuntoIOS.Application.Features.Celulares.CrearCelular;
using PuntoIOS.Application.Features.Celulares.Fotos;
using PuntoIOS.Application.Features.Celulares.Reservas;
using PuntoIOS.Application.Features.Celulares.RevelarImei;
using PuntoIOS.Application.Features.Celulares.Ventas;
using PuntoIOS.Application.Features.Clientes.ActualizarCliente;
using PuntoIOS.Application.Features.Clientes.BuscarClientes;
using PuntoIOS.Application.Features.Clientes.CrearCliente;
using PuntoIOS.Application.Features.Clientes.CuentasWeb;
using PuntoIOS.Application.Features.Clientes.HistorialCliente;
using PuntoIOS.Application.Features.Clientes.ObtenerCliente;
using PuntoIOS.Application.Features.Clientes.SeguimientoCliente;
using PuntoIOS.Application.Features.Comentarios;
using PuntoIOS.Application.Features.Comentarios.DesdeElPortal;
using PuntoIOS.Application.Features.Comentarios.DesdeLaCuenta;
using PuntoIOS.Application.Features.Comentarios.Panel;
using PuntoIOS.Application.Features.Comentarios.Publicos;
using PuntoIOS.Application.Features.Compras.AnularCompra;
using PuntoIOS.Application.Features.Compras.ConsultarCompras;
using PuntoIOS.Application.Features.Compras.RegistrarCompra;
using PuntoIOS.Application.Features.Mostrador.AnularVenta;
using PuntoIOS.Application.Features.Mostrador.ConsultarVentas;
using PuntoIOS.Application.Features.Mostrador.RegistrarVenta;
using PuntoIOS.Application.Features.Dispositivos.ActualizarDispositivo;
using PuntoIOS.Application.Features.Dispositivos.CrearDispositivo;
using PuntoIOS.Application.Features.Dispositivos.HistorialDispositivo;
using PuntoIOS.Application.Features.Dispositivos.ListarDispositivos;
using PuntoIOS.Application.Features.Dispositivos.ObtenerDispositivo;
using PuntoIOS.Application.Features.Dispositivos.RevelarImei;
using PuntoIOS.Application.Features.Identidad.ActualizarRol;
using PuntoIOS.Application.Features.Identidad.ActualizarUsuario;
using PuntoIOS.Application.Features.Identidad.CrearRol;
using PuntoIOS.Application.Features.Identidad.CrearUsuarioDesdeCuenta;
using PuntoIOS.Application.Features.Identidad.EliminarRol;
using PuntoIOS.Application.Features.Identidad.EliminarUsuario;
using PuntoIOS.Application.Features.MiCuenta.ActualizarPerfil;
using PuntoIOS.Application.Features.MiCuenta.ConsultarMisReparaciones;
using PuntoIOS.Application.Features.MiCuenta.DesvincularReparaciones;
using PuntoIOS.Application.Features.MiCuenta.FotoDePerfil;
using PuntoIOS.Application.Features.MiCuenta.ListarProvincias;
using PuntoIOS.Application.Features.MiCuenta.ObtenerPerfil;
using PuntoIOS.Application.Features.MiCuenta.ResponderPresupuesto;
using PuntoIOS.Application.Features.MiCuenta.VincularReparaciones;
using PuntoIOS.Application.Features.Notificaciones;
using PuntoIOS.Application.Features.Notificaciones.ConsultarNotificaciones;
using PuntoIOS.Application.Features.Notificaciones.MarcarLeidas;
using PuntoIOS.Application.Features.Panel;
using PuntoIOS.Application.Features.Pedidos;
using PuntoIOS.Application.Features.Pedidos.Carrito;
using PuntoIOS.Application.Features.Pedidos.CrearPedido;
using PuntoIOS.Application.Features.Pedidos.MisPedidos;
using PuntoIOS.Application.Features.Pedidos.Panel;
using PuntoIOS.Application.Features.Pedidos.Transferencias;
using PuntoIOS.Application.Features.Pedidos.Vencimiento;
using PuntoIOS.Application.Features.Portal;
using PuntoIOS.Application.Features.Portal.ConsultarPortal;
using PuntoIOS.Application.Features.Portal.Puertos;
using PuntoIOS.Application.Features.Portal.ResponderPresupuesto;
using PuntoIOS.Application.Features.Proveedores.BuscarProveedores;
using PuntoIOS.Application.Features.Proveedores.CrearProveedor;
using PuntoIOS.Application.Features.Proveedores.GestionarProveedores;
using PuntoIOS.Application.Features.Reparaciones.AjustesDelPresupuesto;
using PuntoIOS.Application.Features.Reparaciones.ActualizarDatosTecnicos;
using PuntoIOS.Application.Features.Reparaciones.CambiarEstado;
using PuntoIOS.Application.Features.Reparaciones.ConsultarOrdenes;
using PuntoIOS.Application.Features.Reparaciones.CrearVersionPresupuesto;
using PuntoIOS.Application.Features.Reparaciones.EliminarPresupuesto;
using PuntoIOS.Application.Features.Reparaciones.EntregarOrden;
using PuntoIOS.Application.Features.Reparaciones.EnviarPresupuesto;
using PuntoIOS.Application.Features.Reparaciones.Fotos;
using PuntoIOS.Application.Features.Reparaciones.ListarVersionesPresupuesto;
using PuntoIOS.Application.Features.Reparaciones.NotificarPlazosVencidos;
using PuntoIOS.Application.Features.Reparaciones.RecibirEquipo;
using PuntoIOS.Application.Features.Reparaciones.Puertos;
using PuntoIOS.Application.Features.Reparaciones.ResponderPresupuesto;
using PuntoIOS.Application.Features.Reparaciones.SolicitarReparacionWeb;
using PuntoIOS.Application.Features.Reparaciones.VerDesbloqueo;
using PuntoIOS.Application.Features.Testeos;
using PuntoIOS.Application.Features.TiendaPublica;
using PuntoIOS.Application.Features.Identidad.IdentificarUsuario;
using PuntoIOS.Application.Features.Identidad.ListarCuentasCliente;
using PuntoIOS.Application.Features.Identidad.ListarPermisos;
using PuntoIOS.Application.Features.Identidad.ListarRoles;
using PuntoIOS.Application.Features.Identidad.ListarUsuarios;
using PuntoIOS.Application.Features.Identidad.ObtenerSesion;
using PuntoIOS.Application.Features.Identidad.ObtenerUsuarioActual;
using PuntoIOS.Application.Features.Identidad.RegistrarUsuario;
using PuntoIOS.Domain.Identidad;

namespace PuntoIOS.Api.Extensions;

public static class ServiceCollectionExtensions
{
    /// <summary>Registra los casos de uso de Application y el adaptador del usuario actual.</summary>
    public static IServiceCollection AddCasosDeUso(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<ICurrentUserAccessor, HttpContextCurrentUserAccessor>();
        services.AddScoped<IdentificarUsuarioHandler>();
        services.AddScoped<ObtenerUsuarioActualHandler>();
        services.AddScoped<ListarUsuariosHandler>();
        services.AddScoped<ListarRolesHandler>();
        services.AddScoped<ListarPermisosHandler>();
        services.AddScoped<CrearRolHandler>();
        services.AddScoped<ActualizarRolHandler>();
        services.AddScoped<EliminarRolHandler>();
        services.AddScoped<RegistrarUsuarioHandler>();
        services.AddScoped<ActualizarUsuarioHandler>();
        services.AddScoped<EliminarUsuarioHandler>();
        services.AddScoped<ObtenerSesionHandler>();
        services.AddScoped<ListarCuentasClienteHandler>();
        services.AddScoped<CrearUsuarioDesdeCuentaHandler>();
        services.AddScoped<CrearClienteHandler>();
        services.AddScoped<BuscarClientesHandler>();
        services.AddScoped<ObtenerClienteHandler>();
        services.AddScoped<ActualizarClienteHandler>();
        services.AddScoped<HistorialClienteHandler>();
        services.AddScoped<GenerarCodigoSeguimientoHandler>();
        services.AddScoped<ConsultarCodigoSeguimientoHandler>();

        // Cuentas web en Clientes (S23.8b): listar las que no tienen ficha y vincular o desvincular una ficha.
        services.AddScoped<ListarCuentasWebHandler>();
        services.AddScoped<ObtenerCuentaWebHandler>();
        services.AddScoped<VincularCuentaWebHandler>();
        services.AddScoped<DesvincularCuentaWebHandler>();
        services.AddScoped<ListarDispositivosHandler>();
        services.AddScoped<ObtenerDispositivoHandler>();
        services.AddScoped<CrearDispositivoHandler>();
        services.AddScoped<ActualizarDispositivoHandler>();
        services.AddScoped<RevelarImeiHandler>();
        services.AddScoped<HistorialDispositivoHandler>();
        services.AddScoped<RecibirEquipoHandler>();
        services.AddScoped<SolicitarReparacionWebHandler>();
        services.AddScoped<NotificarPlazosVencidosHandler>();
        services.AddScoped<ObtenerOrdenHandler>();
        services.AddScoped<ListarOrdenesHandler>();
        services.AddScoped<ListarTecnicosHandler>();
        services.AddScoped<VerDesbloqueoHandler>();
        services.AddScoped<HistorialOrdenHandler>();
        services.AddScoped<AgregarFotoHandler>();
        services.AddScoped<ListarFotosHandler>();
        services.AddScoped<ObtenerFotoHandler>();
        services.AddScoped<EliminarFotoHandler>();
        services.AddScoped<CambiarEstadoOrdenHandler>();
        services.AddScoped<ActualizarDatosTecnicosHandler>();
        services.AddScoped<CrearVersionPresupuestoHandler>();
        services.AddScoped<ListarVersionesPresupuestoHandler>();
        services.AddScoped<ResponderPresupuestoHandler>();
        services.AddScoped<EliminarPresupuestoHandler>();
        services.AddScoped<EntregarOrdenHandler>();
        services.AddScoped<PuntoIOS.Application.Features.Reparaciones.DeshacerEntrega.DeshacerEntregaDeOrdenHandler>();
        services.AddScoped<PuntoIOS.Application.Features.Entregas.NotificadorDeEntregasDeshechas>();
        services.AddScoped<EnviarPresupuestoHandler>();
        services.AddScoped<ObtenerAjustesDePresupuestoHandler>();
        services.AddScoped<ActualizarAjustesDePresupuestoHandler>();
        services.AddScoped<BuscarProveedoresHandler>();
        services.AddScoped<CrearProveedorHandler>();

        // Proveedores y compras (S29b).
        services.AddScoped<ListarProveedoresHandler>();
        services.AddScoped<ObtenerProveedorHandler>();
        services.AddScoped<ActualizarProveedorHandler>();
        services.AddScoped<CambiarActividadDeProveedorHandler>();
        services.AddScoped<RegistrarCompraHandler>();
        services.AddScoped<AnularCompraHandler>();
        services.AddScoped<ListarComprasHandler>();
        services.AddScoped<ObtenerCompraHandler>();
        services.AddScoped<RegistrarVentaDeMostradorHandler>();
        services.AddScoped<AnularVentaDeMostradorHandler>();
        services.AddScoped<ListarVentasDeMostradorHandler>();
        services.AddScoped<ObtenerVentaDeMostradorHandler>();
        services.AddScoped<BuscarCelularesParaVenderHandler>();
        services.AddScoped<BuscarParaVenderHandler>();

        // Catálogo de celulares (S21): fichas de celulares en venta, su estado, IMEI y fotos.
        services.AddScoped<ListarCelularesHandler>();
        services.AddScoped<ObtenerCelularHandler>();
        services.AddScoped<CrearCelularHandler>();
        services.AddScoped<ActualizarCelularHandler>();
        services.AddScoped<CambiarEstadoCelularHandler>();
        services.AddScoped<RevelarImeiCelularHandler>();
        services.AddScoped<HistorialCelularHandler>();
        services.AddScoped<AgregarFotoCelularHandler>();
        services.AddScoped<ListarFotosCelularHandler>();
        services.AddScoped<ObtenerFotoCelularHandler>();
        services.AddScoped<EliminarFotoCelularHandler>();
        services.AddScoped<ReordenarFotosCelularHandler>();
        services.AddScoped<CambiarCostoCompraHandler>();
        services.AddScoped<AgregarGastoHandler>();
        services.AddScoped<EliminarGastoHandler>();
        services.AddScoped<CambiarPagoDeCostoHandler>();
        services.AddScoped<PagosDeCostos>();

        // Reservas y ventas de celulares (Fase 9): las opciones del vigilante de vencidas (sección "ReservasDeCelulares")
        // y el vigilante los registra AddReservasDeCelulares.
        services.AddScoped<NotificadorDeReservas>();
        services.AddScoped<ObtenerAjustesDeReservasHandler>();
        services.AddScoped<CambiarAjustesDeReservasHandler>();
        services.AddScoped<ReservarCelularHandler>();
        services.AddScoped<ExtenderReservaHandler>();
        services.AddScoped<CancelarReservaHandler>();
        services.AddScoped<DecidirSenaHandler>();
        services.AddScoped<ListarReservasHandler>();
        services.AddScoped<VencerReservasHandler>();
        services.AddScoped<VenderCelularHandler>();
        services.AddScoped<DeshacerVentaHandler>();
        services.AddScoped<RecalcularGananciaHandler>();
        services.AddScoped<ListarVentasHandler>();

        // Accesorios (S23.9): productos, variantes, stock (con su aviso de stock bajo) y fotos.
        services.AddScoped<ListarProductosHandler>();
        services.AddScoped<ObtenerProductoHandler>();
        services.AddSingleton<ListarTiposDeAccesorioHandler>();
        services.AddScoped<CrearProductoHandler>();
        services.AddScoped<ActualizarProductoHandler>();
        services.AddScoped<CambiarEstadoProductoHandler>();
        services.AddScoped<AgregarVarianteHandler>();
        services.AddScoped<ActualizarVarianteHandler>();
        services.AddScoped<NotificadorDeStockBajo>();
        services.AddScoped<RegistradorDeMovimientosDeDinero>();
        services.AddScoped<PuntoIOS.Application.Common.Operaciones.OperacionesUnicas>();
        services.AddScoped<ListarCuentasHandler>();
        services.AddScoped<ListarMovimientosDeDineroHandler>();
        services.AddScoped<ObtenerResumenFinancieroHandler>();
        services.AddScoped<ExportarMovimientosHandler>();
        services.AddScoped<ObtenerVentasDelPeriodoHandler>();
        services.AddScoped<ObtenerVentasDelDiaHandler>();
        services.AddScoped<ObtenerEfectivoHandler>();
        services.AddScoped<ContarEfectivoHandler>();
        services.AddScoped<ListarConteosDeEfectivoHandler>();
        services.AddScoped<RegistrarGastoHandler>();
        services.AddScoped<RegistrarRetiroHandler>();
        services.AddScoped<AnularEgresoManualHandler>();
        services.AddScoped<ListarEgresosManualesHandler>();
        services.AddScoped<RegistrarTransferenciaHandler>();
        services.AddScoped<RegistrarMovimientoHandler>();
        services.AddScoped<ListarMovimientosHandler>();
        services.AddScoped<AgregarFotoProductoHandler>();
        services.AddScoped<ListarFotosProductoHandler>();
        services.AddScoped<ObtenerFotoProductoHandler>();
        services.AddScoped<EliminarFotoProductoHandler>();
        services.AddScoped<ReordenarFotosProductoHandler>();

        // Panel de inicio: "Para hacer hoy".
        services.AddScoped<ObtenerPendientesHandler>();

        // Notificaciones internas: el notificador lo usan los handlers de Reparaciones y del portal (mismo scope, misma
        // unidad de trabajo); los otros cuatro atienden /api/v1/notificaciones.
        services.AddScoped<NotificadorDeReparaciones>();
        services.AddScoped<ListarNotificacionesHandler>();
        services.AddScoped<ContarNotificacionesNoLeidasHandler>();
        services.AddScoped<MarcarNotificacionLeidaHandler>();
        services.AddScoped<MarcarTodasLeidasHandler>();

        // Portal público: límites de la sección "Portal" (el control de intentos lo registra AddInfrastructure).
        services.AddOptions<PortalOptions>().BindConfiguration(PortalOptions.Seccion);
        services.AddSingleton<IBitacoraDelPortal, BitacoraDelPortalConLogger>();
        services.AddSingleton<IBitacoraDePedidosWeb, BitacoraDePedidosWebConLogger>();
        services.AddScoped<ConsultarPortalHandler>();
        services.AddScoped<ResponderPresupuestoPortalHandler>();

        // Catálogo público (S23): anónimo; los límites por IP los registra AddLimitesDelCatalogoPublico.
        services.AddScoped<ListarCatalogoPublicoHandler>();
        services.AddScoped<ObtenerCelularPublicoHandler>();
        services.AddScoped<ObtenerFotoPublicaHandler>();

        // Tienda pública de accesorios (S23.9): anónima, con los mismos límites por IP que el catálogo de celulares.
        services.AddScoped<ListarTiendaPublicaHandler>();
        services.AddScoped<ObtenerProductoPublicoHandler>();
        services.AddScoped<ObtenerFotoProductoPublicaHandler>();
        services.AddScoped<ListarModelosPublicosHandler>();

        // Mi cuenta del cliente (S23.8): perfil, foto, vínculo con la ficha y sus reparaciones. Vincular usa el control de
        // intentos y la bitácora del portal (registrados arriba y en AddInfrastructure); el límite de escrituras lo
        // registra AddLimitesDeMiCuenta.
        services.AddScoped<ObtenerPerfilHandler>();
        services.AddScoped<ActualizarPerfilHandler>();
        services.AddSingleton<ListarProvinciasHandler>();
        services.AddScoped<CambiarFotoDePerfilHandler>();
        services.AddScoped<QuitarFotoDePerfilHandler>();
        services.AddScoped<ObtenerFotoDePerfilHandler>();
        services.AddScoped<VincularReparacionesHandler>();
        services.AddScoped<DesvincularReparacionesHandler>();
        services.AddScoped<ConsultarMisReparacionesHandler>();
        services.AddScoped<ResponderPresupuestoDesdeCuentaHandler>();

        // Carrito y pedidos de la tienda (S23.10): las opciones (sección "Pedidos"), el límite por IP y el vigilante de
        // vencidos los registra AddPedidosDeLaTienda.
        services.AddScoped<NotificadorDePedidos>();
        services.AddScoped<ConsultarCarritoPublicoHandler>();
        services.AddScoped<ObtenerCarritoHandler>();
        services.AddScoped<ReemplazarCarritoHandler>();
        services.AddScoped<FusionarCarritoHandler>();
        services.AddScoped<CrearPedidoHandler>();
        services.AddScoped<ListarMisPedidosHandler>();
        services.AddScoped<ObtenerMiPedidoHandler>();
        services.AddScoped<CancelarMiPedidoHandler>();
        services.AddScoped<InformarPagoHandler>();
        services.AddScoped<ObtenerMiComprobanteHandler>();
        services.AddScoped<ObtenerFotoDeMiCelularHandler>();
        services.AddScoped<ListarPedidosHandler>();
        services.AddScoped<ObtenerPedidoHandler>();
        services.AddScoped<CambiarEstadoPedidoHandler>();
        services.AddScoped<PuntoIOS.Application.Features.Pedidos.DeshacerEntrega.DeshacerEntregaDePedidoHandler>();
        services.AddScoped<ConfirmarPagoHandler>();
        services.AddScoped<RechazarComprobanteHandler>();
        services.AddScoped<RegistrarPagoHandler>();
        services.AddScoped<RegistrarDevolucionHandler>();
        services.AddScoped<ObtenerComprobanteDePedidoHandler>();
        services.AddScoped<ObtenerFotoDeCelularDePedidoHandler>();
        services.AddScoped<VencerPedidosHandler>();
        services.AddScoped<RecordarComprobantesHandler>();
        services.AddScoped<LiberarCelularesSinRevisarHandler>();
        services.AddScoped<ObtenerDatosParaTransferirHandler>();
        services.AddScoped<CambiarDatosParaTransferirHandler>();
        services.AddScoped<ObtenerOpcionesDePagoHandler>();

        // Plan canje: pedir la cotización, "Mis canjes", el panel y la lista pública de modelos. Las opciones (sección "Canjes") y el límite por IP
        // los registra AddPlanCanje.
        services.AddScoped<NotificadorDeCanjes>();
        services.AddScoped<CrearSolicitudDeCanjeHandler>();
        services.AddScoped<ListarMisCanjesHandler>();
        services.AddScoped<ObtenerMiCanjeHandler>();
        services.AddScoped<ObtenerImagenDeMiCanjeHandler>();
        services.AddScoped<ResponderOfertaDeCanjeHandler>();
        services.AddScoped<CancelarMiCanjeHandler>();
        services.AddScoped<ListarCanjesHandler>();
        services.AddScoped<ObtenerCanjeHandler>();
        services.AddScoped<ObtenerImagenDeCanjeHandler>();
        services.AddScoped<OfertarCanjeHandler>();
        services.AddScoped<CerrarCanjeHandler>();

        // Testeo rápido del equipo: iniciarlo y verlo desde las fichas, y completarlo desde el iPhone con el código.
        services.AddScoped<IniciarTesteoHandler>();
        services.AddScoped<ListarTesteosHandler>();
        services.AddScoped<ConsultarTesteoHandler>();
        services.AddScoped<CompletarTesteoHandler>();
        services.AddSingleton<ListarModelosDeIphoneHandler>();

        // Comentarios de clientes: desde la cuenta, desde el seguimiento, en la página de inicio y en el panel. Usan los límites
        // de "mi cuenta", del portal y del catálogo público.
        services.AddScoped<NotificadorDeComentarios>();
        services.AddScoped<ComentariosDeLaPersona>();
        services.AddScoped<ComentaristaDeLaCuenta>();
        services.AddScoped<ConsultarMisComentariosHandler>();
        services.AddScoped<ComentarDesdeCuentaHandler>();
        services.AddScoped<BorrarMiComentarioHandler>();
        services.AddScoped<ComentaristaDelPortal>();
        services.AddScoped<ConsultarComentariosPortalHandler>();
        services.AddScoped<ComentarDesdePortalHandler>();
        services.AddScoped<ListarComentariosPublicosHandler>();
        services.AddScoped<ListarComentariosHandler>();
        services.AddScoped<QuitarOMostrarComentarioHandler>();

        // Control del taller (S30c): tablero, consumos de repuestos e historial de stock.
        services.AddScoped<PuntoIOS.Application.Features.Control.Tablero.ObtenerTableroControlHandler>();
        services.AddScoped<PuntoIOS.Application.Features.Control.Consumos.ListarConsumosControlHandler>();
        services.AddScoped<PuntoIOS.Application.Features.Control.Movimientos.ListarMovimientosControlHandler>();
        return services;
    }

    /// <summary>
    /// Política por defecto: token válido Y usuario local registrado y activo.
    /// Además una política por cada permiso del catálogo, con el código del permiso como nombre, y las combinadas de
    /// <see cref="Politicas.Combinadas"/>.
    /// </summary>
    public static IServiceCollection AddPoliticasDeAutorizacion(this IServiceCollection services)
    {
        var autorizacion = services.AddAuthorizationBuilder()
            .SetDefaultPolicy(new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .RequireClaim(FirebaseClaims.UsuarioId)
                .Build())
            // /sesion responde también a las cuentas de cliente, que no tienen claim de usuario local.
            .AddPolicy(Politicas.SesionValida, policy => policy.RequireAuthenticatedUser());

        foreach (var codigo in Permisos.Catalogo.Keys)
        {
            autorizacion.AddPolicy(codigo, policy => policy
                .RequireAuthenticatedUser()
                .RequireClaim(FirebaseClaims.UsuarioId)
                .RequireClaim(FirebaseClaims.Permiso, codigo));
        }

        // Políticas combinadas (S29b): alcanza con cualquiera de los permisos; el caso de uso decide con el dato en la mano.
        foreach (var (nombre, permisos) in Politicas.Combinadas)
        {
            autorizacion.AddPolicy(nombre, policy => policy
                .RequireAuthenticatedUser()
                .RequireClaim(FirebaseClaims.UsuarioId)
                .RequireClaim(FirebaseClaims.Permiso, permisos));
        }

        return services;
    }
}
