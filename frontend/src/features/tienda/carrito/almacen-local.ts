import type { LineaCarrito } from "./api";

/**
 * Carrito del navegador (sin sesión de cliente): `localStorage` con la clave `puntoios.carrito.v1`. Si el navegador no
 * deja usarlo (modo privado, cuota llena), el carrito sigue funcionando en memoria mientras la página esté abierta.
 * Es un almacén externo para `useSyncExternalStore`: `leerLineas` devuelve siempre la misma referencia hasta que cambia.
 */

export const CLAVE_CARRITO = "puntoios.carrito.v1";
export const MAX_LINEAS = 20;
export const MAX_CANTIDAD = 10;

const VACIO: LineaCarrito[] = [];

let cache: LineaCarrito[] | null = null;
const oyentes = new Set<() => void>();

/** Valida lo leído (puede venir de otra versión o estar roto): ids de texto, cantidades 1–10, sin repetir, hasta 20. */
export function normalizarLineas(valor: unknown): LineaCarrito[] {
  if (!Array.isArray(valor)) return VACIO;
  const porVariante = new Map<string, number>();
  for (const dato of valor) {
    if (!dato || typeof dato !== "object") continue;
    const { varianteId, cantidad } = dato as Record<string, unknown>;
    if (typeof varianteId !== "string" || !varianteId || typeof cantidad !== "number" || !Number.isFinite(cantidad)) {
      continue;
    }
    const entera = Math.trunc(cantidad);
    if (entera < 1) continue;
    if (!porVariante.has(varianteId) && porVariante.size >= MAX_LINEAS) continue;
    porVariante.set(varianteId, Math.min(MAX_CANTIDAD, (porVariante.get(varianteId) ?? 0) + entera));
  }
  return porVariante.size === 0 ? VACIO : [...porVariante].map(([varianteId, cantidad]) => ({ varianteId, cantidad }));
}

function leerDelNavegador(): LineaCarrito[] {
  try {
    const crudo = window.localStorage.getItem(CLAVE_CARRITO);
    return crudo ? normalizarLineas(JSON.parse(crudo)) : VACIO;
  } catch {
    return VACIO;
  }
}

/** Líneas actuales. En el servidor (prerender) siempre vacío: no hay `window`. */
export function leerLineas(): LineaCarrito[] {
  if (cache) return cache;
  if (typeof window === "undefined") return VACIO;
  cache = leerDelNavegador();
  return cache;
}

export function leerLineasEnServidor(): LineaCarrito[] {
  return VACIO;
}

function avisar() {
  for (const oyente of oyentes) oyente();
}

function escribir(lineas: LineaCarrito[]) {
  cache = lineas.length === 0 ? VACIO : lineas;
  try {
    if (lineas.length === 0) window.localStorage.removeItem(CLAVE_CARRITO);
    else window.localStorage.setItem(CLAVE_CARRITO, JSON.stringify(lineas));
  } catch {
    // Sin localStorage: queda en memoria (`cache`).
  }
  avisar();
}

/** Otra pestaña cambió el carrito: se vuelve a leer. */
function alCambiarEnOtraPestana(evento: StorageEvent) {
  if (evento.key !== null && evento.key !== CLAVE_CARRITO) return;
  cache = null;
  avisar();
}

export function suscribir(oyente: () => void): () => void {
  oyentes.add(oyente);
  if (oyentes.size === 1 && typeof window !== "undefined") window.addEventListener("storage", alCambiarEnOtraPestana);
  return () => {
    oyentes.delete(oyente);
    if (oyentes.size === 0 && typeof window !== "undefined") {
      window.removeEventListener("storage", alCambiarEnOtraPestana);
    }
  };
}

export type ResultadoAgregar =
  | { ok: true; cantidad: number; sinCambios: boolean }
  | { ok: false; motivo: "lleno" };

/** Suma unidades de una variante, con tope (10 o lo que haya disponible). Máximo 20 productos distintos. */
export function agregarLinea(varianteId: string, cantidad: number, tope: number = MAX_CANTIDAD): ResultadoAgregar {
  const lineas = leerLineas();
  const limite = Math.max(1, Math.min(MAX_CANTIDAD, tope));
  const actual = lineas.find((l) => l.varianteId === varianteId);
  if (!actual && lineas.length >= MAX_LINEAS) return { ok: false, motivo: "lleno" };
  const nueva = Math.min(limite, (actual?.cantidad ?? 0) + Math.max(1, Math.trunc(cantidad)));
  if (actual && actual.cantidad >= nueva) return { ok: true, cantidad: actual.cantidad, sinCambios: true };
  escribir(
    actual
      ? lineas.map((l) => (l.varianteId === varianteId ? { varianteId, cantidad: nueva } : l))
      : [...lineas, { varianteId, cantidad: nueva }],
  );
  return { ok: true, cantidad: nueva, sinCambios: false };
}

/** Fija la cantidad de una variante (0 = quitarla). */
export function fijarCantidad(varianteId: string, cantidad: number) {
  const lineas = leerLineas();
  const valor = Math.min(MAX_CANTIDAD, Math.max(0, Math.trunc(cantidad)));
  if (valor === 0) {
    escribir(lineas.filter((l) => l.varianteId !== varianteId));
    return;
  }
  escribir(lineas.map((l) => (l.varianteId === varianteId ? { varianteId, cantidad: valor } : l)));
}

/**
 * Descuenta lo que ya se pasó a la cuenta (tras la fusión). Si mientras tanto se agregó algo más, eso queda para la
 * próxima fusión en vez de perderse.
 */
export function descontarLineas(fusionadas: LineaCarrito[]) {
  const restar = new Map(fusionadas.map((l) => [l.varianteId, l.cantidad]));
  const quedan = leerLineas()
    .map((l) => ({ varianteId: l.varianteId, cantidad: l.cantidad - (restar.get(l.varianteId) ?? 0) }))
    .filter((l) => l.cantidad > 0);
  escribir(quedan);
}

/** Solo para pruebas: olvida lo leído para volver a leer `localStorage`. */
export function reiniciarAlmacenLocal() {
  cache = null;
}
