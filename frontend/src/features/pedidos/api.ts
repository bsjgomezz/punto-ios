import type { Pagina } from "@/features/clientes/api";
import type { ComprobanteDto, EstadoDePago, FormaDePago } from "@/features/tienda/carrito/api";
import { apiGet, apiGetBlob, apiPost } from "@/lib/api/client";

/** Estados de un pedido de la tienda: pendiente → preparado → entregado; pendiente → entregado; activos → cancelado. */
export const ESTADOS_DE_PEDIDO = [
  { codigo: "pendiente", nombre: "Pendiente" },
  { codigo: "preparado", nombre: "Preparado" },
  { codigo: "entregado", nombre: "Entregado" },
  { codigo: "cancelado", nombre: "Cancelado" },
] as const;

/**
 * Filtros del listado del panel. "Activos" (pendiente + preparado) es el de entrada y viaja como `estado=activos`;
 * "Todos" no manda `estado`.
 */
export const FILTROS_DE_ESTADO = [
  { valor: "activos", nombre: "Activos" },
  { valor: "pendiente", nombre: "Pendientes" },
  { valor: "preparado", nombre: "Preparados" },
  { valor: "entregado", nombre: "Entregados" },
  { valor: "cancelado", nombre: "Cancelados" },
  { valor: "", nombre: "Todos" },
] as const;

export const FILTRO_POR_DEFECTO = "activos";

/** Filtros por estado del pago. "Todos" no manda `pago`; "Sin pagar" no trae entregados ni cancelados. */
export const FILTROS_DE_PAGO = [
  { valor: "", nombre: "Todos" },
  { valor: "informado", nombre: "Pagos para revisar" },
  { valor: "sin_pagar", nombre: "Sin pagar" },
  { valor: "pagado", nombre: "Pagados" },
  { valor: "a_devolver", nombre: "A devolver" },
] as const;

/** Con qué se pagó, al registrar un pago a mano (backend: `MediosDePago`). */
export const MEDIOS_DE_PAGO = [
  { codigo: "transferencia", nombre: "Transferencia" },
  { codigo: "efectivo", nombre: "Efectivo" },
  { codigo: "otro", nombre: "Otro" },
] as const;

export const ENTREGAS = [
  { codigo: "retiro", nombre: "Retiro en el local" },
  { codigo: "envio", nombre: "Envío" },
] as const;

export const CANCELADO_POR = [
  { codigo: "cliente", nombre: "El cliente" },
  { codigo: "local", nombre: "El local" },
  { codigo: "vencimiento", nombre: "Venció la reserva" },
] as const;

/** Motivo de cancelación del local y del rechazo de un comprobante (backend: `PedidoDeTienda`). */
export const MOTIVO = { min: 3, max: 200 } as const;

const nombreEn = (lista: readonly { codigo: string; nombre: string }[], codigo: string) =>
  lista.find((e) => e.codigo === codigo)?.nombre ?? codigo;

export const nombreDeEstadoPedido = (codigo: string) => nombreEn(ESTADOS_DE_PEDIDO, codigo);
export const nombreDeEntrega = (codigo: string) => nombreEn(ENTREGAS, codigo);
export const nombreDeCanceladoPor = (codigo: string) => nombreEn(CANCELADO_POR, codigo);
export const nombreDeMedioDePago = (codigo: string) => nombreEn(MEDIOS_DE_PAGO, codigo);

/** Método con el que arranca el cobro al entregar un pedido ya pagado; vacío si hay que elegirlo. */
export function metodoDeCobroSugerido(medio: string | null): string {
  if (medio === "transferencia") return "transferencia_bancaria";
  return medio === "efectivo" ? "efectivo" : "";
}

export type EstadoDestino = "preparado" | "entregado" | "cancelado";

/** Transiciones que el panel ofrece desde cada estado (mismas reglas que el backend; si no, 409 `transicion_invalida`). */
export function transicionesDePedido(estado: string): EstadoDestino[] {
  if (estado === "pendiente") return ["preparado", "entregado", "cancelado"];
  if (estado === "preparado") return ["entregado", "cancelado"];
  return [];
}

export type ItemDePedido = {
  varianteId: string;
  productoId: string;
  productoNombre: string;
  varianteNombre: string;
  precioUnitario: number;
  cantidad: number;
  subtotal: number;
};

export type PedidoPanelResumen = {
  id: string;
  numero: string;
  estado: string;
  entrega: string;
  total: number;
  cantidadDeUnidades: number;
  creadoEn: string;
  venceEn: string;
  cliente: { nombre: string; telefono: string };
  formaDePago: FormaDePago;
  estadoDePago: EstadoDePago;
};

export type ClienteDePedido = {
  cuentaClienteId: string;
  clienteId: string | null;
  nombre: string;
  telefono: string;
  localidad: string | null;
  provincia: string | null;
  email: string | null;
};

