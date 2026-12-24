import { apiDelete, apiGet, apiGetBlob, apiPost, apiPostForm, apiPut } from "@/lib/api/client";
import type { Pagina } from "@/features/clientes/api";
import type { Dispositivo } from "@/features/dispositivos/api";

/** Mismo catálogo que el backend (que es quien valida). */
export const TIPOS_DE_REPARACION: { codigo: string; nombre: string }[] = [
  { codigo: "diagnostico", nombre: "Diagnóstico" },
  { codigo: "pantalla", nombre: "Pantalla" },
  { codigo: "bateria", nombre: "Batería" },
  { codigo: "conector_carga", nombre: "Conector de carga" },
  { codigo: "camara", nombre: "Cámara" },
  { codigo: "audio", nombre: "Audio" },
  { codigo: "software", nombre: "Software" },
  { codigo: "microsoldadura", nombre: "Microsoldadura" },
  { codigo: "face_id", nombre: "Face ID" },
  { codigo: "cambio_ic", nombre: "Cambio de IC" },
  { codigo: "placa", nombre: "Placa" },
  { codigo: "recuperacion_datos", nombre: "Recuperación de datos" },
  { codigo: "otro", nombre: "Otro" },
];

export const nombreDeTipo = (codigo: string) => TIPOS_DE_REPARACION.find((t) => t.codigo === codigo)?.nombre ?? codigo;

/**
 * Mismo catálogo que el backend (`GET /reparaciones/estados`), en el orden del ciclo de la orden: el flujo simplificado
 * de la Fase 8b (SDD §6).
 */
export const ESTADOS: { codigo: string; nombre: string }[] = [
  { codigo: "esperando_recepcion", nombre: "A la espera de recibir" },
  { codigo: "recibido", nombre: "Recibido" },
  { codigo: "diagnosticando", nombre: "Diagnosticando" },
  { codigo: "esperando_aprobacion", nombre: "Esperando aprobación" },
  { codigo: "aprobado", nombre: "Aprobado" },
  { codigo: "listo_para_retirar", nombre: "Listo para retirar" },
  { codigo: "devolucion_sin_reparar", nombre: "Devolución sin reparar" },
  { codigo: "entregado", nombre: "Entregado" },
  { codigo: "cancelado", nombre: "Cancelado" },
];

/**
 * Estados del flujo anterior (15 estados). Ninguna orden queda en ellos después de la migración, pero el historial los
 * conserva tal cual: este mapa es SOLO para mostrarlos con su nombre de antes (mismo mapa que el backend,
 * `EstadosDeReparacion.NombresHeredados`).
 */
export const NOMBRES_DE_ESTADOS_HEREDADOS = new Map<string, string>(
  Object.entries({
    en_pruebas: "En pruebas",
    en_diagnostico: "En diagnóstico",
    esperando_presupuesto: "Esperando presupuesto",
    presupuesto_enviado: "Presupuesto enviado",
    presupuesto_rechazado: "Presupuesto rechazado",
    en_reparacion: "En reparación",
    esperando_repuesto: "Esperando repuesto",
    reparacion_completada: "Reparación completada",
    irreparable: "Irreparable",
  }),
);

/** Nombre de un estado vigente o del flujo anterior (historial); si no se conoce, el código tal cual. */
export const nombreDeEstado = (codigo: string) =>
  ESTADOS.find((e) => e.codigo === codigo)?.nombre ?? NOMBRES_DE_ESTADOS_HEREDADOS.get(codigo) ?? codigo;

/** Estados finales: "Solo activas" los excluye y la orden ya no cambia de estado. */
export const ESTADOS_FINALES: string[] = ["entregado", "cancelado"];

/**
 * Estados en los que se arma, envía o elimina el presupuesto (mismo criterio que el backend,
 * `OrdenReparacion.PresupuestoEditable`). En listo para retirar, devolución sin reparar, entregado y cancelado no se
 * ofrece ningún botón de presupuesto.
 */
