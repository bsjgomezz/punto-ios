import { ApiError, apiGet, apiGetBlob, apiPost, apiPostForm, apiPostPublico, apiPut } from "@/lib/api/client";
import { RUTA_TIENDA } from "../api";

/** Una línea del carrito tal como se guarda: solo la variante y la cantidad (los precios los da el servidor). */
export type LineaCarrito = { varianteId: string; cantidad: number };

/** Problema de una fila del carrito (S23.10). */
export type ProblemaDeItem = "sin_stock" | "no_disponible" | "cantidad_reducida";

export type ItemCarritoDto = {
  varianteId: string;
  productoId: string;
  productoNombre: string;
  varianteNombre: string;
  /** Portada del producto, o null. */
  fotoId: string | null;
  precio: number;
  cantidad: number;
  subtotal: number;
  /** min(Disponible, 10); 0 sin stock o si ya no se vende. */
  cantidadMaxima: number;
  problema: ProblemaDeItem | null;
};

export type CarritoDto = {
  items: ItemCarritoDto[];
  /** Solo ítems sin problema o con `cantidad_reducida` (ya ajustada). */
  total: number;
  hayProblemas: boolean;
};

export const CARRITO_VACIO: CarritoDto = { items: [], total: 0, hayProblemas: false };

export type EstadoPedido = "pendiente" | "preparado" | "entregado" | "cancelado";
export type Entrega = "retiro" | "envio";
export type FormaDePago = "whatsapp" | "transferencia";
export type EstadoDePago = "sin_pagar" | "informado" | "pagado" | "rechazado" | "a_devolver" | "devuelto";

/** Un comprobante de transferencia que subió el cliente (se guardan todos, también los rechazados). */
export type ComprobanteDto = {
  id: string;
  tipoContenido: string;
  subidoEn: string;
  estado: "pendiente" | "aceptado" | "rechazado";
  motivoRechazo: string | null;
  revisadoEn: string | null;
};

/** Cuenta del local para transferir. */
export type DatosParaTransferirDto = {
  alias: string;
  cbu: string;
  titular: string;
  banco: string;
  cuit: string | null;
};

export type OpcionesDePago = { transferenciaDisponible: boolean; horasDeReserva: number };

export type PedidoResumenDto = {
  id: string;
  numero: string;
  estado: EstadoPedido | string;
  entrega: Entrega | string;
  total: number;
  cantidadDeUnidades: number;
  creadoEn: string;
  venceEn: string;
  formaDePago: FormaDePago;
  estadoDePago: EstadoDePago;
};

export type ItemDePedidoDto = {
  varianteId: string;
  productoId: string;
  productoNombre: string;
  varianteNombre: string;
  precioUnitario: number;
  cantidad: number;
  subtotal: number;
};

export type PedidoDto = PedidoResumenDto & {
  direccion: string | null;
  nota: string | null;
  items: ItemDePedidoDto[];
  preparadoEn: string | null;
  entregadoEn: string | null;
  canceladoEn: string | null;
  canceladoPor: "cliente" | "local" | "vencimiento" | string | null;
  motivoCancelacion: string | null;
  medioDePago: "transferencia" | "efectivo" | "otro" | null;
  pagadoEn: string | null;
  devueltoEn: string | null;
  comprobantes: ComprobanteDto[];
  /** Solo si el local los tiene cargados y el pedido todavía admite un comprobante. */
  datosParaTransferir: DatosParaTransferirDto | null;
};

export type PaginaDePedidos = {
  items: PedidoResumenDto[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
};

export type DatosDelPedido = {
  entrega: Entrega;
  direccion: string | null;
  nota: string | null;
  totalVisto: number;
  formaDePago: FormaDePago;
};

const MI_CUENTA = "/api/v1/mi-cuenta";

/** Carrito del navegador con precios y problemas actuales. No guarda nada en el servidor. */
export function consultarCarritoPublico(lineas: LineaCarrito[], signal?: AbortSignal): Promise<CarritoDto> {
  return apiPostPublico<CarritoDto>(`${RUTA_TIENDA}/carrito`, { items: lineas }, signal);
}

export function obtenerCarrito(token: string, signal?: AbortSignal): Promise<CarritoDto> {
  return apiGet<CarritoDto>(`${MI_CUENTA}/carrito`, token, signal);
}

/** Reemplaza todo el carrito de la cuenta (cantidad 0 = quitar). */
export function reemplazarCarrito(token: string, lineas: LineaCarrito[]): Promise<CarritoDto> {
  return apiPut<CarritoDto>(`${MI_CUENTA}/carrito`, token, { items: lineas });
}

/** Suma las líneas a lo que ya hay en la cuenta, con los topes. También sirve para "Agregar al carrito". */
export function fusionarCarrito(token: string, lineas: LineaCarrito[]): Promise<CarritoDto> {
  return apiPost<CarritoDto>(`${MI_CUENTA}/carrito/fusionar`, token, { items: lineas });
}

export function listarMisPedidos(token: string, page: number, signal?: AbortSignal): Promise<PaginaDePedidos> {
  return apiGet<PaginaDePedidos>(`${MI_CUENTA}/pedidos?${new URLSearchParams({ page: String(page) })}`, token, signal);
}

export function obtenerMiPedido(token: string, id: string, signal?: AbortSignal): Promise<PedidoDto> {
  return apiGet<PedidoDto>(`${MI_CUENTA}/pedidos/${encodeURIComponent(id)}`, token, signal);
}

/** Cómo se puede pagar un pedido y cuántas horas se reserva el stock. */
export function obtenerOpcionesDePago(token: string, signal?: AbortSignal): Promise<OpcionesDePago> {
  return apiGet<OpcionesDePago>(`${MI_CUENTA}/opciones-de-pago`, token, signal);
}

export function crearPedido(token: string, datos: DatosDelPedido): Promise<PedidoDto> {
  return apiPost<PedidoDto>(`${MI_CUENTA}/pedidos`, token, datos);
}

export function cancelarMiPedido(token: string, id: string, motivo: string | null): Promise<PedidoDto> {
  return apiPost<PedidoDto>(`${MI_CUENTA}/pedidos/${encodeURIComponent(id)}/cancelar`, token, motivo ? { motivo } : {});
}

/**
 * Sube el comprobante de la transferencia y el pago queda informado. 400 `comprobante_invalido` / `comprobante_muy_grande`;
 * 409 `transferencia_no_disponible`, `pedido_vencido`, `demasiados_comprobantes` o `pago_no_admite_comprobante`.
 */
export function subirComprobante(token: string, pedidoId: string, archivo: File): Promise<PedidoDto> {
  const form = new FormData();
  form.append("archivo", archivo);
  return apiPostForm<PedidoDto>(`${MI_CUENTA}/pedidos/${encodeURIComponent(pedidoId)}/comprobante`, token, form);
}

export function obtenerComprobante(
  token: string,
  pedidoId: string,
  comprobanteId: string,
  signal?: AbortSignal,
): Promise<Blob> {
  return apiGetBlob(
    `${MI_CUENTA}/pedidos/${encodeURIComponent(pedidoId)}/comprobantes/${encodeURIComponent(comprobanteId)}`,
    token,
    signal,
  );
}

/** Código de negocio del error (ProblemDetails `codigo`), o null. */
export function codigoDelError(error: unknown): string | null {
  if (!(error instanceof ApiError)) return null;
  const codigo = error.problem?.codigo;
  return typeof codigo === "string" ? codigo : null;
}
