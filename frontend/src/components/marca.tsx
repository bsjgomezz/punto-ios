import type { ReactNode } from "react";
import { BotonInstalar } from "@/features/pwa/boton-instalar";

/** Marca de las pantallas del personal ("Punto iOS" con el punto violeta) y, al lado, el botón "Instalar app". */
export function Marca({ children = "Punto iOS" }: { children?: ReactNode }) {
  return (
    <div className="marca">
      <p className="brand">
        <span className="brand-mark" aria-hidden="true" />
        {children}
      </p>
      <BotonInstalar />
    </div>
  );
}
