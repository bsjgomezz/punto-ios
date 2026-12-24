namespace PuntoIOS.Domain.Identidad;

/// <summary>
/// Catálogo de permisos del sistema. Cada fase agrega los suyos (con su migración).
/// El código del permiso es el que viaja en las políticas de autorización.
/// </summary>
public static class Permisos
{
    public const string UsuariosVer = "usuarios.ver";
    public const string UsuariosGestionar = "usuarios.gestionar";
    public const string RolesVer = "roles.ver";
    public const string RolesGestionar = "roles.gestionar";
    public const string ClientesVer = "clientes.ver";
    public const string ClientesCrear = "clientes.crear";
    public const string ClientesEditar = "clientes.editar";
    public const string ClientesSeguimiento = "clientes.seguimiento";

    /// <summary>
    /// Anular una ficha duplicada al crear la nueva (S23.8b): sus equipos, reparaciones, código de seguimiento y cuenta web
    /// pasan a la ficha nueva. Lo tienen los roles que editan clientes.
    /// </summary>
    public const string ClientesAnular = "clientes.anular";
    public const string DispositivosVer = "dispositivos.ver";
    public const string DispositivosCrear = "dispositivos.crear";
    public const string DispositivosEditar = "dispositivos.editar";
    public const string DispositivosVerImei = "dispositivos.ver_imei";
    public const string ReparacionesVer = "reparaciones.ver";
    public const string ReparacionesCrear = "reparaciones.crear";
    public const string ReparacionesReparar = "reparaciones.reparar";
    public const string ReparacionesVerDesbloqueo = "reparaciones.ver_desbloqueo";

    /// <summary>
    /// Acciones de Recepción sobre la orden (Fase 8b): "Dispositivo recibido" y "Dispositivo entregado" (con el cobro y la
    /// garantía). Reemplaza a los retirados <c>reparaciones.cambiar_estado</c> y <c>reparaciones.entregar</c>.
    /// </summary>
    public const string ReparacionesRecepcion = "reparaciones.recepcion";

    /// <summary>
    /// Acciones del técnico sobre la orden (Fase 8b): empezar a diagnosticar, "No realizarlo" y "Reparación terminada".
    /// Enviar el presupuesto sigue con <see cref="PresupuestosGestionar"/>.
    /// </summary>
    public const string ReparacionesTrabajoTecnico = "reparaciones.trabajo_tecnico";

    /// <summary>Cancelar una orden a la espera de recibir o recibida. Solo roles de administración.</summary>
    public const string ReparacionesCancelar = "reparaciones.cancelar";
    public const string PresupuestosGestionar = "presupuestos.gestionar";

    /// <summary>
    /// Cambiar el multiplicador de los repuestos y, con <see cref="PresupuestosManoDeObra"/>, la mano de obra base del
    /// presupuesto, solo mientras los ajustes no estén bloqueados (S30a-bis). Se le da al Técnico.
    /// </summary>
    public const string PresupuestosAjustes = "presupuestos.ajustes";

    /// <summary>
    /// Bloquear o desbloquear la regulación de montos del presupuesto y cambiarla siempre (S30a-bis). Administrador.
    /// </summary>
    public const string PresupuestosAjustesBloquear = "presupuestos.ajustes_bloquear";

    /// <summary>
    /// Escribir libre la mano de obra de cada presupuesto, aunque los montos estén regulados. Sin él vale la mano de obra base o la
    /// que ya tenía la versión vigente. Lo tienen los roles que arman presupuestos; el Administrador lo prende y lo apaga por rol.
    /// </summary>
    public const string PresupuestosManoDeObra = "presupuestos.mano_de_obra";
    public const string CelularesVer = "celulares.ver";
    public const string CelularesGestionar = "celulares.gestionar";
    public const string CelularesVerImei = "celulares.ver_imei";
    public const string CelularesVerCostos = "celulares.ver_costos";

    /// <summary>
    /// Reservar y vender celulares (Fase 9): cobrar la seña y el saldo, extender y cancelar reservas y decidir la seña. Los
    /// mismos roles que tienen accesorios.gestionar. Los ajustes de reservas piden además celulares.ver_costos.
    /// </summary>
    public const string CelularesVender = "celulares.vender";

