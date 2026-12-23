import type { MontosPorFuente, ResumenFinanciero } from "./api";

/** Resta al centavo: sin restos de coma flotante ni "menos cero". */
const restar = (monto: number, ...otros: number[]) =>
  (otros.reduce((queda, x) => queda - Math.round(x * 100), Math.round(monto * 100)) || 0) / 100;

const NADA: MontosPorFuente = { reparaciones: 0, celulares: 0, mostrador: 0, pedidosWeb: 0, total: 0 };

/** Lo vendido sin costo cargado, en total y según de dónde salió. Un servidor anterior no lo manda: es cero. */
export const sinCostoDe = (r: ResumenFinanciero) => ({
  cantidad: r.sinCosto?.cantidad ?? 0,
  monto: r.sinCosto?.monto ?? 0,
  porFuente: r.sinCostoPorFuente ?? NADA,
});

export type Origen = {
  clave: "reparaciones" | "locales" | "web";
  nombre: string;
  vendido: number;
  costo: number;
  sinCosto: number;
  /** vendido − sinCosto − costo. Puede ser negativo. */
  dejo: number;
};

/** En el orden en que se muestran. */
export const ORIGENES: { clave: Origen["clave"]; nombre: string; montoDe: (m: MontosPorFuente) => number }[] = [
  { clave: "reparaciones", nombre: "Reparaciones", montoDe: (m) => m.reparaciones },
  // Los celulares vendidos desde su ficha y lo cobrado en Vender: para quien mira, todo pasó en el local.
  { clave: "locales", nombre: "En el local", montoDe: (m) => restar(m.celulares, -m.mostrador) },
  { clave: "web", nombre: "Por la web", montoDe: (m) => m.pedidosWeb },
];

/** De dónde salió la plata. Lo que dejaron los tres suma la cuenta antes de los gastos (`gananciaBruta`). */
export const origenesDe = (r: ResumenFinanciero): Origen[] =>
  ORIGENES.map(({ clave, nombre, montoDe }) => {
    const vendido = montoDe(r.ventas);
    const costo = montoDe(r.costoDeLoVendido);
    const sinCosto = montoDe(sinCostoDe(r).porFuente);
    return { clave, nombre, vendido, costo, sinCosto, dejo: restar(vendido, sinCosto, costo) };
  });

/** Un período sin ventas, gastos, retiros, ajustes, anulaciones ni movimientos en ninguna cuenta. */
export const periodoSinMovimientos = (r: ResumenFinanciero): boolean =>
  r.ventas.total === 0 &&
  r.costoDeLoVendido.total === 0 &&
  r.gastosOperativos.total === 0 &&
  !r.retiros &&
  !r.pusisteEnEquipos &&
  !r.hayMovimientosOcultos &&
  r.ajustesDeCaja === 0 &&
  r.ventasAnuladas.cantidad === 0 &&
  r.cuentas.every((c) => c.ingresos === 0 && c.egresos === 0);
