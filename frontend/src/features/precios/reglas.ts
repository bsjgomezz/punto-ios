import { formatearMonto } from "@/features/reparaciones/api";
import { ApiError } from "@/lib/api/client";

export const LO_CAMBIA_GESTION = "El precio lo cambia Gestión.";
export const FALTA_EL_PRECIO = "Falta que Gestión ponga el precio.";

/**
 * 403 `precio_no_permitido`: se mandó otro precio que el que está puesto. `precio`: el que corresponde (null si no hay o si el
 * servidor no lo dice). Si no es el de la pantalla, cambió mientras estaba abierta. null si el error es otro.
 */
export function rechazoDePrecio(error: unknown): { precio: number | null; mensaje: string } | null {
  if (!(error instanceof ApiError) || error.problem?.codigo !== "precio_no_permitido") return null;
  const { precio, title } = error.problem;
  if (typeof precio !== "number") return { precio: null, mensaje: title ?? LO_CAMBIA_GESTION };
  return { precio, mensaje: `El precio que corresponde es ${formatearMonto(precio)}. ${LO_CAMBIA_GESTION}` };
}

/**
 * Guardar una ficha sin permiso para cambiar su precio. Se manda el que se ve, porque un servidor anterior borraría uno que
 * falta; si Gestión lo cambió mientras tanto, el de ahora lo rechaza, y sin mandarlo deja el que está.
 */
export async function guardarSinTocarElPrecio<T>(conElQueSeVe: () => Promise<T>, sinPrecio: () => Promise<T>): Promise<T> {
  try {
    return await conElQueSeVe();
  } catch (error) {
    if (!rechazoDePrecio(error)) throw error;
    return sinPrecio();
  }
}
