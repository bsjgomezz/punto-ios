import type { Pagina } from "@/features/clientes/api";
import { apiGet, apiPost } from "@/lib/api/client";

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

export const ENTREGAS = [
  { codigo: "retiro", nombre: "Retiro en el local" },
  { codigo: "envio", nombre: "Envío" },
] as const;

export const CANCELADO_POR = [
  { codigo: "cliente", nombre: "El cliente" },
  { codigo: "local", nombre: "El local" },
  { codigo: "vencimiento", nombre: "Venció la reserva" },
] as const;

/** Motivo de cancelación del local (backend: `PedidoDeTienda`). */
export const MOTIVO = { min: 3, max: 200 } as const;

const nombreEn = (lista: readonly { codigo: string; nombre: string }[], codigo: string) =>
  lista.find((e) => e.codigo === codigo)?.nombre ?? codigo;

export const nombreDeEstadoPedido = (codigo: string) => nombreEn(ESTADOS_DE_PEDIDO, codigo);
export const nombreDeEntrega = (codigo: string) => nombreEn(ENTREGAS, codigo);
export const nombreDeCanceladoPor = (codigo: string) => nombreEn(CANCELADO_POR, codigo);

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
};

export type FiltrosPedidos = { estado: string; q: string; page: number };

const BASE = "/api/v1/pedidos";
const ruta = (id: string) => `${BASE}/${encodeURIComponent(id)}`;

/** Activos primero (pendientes por vencimiento, luego preparados) y el resto por fecha, el más nuevo primero. */
export function listarPedidos(token: string, filtros: FiltrosPedidos, signal?: AbortSignal): Promise<Pagina<PedidoPanelResumen>> {
  const params = new URLSearchParams();
  if (filtros.estado) params.set("estado", filtros.estado);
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
 * 409 `transicion_invalida`, `stock_insuficiente` o `cobro_requerido` (entregar sin monto o método); 400
 * `motivo_requerido` si cancela sin motivo, `monto_invalido` o `metodo_pago_invalido` si el cobro no sirve.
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

/** "vence en 5 h", "vence en menos de 1 h" o "venció" para un pendiente; `ahora` en ms. */
export function textoDeVencimiento(venceEn: string, ahora: number = Date.now()): string | null {
  const vence = new Date(venceEn).getTime();
  if (Number.isNaN(vence)) return null;
  const restante = vence - ahora;
  if (restante <= 0) return "venció";
  const horas = Math.floor(restante / 3_600_000);
  return horas < 1 ? "vence en menos de 1 h" : `vence en ${horas} h`;
}
