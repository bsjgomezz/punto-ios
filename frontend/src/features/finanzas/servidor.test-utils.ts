import type { Canal, VentaDelDia, VentasDelDia, VentasDelPeriodo } from "@/features/ventas/api";
import type { FlujoDeCuenta, MontosPorFuente, ResumenFinanciero } from "./api";

/*
 * Un servidor de mentira para las pruebas de Plata: de las mismas ventas saca el resumen, las ventas del período y las de un
 * día, con la regla de docs/superpowers/specs/2026-12-22-plata-design.md. Así las dos cuentas coinciden como en el de verdad.
 */

/** Un renglón vendido: lo cobrado y su costo (null = sin cargar). */
export type Renglon = [monto: number, costo: number | null];

export type VentaDePrueba = Pick<VentaDelDia, "id" | "fuente" | "descripcion" | "fecha"> & { renglones: Renglon[] } & Partial<
    Pick<VentaDelDia, "numero" | "celularId" | "celularesSinCosto">
  >;

export type Negocio = {
  /** En orden de hora. */
  ventas: VentaDePrueba[];
  reparaciones: { fecha: string; monto: number; costo: number | null }[];
  gastos: { fecha: string; categoria: string; monto: number }[];
  retiros: number;
  ajustesDeCaja: number;
  ventasAnuladas: { cantidad: number; monto: number };
  cuentas: FlujoDeCuenta[];
};

const suma = (montos: number[]) => montos.reduce((total, x) => total + Math.round(x * 100), 0) / 100;
const enElRango = (desde: string, hasta: string) => (x: { fecha: string }) =>
  x.fecha.slice(0, 10) >= desde && x.fecha.slice(0, 10) <= hasta;
const canalDe = (v: VentaDePrueba) => (v.fuente === "pedido_web" ? ("web" as const) : ("locales" as const));
const delCanal = (canal: Canal) => (v: VentaDePrueba) => canal === "todas" || canalDe(v) === canal;
const diaSiguiente = (dia: string) => new Date(Date.parse(`${dia}T00:00:00Z`) + 86_400_000).toISOString().slice(0, 10);

/** Cuánto entró, cuánto queda aparte por no tener costo y cuánto costó el resto. */
function cuentaDe(renglones: Renglon[]) {
  const vendido = suma(renglones.map(([monto]) => monto));
  const sinCosto = suma(renglones.filter(([, costo]) => costo === null).map(([monto]) => monto));
  const costo = suma(renglones.map(([, c]) => c ?? 0));
  return { vendido, sinCosto, costo, ganancia: suma([vendido, -sinCosto, -costo]), faltantes: renglones.filter(([, c]) => c === null).length };
}

export function resumenDe(n: Negocio, desde: string, hasta: string): ResumenFinanciero {
  const adentro = enElRango(desde, hasta);
  const renglones = {
    reparaciones: n.reparaciones.filter(adentro).map((r): Renglon => [r.monto, r.costo]),
    celulares: n.ventas.filter((v) => adentro(v) && v.fuente === "venta_celular").flatMap((v) => v.renglones),
    mostrador: n.ventas.filter((v) => adentro(v) && v.fuente === "mostrador").flatMap((v) => v.renglones),
    pedidosWeb: n.ventas.filter((v) => adentro(v) && v.fuente === "pedido_web").flatMap((v) => v.renglones),
  };
  const todos = Object.values(renglones).flat();
  const porFuente = (dato: "vendido" | "costo" | "sinCosto"): MontosPorFuente => ({
    reparaciones: cuentaDe(renglones.reparaciones)[dato],
    celulares: cuentaDe(renglones.celulares)[dato],
    mostrador: cuentaDe(renglones.mostrador)[dato],
    pedidosWeb: cuentaDe(renglones.pedidosWeb)[dato],
    total: cuentaDe(todos)[dato],
  });
  const gastos = n.gastos.filter(adentro);
  const total = suma(gastos.map((g) => g.monto));
  const { ganancia, sinCosto, faltantes } = cuentaDe(todos);
  return {
    desde,
    hasta,
    ventas: porFuente("vendido"),
    ventasAnuladas: n.ventasAnuladas,
    costoDeLoVendido: porFuente("costo"),
    gananciaBruta: ganancia,
    gastosOperativos: { total, porCategoria: gastos.map(({ categoria, monto }) => ({ categoria, monto })) },
    gananciaNeta: suma([ganancia, -total]),
    retiros: n.retiros,
    ajustesDeCaja: n.ajustesDeCaja,
    cuentas: n.cuentas,
    serieDiaria: [],
    advertencias: [],
    sinCosto: { cantidad: faltantes, monto: sinCosto },
    sinCostoPorFuente: porFuente("sinCosto"),
  };
}

export function periodoDe(n: Negocio, desde: string, hasta: string, canal: Canal): VentasDelPeriodo {
  const ventas = n.ventas.filter(enElRango(desde, hasta)).filter(delCanal(canal));
  const conFaltantes = (vs: VentaDePrueba[]) => vs.filter((v) => cuentaDe(v.renglones).faltantes > 0).length;
  const serieDiaria: VentasDelPeriodo["serieDiaria"] = [];
  for (let dia = desde; dia <= hasta; dia = diaSiguiente(dia)) {
    const delDia = ventas.filter((v) => v.fecha.startsWith(dia));
    const vendido = (c: Canal) => cuentaDe(delDia.filter(delCanal(c)).flatMap((v) => v.renglones)).vendido;
    serieDiaria.push({
      fecha: dia,
      vendidoLocales: vendido("locales"),
      vendidoWeb: vendido("web"),
      ganancia: cuentaDe(delDia.flatMap((v) => v.renglones)).ganancia,
      cantidad: delDia.length,
      sinCosto: conFaltantes(delDia),
    });
  }
  const { vendido, costo, ganancia, sinCosto } = cuentaDe(ventas.flatMap((v) => v.renglones));
  return {
    desde,
    hasta,
    canal,
    vendido,
    costo,
    ganancia,
    cantidad: ventas.length,
    sinCosto: { cantidad: conFaltantes(ventas), monto: sinCosto },
    serieDiaria,
  };
}