export const ESTADOS_CON_PRESUPUESTO_EDITABLE: string[] = ["diagnosticando", "esperando_aprobacion", "aprobado"];

/** Permisos de las acciones de la orden (mismos códigos que el backend). */
export const PERMISO_RECEPCION = "reparaciones.recepcion";
export const PERMISO_TRABAJO_TECNICO = "reparaciones.trabajo_tecnico";
export const PERMISO_CANCELAR = "reparaciones.cancelar";
export const PERMISO_PRESUPUESTOS = "presupuestos.gestionar";

/** Largo del informe de "No realizarlo" (mismos límites que el backend). */
export const LARGO_MINIMO_INFORME = 10;
export const LARGO_MAXIMO_INFORME = 2000;

/** Mismo catálogo que el backend (TiposDeItemPresupuesto). */
export const TIPOS_DE_ITEM_PRESUPUESTO: { codigo: string; nombre: string }[] = [
  { codigo: "mano_obra", nombre: "Mano de obra" },
  { codigo: "repuesto", nombre: "Repuesto" },
];

export const nombreDeTipoItemPresupuesto = (codigo: string) =>
  TIPOS_DE_ITEM_PRESUPUESTO.find((t) => t.codigo === codigo)?.nombre ?? codigo;

/** Mismo catálogo que el backend (OpcionesDeGarantia). */
export const OPCIONES_DE_GARANTIA: { codigo: string; nombre: string }[] = [
  { codigo: "sin_garantia", nombre: "Sin garantía" },
  { codigo: "15_dias", nombre: "15 días" },
  { codigo: "30_dias", nombre: "30 días" },
  { codigo: "45_dias", nombre: "45 días" },
  { codigo: "60_dias", nombre: "60 días" },
];

export const nombreDeGarantia = (codigo: string) => OPCIONES_DE_GARANTIA.find((g) => g.codigo === codigo)?.nombre ?? codigo;

/** Mismo catálogo que el backend (MetodosDePago). */
export const METODOS_DE_PAGO: { codigo: string; nombre: string }[] = [
  { codigo: "efectivo", nombre: "Efectivo" },
  { codigo: "transferencia_bancaria", nombre: "Transferencia bancaria" },
  { codigo: "tarjeta_debito", nombre: "Tarjeta de débito" },
  { codigo: "tarjeta_credito", nombre: "Tarjeta de crédito" },
  { codigo: "mercado_pago", nombre: "Mercado Pago" },
];

export const nombreDeMetodoDePago = (codigo: string) => METODOS_DE_PAGO.find((m) => m.codigo === codigo)?.nombre ?? codigo;

/**
 * Estados desde los que se puede entregar el equipo: espeja a MaquinaDeEstados del backend (las únicas
 * transiciones a "entregado"). En "devolucion_sin_reparar" no hay garantía y el cobro es opcional.
 */
export const ESTADOS_ENTREGABLES: string[] = ["listo_para_retirar", "devolucion_sin_reparar"];

/** Calidades que se sugieren para un repuesto (el campo es texto libre: se guarda lo que se escriba). */
export const CALIDADES_SUGERIDAS: string[] = [
  "OLED",
  "INCELL",
  "ORIGINAL",
  "OEM",
  "SOFT OLED",
  "HARD OLED",
  "GENÉRICO",
  "REACONDICIONADO",
];

/**
 * Ítem de una versión del presupuesto (vista del personal). Marca, calidad y proveedor son solo de los repuestos y
 * vienen en null en las versiones creadas antes de que existieran. `proveedorNombre` es el nombre al crear la versión.
 */
