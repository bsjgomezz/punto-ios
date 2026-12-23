import type { Rango } from "@/features/finanzas/periodo";
import { PERMISOS_MOSTRADOR } from "@/features/mostrador/api";
import { formatearMonto } from "@/features/reparaciones/api";
import { apiGet } from "@/lib/api/client";

/** Qué ventas se miran: las del local (mostrador y celulares a mano), las de la tienda web o todas. */
export type Canal = "todas" | "locales" | "web";

/** Un día de la serie (backend: `VentasDelPeriodoDto.serieDiaria`). `fecha` es `yyyy-MM-dd` de Argentina. */
export type DiaDeVentas = {
  fecha: string;
  vendidoLocales: number;
  vendidoWeb: number;
  /** Puede ser negativa. No incluye los renglones sin costo cargado. */
  ganancia: number;
  cantidad: number;
  /** Cuántas ventas del día tienen algún renglón sin costo. */
  sinCosto: number;
};

/** `GET /finanzas/ventas`. Siempre vendido − sinCosto.monto − costo = ganancia: lo garantiza el backend, acá no se calcula. */
export type VentasDelPeriodo = {
  desde: string;
  hasta: string;
  canal: Canal;
  vendido: number;
  costo: number;
  ganancia: number;
  cantidad: number;
  /** Ventas con algún renglón sin costo y la plata de esos renglones, que queda aparte. */
  sinCosto: { cantidad: number; monto: number };
  /** Todos los días del rango, también los que no tuvieron ventas. */
  serieDiaria: DiaDeVentas[];
};

export type VentaDelDia = {
  /** Id de la venta de mostrador, de la venta de celular o del pedido, según `fuente`. */
  id: string;
  fuente: "mostrador" | "venta_celular" | "pedido_web";
  canal: Exclude<Canal, "todas">;
  /** "V-000045", "PED-000012" o null en los celulares. */
  numero: string | null;
  descripcion: string;
  /** Instante de la venta (ISO, UTC). */
  fecha: string;
  monto: number;
  /** De la parte con costo cargado; null si no se conoce el costo de nada. */
  costo: number | null;
  ganancia: number | null;
  /** Si a algún renglón le falta el costo. */
  costoFaltante: boolean;
  /** Lo que quedó aparte por no tener costo. Opcional: un servidor anterior no lo manda (y ahí `ganancia` es null). */
  montoSinCosto?: number;
  /** Ganancia acumulada del día (la parte conocida), en el canal pedido, antes y después de esta venta. */
  gananciaAntes: number;
  gananciaDespues: number;
  /** Solo en `venta_celular`. */
  celularId: string | null;
  /** Los celulares de la venta a los que les falta el costo. Opcional: una API anterior no lo manda. */
  celularesSinCosto?: { id: string; nombre: string }[];
};

/** `GET /finanzas/ventas/dia`. Las ventas vienen en orden de hora. */
export type VentasDelDia = {
  fecha: string;
  canal: Canal;
  vendido: number;
  ganancia: number;
  ventas: VentaDelDia[];
};

const VENTAS = "/api/v1/finanzas/ventas";

/** Totales y serie por día. Exige `finanzas.ver`. 400 `rango_obligatorio`, `rango_invalido`, `rango_demasiado_largo` o `canal_invalido`. */
export function obtenerVentasDelPeriodo(
  token: string,
  desde: string,
  hasta: string,
  canal: Canal,
  signal?: AbortSignal,
): Promise<VentasDelPeriodo> {
  return apiGet<VentasDelPeriodo>(`${VENTAS}?${new URLSearchParams({ desde, hasta, canal })}`, token, signal);
}

/** Las ventas de un día con su ganancia acumulada. Exige `finanzas.ver`. */
export function obtenerVentasDelDia(
  token: string,
  fecha: string,
  canal: Canal,
  signal?: AbortSignal,
): Promise<VentasDelDia> {
  return apiGet<VentasDelDia>(`${VENTAS}/dia?${new URLSearchParams({ fecha, canal })}`, token, signal);
}

// ---------- Días con ventas ----------

/** El día más nuevo con ventas; null si no hubo ninguna. */
export const ultimoDiaConVentas = (serie: DiaDeVentas[]): string | null =>
  serie.findLast((d) => d.cantidad > 0)?.fecha ?? null;

/** El día con ventas más cercano hacia atrás. Los días `yyyy-MM-dd` se comparan como texto. */
export const diaConVentasAnterior = (serie: DiaDeVentas[], dia: string): string | null =>
  serie.findLast((d) => d.cantidad > 0 && d.fecha < dia)?.fecha ?? null;

/** El día con ventas más cercano hacia adelante. */
export const diaConVentasSiguiente = (serie: DiaDeVentas[], dia: string): string | null =>
  serie.find((d) => d.cantidad > 0 && d.fecha > dia)?.fecha ?? null;