    /// <summary>Accesorios de la tienda (S23.9): ver productos, variantes y su stock. Todos los roles del sistema.</summary>
    public const string AccesoriosVer = "accesorios.ver";

    /// <summary>Cargar y editar accesorios, sus variantes y fotos. Administrador, Admin2, Gestión y Recepción/Ventas.</summary>
    public const string AccesoriosGestionar = "accesorios.gestionar";

    /// <summary>Registrar ingresos y ajustes de stock. Administrador, Admin2, Gestión y Recepción/Ventas.</summary>
    public const string AccesoriosStock = "accesorios.stock";

    /// <summary>Ver y cargar el costo de los accesorios. Administrador, Admin2 y Gestión.</summary>
    public const string AccesoriosVerCostos = "accesorios.ver_costos";

    /// <summary>
    /// Ver y cambiar el stock mínimo de las variantes (accesorios y repuestos). Administrador, Admin2 y Gestión. Los demás
    /// solo ven si una variante tiene stock bajo, no el número.
    /// </summary>
    public const string AccesoriosStockMinimo = "accesorios.stock_minimo";

    /// <summary>Pedidos de la tienda (S23.10): verlos en el panel. Los mismos roles que tienen accesorios.gestionar.</summary>
    public const string PedidosVer = "pedidos.ver";

    /// <summary>Preparar, entregar y cancelar pedidos de la tienda. Los mismos roles que tienen accesorios.gestionar.</summary>
    public const string PedidosGestionar = "pedidos.gestionar";

    /// <summary>
    /// Cargar o quitar los datos bancarios con los que se cobran los pedidos por transferencia. Solo Administrador y Admin2.
    /// </summary>
    public const string TiendaConfigurar = "tienda.configurar";

    /// <summary>Plan canje: ver las solicitudes de canje (con el IMEI completo y las imágenes) en el panel.</summary>
    public const string CanjesVer = "canjes.ver";

    /// <summary>Plan canje: cargar ofertas y cerrar solicitudes de canje.</summary>
    public const string CanjesGestionar = "canjes.gestionar";

    /// <summary>
    /// Comentarios de los clientes en la web: verlos en el panel, borrarlos y volver a mostrarlos. Administrador, Admin2 y
    /// Gestión.
    /// </summary>
    public const string ComentariosGestionar = "comentarios.gestionar";

    /// <summary>
    /// Sección Repuestos del panel (S29b): ver los productos de tipo repuesto, su stock y sus movimientos, sin costos.
    /// Lo tienen los roles de administración (y el rol Gestión, por la migración) y el Técnico.
    /// </summary>
    public const string RepuestosVer = "repuestos.ver";

    /// <summary>Ver y cargar el costo de los repuestos (S29b). Separado de accesorios.ver_costos.</summary>
    public const string RepuestosVerCostos = "repuestos.ver_costos";

    /// <summary>
    /// Alta y edición de repuestos (datos, estado, variantes y fotos) y sus movimientos de stock (S29b). Sobre un repuesto
    /// reemplaza a accesorios.gestionar y accesorios.stock, que ya no alcanzan.
    /// </summary>
    public const string RepuestosGestionar = "repuestos.gestionar";

    /// <summary>Ver las compras a proveedores (con sus costos) y el listado de proveedores (S29b).</summary>
    public const string ComprasVer = "compras.ver";

    /// <summary>Registrar y anular compras a proveedores y gestionar los proveedores (S29b).</summary>
    public const string ComprasGestionar = "compras.gestionar";

    /// <summary>Control del taller (S30c): tablero de trabajo, uso de repuestos e historial de stock. Solo lectura.</summary>
    public const string ControlVer = "control.ver";

    /// <summary>Finanzas (S31): ver cuentas, movimientos, caja y reportes.</summary>
    public const string FinanzasVer = "finanzas.ver";

    /// <summary>Finanzas (S32): cargar gastos operativos.</summary>
    public const string FinanzasGastos = "finanzas.gastos";

