import { useMemo, useSyncExternalStore } from "react";
import { vi } from "vitest";

/*
 * next/navigation de prueba sobre la dirección de jsdom. Como el router de Next, `usePathname` y `useSearchParams` siguen
 * a `history.replaceState`, y cada navegación nueva (no la de ir atrás) trae otro `bfcacheId`.
 */
const oyentes = new Set<() => void>();
let visita = 0;

const suscribir = (oyente: () => void) => {
  oyentes.add(oyente);
  return () => void oyentes.delete(oyente);
};
const avisar = () => oyentes.forEach((oyente) => oyente());

const reemplazar = window.history.replaceState.bind(window.history);
window.history.replaceState = (...argumentos) => {
  reemplazar(...argumentos);
  avisar();
};

/** Toca un enlace a `direccion`. */
export function abrir(direccion: string) {
  visita++;
  reemplazar(null, "", direccion);
  avisar();
}

/** Vuelve atrás a una dirección ya visitada: misma visita. */
export function volverA(direccion: string, visitaAnterior: number) {
  visita = visitaAnterior;
  reemplazar(null, "", direccion);
  avisar();
}

export const visitaActual = () => visita;

export const push = vi.fn();

export const useRouter = () => ({ replace: vi.fn(), push, bfcacheId: String(useSyncExternalStore(suscribir, () => visita)) });
export const usePathname = () => useSyncExternalStore(suscribir, () => window.location.pathname);
export function useSearchParams() {
  const consulta = useSyncExternalStore(suscribir, () => window.location.search);
  return useMemo(() => new URLSearchParams(consulta), [consulta]);
}