export type ItemPresupuesto = {
  descripcion: string;
  tipo: string;
  monto: number;
  marca?: string | null;
  calidad?: string | null;
  proveedorId?: string | null;
  proveedorNombre?: string | null;
  /** S30a: repuesto del stock (variante del producto); null si es "a comprar" o no es repuesto. */
  varianteId?: string | null;
  /** Unidades (1 si falta: versiones anteriores a S30a). */
  cantidad?: number;
  /** Lo que le cuesta al local (nunca lo ve el cliente). null = no hay, o no lo puede ver: lo aclara `tieneCosto`. */
  costoUnitario?: number | null;
  /** Hay un costo guardado, se vea o no. Puede faltar (servidor anterior): ahí el costo siempre se ve. */
  tieneCosto?: boolean;
};

/**
 * Ítem para crear una versión. Mano de obra: solo `tipo` y `monto` (el backend la guarda como "Mano de obra").
 * Repuesto "a comprar": además `descripcion`, `marca` y `proveedorId` obligatorios, `calidad` y `costoUnitario`
 * opcionales. Repuesto del stock: `varianteId` y `cantidad`; la descripción, la marca y el costo los pone el backend, y
 * con monto 0 también el precio (costo × cantidad × multiplicador).
 */
export type NuevoItemPresupuesto = {
  tipo: string;
  monto: number;
  descripcion?: string;
  marca?: string;
  calidad?: string;
  proveedorId?: string;
  varianteId?: string;
  cantidad?: number;
  costoUnitario?: number;
};

/**
 * Una versión del presupuesto. Nunca se edita: para cambiarlo se crea una versión nueva. Eliminarla es lógico: sigue
 * apareciendo en el listado de versiones con `eliminadaEn` (nunca es la vigente).
 */
export type VersionDePresupuesto = {
  id: string;
  numero: number;
  items: ItemPresupuesto[];
  total: number;
  creadoPor: string | null;
  creadoEn: string;
  /** true = aprobada, false = rechazada, null = todavía sin respuesta. */
  respuestaAprobada: boolean | null;
  respondidoEn: string | null;
  /** Nombre de quién del staff registró la respuesta. */
  respondidoPor: string | null;
  /** true si la respuesta la registró el cliente desde el portal (entonces `respondidoPor` no aplica). */
  respondidoDesdePortal: boolean;
  /** Fecha y hora (ISO) en que se eliminó; null (o ausente) si no está eliminada. */
  eliminadaEn?: string | null;
  /** Nombre de quién la eliminó. */
  eliminadaPor?: string | null;
  /** Fecha y hora (ISO) en que se envió al cliente; null (o ausente) = borrador, que el cliente no ve. */
  enviadaEn?: string | null;
  /** Nombre de quién la envió. */
  enviadaPor?: string | null;
};

export type TipoDesbloqueo = "pin" | "contrasena" | "patron";

export const NOMBRES_DESBLOQUEO: Record<TipoDesbloqueo, string> = {
  pin: "PIN",
  contrasena: "Contraseña",
  patron: "Patrón",
};

export type Persona = { id: string; nombre: string };

