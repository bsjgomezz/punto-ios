/**
 * Nombre para mostrar de cada permiso (mismo catálogo que el backend, `Permisos.Catalogo`). La UI usa los códigos
 * solo para mostrar u ocultar acciones; quien decide es el backend.
 */
export const NOMBRES_DE_PERMISO: Record<string, string> = {
  "usuarios.ver": "Ver usuarios del sistema",
  "usuarios.gestionar": "Registrar usuarios, cambiar su rol y activarlos o desactivarlos",
  "roles.ver": "Ver roles y sus permisos",
  "roles.gestionar": "Crear, renombrar y eliminar roles y cambiar sus permisos",
  "clientes.ver": "Ver y buscar clientes",
  "clientes.crear": "Registrar clientes nuevos",
  "clientes.editar": "Editar los datos de un cliente",
  "clientes.anular": "Anular fichas duplicadas",
  "clientes.seguimiento": "Ver, enviar y regenerar el código de seguimiento del cliente",
  "dispositivos.ver": "Ver los equipos de los clientes",
  "dispositivos.crear": "Registrar equipos de clientes",
  "dispositivos.editar": "Editar los datos de un equipo",
  "dispositivos.ver_imei": "Ver el IMEI o número de serie completo",
  "reparaciones.ver": "Ver las órdenes de reparación",
  "reparaciones.crear": "Recibir equipos y crear órdenes de reparación",
  "reparaciones.reparar": "Trabajar en reparaciones",
  "reparaciones.ver_desbloqueo": "Ver el código o patrón de desbloqueo del equipo",
  "reparaciones.recepcion": "Marcar equipos recibidos y entregarlos, con el cobro y la garantía",
  "reparaciones.trabajo_tecnico": "Empezar a diagnosticar, no realizar una reparación y marcarla terminada",
  "reparaciones.cancelar": "Cancelar una orden a la espera de recibir o recibida",
  "presupuestos.gestionar": "Armar, enviar y eliminar presupuestos y registrar su aprobación o rechazo",
  "presupuestos.ajustes": "Cambiar el multiplicador de los repuestos y la mano de obra base mientras no estén bloqueados",
  "presupuestos.ajustes_bloquear": "Bloquear o desbloquear los montos del presupuesto y cambiarlos siempre",
  "presupuestos.mano_de_obra": "Cambiar la mano de obra del presupuesto",
  "celulares.ver": "Ver celulares en venta",
  "celulares.gestionar": "Cargar y editar celulares en venta",
  "celulares.ver_imei": "Ver el IMEI completo de los celulares en venta",
  "celulares.ver_costos": "Ver costos, gastos y ganancia de los celulares",
  "celulares.vender": "Reservar y vender celulares (cobrar seña y saldo)",
  "accesorios.ver": "Ver accesorios y su stock",
  "accesorios.gestionar": "Cargar y editar accesorios, sus variantes y fotos",
  "accesorios.stock": "Registrar ingresos y ajustes de stock",
  "accesorios.ver_costos": "Ver y cargar el costo de los accesorios",
  "accesorios.stock_minimo": "Ver y cambiar el stock mínimo de accesorios y repuestos (sin el permiso solo se ve si hay stock bajo)",
  "pedidos.ver": "Ver los pedidos de la tienda",
  "pedidos.gestionar": "Preparar, entregar y cancelar pedidos",
  "tienda.configurar": "Cargar los datos bancarios para cobrar los pedidos por transferencia",
  "comentarios.gestionar": "Ver los comentarios de los clientes y borrarlos",
  "canjes.ver": "Ver las solicitudes de canje",
  "canjes.gestionar": "Cargar ofertas y cerrar solicitudes de canje",
  "finanzas.ver": "Ver las finanzas: cuentas, movimientos, gastos y ganancias",
  "finanzas.gastos": "Cargar y anular gastos, y transferir entre cuentas",
  "finanzas.retiros": "Registrar y anular retiros personales",
  "caja.operar": "Ver el efectivo del local y contar la plata",
  "precios.definir": "Poner y cambiar precios",
  "entregas.anular": "Deshacer entregas y ventas ya cobradas",
};

/** Nombre legible del permiso; si es uno que la UI todavía no conoce, `porDefecto` (lo que dice el servidor) o el código. */
export const nombreDePermiso = (codigo: string, porDefecto = codigo) => NOMBRES_DE_PERMISO[codigo] ?? porDefecto;

/** Tiene el rol Administrador: siempre tiene todos los permisos y su nombre no se puede cambiar. */
export const esAdministrador = (quien: { rol: string | null }) => quien.rol === "Administrador";

/** Poner y cambiar precios (Administrador, Admin2 y Gestión). */
export const PERMISO_DEFINIR_PRECIOS = "precios.definir";

/** Deshacer entregas y ventas ya cobradas (de fábrica, solo Administrador). Un servidor anterior no lo manda: no se ofrece. */
export const PERMISO_DESHACER_ENTREGAS = "entregas.anular";

/**
 * Los permisos con los que trabaja la pantalla. El Administrador siempre tiene todos: si el servidor es anterior y todavía no
 * nombra el de los precios, no por eso los deja de cambiar.
 */
export const permisosVigentes = ({ rol, permisos }: { rol: string | null; permisos: string[] }): string[] =>
  esAdministrador({ rol }) && !permisos.includes(PERMISO_DEFINIR_PRECIOS) ? [...permisos, PERMISO_DEFINIR_PRECIOS] : permisos;
