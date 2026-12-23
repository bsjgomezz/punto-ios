import type { Pagina } from "@/features/clientes/api";
import { textoDeVencimiento } from "@/features/pedidos/api";
import { rechazoDePrecio } from "@/features/precios/reglas";
import { ApiError, apiGet, apiPost, apiPut } from "@/lib/api/client";
import type { Celular } from "./api";

/** Estados de una reserva (backend: `ReservaDeCelular`). */
export const ESTADOS_DE_RESERVA = [
  { codigo: "activa", nombre: "Activa" },
  { codigo: "convertida", nombre: "Vendida" },
  { codigo: "vencida", nombre: "Vencida" },
  { codigo: "cancelada", nombre: "Cancelada" },
] as const;

/** Qué pasó con la seña: pendiente (reserva activa), por decidir (venció o se canceló), devuelta, retenida o aplicada. */
export const DESTINOS_DE_SENA = [
  { codigo: "pendiente", nombre: "Pendiente" },
  { codigo: "por_decidir", nombre: "Por decidir" },
  { codigo: "devuelta", nombre: "Devuelta" },
  { codigo: "retenida", nombre: "Retenida" },
  { codigo: "aplicada", nombre: "Aplicada a la venta" },
] as const;

const nombreEn = (lista: readonly { codigo: string; nombre: string }[], codigo: string) =>
  lista.find((e) => e.codigo === codigo)?.nombre ?? codigo;

export const nombreDeEstadoReserva = (codigo: string) => nombreEn(ESTADOS_DE_RESERVA, codigo);
export const nombreDeDestinoSena = (codigo: string) => nombreEn(DESTINOS_DE_SENA, codigo);

/** Límites del backend: ajustes por local, nota de la reserva, motivo de cancelación y plazo máximo de una reserva. */
export const LIMITES_RESERVA = {
  porcentajeMin: 0,
  porcentajeMax: 100,
  horasMin: 1,
  horasMax: 720,
  notaMax: 500,
  motivoMin: 3,
  motivoMax: 200,
  diasMaximos: 30,
} as const;

export type ClienteDeReserva = { id: string; nombre: string; telefono: string };

export type Reserva = {
  id: string;
  cliente: ClienteDeReserva;
  precioAcordado: number;
  montoSena: number;
  metodoPagoSena: string;
  creadaEn: string;
  venceEn: string;
  estado: string;
  destinoSena: string;
  nota: string | null;
  motivoCancelacion: string | null;
};

/** Pedido de la tienda que reservó o compró el celular. */
export type PedidoDelCelular = { id: string; numero: string };

/** `costoTotal` y `ganancia` solo llegan con `celulares.ver_costos` (null mientras la venta no tenga costo). */
export type Venta = {
  id: string;
  cliente: ClienteDeReserva | null;
  precioFinal: number;
  senaAplicada: number;
  saldo: number;
  metodoPagoSaldo: string | null;
  garantia: string;
  garantiaVenceEn: string | null;
  vendidaEn: string;
  costoTotal?: number | null;
  ganancia?: number | null;
  /** Pedido del que salió la venta; null en una venta a mano y ausente en una API anterior. */
  pedido?: PedidoDelCelular | null;
  /** Venta de mostrador en la que se cobró; null si se vendió desde su ficha y ausente en una API anterior. */
  ventaMostradorId?: string | null;
};

/** Datos del equipo que suman los resúmenes de reservas y ventas. */
export type EquipoDeResumen = {
  celularId: string;
  marca: string;
  modelo: string;
  almacenamiento: string;
  color: string | null;
};

export type ReservaResumen = Reserva & EquipoDeResumen;
export type VentaResumen = Venta & EquipoDeResumen;

export type AjustesReservas = { porcentajeSena: number; horasDeReserva: number };

export type NuevaReserva = {
  clienteId: string;
  montoSena: number;
  metodoPagoSena: string;
  venceEn?: string;
  nota?: string;
};

export type NuevaVenta = {
  clienteId?: string;
  precioFinal: number;
  metodoPagoSaldo?: string;
  garantia: string;
};

/** Filtros de la lista de reservas: activas (vence primero), señas por decidir o todas. */
export type FiltroReservas = "activas" | "por_decidir" | "todas";

