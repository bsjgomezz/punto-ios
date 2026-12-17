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
  esperando_recepcion: "Esperando recepciÃ³n",
  recibido: "Recibido",
  diagnosticando: "Diagnosticando",
  esperando_aprobacion: "Esperando aprobaciÃ³n",
  aprobado: "Aprobado",
  listo_para_retirar: "Listo para retirar",
  devolucion_sin_reparar: "DevoluciÃ³n sin reparar",
  entregado: "Entregado",
  cancelado: "Cancelado",
};

export function nombreEstado(estado: string) {
  return ESTADOS[estado] ?? estado;
}

export function formatearFecha(iso: string) {
  return new Date(iso).toLocaleString("es-AR", { dateStyle: "short", timeStyle: "short" });
}

export function formatearMonto(monto: number | null | undefined) {
  if (monto == null) return "â€”";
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