    /// <summary>
    /// Finanzas (S32): ver y cargar retiros personales. Sin él no llega ninguno, en ninguna respuesta (<c>MovimientosOcultos</c>).
    /// </summary>
    public const string FinanzasRetiros = "finanzas.retiros";

    /// <summary>Efectivo (S31): ver lo que tiene que haber en el cajón y contar la plata.</summary>
    public const string CajaOperar = "caja.operar";

    /// <summary>Venta de mostrador (S30b): registrar ventas rápidas de accesorios y repuestos y ver las del local.</summary>
    public const string VentasMostradorRegistrar = "ventas_mostrador.registrar";

    /// <summary>Venta de mostrador (S30b): cobrar un ítem por debajo de su precio de lista.</summary>
    public const string VentasMostradorDescuento = "ventas_mostrador.descuento";

    /// <summary>Venta de mostrador (S30b): anular una venta con motivo (devuelve el stock).</summary>
    public const string VentasMostradorAnular = "ventas_mostrador.anular";

    /// <summary>
    /// Poner y cambiar precios: de los celulares y las variantes, vender un celular a otro precio que el publicado, cotizar un
    /// canje y cobrar otro monto que el total al entregar. Administrador, Admin2 y Gestión.
    /// </summary>
    public const string PreciosDefinir = "precios.definir";

    /// <summary>
    /// Deshacer una entrega (de una reparación o de un pedido web) o la venta de un celular ya cobradas. Solo Administrador.
    /// </summary>
    public const string EntregasAnular = "entregas.anular";

