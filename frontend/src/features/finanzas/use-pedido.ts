"use client";

import { useEffect, useState } from "react";
import { useAuth } from "@/features/auth/auth-provider";
import { ApiError } from "@/lib/api/client";
import { mensajeDeError } from "./api";

type Respuesta<T> = { clave: string } & (
  | { kind: "listo"; datos: T }
  | { kind: "sinPermiso" }
  | { kind: "error"; mensaje: string }
);

/** Lo que se sabe de un pedido. Todo es de lo que está elegido ahora, salvo `ultimos`. */
export type Pedido<T> = {
  cargando: boolean;
  datos: T | null;
  error: string | null;
  sinPermiso: boolean;
  /** Lo último que llegó bien, aunque ya no sea lo elegido: solo para guardar el lugar mientras carga, nunca para mostrarlo. */
  ultimos: T | null;
  reintentar: () => void;
};

/**
 * Un pedido atado a su clave (fechas, canal, día): al cambiar la clave se vuelve a pedir y lo que llegue de la anterior se
 * descarta, así nunca se mezclan números de dos pedidos. Con `clave` null no pide nada.
 */
export function usePedido<T>(
  clave: string | null,
  /** Estable mientras no cambie la clave (useCallback). */
  pedir: (token: string, signal: AbortSignal) => Promise<T>,
  siFalla: string,
): Pedido<T> {
  const { user } = useAuth();
  const [intento, setIntento] = useState(0);
  const [respuesta, setRespuesta] = useState<Respuesta<T> | null>(null);
  const claveDelIntento = clave === null ? null : `${clave}|${intento}`;
  const vigente = respuesta?.clave === claveDelIntento ? respuesta : null;

  useEffect(() => {
    if (!user || claveDelIntento === null) return;
    const controller = new AbortController();
    const guardar = (r: Respuesta<T>) => {
      if (!controller.signal.aborted) setRespuesta(r);
    };
    user
      .getIdToken()
      .then((token) => pedir(token, controller.signal))
      .then((datos) => guardar({ clave: claveDelIntento, kind: "listo", datos }))
      .catch((e: unknown) =>
        guardar(
          e instanceof ApiError && e.status === 403
            ? { clave: claveDelIntento, kind: "sinPermiso" }
            : { clave: claveDelIntento, kind: "error", mensaje: mensajeDeError(e, siFalla) },
        ),
      );
    return () => controller.abort();
  }, [user, claveDelIntento, pedir, siFalla]);

  return {
    cargando: claveDelIntento !== null && vigente === null,
    datos: vigente?.kind === "listo" ? vigente.datos : null,
    error: vigente?.kind === "error" ? vigente.mensaje : null,
    sinPermiso: vigente?.kind === "sinPermiso",
    ultimos: respuesta?.kind === "listo" ? respuesta.datos : null,
    reintentar: () => setIntento((n) => n + 1),
  };
}