const BASE = "/api/v1/celulares";
const ruta = (id: string) => `${BASE}/${encodeURIComponent(id)}`;

export function obtenerAjustesReservas(token: string, signal?: AbortSignal): Promise<AjustesReservas> {
  return apiGet<AjustesReservas>(`${BASE}/ajustes-reservas`, token, signal);
}

/** Pide `celulares.vender` y `celulares.ver_costos`. 400 por campo si algún valor está fuera de rango. */
export function guardarAjustesReservas(token: string, ajustes: AjustesReservas): Promise<AjustesReservas> {
  return apiPut<AjustesReservas>(`${BASE}/ajustes-reservas`, token, ajustes);
}

export function reservarCelular(token: string, id: string, datos: NuevaReserva): Promise<Celular> {
  return apiPost<Celular>(`${ruta(id)}/reserva`, token, datos);
}

export function extenderReserva(token: string, id: string, venceEn: string): Promise<Celular> {
  return apiPut<Celular>(`${ruta(id)}/reserva/vencimiento`, token, { venceEn });
}

export function cancelarReserva(token: string, id: string, motivo: string): Promise<Celular> {
  return apiPost<Celular>(`${ruta(id)}/reserva/cancelar`, token, { motivo });
}

export function decidirSena(token: string, reservaId: string, destino: "devuelta" | "retenida"): Promise<Reserva> {
  return apiPost<Reserva>(`${BASE}/reservas/${encodeURIComponent(reservaId)}/sena`, token, { destino });
}

export function venderCelular(token: string, id: string, datos: NuevaVenta): Promise<Celular> {
  return apiPost<Celular>(`${ruta(id)}/venta`, token, datos);
}

export function listarReservas(
  token: string,
  { estado, page, pageSize }: { estado: FiltroReservas; page: number; pageSize?: number },
  signal?: AbortSignal,
): Promise<Pagina<ReservaResumen>> {
  const params = new URLSearchParams({ estado, page: String(page) });
  if (pageSize) params.set("pageSize", String(pageSize));
  return apiGet<Pagina<ReservaResumen>>(`${BASE}/reservas?${params}`, token, signal);
}

/** `desde` y `hasta` son fechas "AAAA-MM-DD" (vacías = sin límite). */
export function listarVentas(
  token: string,
  { desde, hasta, page, pageSize }: { desde: string; hasta: string; page: number; pageSize?: number },
  signal?: AbortSignal,
): Promise<Pagina<VentaResumen>> {
  const params = new URLSearchParams();
  if (desde) params.set("desde", desde);
  if (hasta) params.set("hasta", hasta);
  params.set("page", String(page));
  if (pageSize) params.set("pageSize", String(pageSize));
  return apiGet<Pagina<VentaResumen>>(`${BASE}/ventas?${params}`, token, signal);
}

/** "vence en 5 h", "vence en menos de 1 h" o "vencida" para una reserva activa; `ahora` en ms. */
export function textoDeVencimientoDeReserva(venceEn: string, ahora: number): string | null {
  const texto = textoDeVencimiento(venceEn, ahora);
  return texto === "venció" ? "vencida" : texto;
}

/** Monto en centavos (entero), para sumar y restar sin errores de coma flotante. */
const centavos = (monto: number) => Math.round(monto * 100);

/** Seña sugerida: el porcentaje del precio, redondeada al centavo. */
export function senaSugerida(precio: number, porcentaje: number): number {
  return Math.round(precio * porcentaje) / 100;
}

/** Saldo que queda por cobrar al vender: precio final menos la seña ya cobrada (puede dar negativo; quien llama avisa). */
export function calcularSaldo(precioFinal: number, senaAplicada: number): number {
  return (centavos(precioFinal) - centavos(senaAplicada)) / 100;
}

const dosDigitos = (n: number) => String(n).padStart(2, "0");

/** Valor para un `<input type="datetime-local">` en la hora local: "AAAA-MM-DDTHH:mm". */
export function paraCampoFechaHora(fecha: Date): string {
  return `${fecha.getFullYear()}-${dosDigitos(fecha.getMonth() + 1)}-${dosDigitos(fecha.getDate())}T${dosDigitos(
    fecha.getHours(),
  )}:${dosDigitos(fecha.getMinutes())}`;
}

