import { render } from "@testing-library/react";
import { Activity, type ReactNode } from "react";

/** Muestra una pantalla como Next con `cacheComponents`: al irse no se desmonta, queda escondida con su estado. */
export function renderConservada(pantalla: () => ReactNode) {
  const vista = render(<Activity mode="visible">{pantalla()}</Activity>);
  return {
    ...vista,
    /** Ir a otra pantalla. */
    irse: () => vista.rerender(<Activity mode="hidden">{pantalla()}</Activity>),
    /** Volver con Atrás o por un enlace. */
    volver: () => vista.rerender(<Activity mode="visible">{pantalla()}</Activity>),
  };
}
