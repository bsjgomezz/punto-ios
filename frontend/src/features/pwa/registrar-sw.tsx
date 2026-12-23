"use client";

import { useEffect, useRef, useState } from "react";

/** Mensaje que activa el service worker en espera (ver public/sw.js). */
export const MENSAJE_ACTUALIZAR = { tipo: "ACTUALIZAR" } as const;

/** Cada cuánto, como mucho, se pregunta si hay una versión nueva al volver a la pestaña. */
export const ENTRE_CONSULTAS_MS = 60_000;

/** Si el worker nuevo no toma el control en este tiempo se recarga igual: nunca queda en "Actualizando…". */
export const ESPERA_AL_ACTUALIZAR_MS = 10_000;

/** URL del service worker de un build: cambia en cada uno y así el navegador detecta la versión nueva. */
export function urlDelServiceWorker(version: string | undefined): string {
  return version ? `/sw.js?v=${encodeURIComponent(version)}` : "/sw.js";
}

/** La versión que está publicada ahora, o null si no se pudo saber (sin internet). */
async function versionPublicada(): Promise<string | null> {
  const respuesta = await fetch("/version", { cache: "no-store" });
  if (!respuesta.ok) return null;
  const { version } = (await respuesta.json()) as { version?: unknown };
  return typeof version === "string" ? version : null;
}

type Aviso =
  /** Hay una versión nueva instalada, esperando. */
  | { tipo: "nueva"; worker: ServiceWorker }
  /** Se actualizó desde otra pestaña: esta sigue con la versión anterior hasta que la persona la recargue. */
  | { tipo: "recargar" };

/**
 * Registra el service worker (solo en producción) y avisa con una franja fija abajo cuando hay una versión nueva. Al tocar
 * "Actualizar", el worker nuevo toma el control y se recarga esta pestaña; las otras avisan pero no se recargan solas, porque
 * ahí puede haber algo a medio escribir.
 *
 * Una pestaña que queda abierta pregunta qué versión está publicada cuando se vuelve a ella. No alcanza con
 * `registration.update()`: la versión va en la dirección del worker, y el de esta pestaña es siempre el mismo.
 *
 * En desarrollo desregistra cualquier worker que haya quedado de un `next start`: guardaría archivos de Turbopack que
 * cambian sin cambiar de nombre.
 */
export function RegistrarSw() {
  const [aviso, setAviso] = useState<Aviso | null>(null);
  const [actualizando, setActualizando] = useState(false);
  /** Se tocó "Actualizar" en esta pestaña. */
  const pedido = useRef(false);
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
    let registrada = process.env.PUNTOIOS_VERSION;
    let ultimaConsulta = 0;

    function avisarSiEspera(reg: ServiceWorkerRegistration) {
      // Sin controlador es la primera instalación: no hay "versión nueva" que avisar.
      if (!cancelado && reg.waiting && sw.controller) setAviso({ tipo: "nueva", worker: reg.waiting });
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
      if (!pedido.current) {
        setAviso({ tipo: "recargar" });
        return;
      }
      if (recargado.current) return;
      recargado.current = true;
      window.location.reload();
    }

    async function registrar(version: string | undefined) {
      const reg = await sw.register(urlDelServiceWorker(version));
      if (cancelado) return;
      if (registro !== reg) {
        registro?.removeEventListener("updatefound", alEncontrarVersion);
        reg.addEventListener("updatefound", alEncontrarVersion);
        registro = reg;
      }
      avisarSiEspera(reg);
    }

    async function buscarVersionNueva() {
      if (document.visibilityState !== "visible" || Date.now() - ultimaConsulta < ENTRE_CONSULTAS_MS) return;
      ultimaConsulta = Date.now();
      const version = await versionPublicada();
      if (cancelado || version === null || version === registrada) return;
      await registrar(version);
      registrada = version;
    }

    // Sin internet o sin service worker la app anda igual: se prueba de nuevo la próxima vez que se vuelva a la pestaña.
    const alVolverALaPestana = () => void buscarVersionNueva().catch(() => undefined);

    sw.addEventListener("controllerchange", alCambiarControlador);
    document.addEventListener("visibilitychange", alVolverALaPestana);
    // Una ventana que nunca se esconde (la compu del mostrador) igual pierde y recupera el foco.
    window.addEventListener("focus", alVolverALaPestana);
    registrar(registrada).catch(() => undefined);

    return () => {
      cancelado = true;
      sw.removeEventListener("controllerchange", alCambiarControlador);
      document.removeEventListener("visibilitychange", alVolverALaPestana);
      window.removeEventListener("focus", alVolverALaPestana);
      registro?.removeEventListener("updatefound", alEncontrarVersion);
    };
  }, []);

  if (!aviso) return null;

  if (aviso.tipo === "recargar") {
    return (
      <div className="aviso-version" role="status" aria-live="polite">
        <p className="aviso-version-texto">Punto iOS se actualizó. Recargá cuando termines lo que estás haciendo.</p>
        <button type="button" className="btn" onClick={() => window.location.reload()}>
          Recargar
        </button>
      </div>
    );
  }

  const { worker } = aviso;
  function actualizar() {
    pedido.current = true;
    setActualizando(true);
    worker.postMessage(MENSAJE_ACTUALIZAR);
    setTimeout(() => {
      if (!recargado.current) window.location.reload();
    }, ESPERA_AL_ACTUALIZAR_MS);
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