export type Orden = {
  id: string;
  numero: number;
  estado: string;
  cliente: { id: string; nombre: string; apellido: string; telefono: string };
  equipo: Dispositivo;
  problemaInformado: string;
  tiposReparacion: string[];
  otroTipoDescripcion: string | null;
  tecnico: Persona | null;
  fechaEstimadaEntrega: string | null;
  desbloqueoTipo: TipoDesbloqueo | null;
  creadoPor: string | null;
  creadoEn: string;
  checklist: Checklist;
  noEnciende: boolean;
  pruebas: string | null;
  diagnostico: string | null;
  mediciones: string | null;
  componentesAfectados: string[];
  trabajoRealizado: string | null;
  /** Privadas del taller: no las ve el cliente. */
  notasInternas: string | null;
  /** Código de la garantía elegida al entregar (null hasta que se entrega). */
  garantiaCodigo: string | null;
  /** Días de garantía (null hasta que se entrega o si fue sin garantía). */
  garantiaDias: number | null;
  /** Fecha "YYYY-MM-DD" en que vence la garantía (null si no hay garantía o todavía no se entregó). */
  garantiaVenceEn: string | null;
  /** Lo que se cobró al entregar (puede ser 0). */
  montoCobrado: number | null;
  /** Código del método de pago del cobro. */
  metodoPago: string | null;
  /** Fecha y hora (ISO) de la entrega; null mientras no se entregó. */
  entregadoEn: string | null;
  /** La versión de presupuesto de número más alto entre las no eliminadas (puede ser un borrador), o null. */
  presupuestoVigente: VersionDePresupuesto | null;
  /** Informe de "No realizarlo" (lo ve también el cliente); null si no hay. */
  informeNoRealizado?: string | null;
  /** Desde cuándo (ISO) corre el plazo de retiro de 30 días; null fuera de listo para retirar o devolución sin reparar. */
  plazoRetiroDesde?: string | null;
  /** Hasta cuándo (ISO) se puede retirar (30 días desde `plazoRetiroDesde`); null si no corre el plazo. */
  plazoRetiroHasta?: string | null;
  plazoVencido?: boolean;
  /** Datos que escribió la persona al pedir la reparación por la web (S23.4); solo para el personal. */
  solicitudWeb?: SolicitudWeb | null;
  /** Repuestos del stock reservados para la orden (S30a). Puede faltar en respuestas viejas: vale []. */
  repuestosReservados?: ReservaDeRepuesto[];
};

/** Estados de una reserva de repuesto (mismos códigos que el backend). */
export const ESTADOS_DE_RESERVA_DE_REPUESTO: { codigo: string; nombre: string }[] = [
  { codigo: "reservada", nombre: "Reservada" },
  { codigo: "consumida", nombre: "Consumida" },
  { codigo: "liberada", nombre: "Liberada" },
];

export const nombreDeEstadoDeReserva = (codigo: string) =>
  ESTADOS_DE_RESERVA_DE_REPUESTO.find((e) => e.codigo === codigo)?.nombre ?? codigo;

/**
 * Repuesto del stock reservado para la orden al aprobar el presupuesto. `cantidad` es lo que pide la reparación y
 * `cantidadReservada` lo que se pudo apartar: si es menos, queda `faltante` (hay que comprar o ajustar el stock).
 */
export type ReservaDeRepuesto = {
  id: string;
  descripcion: string;
  cantidad: number;
  cantidadReservada: number;
  estado: string;
  faltante: boolean;
  creadaEn: string;
  cerradaEn: string | null;
};

/**
 * Regla de precio del presupuesto (S30a-bis): cada repuesto se cobra a su costo × `multiplicadorRepuesto` y la mano de
 * obra tiene un monto base. Con `bloqueado`, el backend exige el precio de los repuestos y el técnico no lo puede cambiar.
 */
export type AjustesDePresupuesto = {
  /** null = no lo puede ver (falta `repuestos.ver_costos`): el precio del repuesto lo pone el sistema al guardar. */
  multiplicadorRepuesto: number | null;
  manoDeObraBase: number;
  bloqueado: boolean;
  actualizadoPor: string | null;
  actualizadoEn: string | null;
  /**
   * Quien mira escribe la mano de obra de cada presupuesto (`presupuestos.mano_de_obra`), aunque esté `bloqueado`. Sin eso vale la
   * base, o la que ya tenía el presupuesto. Ausente: un servidor anterior, donde la mano de obra también la regula `bloqueado`.
   */
  puedeCambiarManoDeObra?: boolean;
};

