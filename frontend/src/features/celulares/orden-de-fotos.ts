/** Rectángulo de un casillero de la galería en pantalla (lo que devuelve `getBoundingClientRect`). */
export type Casillero = { left: number; top: number; width: number; height: number };

/** Copia de `lista` con el elemento de la posición `desde` movido a la posición `hasta` (las demás se corren). */
export function moverElemento<T>(lista: readonly T[], desde: number, hasta: number): T[] {
  const copia = [...lista];
  if (desde < 0 || desde >= copia.length || hasta < 0 || hasta >= copia.length || desde === hasta) return copia;
  const [movido] = copia.splice(desde, 1);
  copia.splice(hasta, 0, movido);
  return copia;
}

/**
 * Posición del casillero cuyo centro queda más cerca del puntero: ahí cae la foto que se arrastra. -1 si no hay
 * casilleros. Se usa el centro (y no "el casillero debajo del puntero") para que soltar entre dos fotos o un poco
 * afuera de la galería igual tenga un destino claro.
 */
export function casilleroMasCercano(x: number, y: number, casilleros: readonly (Casillero | null | undefined)[]): number {
  let mejor = -1;
  let mejorDistancia = Number.POSITIVE_INFINITY;
  casilleros.forEach((c, indice) => {
    if (!c) return;
    const dx = x - (c.left + c.width / 2);
    const dy = y - (c.top + c.height / 2);
    const distancia = dx * dx + dy * dy;
    if (distancia < mejorDistancia) {
      mejor = indice;
      mejorDistancia = distancia;
    }
  });
  return mejor;
}

/** Píxeles que tiene que moverse el puntero para que cuente como arrastre (menos es un toque o un clic). */
export const UMBRAL_DE_ARRASTRE = 6;

/** Si el puntero se movió lo suficiente desde donde se apoyó como para empezar a arrastrar. */
export function superaUmbral(x0: number, y0: number, x: number, y: number): boolean {
  return Math.hypot(x - x0, y - y0) >= UMBRAL_DE_ARRASTRE;
}
