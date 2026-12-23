import type { Entrega, FormaDePago } from "./api";

/** Lo que se escribió en "Hacer el pedido". */
export type BorradorDelPedido = { entrega: Entrega; direccion: string; nota: string; pago: FormaDePago };

/*
 * Para confirmar el email hay que ir al correo, y su enlace vuelve al carrito en otra pestaña: lo escrito tiene que estar ahí
 * también. Se guarda solo en ese caso, es de una cuenta, dura un día y se borra al hacer el pedido o cerrar sesión. Este archivo
 * va con la app entera (lo usa `AuthProvider`): sin más dependencias.
 */
const CLAVE = "puntoios.pedido.borrador.v1";
const DURA_MS = 24 * 60 * 60 * 1000;

export function guardarBorradorDelPedido(uid: string, borrador: BorradorDelPedido, ahora = Date.now()): void {
  try {
    window.localStorage.setItem(CLAVE, JSON.stringify({ uid, vence: ahora + DURA_MS, borrador }));
  } catch {
    // Sin almacén (modo privado, cuota llena) queda lo que hay en la pantalla.
  }
}

/** El de esa cuenta, si no venció. Se valida: puede ser de otra versión o estar roto. */
export function leerBorradorDelPedido(uid: string, ahora = Date.now()): BorradorDelPedido | null {
  try {
    const guardado = JSON.parse(window.localStorage.getItem(CLAVE) ?? "null") as {
      uid?: unknown;
      vence?: unknown;
      borrador?: Record<string, unknown>;
    } | null;
    if (!guardado || guardado.uid !== uid || typeof guardado.vence !== "number" || guardado.vence < ahora) return null;
    const { entrega, direccion, nota, pago } = guardado.borrador ?? {};
    return {
      entrega: entrega === "envio" ? "envio" : "retiro",
      direccion: typeof direccion === "string" ? direccion : "",
      nota: typeof nota === "string" ? nota : "",
      pago: pago === "whatsapp" ? "whatsapp" : "transferencia",
    };
  } catch {
    return null;
  }
}

export function olvidarBorradorDelPedido(): void {
  try {
    window.localStorage.removeItem(CLAVE);
  } catch {
    // Sin almacén no hay nada que borrar.
  }
}
