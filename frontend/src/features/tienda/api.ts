import { apiGetPublico } from "@/lib/api/client";
import { API_BASE_URL } from "@/lib/api/config";

/**
 * Disponibilidad pública de un accesorio o de una variante: nunca la cantidad exacta. "ultimas_unidades" = 1 a 3
 * (sumando las variantes activas, en el listado).
 */
export type Disponibilidad = "disponible" | "ultimas_unidades" | "sin_stock";

/**
 * Accesorio tal como lo devuelve la tienda pública (`GET /api/v1/publico/accesorios`). `modelosCompatibles` vacía =
 * universal. `fotos` viene en el orden de la ficha: la primera es la portada.
 */
export type AccesorioPublico = {
  id: string;
  tipo: string;
  tipoNombre: string;
  nombre: string;
  marca: string | null;
  modelosCompatibles: string[];
  fotos: { id: string }[];
  precioDesde: number;
  precioHasta: number;
  disponibilidad: Disponibilidad;
};

/** Variante activa de la ficha pública: sin SKU, costo ni stock exacto. */
export type VariantePublica = {
  id: string;
  nombre: string;
  precio: number;
  disponibilidad: Disponibilidad;
  /** Tope del selector de cantidad (S23.10): min(disponible, 10); 0 sin stock. Nunca revela el stock por encima de 10. */
  cantidadMaxima: number;
};

/** Ficha pública (`GET /{id}`): lo del listado más la descripción y las variantes activas. */
export type AccesorioPublicoDetalle = AccesorioPublico & {
  descripcion: string | null;
  variantes: VariantePublica[];
};

export const RUTA_TIENDA = "/api/v1/publico/accesorios";

/**
 * Accesorios publicados: con stock primero, después por nombre (el orden lo decide el backend). Con `modelo`, el backend
 * devuelve los compatibles con ese modelo y los universales.
 */
export function obtenerAccesorios(modelo: string | null, signal?: AbortSignal): Promise<AccesorioPublico[]> {
  const consulta = modelo ? `?${new URLSearchParams({ modelo })}` : "";
  return apiGetPublico<AccesorioPublico[]>(`${RUTA_TIENDA}${consulta}`, signal);
}

/** Ficha pública. Un accesorio que no está publicado responde 404 (`producto_no_disponible`). */
export function obtenerAccesorio(id: string, signal?: AbortSignal): Promise<AccesorioPublicoDetalle> {
  return apiGetPublico<AccesorioPublicoDetalle>(`${RUTA_TIENDA}/${encodeURIComponent(id)}`, signal);
}

/** Modelos compatibles de los productos publicados, ya ordenados por el backend (los chips del filtro). */
export function obtenerModelos(signal?: AbortSignal): Promise<string[]> {
  return apiGetPublico<string[]>(`${RUTA_TIENDA}/modelos`, signal);
}

/** URL directa de una foto (pública y cacheable: va en un `<img>` sin token). */
export function urlDeFotoDeAccesorio(productoId: string, fotoId: string, base: string = API_BASE_URL): string {
  return `${base}${RUTA_TIENDA}/${encodeURIComponent(productoId)}/fotos/${encodeURIComponent(fotoId)}`;
}
