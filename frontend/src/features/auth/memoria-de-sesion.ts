"use client";

import { createContext, useContext } from "react";
import type { SesionPersonal } from "./use-sesion";

/** Cuánto vale una sesión del personal ya confirmada por el servidor antes de volver a preguntar. */
export const VIGENCIA_DE_SESION_MS = 2 * 60_000;

export type MemoriaDeSesion = {
  leer: (uid: string | undefined) => SesionPersonal | null;
  guardar: (uid: string | undefined, sesion: SesionPersonal) => void;
  olvidar: () => void;
};

/**
 * Última sesión del personal que confirmó el servidor, solo en memoria. Sin esto cada pantalla y cada pestaña consultaba
 * `/sesion`, que tiene un cupo por minuto y por IP: varios empleados en el mismo wifi lo agotaban. Solo decide qué se
 * dibuja; los permisos los revisa el backend en cada pedido. Sin conexión no se usa: ahí vale la copia de F12.
 */
export function crearMemoriaDeSesion(): MemoriaDeSesion {
  let ultima: { uid: string; sesion: SesionPersonal; vence: number } | null = null;
  return {
    leer: (uid) =>
      ultima !== null && uid === ultima.uid && Date.now() < ultima.vence && navigator.onLine !== false ? ultima.sesion : null,
    guardar: (uid, sesion) => {
      if (uid) ultima = { uid, sesion, vence: Date.now() + VIGENCIA_DE_SESION_MS };
    },
    olvidar: () => {
      ultima = null;
    },
  };
}

/** La da `AuthProvider`; null (sin proveedor) = consultar siempre. */
export const MemoriaDeSesionContext = createContext<MemoriaDeSesion | null>(null);

export const useMemoriaDeSesion = () => useContext(MemoriaDeSesionContext);
