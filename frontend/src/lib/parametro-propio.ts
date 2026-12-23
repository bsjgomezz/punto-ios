"use client";

import { usePathname, useSearchParams } from "next/navigation";
import { useState } from "react";

/**
 * Un parámetro de la dirección de esta pantalla (`ruta`). Mientras Next la conserva escondida (ver pantalla-conservada.ts)
 * `useSearchParams` le muestra la dirección de otra: ahí queda el último valor propio. No alcanza con leerlo en un `useState`
 * inicial, porque al volver por otro enlace la pantalla no se vuelve a montar.
 */
export function useParametroPropio(ruta: string, nombre: string): string | null {
  const aLaVista = usePathname() === ruta;
  const valor = useSearchParams().get(nombre);
  const [ultimo, setUltimo] = useState(valor);
  if (aLaVista && valor !== ultimo) setUltimo(valor);
  return aLaVista ? valor : ultimo;
}
