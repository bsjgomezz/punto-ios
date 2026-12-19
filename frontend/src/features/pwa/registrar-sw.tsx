"use client";

import { useEffect, useRef, useState } from "react";

/** Mensaje que activa el service worker en espera (ver public/sw.js). */
export const MENSAJE_ACTUALIZAR = { tipo: "ACTUALIZAR" } as const;

/** URL del service worker de este build: cambia en cada build y así el navegador detecta la versión nueva. */
export function urlDelServiceWorker(version: string | undefined): string {
  return version ? `/sw.js?v=${encodeURIComponent(version)}` : "/sw.js";
}

/**
 * Registra el service worker (solo en producción) y, si hay una versión nueva esperando, muestra un aviso fijo abajo
 * con el botón Actualizar. Al tocarlo, el worker nuevo toma el control y la página se recarga una vez.
 *
 * En desarrollo desregistra cualquier worker que haya quedado de un `next start`: guardaría archivos de Turbopack que
 * cambian sin cambiar de nombre.
 */
export function RegistrarSw() {
  const [enEspera, setEnEspera] = useState<ServiceWorker | null>(null);
  const [actualizando, setActualizando] = useState(false);
  const recargado = useRef(false);

  useEffect(() => {
    if (typeof navigator === "undefined" || !("serviceWorker" in navigator)) return;
    const sw = navigator.serviceWorker;

    if (process.env.NODE_ENV !== "production") {
      sw.getRegistrations?.()
        .then((registros) => registros.forEach((registro) => void registro.unregister()))
        .catch(() => {});
      return;
    }

    let cancelado = false;
    let registro: ServiceWorkerRegistration | null = null;

    function avisarSiEspera(reg: ServiceWorkerRegistration) {
      // Sin controlador es la primera instalación: no hay "versión nueva" que avisar.
      if (!cancelado && reg.waiting && sw.controller) setEnEspera(reg.waiting);
    }

    function alEncontrarVersion() {
      const reg = registro;
      const nuevo = reg?.installing;
      if (!reg || !nuevo) return;
      nuevo.addEventListener("statechange", () => {
        if (nuevo.state === "installed") avisarSiEspera(reg);
      });
    }

    function alCambiarControlador() {
      if (recargado.current) return;
      recargado.current = true;
      window.location.reload();
    }

    function alVolverALaPestana() {
      if (document.visibilityState === "visible") registro?.update().catch(() => {});
    }

    sw.addEventListener("controllerchange", alCambiarControlador);
    document.addEventListener("visibilitychange", alVolverALaPestana);

    sw.register(urlDelServiceWorker(process.env.PUNTOIOS_VERSION))
      .then((reg) => {
        if (cancelado) return;
        registro = reg;
        avisarSiEspera(reg);
        reg.addEventListener("updatefound", alEncontrarVersion);
      })
      .catch(() => {
        // Sin service worker la app anda igual, solo que no se puede instalar ni ver sin red.
      });

    return () => {
      cancelado = true;
      sw.removeEventListener("controllerchange", alCambiarControlador);
      document.removeEventListener("visibilitychange", alVolverALaPestana);
      registro?.removeEventListener("updatefound", alEncontrarVersion);
    };
  }, []);

  if (!enEspera) return null;

  function actualizar() {
    if (!enEspera) return;
    setActualizando(true);
    enEspera.postMessage(MENSAJE_ACTUALIZAR);
  }

  return (
    <div className="aviso-version" role="status" aria-live="polite">
      <p className="aviso-version-texto">Hay una versión nueva de Punto iOS</p>
      <button type="button" className="btn" onClick={actualizar} disabled={actualizando}>
        {actualizando ? "Actualizando…" : "Actualizar"}
      </button>
    </div>
  );
}
