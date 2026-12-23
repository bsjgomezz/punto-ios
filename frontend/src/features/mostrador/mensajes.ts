import { ApiError } from "@/lib/api/client";

/** Lo que dice el servidor cuando el problema es del pedido; si no respondió, que se pruebe otra vez. */
export function mensajeDeError(error: unknown): string {
  if (error instanceof ApiError) {
    if (error.status === 403) return error.problem?.title ?? "Tu rol no permite esta operación.";
    if (error.status >= 400 && error.status < 500) return error.message;
  }
  return "No se pudo completar. Verificá la conexión e intentá de nuevo.";
}
