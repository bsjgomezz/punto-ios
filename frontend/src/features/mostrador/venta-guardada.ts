import { useSyncExternalStore } from "react";
import type { VentaEnCurso } from "./venta-en-curso";

export const VENTA_VACIA: VentaEnCurso = {
  lineas: [],
  cliente: null,
  metodo: null,
  nota: "",
  cobrando: false,
  error: null,
  comprobante: null,
};

/*
 * La venta en curso vive fuera de las pantallas: ir a una ficha y volver no la pierde, aunque Next haya descartado la
 * pantalla (conserva unas pocas). Solo en memoria: recargar empieza de cero. Es de una cuenta: `AuthProvider` la vacía al
 * cerrar sesión o entrar con otra, y nadie más la puede leer. Este archivo va con la app entera (lo usa `AuthProvider`):
 * sin más dependencias.
 */
let guardada: { uid: string; venta: VentaEnCurso } | null = null;
const oyentes = new Set<() => void>();

function guardar(nueva: typeof guardada) {
  guardada = nueva;
  oyentes.forEach((avisar) => avisar());
}

export const leerVenta = (uid: string | undefined): VentaEnCurso =>
  guardada !== null && guardada.uid === uid ? guardada.venta : VENTA_VACIA;

export function cambiarVenta(uid: string, cambio: (venta: VentaEnCurso) => VentaEnCurso) {
  guardar({ uid, venta: cambio(leerVenta(uid)) });
}

/** Deja solo la venta de esa cuenta (null = ninguna): la de cualquier otra se vacía. */
export function conservarVentaDe(uid: string | null) {
  if (guardada !== null && guardada.uid !== uid) guardar(null);
}

function suscribir(avisar: () => void) {
  oyentes.add(avisar);
  return () => void oyentes.delete(avisar);
}

export const useVentaEnCurso = (uid: string | undefined): VentaEnCurso =>
  useSyncExternalStore(
    suscribir,
    () => leerVenta(uid),
    () => VENTA_VACIA,
  );
