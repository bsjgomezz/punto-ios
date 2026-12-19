"use client";

import { createContext, useCallback, useContext, useMemo, useSyncExternalStore, type ReactNode } from "react";
import { AVISO_INSTALACION as AVISO } from "./script-instalacion";

/** Evento que Chrome y Edge disparan cuando la app se puede instalar (no está en los tipos del DOM). */
export interface EventoInstalacion extends Event {
  prompt: () => Promise<void>;
  userChoice: Promise<{ outcome: "accepted" | "dismissed"; platform?: string }>;
}

type VentanaConInstalacion = Window & {
  __puntoiosInstalar?: EventoInstalacion | null;
  __puntoiosInstalada?: boolean;
};

type EstadoInstalacion = { evento: EventoInstalacion | null; instalada: boolean };

const SIN_EVENTO: EstadoInstalacion = { evento: null, instalada: false };
let ultimo: EstadoInstalacion = SIN_EVENTO;

function ventana(): VentanaConInstalacion {
  return window as VentanaConInstalacion;
}

function leer(): EstadoInstalacion {
  const w = ventana();
  const evento = w.__puntoiosInstalar ?? null;
  const instalada = w.__puntoiosInstalada === true;
  if (ultimo.evento !== evento || ultimo.instalada !== instalada) ultimo = { evento, instalada };
  return ultimo;
}

function avisar() {
  window.dispatchEvent(new Event(AVISO));
}

/*
 * Además del script del <head>, se escucha acá: si el script no corrió (o el evento llega después), igual se guarda.
 * Hacer lo mismo dos veces no cambia nada: el evento queda en `window`.
 */
function alPoderInstalar(event: Event) {
  event.preventDefault();
  ventana().__puntoiosInstalar = event as EventoInstalacion;
  avisar();
}

function alInstalar() {
  const w = ventana();
  w.__puntoiosInstalar = null;
  w.__puntoiosInstalada = true;
  avisar();
}

function suscribir(cambio: () => void) {
  window.addEventListener(AVISO, cambio);
  window.addEventListener("beforeinstallprompt", alPoderInstalar);
  window.addEventListener("appinstalled", alInstalar);
  return () => {
    window.removeEventListener(AVISO, cambio);
    window.removeEventListener("beforeinstallprompt", alPoderInstalar);
    window.removeEventListener("appinstalled", alInstalar);
  };
}

type ValorInstalacion = {
  /** true si el navegador ofreció instalar (Chrome/Edge): se puede mostrar "Instalar ahora". */
  puedeInstalarAhora: boolean;
  /** true si se instaló desde esta pestaña. */
  instalada: boolean;
  /** Abre el cartel de instalación del navegador. Devuelve la respuesta, o null si no había nada que abrir. */
  instalar: () => Promise<"accepted" | "dismissed" | null>;
};

const SIN_PROVEEDOR: ValorInstalacion = {
  puedeInstalarAhora: false,
  instalada: false,
  instalar: async () => null,
};

const InstalacionContext = createContext<ValorInstalacion>(SIN_PROVEEDOR);

/** Guarda el `beforeinstallprompt` desde que carga la página y lo comparte con el botón "Instalar app". */
export function InstalacionProvider({ children }: { children: ReactNode }) {
  const estado = useSyncExternalStore(suscribir, leer, () => SIN_EVENTO);

  const instalar = useCallback(async () => {
    const evento = estado.evento;
    if (!evento) return null;
    // Un mismo evento se puede usar una sola vez.
    ventana().__puntoiosInstalar = null;
    avisar();
    await evento.prompt();
    const { outcome } = await evento.userChoice;
    return outcome;
  }, [estado.evento]);

  const valor = useMemo<ValorInstalacion>(
    () => ({ puedeInstalarAhora: estado.evento !== null, instalada: estado.instalada, instalar }),
    [estado.evento, estado.instalada, instalar],
  );

  return <InstalacionContext.Provider value={valor}>{children}</InstalacionContext.Provider>;
}

/** Estado de la instalación. Sin proveedor (p. ej. en pruebas de una pantalla) no ofrece "Instalar ahora". */
export function useInstalacion(): ValorInstalacion {
  return useContext(InstalacionContext);
}

function suscribirModoApp(cambio: () => void) {
  if (typeof window.matchMedia !== "function") return () => {};
  const consulta = window.matchMedia("(display-mode: standalone)");
  consulta.addEventListener?.("change", cambio);
  return () => consulta.removeEventListener?.("change", cambio);
}

/** ¿Está abierta como app instalada? (Android/PC: display-mode standalone; iPhone: navigator.standalone). */
export function estaEnModoApp(): boolean {
  const enIphone = (window.navigator as Navigator & { standalone?: boolean }).standalone === true;
  const enOtros = typeof window.matchMedia === "function" && window.matchMedia("(display-mode: standalone)").matches;
  return enIphone || enOtros;
}

/** En el servidor se supone instalada: el botón aparece recién al hidratar, sin diferencias entre servidor y cliente. */
export function useEnModoApp(): boolean {
  return useSyncExternalStore(suscribirModoApp, estaEnModoApp, () => true);
}
