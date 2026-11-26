"use client";

import { useEffect, useRef, useSyncExternalStore } from "react";
import { useAuth } from "@/features/auth/auth-provider";
import { contarNoLeidas, marcarLeida } from "./api";

/*
 * Contador de no leídas compartido.
 *
 * Es un store de módulo con suscripción (useSyncExternalStore) en vez de un contexto: la campanita vive
 * dentro de SessionBar, que cada pantalla renderiza por su cuenta, así que no hay un ancestro común
 * cómodo sin tocar el layout. El store guarda el número y la función que vuelve a consultarlo; la
 * campanita (useContadorNotificaciones) es la única que consulta al backend y registra esa función, y
 * cualquier otra pantalla (p. ej. /notificaciones) lee el número con useCantidadNoLeidas y lo corrige con
 * fijarCantidadNoLeidas / refrescarContadorNotificaciones.
 */

const INTERVALO_MS = 30_000;

let cantidad: number | null = null;
const oyentes = new Set<() => void>();
let refrescador: (() => void) | null = null;

function suscribir(oyente: () => void) {
  oyentes.add(oyente);
  return () => {
    oyentes.delete(oyente);
  };
}

const obtener = () => cantidad;
const obtenerEnServidor = () => null;

export function fijarCantidadNoLeidas(valor: number) {
  const nuevo = Math.max(0, valor);
  if (nuevo === cantidad) return;
  cantidad = nuevo;
  oyentes.forEach((oyente) => oyente());
}

/** Resta una (al marcar una notificación como leída de forma optimista). */
export function restarNoLeida() {
  if (cantidad !== null && cantidad > 0) fijarCantidadNoLeidas(cantidad - 1);
}

/** Vuelve a pedir el contador al backend (si la campanita está montada y no hay otra consulta en vuelo). */
export function refrescarContadorNotificaciones() {
  refrescador?.();
}

/**
 * Marca una notificación como leída sin bloquear la navegación: resta una al contador enseguida, manda el
 * POST y después vuelve a consultar el contador. Si el POST falla no muestra nada (el próximo refresco
 * corrige el número).
 */
export function marcarLeidaEnSegundoPlano(obtenerToken: () => Promise<string>, id: string) {
  restarNoLeida();
  obtenerToken()
    .then((token) => marcarLeida(token, id))
    .then(() => refrescarContadorNotificaciones())
    .catch(() => {});
}

/** Solo para tests: el store es de módulo y sobrevive entre casos. */
export function reiniciarContadorNotificaciones() {
  cantidad = null;
  refrescador = null;
  oyentes.forEach((oyente) => oyente());
}

/** Lee el contador compartido sin consultar al backend. `null` mientras no hubo respuesta. */
export function useCantidadNoLeidas(): number | null {
  return useSyncExternalStore(suscribir, obtener, obtenerEnServidor);
}

/**
 * Consulta el contador de no leídas: al montar, cada 30 s solo con la pestaña visible y al volver a la
 * pestaña. No superpone consultas, cancela al desmontar y ante un error se queda con el último valor.
 */
export function useContadorNotificaciones(): { cantidad: number; refrescar: () => void } {
  const { user } = useAuth();
  const valor = useCantidadNoLeidas();
  const hayUsuario = user !== null && user !== undefined;

  // El usuario va por ref para que un objeto nuevo en cada render no reinicie la consulta.
  const usuarioRef = useRef(user);
  useEffect(() => {
    usuarioRef.current = user;
  });

  useEffect(() => {
    if (!hayUsuario) return;
    const controller = new AbortController();
    let enVuelo = false;

    function consultar() {
      const usuario = usuarioRef.current;
      if (enVuelo || controller.signal.aborted || !usuario) return;
      enVuelo = true;
      // Promise.resolve: si getIdToken lanzara de forma síncrona, el error también queda silencioso.
      Promise.resolve()
        .then(() => usuario.getIdToken())
        .then((token) => contarNoLeidas(token, controller.signal))
        .then((respuesta) => {
          if (!controller.signal.aborted && typeof respuesta?.cantidad === "number") fijarCantidadNoLeidas(respuesta.cantidad);
        })
        .catch(() => {
          // Silencioso: se mantiene el último valor conocido.
        })
        .finally(() => {
          enVuelo = false;
        });
    }

    function siEstaVisible() {
      if (document.visibilityState === "visible") consultar();
    }

    consultar();
    const intervalo = setInterval(siEstaVisible, INTERVALO_MS);
    document.addEventListener("visibilitychange", siEstaVisible);
    refrescador = consultar;

    return () => {
      controller.abort();
      clearInterval(intervalo);
      document.removeEventListener("visibilitychange", siEstaVisible);
      if (refrescador === consultar) refrescador = null;
    };
  }, [hayUsuario]);

  return { cantidad: valor ?? 0, refrescar: refrescarContadorNotificaciones };
}
