import { rutaPropia } from "@/lib/ruta-propia";
import { apiGet, apiPost } from "@/lib/api/client";
import type { Pagina } from "@/features/clientes/api";

/**
 * Tipos que hoy genera el backend. Puede aparecer otro en el futuro: la UI no depende del tipo
 * (muestra título, texto y enlace tal como vienen), así que se trata como texto libre.
 */
export type TipoNotificacion =
  | "presupuesto_respondido_portal"
  | "presupuesto_creado"
  | "estado_cambiado"
  | "equipo_recibido"
  | "comentario_nuevo"
  | "entrega_deshecha"
  | "comprobante_sin_revisar"
  | "iphone_liberado"
  | (string & {});

export type Notificacion = {
  id: string;
  tipo: TipoNotificacion;
  titulo: string;
  texto: string;
  /** Ruta relativa del frontend (p. ej. `/reparaciones/{id}`). */
  enlace: string;
  creadaEn: string;
  leidaEn: string | null;
};

export const TAMANO_PAGINA_NOTIFICACIONES = 20;
/** Cuántas muestra la bandeja de la campanita. */
export const TAMANO_BANDEJA = 10;

export function listarNotificaciones(
  token: string,
  { soloNoLeidas = false, page = 1, pageSize = TAMANO_PAGINA_NOTIFICACIONES }: { soloNoLeidas?: boolean; page?: number; pageSize?: number },
  signal?: AbortSignal,
): Promise<Pagina<Notificacion>> {
  const params = new URLSearchParams({
    soloNoLeidas: String(soloNoLeidas),
    page: String(page),
    pageSize: String(pageSize),
  });
  return apiGet<Pagina<Notificacion>>(`/api/v1/notificaciones?${params}`, token, signal);
}

export function contarNoLeidas(token: string, signal?: AbortSignal): Promise<{ cantidad: number }> {
  return apiGet<{ cantidad: number }>("/api/v1/notificaciones/no-leidas", token, signal);
}

export function marcarLeida(token: string, id: string): Promise<Notificacion> {
  return apiPost<Notificacion>(`/api/v1/notificaciones/${encodeURIComponent(id)}/leida`, token, {});
}

export function marcarTodasLeidas(token: string): Promise<{ marcadas: number }> {
  return apiPost<{ marcadas: number }>("/api/v1/notificaciones/leidas", token, {});
}

/** Solo se navega a rutas de este sitio: cualquier otra cosa (externo, `//host`, `javascript:`…) va a la lista. */
export function enlaceSeguro(enlace: string | null | undefined): string {
  return rutaPropia(enlace) ?? "/notificaciones";
}

const MESES = ["ene", "feb", "mar", "abr", "may", "jun", "jul", "ago", "sep", "oct", "nov", "dic"];

const MINUTO = 60_000;
const HORA = 60 * MINUTO;

/**
 * Hora relativa corta: "recién", "hace 5 min", "hace 2 h", "ayer" o fecha corta ("12 nov"; con el año
 * si no es el actual). "Ayer" es el día calendario anterior en la hora local.
 */
export function formatearHoraRelativa(iso: string, ahora: Date = new Date()): string {
  const fecha = new Date(iso);
  if (Number.isNaN(fecha.getTime())) return "";
  const diferencia = ahora.getTime() - fecha.getTime();

  if (diferencia < MINUTO) return "recién";
  if (diferencia < HORA) return `hace ${Math.floor(diferencia / MINUTO)} min`;
  if (diferencia < 24 * HORA) return `hace ${Math.floor(diferencia / HORA)} h`;

  const ayer = new Date(ahora.getFullYear(), ahora.getMonth(), ahora.getDate() - 1);
  if (fecha.getFullYear() === ayer.getFullYear() && fecha.getMonth() === ayer.getMonth() && fecha.getDate() === ayer.getDate()) {
    return "ayer";
  }

  const corta = `${fecha.getDate()} ${MESES[fecha.getMonth()]}`;
  return fecha.getFullYear() === ahora.getFullYear() ? corta : `${corta} ${fecha.getFullYear()}`;
}
