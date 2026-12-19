import type { UsuarioActual } from "@/features/auth/use-me";
import { PREFIJO_ME } from "./copia-stock";

/**
 * Última identidad confirmada por el servidor (`/api/v1/me`), por usuario: `puntoios.me.<uid>` (F12, S35d). Sirve solo
 * para dejar ver el stock sin conexión. Se usa únicamente cuando el pedido falla por red; un 401/403 real nunca la usa.
 */

export const claveIdentidad = (uid: string) => `${PREFIJO_ME}${uid}`;

function almacen(): Storage | null {
  try {
    return typeof window === "undefined" ? null : window.localStorage;
  } catch {
    return null;
  }
}

export function guardarCopiaIdentidad(uid: string | null | undefined, me: UsuarioActual): void {
  const ls = almacen();
  if (!ls || !uid || me.uid !== uid) return;
  const copia: UsuarioActual = {
    uid: me.uid,
    email: me.email,
    emailVerificado: me.emailVerificado,
    nombre: me.nombre,
    usuarioId: me.usuarioId,
    rol: me.rol,
    permisos: me.permisos,
  };
  try {
    ls.setItem(claveIdentidad(uid), JSON.stringify(copia));
  } catch {
    // Cuota llena: sin copia, sin conexión no se entra (como antes).
  }
}

/** La copia guardada, marcada `sinConexion: true`; null si no hay o no es del personal. */
export function leerCopiaIdentidad(uid: string | null | undefined): UsuarioActual | null {
  const ls = almacen();
  if (!ls || !uid) return null;
  try {
    const crudo = ls.getItem(claveIdentidad(uid));
    if (!crudo) return null;
    const dato = JSON.parse(crudo) as Record<string, unknown>;
    if (
      dato.uid !== uid ||
      typeof dato.rol !== "string" ||
      !dato.rol ||
      !Array.isArray(dato.permisos) ||
      !dato.permisos.every((p) => typeof p === "string")
    ) {
      return null;
    }
    return {
      uid,
      email: typeof dato.email === "string" ? dato.email : null,
      emailVerificado: dato.emailVerificado === true,
      nombre: typeof dato.nombre === "string" ? dato.nombre : null,
      usuarioId: typeof dato.usuarioId === "string" ? dato.usuarioId : null,
      rol: dato.rol,
      permisos: dato.permisos as string[],
      sinConexion: true,
    };
  } catch {
    return null;
  }
}

/**
 * Fallo de red: el pedido no llegó al servidor (`TypeError` de fetch) o Firebase no pudo renovar el token sin
 * internet. Nunca una respuesta del servidor (`ApiError`, p. ej. 401/403).
 */
export function esFalloDeRed(error: unknown): boolean {
  if (error instanceof TypeError) return true;
  const code = typeof error === "object" && error !== null && "code" in error ? (error as { code: unknown }).code : null;
  return code === "auth/network-request-failed";
}
