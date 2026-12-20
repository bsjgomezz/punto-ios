import { estaEnModoApp } from "@/features/pwa/instalacion";

/*
 * Ingreso con Google en celulares y en la app instalada (iPhone: la ventana emergente de Google no abre o nunca
 * vuelve, y la promesa queda colgada). Ahí se usa la redirección: la página se va a Google y vuelve a /ingresar.
 * Antes de irse se deja una marca en sessionStorage (dura lo que la pestaña) con el "Recordarme" y el `volver`, para
 * terminar el ingreso al volver.
 */

const CLAVE = "puntoios.ingreso-google";

export type MarcaIngresoGoogle = {
  /** "Recordarme en este dispositivo": false deja la sesión solo hasta cerrar el navegador. */
  remember: boolean;
  /** Ruta a la que volver después de ingresar (el `volver` de /ingresar). */
  volver: string | null;
};

type Entorno = {
  userAgent: string;
  platform: string;
  maxTouchPoints: number;
  modoApp: boolean;
};

function entornoActual(): Entorno | null {
  if (typeof window === "undefined") return null;
  const nav = window.navigator;
  return {
    userAgent: nav.userAgent ?? "",
    platform: nav.platform ?? "",
    maxTouchPoints: nav.maxTouchPoints ?? 0,
    modoApp: estaEnModoApp(),
  };
}

/**
 * ¿Ingresar con redirección en vez de ventana emergente? Sí en iPhone/iPod/iPad (también el iPad que se presenta
 * como Mac con pantalla táctil), en Android y cuando la app está instalada (standalone). En la compu, ventana.
 */
export function usarRedireccionParaGoogle(entorno: Entorno | null = entornoActual()): boolean {
  if (!entorno) return false;
  if (entorno.modoApp) return true;
  if (/iPhone|iPad|iPod/i.test(entorno.userAgent)) return true;
  const ipadComoMac =
    (entorno.platform === "MacIntel" || /Macintosh/i.test(entorno.userAgent)) && entorno.maxTouchPoints > 1;
  if (ipadComoMac) return true;
  return /Android/i.test(entorno.userAgent);
}

function almacen(): Storage | null {
  try {
    return typeof window === "undefined" ? null : window.sessionStorage;
  } catch {
    return null;
  }
}

/** Se llama justo antes de redirigir a Google. */
export function marcarIngresoGoogle(marca: MarcaIngresoGoogle): void {
  try {
    almacen()?.setItem(CLAVE, JSON.stringify(marca));
  } catch {
    // Sin sessionStorage (modo privado viejo) igual se puede ingresar: solo se pierde el "Recordarme" y el volver.
  }
}

/** El texto guardado tal cual (sirve para borrar solo esa marca y no una más nueva). */
export function leerMarcaCruda(): string | null {
  try {
    return almacen()?.getItem(CLAVE) ?? null;
  } catch {
    return null;
  }
}

export function interpretarMarca(cruda: string | null): MarcaIngresoGoogle | null {
  if (!cruda) return null;
  try {
    const valor = JSON.parse(cruda) as Partial<MarcaIngresoGoogle> | null;
    if (!valor || typeof valor !== "object") return null;
    return {
      remember: valor.remember !== false,
      volver: typeof valor.volver === "string" ? valor.volver : null,
    };
  } catch {
    return null;
  }
}

/** ¿Hay un ingreso con Google por redirección empezado en esta pestaña? */
export function hayIngresoGooglePendiente(): boolean {
  return leerMarcaCruda() !== null;
}

/** Borra la marca; con `soloSiEs`, solo si sigue siendo esa (no pisa una redirección empezada después). */
export function borrarMarcaIngresoGoogle(soloSiEs?: string): void {
  try {
    const guardada = almacen();
    if (!guardada) return;
    if (soloSiEs !== undefined && guardada.getItem(CLAVE) !== soloSiEs) return;
    guardada.removeItem(CLAVE);
  } catch {
    // Nada que hacer.
  }
}
