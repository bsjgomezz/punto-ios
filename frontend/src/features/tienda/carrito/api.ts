import { ApiError, apiGet, apiPost, apiPostPublico, apiPut } from "@/lib/api/client";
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

export type PedidoResumenDto = {
  id: string;
  numero: string;
  estado: EstadoPedido | string;
  entrega: Entrega | string;
  total: number;
  cantidadDeUnidades: number;
  creadoEn: string;
  venceEn: string | null;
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

export function crearPedido(token: string, datos: DatosDelPedido): Promise<PedidoDto> {
  return apiPost<PedidoDto>(`${MI_CUENTA}/pedidos`, token, datos);
}

export function cancelarMiPedido(token: string, id: string, motivo: string | null): Promise<PedidoDto> {
  return apiPost<PedidoDto>(`${MI_CUENTA}/pedidos/${encodeURIComponent(id)}/cancelar`, token, motivo ? { motivo } : {});
}

/** Código de negocio del error (ProblemDetails `codigo`), o null. */
export function codigoDelError(error: unknown): string | null {
  if (!(error instanceof ApiError)) return null;
  const codigo = error.problem?.codigo;
  return typeof codigo === "string" ? codigo : null;
}