/** Escribir la mano de obra de cada presupuesto. */
export const PERMISO_MANO_DE_OBRA = "presupuestos.mano_de_obra";
/** Armar presupuestos: los roles que lo tienen son los que se listan en "Quién puede cambiar la mano de obra". */
export const PERMISO_ARMAR_PRESUPUESTOS = "presupuestos.gestionar";
export const LA_FIJA_EL_ADMINISTRADOR = "La mano de obra la fija el Administrador.";
export const PERMISO_AJUSTES_PRESUPUESTO = "presupuestos.ajustes";
export const PERMISO_AJUSTES_PRESUPUESTO_BLOQUEAR = "presupuestos.ajustes_bloquear";
/** Sin este permiso los costos de los repuestos y el multiplicador llegan en null. */
export const PERMISO_VER_COSTOS_DE_REPUESTOS = "repuestos.ver_costos";

/** Valores iniciales del local (los del backend), para mostrar algo mientras cargan los guardados. */
export const AJUSTES_POR_DEFECTO: AjustesDePresupuesto = {
  multiplicadorRepuesto: 2,
  manoDeObraBase: 20000,
  bloqueado: false,
  actualizadoPor: null,
  actualizadoEn: null,
};

/** Los mismos para quien no ve costos: sin multiplicador, así no aparece un precio que después no es. */
export const AJUSTES_POR_DEFECTO_SIN_COSTOS: AjustesDePresupuesto = { ...AJUSTES_POR_DEFECTO, multiplicadorRepuesto: null };

/** Cantidad máxima de un repuesto del stock en un ítem (la del backend). */
export const CANTIDAD_MAXIMA_REPUESTO = 20;

/** Precio sugerido de un repuesto: costo × cantidad × multiplicador, redondeado a 2 decimales (igual que el backend). */
export function precioSugerido(costoUnitario: number, cantidad: number, multiplicador: number): number {
  return Math.round(costoUnitario * cantidad * multiplicador * 100) / 100;
}

export function obtenerAjustesDePresupuesto(token: string, signal?: AbortSignal): Promise<AjustesDePresupuesto> {
  return apiGet<AjustesDePresupuesto>("/api/v1/reparaciones/presupuesto/ajustes", token, signal);
}

/**
 * `bloqueado`: undefined = no cambiarlo (es lo que manda quien no tiene permiso para bloquear). `multiplicadorRepuesto`:
 * igual, para quien no ve costos (mandar un número daría 403 `sin_permiso_costos`).
 */
export function actualizarAjustesDePresupuesto(
  token: string,
  datos: { multiplicadorRepuesto?: number; manoDeObraBase: number; bloqueado?: boolean },
): Promise<AjustesDePresupuesto> {
  return apiPut<AjustesDePresupuesto>("/api/v1/reparaciones/presupuesto/ajustes", token, datos);
}

export type SolicitudWeb = {
  nombre: string;
  apellido: string;
  telefono: string;
  marca: string;
  modelo: string;
  creadaEn: string;
};

/** Datos técnicos que carga el técnico. El backend los reemplaza todos juntos: un campo en `null` se borra. */
export type DatosTecnicos = {
  pruebas: string | null;
  diagnostico: string | null;
  mediciones: string | null;
  componentesAfectados: string[];
  trabajoRealizado: string | null;
  notasInternas: string | null;
};

export type OrdenResumen = {
  id: string;
  numero: number;
  estado: string;
  clienteId: string;
  cliente: string;
  equipo: string;
  tecnico: string | null;
  fechaEstimadaEntrega: string | null;
  creadoEn: string;
  esPedidoWeb?: boolean;
  plazoRetiroHasta?: string | null;
  plazoVencido?: boolean;
};

export type NuevaOrden = {
  clienteId: string;
  dispositivoId?: string;
  equipoNuevo?: { marca: string; modelo: string; almacenamiento?: string; color?: string; imeiSerie?: string };
  problemaInformado: string;
  tiposReparacion: string[];
  otroTipoDescripcion?: string;
  tecnicoId?: string;
  fechaEstimadaEntrega?: string;
  desbloqueoTipo?: TipoDesbloqueo;
  desbloqueoValor?: string;
  checklist?: { items: Record<string, boolean>; saludBateria?: number; notas?: string };
  /** Id del envío (`EnvioUnico`): repetirlo no registra dos veces. Con otro contenido, 409 `operacion_repetida`. */
  operacionId?: string;
};

