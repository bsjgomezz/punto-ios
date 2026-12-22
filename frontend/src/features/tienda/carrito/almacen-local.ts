import type { LineaCarrito } from "./api";

/**
 * Carrito del navegador (sin sesión de cliente): `localStorage` con la clave `puntoios.carrito.v1` para los accesorios y
 * otra, `puntoios.carrito.celulares.v1`, para los iPhones (una lista de ids: siempre es una unidad). Van aparte para que
 * una pestaña de antes, que reescribe la primera, no los borre. Si el navegador no deja usarlo (modo privado, cuota
 * llena), el carrito sigue funcionando en memoria mientras la página esté abierta.
 * Es un almacén externo para `useSyncExternalStore`: `leerLineas` y `leerCelulares` devuelven siempre la misma referencia
 * hasta que cambian.
 */

export const CLAVE_CARRITO = "puntoios.carrito.v1";
export const CLAVE_CELULARES = "puntoios.carrito.celulares.v1";
/** Líneas distintas en total, sumando accesorios e iPhones. */
export const MAX_LINEAS = 20;
export const MAX_CANTIDAD = 10;

const VACIO: LineaCarrito[] = [];
const SIN_CELULARES: string[] = [];

let cache: LineaCarrito[] | null = null;
let cacheCelulares: string[] | null = null;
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

/** Valida los ids de iPhones leídos: solo textos, sin repetir, hasta 20. */
export function normalizarCelulares(valor: unknown): string[] {
  if (!Array.isArray(valor)) return SIN_CELULARES;
  const ids = new Set(valor.filter((id): id is string => typeof id === "string" && id !== ""));
  return ids.size === 0 ? SIN_CELULARES : [...ids].slice(0, MAX_LINEAS);
}

function leerDelNavegador<T>(clave: string, normalizar: (valor: unknown) => T): T {
  try {
    const crudo = window.localStorage.getItem(clave);
    return normalizar(crudo ? JSON.parse(crudo) : null);
  } catch {
    return normalizar(null);
  }
}

/** Líneas actuales. En el servidor (prerender) siempre vacío: no hay `window`. */
export function leerLineas(): LineaCarrito[] {
  if (cache) return cache;
  if (typeof window === "undefined") return VACIO;
  cache = leerDelNavegador(CLAVE_CARRITO, normalizarLineas);
  return cache;
}

export function leerLineasEnServidor(): LineaCarrito[] {
  return VACIO;
}

/** Ids de los iPhones del carrito. En el servidor (prerender) siempre vacío. */
export function leerCelulares(): string[] {
  if (cacheCelulares) return cacheCelulares;
  if (typeof window === "undefined") return SIN_CELULARES;
  cacheCelulares = leerDelNavegador(CLAVE_CELULARES, normalizarCelulares);
  return cacheCelulares;
}

export function leerCelularesEnServidor(): string[] {
  return SIN_CELULARES;
}

function avisar() {
  for (const oyente of oyentes) oyente();
}

function guardar(clave: string, lista: unknown[]) {
  try {
    if (lista.length === 0) window.localStorage.removeItem(clave);
    else window.localStorage.setItem(clave, JSON.stringify(lista));
  } catch {
    // Sin localStorage: queda en memoria (`cache` y `cacheCelulares`).
  }
  avisar();
}

function escribir(lineas: LineaCarrito[]) {
  cache = lineas.length === 0 ? VACIO : lineas;
  guardar(CLAVE_CARRITO, lineas);
}

function escribirCelulares(celulares: string[]) {
  cacheCelulares = celulares.length === 0 ? SIN_CELULARES : celulares;
  guardar(CLAVE_CELULARES, celulares);
}

/** Otra pestaña cambió el carrito: se vuelve a leer. */
function alCambiarEnOtraPestana(evento: StorageEvent) {
  // key null: se borró todo el almacenamiento.
  if (evento.key !== null && evento.key !== CLAVE_CARRITO && evento.key !== CLAVE_CELULARES) return;
  if (evento.key !== CLAVE_CELULARES) cache = null;
  if (evento.key !== CLAVE_CARRITO) cacheCelulares = null;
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

const estaLleno = () => leerLineas().length + leerCelulares().length >= MAX_LINEAS;

/** Suma unidades de una variante, con tope (10 o lo que haya disponible). Máximo 20 productos distintos, con los iPhones. */
export function agregarLinea(varianteId: string, cantidad: number, tope: number = MAX_CANTIDAD): ResultadoAgregar {
  const lineas = leerLineas();
  const limite = Math.max(1, Math.min(MAX_CANTIDAD, tope));
  const actual = lineas.find((l) => l.varianteId === varianteId);
  if (!actual && estaLleno()) return { ok: false, motivo: "lleno" };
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

/** Suma un iPhone (una unidad): si ya estaba, no cambia nada. */
export function agregarCelular(id: string): ResultadoAgregar {
  const celulares = leerCelulares();
  if (celulares.includes(id)) return { ok: true, cantidad: 1, sinCambios: true };
  if (estaLleno()) return { ok: false, motivo: "lleno" };
  escribirCelulares([...celulares, id]);
  return { ok: true, cantidad: 1, sinCambios: false };
}

export function quitarCelular(id: string) {
  descontarCelulares([id]);
}

/** Saca los iPhones que ya se pasaron a la cuenta; los que se agregaron mientras tanto quedan. */
export function descontarCelulares(ids: string[]) {
  const celulares = leerCelulares();
  const quedan = celulares.filter((id) => !ids.includes(id));
  if (quedan.length !== celulares.length) escribirCelulares(quedan);
}

/** Solo para pruebas: olvida lo leído para volver a leer `localStorage`. */
export function reiniciarAlmacenLocal() {
  cache = null;
  cacheCelulares = null;
}
