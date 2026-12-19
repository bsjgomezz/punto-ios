"use client";

import type { ReactNode } from "react";
import { ConexionContext, useEstadoConexionSondeado } from "./use-conexion";

/** Un solo sondeo de conexión para toda la app (montado en `layout.tsx`). */
export function ConexionProvider({ children }: { children: ReactNode }) {
  const estado = useEstadoConexionSondeado();
  return <ConexionContext.Provider value={estado}>{children}</ConexionContext.Provider>;
}
