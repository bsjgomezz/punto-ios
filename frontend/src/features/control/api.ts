import type { Pagina } from "@/features/clientes/api";
import { apiGet } from "@/lib/api/client";

export const PERMISOS_CONTROL = {
  ver: "control.ver",
} as const;

export type EstadoCantidad = { estado: string; cantidad: number };
export type PromedioReparacion = { dias30: number | null; muestras30: number; dias90: number | null; muestras90: number };
export type TecnicoTablero = {
  tecnicoUsuarioId: string | null;
  nombre: string;
  porEstado: EstadoCantidad[];
  totalActivas: number;
  atrasadas: number;
  promedio: PromedioReparacion;
};
export type TableroControl = { tecnicos: TecnicoTablero[]; totalActivas: number; totalAtrasadas: number };

export type ConsumoRepuesto = {
  movimientoId: string;
  fecha: string;
  tecnicoUsuarioId: string | null;
  tecnicoNombre: string;
  ordenId: string;
  numeroOrden: number;
  productoId: string;
  productoNombre: string;
  varianteId: string;
  varianteNombre: string;
  sku: string;
  cantidad: number;
  costoUnitario: number | null;
  costoTotal: number | null;
};

export type MovimientoStockControl = {
  id: string;
  fecha: string;
  tipo: string;
  tipoNombre: string | null;
  cantidad: number;
  stockResultante: number;
  motivo: string | null;
  costoUnitario: number | null;
  productoId: string;
  productoNombre: string;
  tipoProducto: string;
  varianteId: string;
  varianteNombre: string;
  sku: string;
  usuarioId: string | null;
  usuarioNombre: string;
};

const ESTADOS: Record<string, string> = {
  esperando_recepcion: "Esperando recepción",
  recibido: "Recibido",
  diagnosticando: "Diagnosticando",
  esperando_aprobacion: "Esperando aprobación",
  aprobado: "Aprobado",
  listo_para_retirar: "Listo para retirar",
  devolucion_sin_reparar: "Devolución sin reparar",
  entregado: "Entregado",
  cancelado: "Cancelado",
};

// Colores alineados con .estado-chip[data-estado=...] de globals.css.
export const COLOR_ESTADO: Record<string, string> = {
  esperando_recepcion: "#9b95a8",
  recibido: "#b4aec2",
  diagnosticando: "#22c3d6",
  esperando_aprobacion: "#e8b04a",
  aprobado: "var(--violet)",
  listo_para_retirar: "#3ccf7a",
  devolucion_sin_reparar: "#f0646e",
  entregado: "var(--violet)",
  cancelado: "#7d7889",
};

// Orden estable para la barra/leyenda (estados activos primero).
export const ORDEN_ESTADOS = [
  "esperando_recepcion",
  "recibido",
  "diagnosticando",
  "esperando_aprobacion",
  "aprobado",
  "listo_para_retirar",
  "devolucion_sin_reparar",
] as const;

const TIPOS_MOVIMIENTO: Record<string, string> = {
  ingreso: "Ingreso",
  ajuste_positivo: "Ajuste positivo",
  ajuste_negativo: "Ajuste negativo",
  devolucion: "Devolución",
  venta: "Venta",
  compra: "Compra",
  anulacion_compra: "Anulación de compra",
  consumo_reparacion: "Consumo en reparación",
};

const MOVIMIENTOS_SUMA = new Set(["ingreso", "compra", "ajuste_positivo", "devolucion"]);

export function nombreEstado(estado: string) {
  return ESTADOS[estado] ?? estado;
}

export function nombreTipoMovimiento(tipo: string) {
  return TIPOS_MOVIMIENTO[tipo] ?? tipo;
}

export function esMovimientoSuma(tipo: string) {
  return MOVIMIENTOS_SUMA.has(tipo);
}

export function nombreTipoProducto(tipo: string) {
  if (tipo === "repuesto") return "Repuesto";
  // Cualquier otro tipo (funda, cargador, cable…) es un accesorio de la tienda.
  return "Accesorio";
}

export function formatearFecha(iso: string) {
  return new Date(iso).toLocaleString("es-AR", { dateStyle: "short", timeStyle: "short" });
}

export function formatearMonto(monto: number | null | undefined) {
  if (monto == null) return "—";
  return monto.toLocaleString("es-AR", { style: "currency", currency: "ARS" });
}

export async function obtenerTablero(token: string): Promise<TableroControl> {
  return apiGet("/api/v1/control/tablero", token);
}

export async function listarConsumos(
  token: string,
  params: { desde?: string; hasta?: string; page?: number; pageSize?: number },
): Promise<Pagina<ConsumoRepuesto>> {
  const q = new URLSearchParams();
  if (params.desde) q.set("desde", params.desde);
  if (params.hasta) q.set("hasta", params.hasta);
  q.set("page", String(params.page ?? 1));
  q.set("pageSize", String(params.pageSize ?? 20));
  return apiGet(`/api/v1/control/consumos?${q.toString()}`, token);
}

export async function listarMovimientos(
  token: string,
  params: { tipo?: string; desde?: string; hasta?: string; page?: number; pageSize?: number },
): Promise<Pagina<MovimientoStockControl>> {
  const q = new URLSearchParams();
  if (params.tipo) q.set("tipo", params.tipo);
  if (params.desde) q.set("desde", params.desde);
  if (params.hasta) q.set("hasta", params.hasta);
  q.set("page", String(params.page ?? 1));
  q.set("pageSize", String(params.pageSize ?? 20));
  return apiGet(`/api/v1/control/movimientos?${q.toString()}`, token);
}
