"use client";

import { useEffect, useState } from "react";
import type { User } from "firebase/auth";
import { ApiError } from "@/lib/api/client";
import { esServidorAnterior, obtenerCelularParaVender } from "./api";
import { agregarCelular, nombreDeCelular } from "./venta-en-curso";
import { cambiarVenta, leerVenta } from "./venta-guardada";
import { ES_ID } from "./venta-enlazada";

/** Aviso corto arriba de la lista. `silencioso`: solo para el lector de pantalla (en la pantalla ya se ve). */
export type Aviso = { tipo: "ok" | "error" | "silencioso"; texto: string; enlace?: { href: string; texto: string } };

const NO_ESTA = "Ese celular ya no está disponible para vender.";

function avisoDeError(id: string, error: ApiError): Aviso {
  if (esServidorAnterior(error)) {
    return {
      tipo: "error",
      texto: "Todavía no se pueden vender celulares desde acá.",
      enlace: { href: `/celulares/${id}?vender=1`, texto: "Venderlo desde su ficha" },
    };
  }
  if (error.status === 403) return { tipo: "error", texto: "Tu rol no permite vender celulares." };
  return { tipo: "error", texto: NO_ESTA };
}

/**
 * `/mostrador?celular={id}`: "Vender" en la ficha de un celular. Lo agrega a la venta en curso y avisa; `onListo` limpia
 * la dirección, así recargar o volver atrás no lo agrega otra vez. Un corte de conexión se puede reintentar.
 */
export function useCelularDeLaFicha({
  user,
  id,
  cobrando,
  onListo,
}: {
  user: User | null;
  /** El de la dirección; null = no se llegó desde una ficha. */
  id: string | null;
  /** Con un cobro en camino se espera: la venta se vacía al terminar. */
  cobrando: boolean;
  /** Estable. */
  onListo: (aviso: Aviso) => void;
}): { buscando: boolean; reintentar: (() => void) | null } {
  const [falla, setFalla] = useState<string | null>(null);
  const [intento, setIntento] = useState(0);

  useEffect(() => {
    if (!user || id === null || cobrando) return;
    const control = new AbortController();
    const buscar = async () => (ES_ID.test(id) ? obtenerCelularParaVender(await user.getIdToken(), id, control.signal) : null);
    buscar()
      .then((celular) => {
        if (control.signal.aborted) return;
        if (!celular) return onListo({ tipo: "error", texto: NO_ESTA });
        const { venta, resultado } = agregarCelular(leerVenta(user.uid), celular);
        cambiarVenta(user.uid, () => venta);
        const nombre = nombreDeCelular(celular);
        if (resultado === "llena") return onListo({ tipo: "error", texto: AVISO_VENTA_LLENA });
        onListo({
          tipo: "ok",
          texto: resultado === "agregado" ? `Agregamos el ${nombre} a esta venta.` : `El ${nombre} ya está en esta venta.`,
        });
      })
      .catch((error: unknown) => {
        if (control.signal.aborted) return;
        if (error instanceof ApiError && error.status < 500) onListo(avisoDeError(id, error));
        else setFalla(id);
      });
    return () => control.abort();
  }, [user, id, cobrando, intento, onListo]);

  const fallo = id !== null && falla === id;
  return {
    buscando: id !== null && !fallo,
    reintentar: fallo
      ? () => {
          setFalla(null);
          setIntento((n) => n + 1);
        }
      : null,
  };
}

export const AVISO_VENTA_LLENA = "Una venta lleva hasta 50 renglones. Cobrá esta y empezá otra.";
