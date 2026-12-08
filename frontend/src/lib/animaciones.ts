"use client";

import { useSyncExternalStore } from "react";

/**
 * Preferencia de animaciones del sitio. Se guarda en el navegador y se refleja como `data-animaciones="on|off"` en
 * `<html>`: el CSS apaga animaciones y transiciones con `html[data-animaciones="off"]`.
 *
 * Sin una elección guardada, arranca apagada si el sistema pide reducir movimiento o si el equipo tiene pocos recursos
 * (2 núcleos o menos, o 2 GB de memoria o menos); si no, prendida.
 */
export const CLAVE_ANIMACIONES = "puntoios.animaciones";

const EVENTO = "puntoios:animaciones";

/**
 * Script que corre en el <head> antes de pintar (lo inserta el layout), para que no se vea un parpadeo de animaciones
 * que después se apagan. Es la misma regla que `preferenciaInicial`, escrita sin dependencias.
 */
export const SCRIPT_ANIMACIONES = `(function(){try{var d=document.documentElement,v=null;try{v=localStorage.getItem(${JSON.stringify(
  CLAVE_ANIMACIONES,
)})}catch(e){}if(v!=="on"&&v!=="off"){var n=navigator,r=window.matchMedia&&window.matchMedia("(prefers-reduced-motion: reduce)").matches,p=(n.hardwareConcurrency&&n.hardwareConcurrency<=2)||(n.deviceMemory&&n.deviceMemory<=2);v=r||p?"off":"on"}d.setAttribute("data-animaciones",v)}catch(e){}})();`;

type NavegadorConMemoria = Navigator & { deviceMemory?: number };

/** La regla sin elección guardada (la misma que el script del <head>). */
export function preferenciaInicial(): boolean {
  if (typeof window === "undefined") return true;
  try {
    const guardada = window.localStorage.getItem(CLAVE_ANIMACIONES);
    if (guardada === "on") return true;
    if (guardada === "off") return false;
  } catch {
    // Almacenamiento bloqueado (modo privado): se decide por el equipo.
  }
  const reducir = typeof window.matchMedia === "function" && window.matchMedia("(prefers-reduced-motion: reduce)").matches;
  const navegador = window.navigator as NavegadorConMemoria;
  const pocosRecursos =
    (navegador.hardwareConcurrency > 0 && navegador.hardwareConcurrency <= 2) ||
    (navegador.deviceMemory !== undefined && navegador.deviceMemory > 0 && navegador.deviceMemory <= 2);
  return !(reducir || pocosRecursos);
}

/** ¿Están prendidas ahora? Lee el atributo de <html>; si todavía no está, aplica la regla inicial. */
export function animacionesActivas(): boolean {
  if (typeof document === "undefined") return true;
  const valor = document.documentElement.getAttribute("data-animaciones");
  if (valor === "on") return true;
  if (valor === "off") return false;
  return preferenciaInicial();
}

/** Prende o apaga las animaciones, guarda la elección y avisa a quien esté escuchando. */
export function cambiarAnimaciones(activas: boolean) {
  document.documentElement.setAttribute("data-animaciones", activas ? "on" : "off");
  try {
    window.localStorage.setItem(CLAVE_ANIMACIONES, activas ? "on" : "off");
  } catch {
    // Sin almacenamiento la elección dura hasta cerrar la pestaña.
  }
  window.dispatchEvent(new Event(EVENTO));
}

function suscribir(avisar: () => void) {
  // Otra pestaña cambió la elección: se aplica también acá.
  const desdeOtraPestana = (evento: StorageEvent) => {
    if (evento.key !== CLAVE_ANIMACIONES || (evento.newValue !== "on" && evento.newValue !== "off")) return;
    document.documentElement.setAttribute("data-animaciones", evento.newValue);
    avisar();
  };
  window.addEventListener(EVENTO, avisar);
  window.addEventListener("storage", desdeOtraPestana);
  return () => {
    window.removeEventListener(EVENTO, avisar);
    window.removeEventListener("storage", desdeOtraPestana);
  };
}

/** Estado de las animaciones para un componente (true en el servidor, para que el primer render coincida). */
export function useAnimaciones(): boolean {
  return useSyncExternalStore(suscribir, animacionesActivas, () => true);
}
