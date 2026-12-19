"use client";

import { useConexion } from "./use-conexion";

/** Motivo que se muestra en los botones que guardan cuando no hay conexión. */
export const MOTIVO_SIN_CONEXION = "Sin conexión: esperá a que vuelva para guardar.";

/**
 * Nada se carga sin conexión (F12): los botones que guardan se desactivan salvo con `"en-linea"`.
 * Uso: `disabled={ocupado || !puedeGuardar}` y `title={puedeGuardar ? undefined : MOTIVO_SIN_CONEXION}`.
 */
export function usePuedeGuardar(): boolean {
  return useConexion() === "en-linea";
}

/** `title` para un botón que guarda: el motivo solo cuando no se puede guardar. */
export function tituloSinConexion(puedeGuardar: boolean): string | undefined {
  return puedeGuardar ? undefined : MOTIVO_SIN_CONEXION;
}