    /// <summary>Todos los permisos con su descripción (se siembran en la base de datos).</summary>
    public static readonly IReadOnlyDictionary<string, string> Catalogo = new Dictionary<string, string>
    {
        [UsuariosVer] = "Ver usuarios del sistema",
        [UsuariosGestionar] = "Registrar usuarios, cambiar su rol y activarlos o desactivarlos",
        [RolesVer] = "Ver roles y sus permisos",
        [RolesGestionar] = "Crear, renombrar y eliminar roles y cambiar sus permisos",
        [ClientesVer] = "Ver y buscar clientes",
        [ClientesCrear] = "Registrar clientes nuevos",
        [ClientesEditar] = "Editar los datos de un cliente",
        [ClientesSeguimiento] = "Ver, enviar y regenerar el código de seguimiento del cliente (queda registrado)",
        [ClientesAnular] = "Anular una ficha duplicada y pasar sus equipos y reparaciones a otra",
        [DispositivosVer] = "Ver los equipos de los clientes (IMEI enmascarado)",
        [DispositivosCrear] = "Registrar equipos de clientes",
        [DispositivosEditar] = "Editar los datos de un equipo",
        [DispositivosVerImei] = "Ver el IMEI o número de serie completo (queda registrado)",
        [ReparacionesVer] = "Ver las órdenes de reparación",
        [ReparacionesCrear] = "Recibir equipos y crear órdenes de reparación",
        [ReparacionesReparar] = "Trabajar en reparaciones (se le pueden asignar órdenes)",
        [ReparacionesVerDesbloqueo] = "Ver el código o patrón de desbloqueo del equipo (queda registrado)",
        [ReparacionesRecepcion] = "Marcar el equipo recibido y entregarlo, con el cobro y la garantía (queda registrado)",
        [ReparacionesTrabajoTecnico] = "Empezar a diagnosticar, no realizar la reparación (con informe) y marcarla terminada (queda registrado)",
        [ReparacionesCancelar] = "Cancelar una orden a la espera de recibir o recibida (queda registrado)",
        [PresupuestosGestionar] = "Armar, enviar y eliminar versiones del presupuesto y registrar su aprobación o rechazo (queda registrado)",
        [PresupuestosAjustes] = "Cambiar el multiplicador de los repuestos y la mano de obra base (con \"Cambiar la mano de obra\") mientras no estén bloqueados",
        [PresupuestosAjustesBloquear] = "Bloquear o desbloquear los montos del presupuesto y cambiarlos siempre (queda registrado)",
        [PresupuestosManoDeObra] = "Cambiar la mano de obra del presupuesto",
        [CelularesVer] = "Ver celulares en venta",
        [CelularesGestionar] = "Cargar y editar celulares en venta",
        [CelularesVerImei] = "Ver el IMEI completo de los celulares en venta (queda registrado)",
        [CelularesVerCostos] = "Ver el costo de compra, los gastos de reacondicionamiento y la ganancia estimada de los celulares en venta (con celulares.gestionar, también cargarlos)",
        [CelularesVender] = "Reservar y vender celulares (cobrar seña y saldo)",
        [AccesoriosVer] = "Ver accesorios y su stock",
        [AccesoriosGestionar] = "Cargar y editar accesorios, sus variantes y fotos",
        [AccesoriosStock] = "Registrar ingresos y ajustes de stock",
        [AccesoriosVerCostos] = "Ver y cargar el costo de los accesorios",
        [AccesoriosStockMinimo] = "Ver y cambiar el stock mínimo de accesorios y repuestos (sin el permiso solo se ve si hay stock bajo)",
        [PedidosVer] = "Ver los pedidos de la tienda",
        [PedidosGestionar] = "Preparar, entregar y cancelar pedidos",
        [TiendaConfigurar] = "Cargar los datos bancarios para cobrar los pedidos por transferencia",
        [CanjesVer] = "Ver las solicitudes de canje",
        [CanjesGestionar] = "Cargar ofertas y cerrar solicitudes de canje",
        [ComentariosGestionar] = "Ver los comentarios de los clientes y borrarlos",
        [RepuestosVer] = "Ver los repuestos, su stock y sus movimientos (sin costos)",
        [RepuestosVerCostos] = "Ver y cargar el costo de los repuestos",
        [RepuestosGestionar] = "Cargar y editar repuestos, sus variantes y fotos, y registrar sus movimientos de stock",
        [ComprasVer] = "Ver las compras a proveedores (con sus costos) y los proveedores",
        [ComprasGestionar] = "Registrar y anular compras a proveedores y cargar, editar y dar de baja proveedores",
        [ControlVer] = "Ver el control del taller: tablero de trabajo, uso de repuestos e historial de stock",
        [FinanzasVer] = "Ver finanzas: cuentas, movimientos, caja y reportes",
        [FinanzasGastos] = "Cargar gastos operativos (queda registrado)",
        [FinanzasRetiros] = "Ver y cargar los retiros personales (queda registrado)",
        [CajaOperar] = "Ver el efectivo del local y contar la plata",
        [VentasMostradorRegistrar] = "Registrar ventas de mostrador de accesorios y repuestos y ver las ventas del local",
        [VentasMostradorDescuento] = "Cobrar un ítem de una venta de mostrador por debajo de su precio de lista",
        [VentasMostradorAnular] = "Anular una venta de mostrador con motivo (devuelve el stock; queda registrado)",
        [PreciosDefinir] = "Poner y cambiar precios",
        [EntregasAnular] = "Deshacer entregas y ventas ya cobradas (queda registrado)",
    };

    /// <summary>Secciones en las que se muestra el catálogo, en el orden acordado para la pantalla de roles.</summary>
    public const string GrupoUsuariosYRoles = "Usuarios y roles";
    public const string GrupoClientes = "Clientes";
    public const string GrupoEquipos = "Equipos de clientes";
    public const string GrupoReparaciones = "Reparaciones";
    public const string GrupoPresupuestos = "Presupuestos";
    public const string GrupoCelulares = "Celulares en venta";
    public const string GrupoAccesorios = "Accesorios";
    public const string GrupoPedidos = "Pedidos";
    public const string GrupoCanjes = "Canjes";
    public const string GrupoComentarios = "Comentarios";
    public const string GrupoRepuestos = "Repuestos";
    public const string GrupoCompras = "Compras y proveedores";
    public const string GrupoControl = "Control del taller";
    public const string GrupoFinanzas = "Finanzas";
    public const string GrupoMostrador = "Venta de mostrador";
    public const string GrupoPreciosYEntregas = "Precios y entregas";

