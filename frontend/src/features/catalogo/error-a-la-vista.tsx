"use client";

import { useEffect, useRef, type ReactNode } from "react";

/**
 * Error al lado del botón que se tocó. Si queda cortado por el borde de la pantalla, la corre lo justo para que se vea.
 * `role`: solo si no va dentro de una región que ya se anuncia.
 */
export function ErrorALaVista({
  children,
  className,
  role,
}: {
  children: ReactNode;
  className?: string;
  role?: "alert";
}) {
  const parrafo = useRef<HTMLParagraphElement>(null);
  useEffect(() => {
    parrafo.current?.scrollIntoView?.({ block: "nearest" });
  }, []);
  return (
    <p ref={parrafo} className={className ? `form-error ${className}` : "form-error"} role={role}>
      {children}
    </p>
  );
}