// ---------- Enlaces ----------

/** Pantalla de origen de la venta, o null si el rol no puede verla (el backend igual decide). */
export function enlaceDeVenta(v: VentaDelDia, permisos: string[]): { href: string; texto: string } | null {
  const conNumero = (texto: string) => (v.numero ? `${texto} ${v.numero}` : texto);
  switch (v.fuente) {
    case "pedido_web":
      if (!permisos.includes("pedidos.ver")) return null;
      return { href: `/pedidos/${encodeURIComponent(v.id)}`, texto: conNumero("Ver pedido") };
    case "venta_celular":
      if (!permisos.includes("celulares.ver") || !v.celularId) return null;
      return { href: `/celulares/${encodeURIComponent(v.celularId)}`, texto: "Ver ficha del celular" };
    case "mostrador":
      if (!permisos.includes(PERMISOS_MOSTRADOR.registrar)) return null;
      return { href: `/mostrador?venta=${encodeURIComponent(v.id)}`, texto: conNumero("Ver venta") };
    default:
      return null;
  }
}

/** Sección de costos de la ficha de cada celular sin costo; vacío si el rol no puede cargarlo. */
export function enlacesDeCosto(v: VentaDelDia, permisos: string[]): { href: string; texto: string }[] {
  if (!permisos.includes("celulares.gestionar") || !permisos.includes("celulares.ver_costos")) return [];
  const celulares = v.celularesSinCosto ?? [];
  return celulares.map(({ id, nombre }) => ({
    href: `/celulares/${encodeURIComponent(id)}#costos`,
    texto: celulares.length === 1 ? "Cargar el costo del celular" : `Cargar el costo del ${nombre}`,
  }));
}

// ---------- Textos ----------

/** Dónde se hicieron las ventas de un canal, para completar una frase: "No hubo ventas por la web". */
export const DONDE: Record<Exclude<Canal, "todas">, string> = { locales: "en el local", web: "por la web" };

/** "No hubo ventas este día." o "No hubo ventas por la web este día." */
export const sinVentas = (canal: Canal, cuando: string) => `No hubo ventas ${canal === "todas" ? "" : `${DONDE[canal]} `}${cuando}.`;

const formatoPartes = new Intl.DateTimeFormat("es-AR", {
  weekday: "short",
  day: "numeric",
  month: "short",
  year: "numeric",
  timeZone: "UTC",
});

/** Partes de un `yyyy-MM-dd` (ya es un día de Argentina: se formatea sin correrlo). */
function partes(dia: string) {
  const p = Object.fromEntries(formatoPartes.formatToParts(new Date(`${dia}T00:00:00Z`)).map((x) => [x.type, x.value]));
  const limpio = (t: string) => t.replace(".", "");
  return { semana: limpio(p.weekday), dia: p.day, mes: limpio(p.month), anio: p.year };
}

/** "Vie 5 de dic"; con el año si no es el actual. */
export function tituloDelDia(dia: string, hoy: string): string {
  const p = partes(dia);
  const semana = p.semana.charAt(0).toUpperCase() + p.semana.slice(1);
  return `${semana} ${p.dia} de ${p.mes}${p.anio === hoy.slice(0, 4) ? "" : ` de ${p.anio}`}`;
}

/** "Del 1 al 22 de dic", "Del 28 de nov al 4 de dic" o "El 22 de dic"; con el año si alguno no es el actual. */
export function rangoEnPalabras({ desde, hasta }: Rango, hoy: string): string {
  const [d, h] = [partes(desde), partes(hasta)];
  const conAnio = d.anio !== hoy.slice(0, 4) || h.anio !== hoy.slice(0, 4);
  const entero = (p: typeof d) => `${p.dia} de ${p.mes}${conAnio ? ` de ${p.anio}` : ""}`;
  if (desde === hasta) return `El ${entero(h)}`;
  const mismoMes = desde.slice(0, 7) === hasta.slice(0, 7);
  return `Del ${mismoMes ? d.dia : entero(d)} al ${entero(h)}`;
}

const formatoHora = new Intl.DateTimeFormat("es-AR", {
  timeZone: "America/Argentina/Buenos_Aires",
  hour: "2-digit",
  minute: "2-digit",
  hourCycle: "h23",
});

/** "18:05" en hora de Argentina, siempre de 24 horas: ocupa lo mismo en todas las filas. */
export const horaDeVenta = (iso: string) => formatoHora.format(new Date(iso));

/** Monto para leer en voz alta: "menos $ 4.000,00". Muchos lectores de pantalla saltean el guion de un negativo. */
export const leerMonto = (valor: number) => `${valor < 0 ? "menos " : ""}${formatearMonto(Math.abs(valor))}`;