export function diaDe(n: Negocio, fecha: string, canal: Canal): VentasDelDia {
  let acumulado = 0;
  const ventas = n.ventas
    .filter((v) => v.fecha.startsWith(fecha))
    .filter(delCanal(canal))
    .map(({ renglones, ...v }): VentaDelDia => {
      const { vendido, costo, ganancia, sinCosto, faltantes } = cuentaDe(renglones);
      const nada = faltantes === renglones.length;
      const gananciaAntes = acumulado;
      if (!nada) acumulado = suma([acumulado, ganancia]);
      return {
        numero: null,
        celularId: null,
        celularesSinCosto: [],
        ...v,
        canal: v.fuente === "pedido_web" ? "web" : "locales",
        monto: vendido,
        costo: nada ? null : costo,
        ganancia: nada ? null : ganancia,
        costoFaltante: faltantes > 0,
        montoSinCosto: sinCosto,
        gananciaAntes,
        gananciaDespues: acumulado,
      };
    });
  return { fecha, canal, vendido: suma(ventas.map((v) => v.monto)), ganancia: acumulado, ventas };
}

/**
 * Lo que respondería el servidor a una ruta de `/api/v1/finanzas` (con su query), y el nombre corto del pedido para mirar qué
 * se pidió: "resumen DESDE HASTA", "periodo DESDE HASTA canal" o "dia FECHA canal". null si no es de Plata.
 */
export function responderPlata(n: Negocio, url: URL): { pedido: string; cuerpo: unknown } | null {
  const p = url.searchParams;
  const [desde, hasta, fecha, canal] = [p.get("desde") ?? "", p.get("hasta") ?? "", p.get("fecha") ?? "", p.get("canal") as Canal];
  if (url.pathname.endsWith("/finanzas/resumen")) return { pedido: `resumen ${desde} ${hasta}`, cuerpo: resumenDe(n, desde, hasta) };
  if (url.pathname.endsWith("/finanzas/ventas")) return { pedido: `periodo ${desde} ${hasta} ${canal}`, cuerpo: periodoDe(n, desde, hasta, canal) };
  if (url.pathname.endsWith("/finanzas/ventas/dia")) return { pedido: `dia ${fecha} ${canal}`, cuerpo: diaDe(n, fecha, canal) };
  return null;
}

const cuenta = (nombre: string, codigo: string, ingresos: number, egresos: number, saldoActual: number): FlujoDeCuenta => ({
  cuentaId: codigo,
  nombre,
  codigo,
  ingresos,
  egresos,
  saldoActual,
});

/**
 * El negocio de casi todas las pruebas. En diciembre: vendió 1.407.000,50; apartó 12.000 (un vidrio sin costo); le costó
 * 1.011.000,25; gastó 170.000; le quedó 214.000,25. El 22 es "hoy" y no hubo ventas.
 */
export const NEGOCIO: Negocio = {
  ventas: [
    { id: "a1", fuente: "mostrador", numero: "V-000040", descripcion: "Cable USB-C", fecha: "2026-12-02T14:00:00Z", renglones: [[15000, 20000]] },
    { id: "b1", fuente: "mostrador", numero: "V-000045", descripcion: "Funda de silicona × 2", fecha: "2026-12-05T13:12:00Z", renglones: [[30000, 21000]] },
    { id: "b2", fuente: "mostrador", numero: "V-000046", descripcion: "Vidrio templado", fecha: "2026-12-05T15:30:00Z", renglones: [[12000, null]] },
    { id: "b3", fuente: "pedido_web", numero: "PED-000012", descripcion: "iPhone 13 128 GB Azul", fecha: "2026-12-05T19:40:00Z", renglones: [[850000, 620000]] },
    { id: "c1", fuente: "venta_celular", numero: null, celularId: "cel9", descripcion: "iPhone 11 64 GB Negro", fecha: "2026-12-18T21:05:00Z", renglones: [[400000, 310000]] },
  ],
  reparaciones: [{ fecha: "2026-12-10T15:00:00Z", monto: 100000.5, costo: 40000.25 }],
  gastos: [
    { fecha: "2026-12-04T12:00:00Z", categoria: "Alquiler", monto: 150000 },
    { fecha: "2026-12-06T12:00:00Z", categoria: "Servicios", monto: 20000 },
  ],
  retiros: 170000,
  ajustesDeCaja: -500,
  ventasAnuladas: { cantidad: 2, monto: 21000 },
  cuentas: [
    cuenta("Efectivo", "efectivo", 600000, 210000, 48500),
    cuenta("Banco", "banco", 1100000, 498300, 912300),
    cuenta("Mercado Pago", "mercado_pago", 250000, 15000, 134250.5),
  ],
};

/** Un período sin nada, con la plata que ya había en las cuentas. */
export const SIN_MOVIMIENTOS: Negocio = {
  ventas: [],
  reparaciones: [],
  gastos: [],
  retiros: 0,
  ajustesDeCaja: 0,
  ventasAnuladas: { cantidad: 0, monto: 0 },
  cuentas: NEGOCIO.cuentas.map((c) => ({ ...c, ingresos: 0, egresos: 0 })),
};
