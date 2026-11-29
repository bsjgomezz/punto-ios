import { apiGetPublico } from "@/lib/api/client";
import { API_BASE_URL } from "@/lib/api/config";

/**
 * Equipo tal como lo devuelve el catálogo público (backend: `CelularPublicoDto`). Nunca trae IMEI, costos ni datos
 * internos. `fotoIds` viene en el orden de la ficha: la primera es la portada.
 */
export type EquipoPublico = {
  id: string;
  marca: string;
  modelo: string;
  almacenamiento: string;
  color: string | null;
  estadoFisico: { codigo: string; nombre: string };
  saludBateria: number | null;
  defectos: string | null;
  /** En pesos. Un equipo publicado o reservado siempre lo tiene; null solo por seguridad. */
  precioVenta: number | null;
  estado: "disponible" | "reservado";
  fotoIds: string[];
};

export const RUTA_CATALOGO = "/api/v1/publico/celulares";

/** Equipos publicados: disponibles primero, después reservados (el orden lo decide el backend). */
export function obtenerCatalogo(signal?: AbortSignal): Promise<EquipoPublico[]> {
  return apiGetPublico<EquipoPublico[]>(RUTA_CATALOGO, signal);
}

/** Ficha pública. Un equipo que ya no está a la venta responde 404 (`equipo_no_disponible`). */
export function obtenerEquipo(id: string, signal?: AbortSignal): Promise<EquipoPublico> {
  return apiGetPublico<EquipoPublico>(`${RUTA_CATALOGO}/${encodeURIComponent(id)}`, signal);
}

/** URL directa de una foto (pública y cacheable: va en un `<img>` sin token). */
export function urlDeFoto(equipoId: string, fotoId: string, base: string = API_BASE_URL): string {
  return `${base}${RUTA_CATALOGO}/${encodeURIComponent(equipoId)}/fotos/${encodeURIComponent(fotoId)}`;
}