/** Fecha de un `<input type="datetime-local">` (hora local), o null si está vacío o no es válido. */
export function deCampoFechaHora(valor: string): Date | null {
  if (!/^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}/.test(valor)) return null;
  const fecha = new Date(valor);
  return Number.isNaN(fecha.getTime()) ? null : fecha;
}

const HORA_MS = 3_600_000;
const DIA_MS = 24 * HORA_MS;

/** Vencimiento propuesto: dentro de `horas` desde `desde`. */
export const vencimientoEn = (desde: number, horas: number) => new Date(desde + horas * HORA_MS);

/** Último vencimiento posible: 30 días después de creada la reserva (o de ahora, si todavía no existe). */
export const vencimientoMaximo = (desde: number) => desde + LIMITES_RESERVA.diasMaximos * DIA_MS;

/** Resultado de un error de reserva o venta: el mensaje y si hay que volver a leer la ficha (cambió mientras tanto). */
export type ErrorDeReserva = { mensaje: string; recargar: boolean; codigo?: string };

const MENSAJES: Record<string, { mensaje: string; recargar?: boolean }> = {
  celular_no_disponible: {
    mensaje: "El celular ya no está disponible: se reservó, se vendió o venció su reserva mientras tanto. Actualizamos la ficha.",
    recargar: true,
  },
  sin_precio: { mensaje: "El celular no tiene precio de venta: hay que ponérselo antes de reservarlo o venderlo." },
  sena_invalida: { mensaje: "La seña tiene que ser mayor a cero y no puede superar el precio del celular." },
  vencimiento_invalido: {
    mensaje: `El vencimiento tiene que ser posterior a ahora y dentro de los ${LIMITES_RESERVA.diasMaximos} días desde que se hizo la reserva.`,
  },
  reserva_inexistente: { mensaje: "La reserva ya no existe. Actualizamos la ficha.", recargar: true },
  reserva_no_activa: {
    mensaje: "La reserva ya no está activa: venció, se canceló o se vendió el celular. Actualizamos la ficha.",
    recargar: true,
  },
  sena_ya_decidida: { mensaje: "Ya se había marcado qué pasó con esa seña. Actualizamos la ficha.", recargar: true },
  ficha_anulada: { mensaje: "La ficha de ese cliente está anulada por duplicada: buscá y elegí la ficha vigente." },
  precio_menor_que_sena: { mensaje: "El precio final no puede ser menor que la seña ya cobrada." },
  metodo_pago_requerido: { mensaje: "Elegí el método de pago." },
  garantia_invalida: { mensaje: "Elegí una garantía de la lista." },
  reservado_por_pedido: {
    mensaje: "Un cliente lo compró desde la tienda: está reservado por un pedido. Actualizamos la ficha.",
    recargar: true,
  },
  usar_reserva: { mensaje: 'Para reservar el celular usá "Reservar" en la sección Reserva y venta.' },
  usar_venta: { mensaje: 'Para vender el celular usá "Vender" en la sección Reserva y venta.' },
};

/** Traduce un error de las acciones de reserva y venta a un mensaje claro (por `codigo`, luego por estado HTTP). */
export function errorDeReserva(error: unknown, porDefecto: string): ErrorDeReserva {
  if (!(error instanceof ApiError)) return { mensaje: porDefecto, recargar: false };
  // El precio cambió con la ficha abierta: se cierra el formulario y se vuelve a leer.
  const precio = rechazoDePrecio(error);
  if (precio) return { mensaje: `${precio.mensaje} Actualizamos la ficha.`, recargar: true, codigo: "precio_no_permitido" };
  if (error.status === 403) return { mensaje: "Tu rol no permite reservar ni vender celulares.", recargar: false };
  const codigo = typeof error.problem?.codigo === "string" ? error.problem.codigo : undefined;
  const conocido = codigo ? MENSAJES[codigo] : undefined;
  if (conocido) return { mensaje: conocido.mensaje, recargar: conocido.recargar ?? false, codigo };
  if (error.status === 404) return { mensaje: "No se encontró el celular. Actualizamos la ficha.", recargar: true, codigo };
  if (error.problem?.title) return { mensaje: error.problem.title, recargar: false, codigo };
  return { mensaje: porDefecto, recargar: false, codigo };
}