export function listarOrdenes(
  token: string,
  {
    clienteId,
    page = 1,
    tecnicoId,
    soloActivas,
    plazoVencido,
    pendiente,
  }: {
    clienteId?: string;
    page?: number;
    tecnicoId?: string;
    soloActivas?: boolean;
    plazoVencido?: boolean;
    /** `entregar`: terminadas o sin reparar que esperan que las retiren. */
    pendiente?: string;
  },
  signal?: AbortSignal,
): Promise<Pagina<OrdenResumen>> {
  const params = new URLSearchParams({ page: String(page), pageSize: "20" });
  if (clienteId) params.set("clienteId", clienteId);
  if (tecnicoId) params.set("tecnicoId", tecnicoId);
  if (soloActivas !== undefined) params.set("soloActivas", String(soloActivas));
  if (plazoVencido !== undefined) params.set("plazoVencido", String(plazoVencido));
  if (pendiente) params.set("pendiente", pendiente);
  return apiGet<Pagina<OrdenResumen>>(`/api/v1/reparaciones?${params}`, token, signal);
}

export function obtenerOrden(token: string, id: string, signal?: AbortSignal): Promise<Orden> {
  return apiGet<Orden>(`/api/v1/reparaciones/${encodeURIComponent(id)}`, token, signal);
}

export function recibirEquipo(token: string, datos: NuevaOrden): Promise<Orden> {
  return apiPost<Orden>("/api/v1/reparaciones", token, datos);
}

const rutaDeOrden = (ordenId: string) => `/api/v1/reparaciones/${encodeURIComponent(ordenId)}`;

/** "Dispositivo recibido": a la espera de recibir → recibido. */
export function marcarRecibido(token: string, ordenId: string): Promise<Orden> {
  return apiPost<Orden>(`${rutaDeOrden(ordenId)}/recibir`, token, {});
}

/** "Empezar a diagnosticar": recibido → diagnosticando. */
export function iniciarDiagnostico(token: string, ordenId: string): Promise<Orden> {
  return apiPost<Orden>(`${rutaDeOrden(ordenId)}/diagnostico/iniciar`, token, {});
}

/** "No realizarlo": diagnosticando → devolución sin reparar, con el informe que verá el cliente. */
export function noRealizar(token: string, ordenId: string, informe: string): Promise<Orden> {
  return apiPost<Orden>(`${rutaDeOrden(ordenId)}/no-realizar`, token, { informe });
}

/** "Reparación terminada": aprobado → listo para retirar, confirmando que se volvió a testear. */
export function terminarReparacion(token: string, ordenId: string): Promise<Orden> {
  return apiPost<Orden>(`${rutaDeOrden(ordenId)}/terminar`, token, { confirmaTesteo: true });
}

/** Cancelar: a la espera de recibir o recibido → cancelado. Solo administración. */
export function cancelarOrden(token: string, ordenId: string): Promise<Orden> {
  return apiPost<Orden>(`${rutaDeOrden(ordenId)}/cancelar`, token, {});
}

/** Reemplaza los datos técnicos de la orden: hay que mandar siempre los seis campos (lo que no se manda se borra). */
export function actualizarDatosTecnicos(token: string, ordenId: string, datos: DatosTecnicos): Promise<Orden> {
  return apiPut<Orden>(`/api/v1/reparaciones/${encodeURIComponent(ordenId)}/datos-tecnicos`, token, datos);
}

/**
 * Crea una versión nueva del presupuesto (nunca se edita una existente): borrador (`enviar` false, el cliente no lo ve)
 * o "Guardar y enviar" (pasa a esperar la aprobación del cliente).
 */
