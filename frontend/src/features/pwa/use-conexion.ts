"use client";

import { createContext, useContext, useEffect, useState, useSyncExternalStore } from "react";
import { API_BASE_URL } from "@/lib/api/config";
import { probeEndpoint } from "@/lib/api/probe";

/**
 * Estado de la conexión (F12, S35c). Son dos problemas distintos: el equipo sin internet, o con internet pero sin
 * llegar al servidor del local (la notebook apagada o el túnel caído).
 */
export type EstadoConexion = "en-linea" | "sin-internet" | "sin-servidor";

/** Cada cuánto se vuelve a consultar al servidor mientras no responde. Con todo andando no se consulta en loop. */
export const INTERVALO_SIN_SERVIDOR_MS = 30_000;

/** Sin provider (pruebas, pantallas sueltas) se asume en línea: nunca bloquea por accidente. */
export const ConexionContext = createContext<EstadoConexion>("en-linea");

/** Estado de la conexión de toda la app (un solo sondeo, en `ConexionProvider`). */
export function useConexion(): EstadoConexion {
  return useContext(ConexionContext);
}

function suscribirOnline(cambio: () => void) {
  window.addEventListener("online", cambio);
  window.addEventListener("offline", cambio);
  return () => {
    window.removeEventListener("online", cambio);
    window.removeEventListener("offline", cambio);
  };
}

const leerOnline = () => navigator.onLine;
// En el servidor (prerender) no hay navigator: se pinta "en línea" y el cliente corrige al hidratar.
const onlineEnServidor = () => true;

/**
 * Calcula el estado sondeando `API_BASE_URL/health`: al montar, al volver internet, al volver a la pestaña y cada
 * 30 s solo mientras el servidor no responde. Lo usa `ConexionProvider`; las pantallas usan `useConexion`.
 */
export function useEstadoConexionSondeado(): EstadoConexion {
  const online = useSyncExternalStore(suscribirOnline, leerOnline, onlineEnServidor);
  const [servidorCaido, setServidorCaido] = useState(false);

  useEffect(() => {
    let activo = true;
    let controller: AbortController | null = null;

    function sondear() {
      if (!navigator.onLine) return;
      controller?.abort();
      const actual = new AbortController();
      controller = actual;
      void probeEndpoint(`${API_BASE_URL}/health`, actual.signal).then((resultado) => {
        // Un sondeo cortado (por otro más nuevo o al desmontar) no decide nada.
        if (!activo || actual.signal.aborted) return;
        setServidorCaido(resultado.state === "error");
      });
    }

    function alVolverALaPestana() {
      if (document.visibilityState === "visible") sondear();
    }

    sondear();
    window.addEventListener("online", sondear);
    document.addEventListener("visibilitychange", alVolverALaPestana);
    return () => {
      activo = false;
      controller?.abort();
      window.removeEventListener("online", sondear);
      document.removeEventListener("visibilitychange", alVolverALaPestana);
    };
  }, []);

  const sinServidor = online && servidorCaido;

  useEffect(() => {
    if (!sinServidor) return;
    let activo = true;
    const controller = new AbortController();
    const id = window.setInterval(() => {
      void probeEndpoint(`${API_BASE_URL}/health`, controller.signal).then((resultado) => {
        if (activo && !controller.signal.aborted && resultado.state === "ok") setServidorCaido(false);
      });
    }, INTERVALO_SIN_SERVIDOR_MS);
    return () => {
      activo = false;
      controller.abort();
      window.clearInterval(id);
    };
  }, [sinServidor]);

  if (!online) return "sin-internet";
  return servidorCaido ? "sin-servidor" : "en-linea";
}
