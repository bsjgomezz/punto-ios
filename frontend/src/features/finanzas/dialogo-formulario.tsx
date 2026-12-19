"use client";

import { useEffect, useId, useLayoutEffect, useRef, type FormEvent, type ReactNode } from "react";
import { tituloSinConexion, usePuedeGuardar } from "@/features/pwa/use-puede-guardar";

/**
 * Diálogo con formulario, con el mismo patrón que `DialogoConfirmacion` (cuenta): al abrir, el foco entra (al primer
 * campo); Tab y Shift+Tab no salen; Escape vuelve sin hacer nada. Enter envía. El error de la API se muestra adentro
 * (`.form-error`) y el diálogo sigue abierto.
 */
export function DialogoFormulario({
  titulo,
  children,
  textoConfirmar,
  ocupado,
  textoOcupado,
  error,
  onEnviar,
  onVolver,
  className,
}: {
  titulo: string;
  children?: ReactNode;
  textoConfirmar: string;
  ocupado: boolean;
  textoOcupado: string;
  error?: string | null;
  onEnviar: () => void;
  onVolver: () => void;
  className?: string;
}) {
  const dialogo = useRef<HTMLDivElement>(null);
  const idTitulo = useId();
  const puedeGuardar = usePuedeGuardar();
  const onVolverRef = useRef(onVolver);
  const ocupadoRef = useRef(ocupado);
  // Layout: las refs quedan al día en el mismo commit, antes de que llegue un Escape.
  useLayoutEffect(() => {
    onVolverRef.current = onVolver;
    ocupadoRef.current = ocupado;
  }, [onVolver, ocupado]);

  useEffect(() => {
    const raiz = dialogo.current;
    raiz
      ?.querySelector<HTMLElement>("input:not([disabled]), select:not([disabled]), textarea:not([disabled]), button:not([disabled])")
      ?.focus();
    function alTeclear(event: KeyboardEvent) {
      if (event.key === "Escape") {
        event.preventDefault();
        if (!ocupadoRef.current) onVolverRef.current();
        return;
      }
      if (event.key !== "Tab" || !dialogo.current) return;
      const focusables = Array.from(
        dialogo.current.querySelectorAll<HTMLElement>(
          'button:not([disabled]), a[href], input:not([disabled]), select:not([disabled]), textarea:not([disabled]), [tabindex]:not([tabindex="-1"])',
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

  function alEnviar(event: FormEvent) {
    event.preventDefault();
    if (!ocupado && puedeGuardar) onEnviar();
  }

  return (
    <div
      ref={dialogo}
      className={`dup-warning portal-dialogo fin-dialogo${className ? ` ${className}` : ""}`}
      role="dialog"
      aria-modal="true"
      aria-labelledby={idTitulo}
      tabIndex={-1}
    >
      <form onSubmit={alEnviar} noValidate className="fin-dialogo-form">
        <p id={idTitulo} className="fin-dialogo-titulo">
          <strong>{titulo}</strong>
        </p>
        {children}
        {error && (
          <p className="form-error" role="alert">
            {error}
          </p>
        )}
        <div className="form-actions">
          <button type="submit" className="btn" disabled={ocupado || !puedeGuardar} title={tituloSinConexion(puedeGuardar)}>
            {textoConfirmar}
          </button>
          <button type="button" className="btn btn-quiet" disabled={ocupado} onClick={onVolver}>
            Volver
          </button>
        </div>
        {ocupado ? (
          <p className="client-meta" role="status">
            {textoOcupado}
          </p>
        ) : null}
      </form>
    </div>
  );
}
