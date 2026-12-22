import type { Pagina } from "@/features/clientes/api";
import { apiGet, apiPost } from "@/lib/api/client";

/** Métodos de pago (backend: `MetodosDePago`), en el orden de los botones. */
export const METODOS_DE_PAGO = [
  { codigo: "efectivo", nombre: "Efectivo", corto: "Efectivo" },
  { codigo: "transferencia_bancaria", nombre: "Transferencia bancaria", corto: "Transferencia" },
  { codigo: "tarjeta_debito", nombre: "Tarjeta de débito", corto: "Débito" },
  { codigo: "tarjeta_credito", nombre: "Tarjeta de crédito", corto: "Crédito" },
  { codigo: "mercado_pago", nombre: "Mercado Pago", corto: "Mercado Pago" },
] as const;

export type MetodoDePago = (typeof METODOS_DE_PAGO)[number]["codigo"];

export const nombreDeMetodo = (codigo: string) => METODOS_DE_PAGO.find((m) => m.codigo === codigo)?.nombre ?? codigo;

/** Límites del dominio (backend: `VentaDeMostrador`). */
export const LIMITES_VENTA = {
  itemsMax: 50,
  cantidadMin: 1,
  cantidadMax: 999,
  notaMax: 300,
  motivoMin: 3,
  motivoMax: 300,
  busquedaMax: 60,
} as const;

export const PERMISOS_MOSTRADOR = {
  registrar: "ventas_mostrador.registrar",
  descuento: "ventas_mostrador.descuento",
  anular: "ventas_mostrador.anular",
} as const;

export const TAMANO_PAGINA_VENTAS = 50;

/** Variante que se puede vender: precio de lista y unidades disponibles (sin lo reservado). */
export type VarianteParaVender = {
  varianteId: string;
  productoId: string;
  productoNombre: string;
  varianteNombre: string;
  sku: string;
  /** Tipo del producto: `repuesto` o el tipo de accesorio. */
  tipoProducto: string;
  precio: number;
  disponible: number;
};

export type ItemDeVenta = {
  varianteId: string;
  productoId: string;
  productoNombre: string;
  varianteNombre: string;
  sku: string;
  tipoProducto: string;
  cantidad: number;
  precioLista: number;
  precioUnitario: number;
  subtotal: number;
};

export type VentaDeMostrador = {
  id: string;
  /** `V-000045`. */
  numero: string;
  estado: "registrada" | "anulada" | string;
  items: ItemDeVenta[];
  unidades: number;
  total: number;
  tieneDescuento: boolean;
  metodoPago: string;
  clienteId: string | null;
  cliente: string | null;
  nota: string | null;
  usuario: string | null;
  registradaEn: string;
  anuladaEn: string | null;
  anuladaPor: string | null;
  motivoAnulacion: string | null;
};

export type TotalPorMetodo = { metodo: string; nombre: string; ventas: number; total: number };

export type ListadoDeVentas = {
  ventas: Pagina<VentaDeMostrador>;
  resumen: { ventas: number; total: number; anuladas: number; porMetodo: TotalPorMetodo[] };
};

export type NuevaVenta = {
  items: { varianteId: string; cantidad: number; precioUnitario?: number }[];
  metodoPago: MetodoDePago;
  clienteId?: string;
  nota?: string;
};

/** Cada variante sin unidades suficientes (409 `sin_stock_suficiente`, en `items` del ProblemDetails). */
export type ItemSinStock = {
  varianteId: string;
  productoNombre: string;
  varianteNombre: string;
  cantidad: number;
  disponible: number;
};

const BASE = "/api/v1/mostrador";

export function buscarParaVender(token: string, texto: string, signal?: AbortSignal): Promise<VarianteParaVender[]> {
  return apiGet<VarianteParaVender[]>(`${BASE}/productos?${new URLSearchParams({ q: texto })}`, token, signal);
}

/** Ventas de un día (`yyyy-MM-dd`; sin día, hoy en Argentina) con el resumen por método de pago. */
export function listarVentas(token: string, dia?: string, signal?: AbortSignal): Promise<ListadoDeVentas> {
  const params = new URLSearchParams({ page: "1", pageSize: String(TAMANO_PAGINA_VENTAS) });
  if (dia) {
    params.set("desde", dia);
    params.set("hasta", dia);
  }
  return apiGet<ListadoDeVentas>(`${BASE}/ventas?${params}`, token, signal);
}

/** Una venta por su id, sea del día que sea. 404 si no existe. */
export function obtenerVenta(token: string, id: string, signal?: AbortSignal): Promise<VentaDeMostrador> {
  return apiGet<VentaDeMostrador>(`${BASE}/ventas/${encodeURIComponent(id)}`, token, signal);
}

/** Registra la venta (resta el stock disponible) y devuelve el comprobante. */
export function registrarVenta(token: string, datos: NuevaVenta): Promise<VentaDeMostrador> {
  return apiPost<VentaDeMostrador>(`${BASE}/ventas`, token, datos);
}

/** Anula la venta y devuelve el stock. 409 `venta_ya_anulada`. */
export function anularVenta(token: string, id: string, motivo: string): Promise<VentaDeMostrador> {
  return apiPost<VentaDeMostrador>(`${BASE}/ventas/${encodeURIComponent(id)}/anular`, token, { motivo });
}

const formatoHora = new Intl.DateTimeFormat("es-AR", {
  timeZone: "America/Argentina/Buenos_Aires",
  hour: "2-digit",
  minute: "2-digit",
});

const formatoFechaHora = new Intl.DateTimeFormat("es-AR", {
  timeZone: "America/Argentina/Buenos_Aires",
  dateStyle: "short",
  timeStyle: "short",
});

export const horaDe = (instante: string) => formatoHora.format(new Date(instante));

export const fechaYHoraDe = (instante: string) => formatoFechaHora.format(new Date(instante));

/**
 * Texto del comprobante para compartir por WhatsApp: número, fecha, ítems con cantidad y subtotal, total y método.
 * `formatear` es el formato de montos de la app.
 */
export function textoDelComprobante(venta: VentaDeMostrador, formatear: (monto: number) => string): string {
  const lineas = [
    `Punto iOS — Comprobante ${venta.numero}`,
    fechaYHoraDe(venta.registradaEn),
    "",
    ...venta.items.map(
      (i) => `${i.cantidad} × ${i.productoNombre} (${i.varianteNombre}) — ${formatear(i.subtotal)}`,
    ),
    "",
    `Total: ${formatear(venta.total)}`,
    `Pago: ${nombreDeMetodo(venta.metodoPago)}`,
  ];
  if (venta.estado === "anulada") lineas.push("ANULADA");
  return lineas.join("\n");
}

/** Enlace de WhatsApp para compartir el comprobante (el vendedor elige el contacto). */
export const enlaceWhatsApp = (texto: string) => `https://wa.me/?text=${encodeURIComponent(texto)}`;