    public static readonly IReadOnlyList<string> OrdenDeGrupos =
    [
        GrupoUsuariosYRoles,
        GrupoClientes,
        GrupoEquipos,
        GrupoReparaciones,
        GrupoPresupuestos,
        GrupoCelulares,
        GrupoAccesorios,
        GrupoPedidos,
        GrupoCanjes,
        GrupoComentarios,
        GrupoRepuestos,
        GrupoCompras,
        GrupoControl,
        GrupoFinanzas,
        GrupoMostrador,
        GrupoPreciosYEntregas,
    ];

    /// <summary>Grupo al que pertenece cada permiso. Toda clave del catálogo tiene que estar acá.</summary>
    public static readonly IReadOnlyDictionary<string, string> Grupos = new Dictionary<string, string>
    {
        [UsuariosVer] = GrupoUsuariosYRoles,
        [UsuariosGestionar] = GrupoUsuariosYRoles,
        [RolesVer] = GrupoUsuariosYRoles,
        [RolesGestionar] = GrupoUsuariosYRoles,
        [ClientesVer] = GrupoClientes,
        [ClientesCrear] = GrupoClientes,
        [ClientesEditar] = GrupoClientes,
        [ClientesSeguimiento] = GrupoClientes,
        [ClientesAnular] = GrupoClientes,
        [DispositivosVer] = GrupoEquipos,
        [DispositivosCrear] = GrupoEquipos,
        [DispositivosEditar] = GrupoEquipos,
        [DispositivosVerImei] = GrupoEquipos,
        [ReparacionesVer] = GrupoReparaciones,
        [ReparacionesCrear] = GrupoReparaciones,
        [ReparacionesReparar] = GrupoReparaciones,
        [ReparacionesVerDesbloqueo] = GrupoReparaciones,
        [ReparacionesRecepcion] = GrupoReparaciones,
        [ReparacionesTrabajoTecnico] = GrupoReparaciones,
        [ReparacionesCancelar] = GrupoReparaciones,
        [PresupuestosGestionar] = GrupoPresupuestos,
        [PresupuestosAjustes] = GrupoPresupuestos,
        [PresupuestosAjustesBloquear] = GrupoPresupuestos,
        [PresupuestosManoDeObra] = GrupoPresupuestos,
        [CelularesVer] = GrupoCelulares,
        [CelularesGestionar] = GrupoCelulares,
        [CelularesVerImei] = GrupoCelulares,
        [CelularesVerCostos] = GrupoCelulares,
        [CelularesVender] = GrupoCelulares,
        [AccesoriosVer] = GrupoAccesorios,
        [AccesoriosGestionar] = GrupoAccesorios,
        [AccesoriosStock] = GrupoAccesorios,
        [AccesoriosVerCostos] = GrupoAccesorios,
        [AccesoriosStockMinimo] = GrupoAccesorios,
        [PedidosVer] = GrupoPedidos,
        [PedidosGestionar] = GrupoPedidos,
        [TiendaConfigurar] = GrupoPedidos,
        [CanjesVer] = GrupoCanjes,
        [CanjesGestionar] = GrupoCanjes,
        [ComentariosGestionar] = GrupoComentarios,
        [RepuestosVer] = GrupoRepuestos,
        [RepuestosVerCostos] = GrupoRepuestos,
        [RepuestosGestionar] = GrupoRepuestos,
        [ComprasVer] = GrupoCompras,
        [ComprasGestionar] = GrupoCompras,
        [ControlVer] = GrupoControl,
        [FinanzasVer] = GrupoFinanzas,
        [FinanzasGastos] = GrupoFinanzas,
        [FinanzasRetiros] = GrupoFinanzas,
        [CajaOperar] = GrupoFinanzas,
        [VentasMostradorRegistrar] = GrupoMostrador,
        [VentasMostradorDescuento] = GrupoMostrador,
        [VentasMostradorAnular] = GrupoMostrador,
        [PreciosDefinir] = GrupoPreciosYEntregas,
        [EntregasAnular] = GrupoPreciosYEntregas,
    };
}