export type PedidoPanel = Omit<PedidoPanelResumen, "cliente"> & {
  direccion: string | null;
  nota: string | null;
  items: ItemDePedido[];
  preparadoEn: string | null;
  entregadoEn: string | null;
  canceladoEn: string | null;
  canceladoPor: string | null;
  motivoCancelacion: string | null;
  cliente: ClienteDePedido;
  medioDePago: string | null;
  pagadoEn: string | null;
  devueltoEn: string | null;
  /** En el orden en que se subieron: el último es el que se revisa. */
  comprobantes: ComprobanteDto[];
};

export type FiltrosPedidos = { estado: string; pago: string; q: string; page: number };

const BASE = "/api/v1/pedidos";
const ruta = (id: string) => `${BASE}/${encodeURIComponent(id)}`;

/** Activos primero (pendientes por vencimiento, luego preparados) y el resto por fecha, el más nuevo primero. */
export function listarPedidos(token: string, filtros: FiltrosPedidos, signal?: AbortSignal): Promise<Pagina<PedidoPanelResumen>> {
  const params = new URLSearchParams();
  if (filtros.estado) params.set("estado", filtros.estado);
  if (filtros.pago) params.set("pago", filtros.pago);
  if (filtros.q.trim()) params.set("q", filtros.q.trim());
  params.set("page", String(filtros.page));
  return apiGet<Pagina<PedidoPanelResumen>>(`${BASE}?${params}`, token, signal);
}

export function obtenerPedido(token: string, id: string, signal?: AbortSignal): Promise<PedidoPanel> {
  return apiGet<PedidoPanel>(ruta(id), token, signal);
}

/** Cobro que se anota al entregar (S31): monto mayor a cero y código de método de pago. */
export type CobroDePedido = { montoCobrado: number; metodoPago: string };

/** Lo que acompaña al cambio de estado: el motivo al cancelar o el cobro al entregar. */
export type DatosDeCambio = { motivo?: string; cobro?: CobroDePedido };

/**
 * 409 `transicion_invalida`, `stock_insuficiente`, `cobro_requerido` (entregar sin monto o método) o `pago_por_revisar`
 * (entregar o cancelar con un comprobante sin revisar); 400 `motivo_requerido` si cancela sin motivo, `monto_invalido` o
 * `metodo_pago_invalido` si el cobro no sirve.
 */
export function cambiarEstadoDePedido(token: string, id: string, estado: EstadoDestino, datos: DatosDeCambio = {}): Promise<PedidoPanel> {
  const cuerpo: Record<string, unknown> = { estado };
  if (datos.motivo !== undefined) cuerpo.motivo = datos.motivo;
  if (datos.cobro) {
    cuerpo.montoCobrado = datos.cobro.montoCobrado;
    cuerpo.metodoPago = datos.cobro.metodoPago;
  }
  return apiPost<PedidoPanel>(`${ruta(id)}/estado`, token, cuerpo);
}

/**
 * Acepta el comprobante `comprobanteId`, el que se revisó: queda pagado por transferencia. 409 `pago_no_informado` o
 * `comprobante_desactualizado` (el cliente subió otro: no cambia nada).
 */
export function confirmarPago(token: string, id: string, comprobanteId: string): Promise<PedidoPanel> {
  return apiPost<PedidoPanel>(`${ruta(id)}/pago/confirmar`, token, { comprobanteId });
}

/** Rechaza el comprobante revisado; el cliente ve el motivo. 400 `motivo_requerido` / `motivo_invalido`; 409 como al confirmar. */
export function rechazarComprobante(token: string, id: string, comprobanteId: string, motivo: string): Promise<PedidoPanel> {
  return apiPost<PedidoPanel>(`${ruta(id)}/pago/rechazar`, token, { comprobanteId, motivo });
}

/** Registra un pago sin comprobante. 400 `medio_invalido`; 409 `pago_ya_registrado`, `pago_por_revisar` o `transicion_invalida`. */
export function registrarPago(token: string, id: string, medio: string): Promise<PedidoPanel> {
  return apiPost<PedidoPanel>(`${ruta(id)}/pago/registrar`, token, { medio });
}

/** Anota que ya se devolvió el pago de un pedido cancelado. 409 `sin_devolucion_pendiente`. */
export function registrarDevolucion(token: string, id: string): Promise<PedidoPanel> {
  return apiPost<PedidoPanel>(`${ruta(id)}/pago/devolucion`, token, {});
}

export function obtenerComprobanteDePedido(
  token: string,
  id: string,
  comprobanteId: string,
  signal?: AbortSignal,
): Promise<Blob> {
  return apiGetBlob(`${ruta(id)}/comprobantes/${encodeURIComponent(comprobanteId)}`, token, signal);
}

/** "vence en 5 h", "vence en menos de 1 h" o "venció" para un pendiente; `ahora` en ms. */
export function textoDeVencimiento(venceEn: string, ahora: number = Date.now()): string | null {
  const vence = new Date(venceEn).getTime();
  if (Number.isNaN(vence)) return null;
  const restante = vence - ahora;
  if (restante <= 0) return "venció";
  const horas = Math.floor(restante / 3_600_000);
  return horas < 1 ? "vence en menos de 1 h" : `vence en ${horas} h`;
}
