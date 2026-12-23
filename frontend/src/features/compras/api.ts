import type { Pagina } from "@/features/clientes/api";
import { apiGet, apiPost } from "@/lib/api/client";

/** Estados de una compra: `registrada` → `anulada` (con motivo). */
export const ESTADOS_DE_COMPRA = [
  { codigo: "registrada", nombre: "Registrada" },
  { codigo: "anulada", nombre: "Anulada" },
] as const;

export const nombreDeEstadoCompra = (codigo: string) =>
  ESTADOS_DE_COMPRA.find((e) => e.codigo === codigo)?.nombre ?? codigo;

/** Límites del dominio (backend: `CompraAProveedor`). */
export const LIMITES_COMPRA = {
  comprobanteMax: 60,
  notaMax: 500,
  itemsMax: 100,
  cantidadMin: 1,
  cantidadMax: 9999,
  motivoMin: 3,
  motivoMax: 300,
} as const;

export const TAMANO_PAGINA_COMPRAS = 20;

export type CompraResumen = {
  id: string;
  /** `C-000123`. */
  numero: string;
  proveedorId: string;
  proveedorNombre: string;
  /** Día de la compra, `yyyy-MM-dd`. */
  fecha: string;
  comprobante: string | null;
  estado: string;
  cantidadItems: number;
  unidades: number;
  total: number;
  registradaEn: string;
};

export type ItemDeCompra = {
  varianteId: string;
  productoId: string;
  productoNombre: string;
  varianteNombre: string;
  cantidad: number;
  costoUnitario: number;
  subtotal: number;
};

export type Compra = {
  id: string;
  numero: string;
  proveedorId: string;
  proveedorNombre: string;
  fecha: string;
  comprobante: string | null;
  nota: string | null;
  estado: string;
  items: ItemDeCompra[];
  unidades: number;
  total: number;
  usuario: string | null;
  registradaEn: string;
  anuladaEn: string | null;
  anuladaPor: string | null;
  motivoAnulacion: string | null;
  /** Nombre de la cuenta con la que se pagó ("Pagada con", S31); ausente o null si no se registró el pago. */
  cuentaPagoNombre?: string | null;
};

/** Cada variante que no alcanza para anular (409 `stock_insuficiente`, en `items` del ProblemDetails). */
export type ItemSinStockParaAnular = {
  varianteId: string;
  productoNombre: string;
  varianteNombre: string;
  cantidad: number;
  disponible: number;
};

export type NuevaCompra = {
  proveedorId: string;
  /** `yyyy-MM-dd`, no futura; sin ella el backend usa hoy. */
  fecha?: string;
  comprobante?: string;
  nota?: string;
  items: { varianteId: string; cantidad: number; costoUnitario: number }[];
  /** Cuenta de dinero con la que se pagó (opcional): registra un egreso "Mercadería" por el total. */
  cuentaPagoId?: string;
  /** Id del envío (`EnvioUnico`): repetirlo no registra dos veces. Con otro contenido, 409 `operacion_repetida`. */
  operacionId?: string;
};

export type FiltrosCompras = { proveedorId: string; desde: string; hasta: string; estado: string; page: number };

const BASE = "/api/v1/compras";

export function listarCompras(token: string, filtros: FiltrosCompras, signal?: AbortSignal): Promise<Pagina<CompraResumen>> {
  const params = new URLSearchParams({ page: String(filtros.page), pageSize: String(TAMANO_PAGINA_COMPRAS) });
  if (filtros.proveedorId) params.set("proveedorId", filtros.proveedorId);
  if (filtros.desde) params.set("desde", filtros.desde);
  if (filtros.hasta) params.set("hasta", filtros.hasta);
  if (filtros.estado) params.set("estado", filtros.estado);
  return apiGet<Pagina<CompraResumen>>(`${BASE}?${params}`, token, signal);
}

export function obtenerCompra(token: string, id: string, signal?: AbortSignal): Promise<Compra> {
  return apiGet<Compra>(`${BASE}/${encodeURIComponent(id)}`, token, signal);
}

/** Registra la compra (suma stock y lleva el costo al promedio ponderado) y devuelve su ficha. */
export function registrarCompra(token: string, datos: NuevaCompra): Promise<Compra> {
  return apiPost<Compra>(BASE, token, datos);
}

/** Anula la compra y resta su stock. 409 `stock_insuficiente` (con `items`) o `compra_ya_anulada`. */
export function anularCompra(token: string, id: string, motivo: string): Promise<Compra> {
  return apiPost<Compra>(`${BASE}/${encodeURIComponent(id)}/anular`, token, { motivo });
}

/** Redondeo a centavos con el medio centavo lejos del cero, como el backend. */
export function redondearACentavos(monto: number): number {
  const signo = monto < 0 ? -1 : 1;
  return (signo * Math.round(Math.abs(monto) * 100 + 1e-9)) / 100;
}

/**
 * Costo de la variante después de la compra (misma fórmula que el backend): sin costo anterior o sin stock, el costo de
 * la compra; si no, el promedio ponderado `(stock × costo + cantidad × costoUnitario) / (stock + cantidad)`.
 */
export function costoPromedio(stockAntes: number, costoAntes: number | null, cantidad: number, costoUnitario: number): number {
  if (costoAntes === null || stockAntes <= 0) return costoUnitario;
  return redondearACentavos((stockAntes * costoAntes + cantidad * costoUnitario) / (stockAntes + cantidad));
}

/** Hoy en Argentina (`yyyy-MM-dd`), el mismo día que usa el backend para la fecha de la compra. */
export function hoyEnArgentina(ahora: Date = new Date()): string {
  return new Intl.DateTimeFormat("en-CA", {
    timeZone: "America/Argentina/Buenos_Aires",
    year: "numeric",
    month: "2-digit",
    day: "2-digit",
  }).format(ahora);
}

const formatoDia = new Intl.DateTimeFormat("es-AR", { dateStyle: "medium" });

/** `2026-12-08` → "8 dic 2026" (sin correr el día por la zona horaria). */
export function formatearDia(dia: string): string {
  const [a, m, d] = dia.split("-").map(Number);
  if (!a || !m || !d) return dia;
  return formatoDia.format(new Date(a, m - 1, d));
}