export function crearVersionPresupuesto(
  token: string,
  ordenId: string,
  items: NuevoItemPresupuesto[],
  enviar: boolean,
): Promise<Orden> {
  return apiPost<Orden>(`${rutaDeOrden(ordenId)}/presupuestos`, token, { items, enviar });
}

/** Envía al cliente la versión vigente, que es un borrador; la orden pasa a esperar su aprobación. */
export function enviarPresupuesto(token: string, ordenId: string): Promise<Orden> {
  return apiPost<Orden>(`${rutaDeOrden(ordenId)}/presupuestos/vigente/enviar`, token, {});
}

/** Todas las versiones de presupuesto de la orden (también las eliminadas), de la más nueva a la más vieja. */
export function listarVersionesPresupuesto(token: string, ordenId: string, signal?: AbortSignal): Promise<VersionDePresupuesto[]> {
  return apiGet<VersionDePresupuesto[]>(`/api/v1/reparaciones/${encodeURIComponent(ordenId)}/presupuestos`, token, signal);
}

/**
 * Elimina la versión vigente del presupuesto (queda registrada como eliminada) y devuelve la orden: la vigente pasa a
 * ser la anterior, si hay, y la orden puede volver a otro estado. No se puede si está aprobada.
 */
export function eliminarPresupuestoVigente(token: string, ordenId: string): Promise<Orden> {
  return apiDelete<Orden>(`/api/v1/reparaciones/${encodeURIComponent(ordenId)}/presupuestos/vigente`, token);
}

/** Aprueba o rechaza la versión vigente del presupuesto; la orden puede cambiar de estado. */
export function responderPresupuesto(token: string, ordenId: string, aprobado: boolean): Promise<Orden> {
  return apiPost<Orden>(`/api/v1/reparaciones/${encodeURIComponent(ordenId)}/presupuestos/respuesta`, token, { aprobado });
}

/**
 * "Dispositivo entregado": registra garantía y cobro, y pasa la orden a "entregado" (solo desde ESTADOS_ENTREGABLES).
 * En una devolución sin reparar va sin garantía (null) y el cobro es opcional (monto y método en null).
 */
export function entregarOrden(
  token: string,
  ordenId: string,
  datos: { garantiaCodigo: string | null; montoCobrado: number | null; metodoPago: string | null },
): Promise<Orden> {
  return apiPost<Orden>(`/api/v1/reparaciones/${encodeURIComponent(ordenId)}/entrega`, token, datos);
}

/** Igual formato que usa el backend para mostrar montos en pesos argentinos. */
export function formatearMonto(monto: number): string {
  return new Intl.NumberFormat("es-AR", { style: "currency", currency: "ARS" }).format(monto);
}

export function listarTecnicos(token: string, signal?: AbortSignal): Promise<Persona[]> {
  return apiGet<Persona[]>("/api/v1/reparaciones/tecnicos", token, signal);
}

/** El backend deja registrado quién lo vio. */
export function verDesbloqueo(token: string, id: string): Promise<{ tipo: TipoDesbloqueo; valor: string }> {
  return apiPost<{ tipo: TipoDesbloqueo; valor: string }>(`/api/v1/reparaciones/${encodeURIComponent(id)}/desbloqueo`, token, {});
}

/** Sube una foto del equipo (JPG, PNG o WebP, hasta 10 MB; hasta 10 por orden). */
export function subirFoto(token: string, ordenId: string, archivo: File): Promise<Foto> {
  const datos = new FormData();
  datos.append("foto", archivo);
  return apiPostForm<Foto>(`/api/v1/reparaciones/${encodeURIComponent(ordenId)}/fotos`, token, datos);
}

export function listarFotos(token: string, ordenId: string, signal?: AbortSignal): Promise<Foto[]> {
  return apiGet<Foto[]>(`/api/v1/reparaciones/${encodeURIComponent(ordenId)}/fotos`, token, signal);
}

