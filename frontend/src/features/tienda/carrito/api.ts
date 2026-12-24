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

/** Un iPhone del carrito (siempre una unidad). */
export type CelularDeCarritoDto = {
  celularId: string;
  /** Marca, modelo y almacenamiento vienen vacíos si el equipo ya no se puede nombrar (archivado o inexistente). */
  marca: string;
  modelo: string;
  almacenamiento: string;
  color: string | null;
  fotoId: string | null;
  /** 0 con `no_disponible`. */
  precio: number;
  /** `no_disponible`: se vendió, se reservó o se sacó de la tienda. */
  problema: "no_disponible" | null;
};

export type CarritoDto = {
  items: ItemCarritoDto[];
  /** Solo ítems sin problema o con `cantidad_reducida` (ya ajustada) e iPhones disponibles. */
  total: number;
  /** De los accesorios o de los iPhones. */
  hayProblemas: boolean;
  celulares: CelularDeCarritoDto[];
};

export const CARRITO_VACIO: CarritoDto = { items: [], total: 0, hayProblemas: false, celulares: [] };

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

/** Un iPhone del pedido: la copia de sus datos y su precio del momento en que se pidió. */
export type CelularDePedidoDto = {
  celularId: string;
  marca: string;
  modelo: string;
  almacenamiento: string;
  color: string | null;
  tieneFoto: boolean;
  precio: number;
  /**
   * Dejó de estar apartado porque nadie revisó el comprobante: `en_venta` si sigue en la tienda (al revisarlo se aparta de
   * nuevo) o `no_disponible`. null o ausente (un servidor anterior) = apartado.
   */
  situacion?: "en_venta" | "no_disponible" | null;
};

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
  /** Las funciones de este módulo siempre lo completan (`[]` si la API todavía no lo manda). */
  celulares?: CelularDePedidoDto[];
  /** Cuándo dejaron de estar apartados sus iPhones; null o ausente si lo están. */
  celularesLiberadosEn?: string | null;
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
  /**
   * Los iPhones que mostraba la pantalla al confirmar (`[]` si no había). Si no son los del carrito de la cuenta, 409
   * `carrito_desactualizado`.
   */
  celularesVistos: string[];
};

const MI_CUENTA = "/api/v1/mi-cuenta";

/** La página se puede publicar antes que la API: una respuesta sin `celulares` es una sin iPhones. */
function conCelulares<C, T extends { celulares?: C[] }>(respuesta: T): T & { celulares: C[] } {
  return { ...respuesta, celulares: respuesta.celulares ?? [] };
}

/** Carrito del navegador con precios y problemas actuales. No guarda nada en el servidor. */
export async function consultarCarritoPublico(
  lineas: LineaCarrito[],
  celulares: string[],
  signal?: AbortSignal,
): Promise<CarritoDto> {
  return conCelulares(await apiPostPublico<CarritoDto>(`${RUTA_TIENDA}/carrito`, { items: lineas, celulares }, signal));
}

export async function obtenerCarrito(token: string, signal?: AbortSignal): Promise<CarritoDto> {
  return conCelulares(await apiGet<CarritoDto>(`${MI_CUENTA}/carrito`, token, signal));
}

/**
 * Reemplaza todo el carrito de la cuenta (cantidad 0 = quitar). `celulares`: `[]` los quita todos; `undefined` no toca
 * los que estén guardados.
 */
export async function reemplazarCarrito(
  token: string,
  lineas: LineaCarrito[],
  celulares: string[] | undefined,
): Promise<CarritoDto> {
  return conCelulares(await apiPut<CarritoDto>(`${MI_CUENTA}/carrito`, token, { items: lineas, celulares }));
}

/**
 * Suma las líneas a lo que ya hay en la cuenta, con los topes, y une los iPhones. También sirve para "Agregar al carrito".
 */
export async function fusionarCarrito(token: string, lineas: LineaCarrito[], celulares: string[]): Promise<CarritoDto> {
  return conCelulares(await apiPost<CarritoDto>(`${MI_CUENTA}/carrito/fusionar`, token, { items: lineas, celulares }));
}

export async function listarMisPedidos(token: string, page: number, signal?: AbortSignal): Promise<PaginaDePedidos> {
  const consulta = new URLSearchParams({ page: String(page) });
  const pagina = await apiGet<PaginaDePedidos>(`${MI_CUENTA}/pedidos?${consulta}`, token, signal);
  return { ...pagina, items: pagina.items.map((pedido) => conCelulares(pedido)) };
}

export async function obtenerMiPedido(token: string, id: string, signal?: AbortSignal): Promise<PedidoDto> {
  return conCelulares(await apiGet<PedidoDto>(`${MI_CUENTA}/pedidos/${encodeURIComponent(id)}`, token, signal));
}

/** Cómo se puede pagar un pedido y cuántas horas se reserva el stock. */
export function obtenerOpcionesDePago(token: string, signal?: AbortSignal): Promise<OpcionesDePago> {
  return apiGet<OpcionesDePago>(`${MI_CUENTA}/opciones-de-pago`, token, signal);
}

export async function crearPedido(token: string, datos: DatosDelPedido): Promise<PedidoDto> {
  return conCelulares(await apiPost<PedidoDto>(`${MI_CUENTA}/pedidos`, token, datos));
}

export async function cancelarMiPedido(token: string, id: string, motivo: string | null): Promise<PedidoDto> {
  const ruta = `${MI_CUENTA}/pedidos/${encodeURIComponent(id)}/cancelar`;
  return conCelulares(await apiPost<PedidoDto>(ruta, token, motivo ? { motivo } : {}));
}

/**
 * Sube el comprobante de la transferencia y el pago queda informado. 400 `comprobante_invalido` / `comprobante_muy_grande`;
 * 409 `transferencia_no_disponible`, `pedido_vencido`, `demasiados_comprobantes` o `pago_no_admite_comprobante`.
 */
export async function subirComprobante(token: string, pedidoId: string, archivo: File): Promise<PedidoDto> {
  const form = new FormData();
  form.append("archivo", archivo);
  const ruta = `${MI_CUENTA}/pedidos/${encodeURIComponent(pedidoId)}/comprobante`;
  return conCelulares(await apiPostForm<PedidoDto>(ruta, token, form));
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

/** Foto de un iPhone de un pedido propio (también si ya se vendió o se ocultó). 404 `foto_inexistente`. */
export function obtenerFotoDeMiCelular(
  token: string,
  pedidoId: string,
  celularId: string,
  signal?: AbortSignal,
): Promise<Blob> {
  return apiGetBlob(
    `${MI_CUENTA}/pedidos/${encodeURIComponent(pedidoId)}/celulares/${encodeURIComponent(celularId)}/foto`,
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
