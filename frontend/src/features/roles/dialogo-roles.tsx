"use client";

import { useId, useRef, useEffect, type ReactNode, useLayoutEffect } from "react";

/** Diálogo accesible reutilizado por las confirmaciones de roles: foco atrapado y Escape. */
export function DialogoRoles({
  titulo,
  onCerrar,
  children,
}: {
  titulo: string;
  onCerrar: () => void;
  children: ReactNode;
}) {
  const tituloId = useId();
  const dialogo = useRef<HTMLDivElement>(null);
  const onCerrarRef = useRef(onCerrar);
  // Layout: las refs quedan al día en el mismo commit, antes de que llegue un Escape.
  useLayoutEffect(() => {
    onCerrarRef.current = onCerrar;
  }, [onCerrar]);

  useEffect(() => {
    dialogo.current?.querySelector<HTMLElement>("button:not([disabled]), input:not([disabled])")?.focus();
    function alTeclear(event: KeyboardEvent) {
      if (event.key === "Escape") {
        event.preventDefault();
        onCerrarRef.current();
        return;
      }
      if (event.key !== "Tab" || !dialogo.current) return;
      const focusables = Array.from(
        dialogo.current.querySelectorAll<HTMLElement>(
          'button:not([disabled]), a[href], input:not([disabled]), [tabindex]:not([tabindex="-1"])',
        ),
      );
      if (focusables.length === 0) {
        event.preventDefault();
        dialogo.current.focus();
        return;
      }
      const primero = focusables[0];
      const ultimo = focusables[focusables.length - 1];
      const activo = document.activeElement;
      if (!dialogo.current.contains(activo)) {
        event.preventDefault();
        primero.focus();
      } else if (event.shiftKey && activo === primero) {
        event.preventDefault();
        ultimo.focus();
      } else if (!event.shiftKey && activo === ultimo) {
        event.preventDefault();
        primero.focus();
      }
    }
    document.addEventListener("keydown", alTeclear);
    return () => document.removeEventListener("keydown", alTeclear);
  }, []);

  return (
    <div
      ref={dialogo}
      className="dup-warning portal-dialogo dialogo-roles"
      role="dialog"
      aria-modal="true"
      aria-labelledby={tituloId}
      tabIndex={-1}
    >
      <h3 id={tituloId}>{titulo}</h3>
      {children}
    </div>
  );
}
