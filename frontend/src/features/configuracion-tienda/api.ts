import { apiGet, apiPut } from "@/lib/api/client";

/** Datos bancarios del local para cobrar por transferencia; todo null si no están cargados. */
export type DatosParaTransferir = {
  alias: string | null;
  cbu: string | null;
  titular: string | null;
  banco: string | null;
  cuit: string | null;
};

export const SIN_DATOS: DatosParaTransferir = { alias: null, cbu: null, titular: null, banco: null, cuit: null };

const RUTA = "/api/v1/tienda/datos-para-transferir";

/** Pide el permiso `tienda.configurar` (403 si falta). */
export function obtenerDatosParaTransferir(token: string, signal?: AbortSignal): Promise<DatosParaTransferir> {
  return apiGet<DatosParaTransferir>(RUTA, token, signal);
}

/** Todo null quita los datos. 400 `datos_para_transferir_invalidos` con `campos` si alguno no vale. */
export function guardarDatosParaTransferir(token: string, datos: DatosParaTransferir): Promise<DatosParaTransferir> {
  return apiPut<DatosParaTransferir>(RUTA, token, datos);
}
