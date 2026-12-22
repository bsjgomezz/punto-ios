import { formatearMonto } from "@/features/reparaciones/api";
import type { Canje, CanjePanel } from "./api";

/** Filtros del listado del panel: "Activas" es el de entrada; "Todas" no manda `estado`. */
export const FILTROS_DE_CANJE = [
  { valor: "activas", nombre: "Activas" },
  { valor: "nueva", nombre: "Nuevas" },
  { valor: "cotizada", nombre: "Cotizadas" },
  { valor: "plazo_finalizado", nombre: "Plazo finalizado" },
  { valor: "aceptada", nombre: "Aceptadas" },
  { valor: "rechazada", nombre: "Rechazadas" },
  { valor: "cerrada", nombre: "Cerradas" },
  { valor: "cancelada", nombre: "Canceladas" },
  { valor: "", nombre: "Todas" },
] as const;

const ESTADOS: Record<string, string> = {
  nueva: "Nueva",
  cotizada: "Cotizada",
  aceptada: "Aceptada",
  rechazada: "Rechazada",
  cerrada: "Cerrada",
  cancelada: "Cancelada",
};

const MOTIVOS: Record<string, string> = { concretada: "Concretada", sin_acuerdo: "Sin acuerdo" };

export const nombreDeEstadoDeCanje = (estado: string) => ESTADOS[estado] ?? estado;
export const nombreDeMotivoDeCierre = (motivo: string) => MOTIVOS[motivo] ?? motivo;

function partes(dia: string): [number, number, number] {
  const [a, m, d] = dia.split("-").map(Number);
  return [a, m, d];
}

/** "22 dic 2026": arma la fecha local para no correrse un día (nunca `new Date("2026-12-22")`, que es UTC). */
export function formatearPlazo(dia: string): string {
  const [a, m, d] = partes(dia);
  return new Intl.DateTimeFormat("es-AR", { dateStyle: "medium" }).format(new Date(a, m - 1, d));
}

/** Día de hoy (`yyyy-MM-dd`) en Argentina. */
export function hoyEnArgentina(ahora: Date = new Date()): string {
  return new Intl.DateTimeFormat("en-CA", { timeZone: "America/Argentina/Buenos_Aires" }).format(ahora);
}

/** Suma días a un `yyyy-MM-dd` sin depender de la zona horaria. */
export function sumarDias(dia: string, dias: number): string {
  const [a, m, d] = partes(dia);
  return new Date(Date.UTC(a, m - 1, d + dias)).toISOString().slice(0, 10);
}

/** Mensaje de WhatsApp con la oferta vigente para el cliente. */
export function mensajeDeOferta(canje: CanjePanel, urlCuenta: string): string {
  const nombre = canje.cliente.nombre.trim().split(/\s+/)[0] ?? "";
  const oferta = canje.ofertaVigente;
  const propuesta = oferta
    ? ` Por tu ${canje.modeloNombre} ${canje.almacenamiento} te ofrecemos ${formatearMonto(oferta.monto)}, válido hasta el ${formatearPlazo(oferta.plazoHasta)}.`
    : "";
  return `Hola ${nombre}, te escribimos de Punto iOS por tu solicitud de canje ${canje.numero}.${propuesta} Podés aceptarla o rechazarla desde Mi cuenta, en Canjes: ${urlCuenta}`;
}

/** Mensaje de WhatsApp del cliente para coordinar la entrega cuando ya aceptó la oferta. */
export function mensajeDeCanjeAceptado(
  canje: Pick<Canje, "numero" | "modeloNombre" | "almacenamiento" | "ofertaVigente">,
): string {
  const monto = canje.ofertaVigente ? ` de ${formatearMonto(canje.ofertaVigente.monto)}` : "";
  return `Hola, acepté la oferta${monto} por mi ${canje.modeloNombre} ${canje.almacenamiento} (solicitud ${canje.numero}). Quiero coordinar la entrega.`;
}