/**
 * Quita una foto de la orden (el backend la marca como quitada y lo deja en el historial). Con la orden entregada o
 * cancelada responde 409 `fotos_no_editables`.
 */
export function quitarFoto(token: string, ordenId: string, fotoId: string): Promise<void> {
  return apiDelete(`/api/v1/reparaciones/${encodeURIComponent(ordenId)}/fotos/${encodeURIComponent(fotoId)}`, token);
}

/** Descarga la foto y devuelve una URL de objeto local para mostrarla (hay que revocarla al dejar de usarla). */
export async function obtenerFotoUrl(token: string, ordenId: string, fotoId: string, signal?: AbortSignal): Promise<string> {
  const blob = await apiGetBlob(`/api/v1/reparaciones/${encodeURIComponent(ordenId)}/fotos/${encodeURIComponent(fotoId)}`, token, signal);
  return URL.createObjectURL(blob);
}

export function formatearFecha(fecha: string): string {
  const [anio, mes, dia] = fecha.split("-").map(Number);
  return new Intl.DateTimeFormat("es-AR", { dateStyle: "long" }).format(new Date(anio, mes - 1, dia));
}

/** Fecha de un timestamp ISO (plazo de retiro y alta del pedido web) en la zona del navegador. */
export function formatearFechaHora(iso: string): string {
  return new Intl.DateTimeFormat("es-AR", { dateStyle: "long" }).format(new Date(iso));
}

export const AVISO_FECHA_ESTIMADA =
  "Es orientativa: se calcula con lo que cuenta el cliente. Si al revisar el equipo aparecen otros problemas (por ejemplo, si llegó sin encender y no se pudo probar), la fecha puede cambiar y se le avisa.";

/** Mismo catálogo que el backend (`ItemsDeChecklist.Catalogo`): código, grupo y texto para la pantalla. */
export const CHECKLIST_CATALOGO: { codigo: string; grupo: string; nombre: string }[] = [
  { codigo: "enciende", grupo: "Encendido", nombre: "Enciende" },
  { codigo: "carga", grupo: "Encendido", nombre: "Carga" },
  { codigo: "pantalla", grupo: "Encendido", nombre: "La pantalla da imagen" },
  { codigo: "tactil", grupo: "Encendido", nombre: "El táctil responde" },
  { codigo: "camara_trasera", grupo: "Funciones", nombre: "Cámara trasera" },
  { codigo: "camara_frontal", grupo: "Funciones", nombre: "Cámara frontal" },
  { codigo: "face_id", grupo: "Funciones", nombre: "Face ID / Touch ID" },
  { codigo: "microfono", grupo: "Funciones", nombre: "Micrófono" },
  { codigo: "parlante", grupo: "Funciones", nombre: "Parlante" },
  { codigo: "auricular", grupo: "Funciones", nombre: "Auricular (llamadas)" },
  { codigo: "senal", grupo: "Funciones", nombre: "Señal" },
  { codigo: "wifi", grupo: "Funciones", nombre: "Wi-Fi" },
  { codigo: "botones", grupo: "Funciones", nombre: "Botones" },
  { codigo: "icloud", grupo: "Batería y cuenta", nombre: "iCloud / Buscar mi iPhone activo" },
  { codigo: "sim", grupo: "Batería y cuenta", nombre: "Trae chip / SIM" },
];

/** Ítem del checklist que, si se marca que no funciona, impide estimar una fecha de entrega. */
export const ITEM_ENCIENDE = "enciende";

/** Mismo texto que el backend (`ItemsDeChecklist.RazonSinFecha`). */
export const RAZON_SIN_FECHA = "No enciende y no se puede determinar la falla en su totalidad.";

export type Checklist = {
  items: Record<string, boolean>;
  saludBateria: number | null;
  notas: string | null;
};

export type Foto = { id: string; creadoEn: string };
