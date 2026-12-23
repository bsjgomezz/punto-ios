"use client";

import { useEffect, useId, useRef, type ReactNode, useLayoutEffect } from "react";
import { tituloSinConexion, usePuedeGuardar } from "@/features/pwa/use-puede-guardar";

/**
 * Confirmación en línea con el mismo patrón y estilo que la del portal (rechazo de presupuesto) y la de usuarios:
 * al abrir, el foco entra (al elemento con `data-foco-inicial`, si hay algo que completar); Tab y Shift+Tab no salen;
 * Escape cierra sin hacer nada.
 */
export function DialogoConfirmacion({
  titulo,
  children,
  textoConfirmar,
  ocupado,
  textoOcupado,
  incompleto = false,
  onConfirmar,
  onVolver,
}: {
  titulo: string;
  children?: ReactNode;
  textoConfirmar: string;
  ocupado: boolean;
  textoOcupado: string;
  /** Falta completar algo del diálogo: todavía no se puede confirmar. */
  incompleto?: boolean;
  onConfirmar: () => void;
  onVolver: () => void;
}) {
  const dialogo = useRef<HTMLDivElement>(null);
  const idTitulo = useId();
  // Todo lo que confirma este diálogo guarda en el servidor: sin conexión, el botón queda desactivado (F12, S35c).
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
    (raiz?.querySelector<HTMLElement>("[data-foco-inicial]") ?? raiz?.querySelector<HTMLElement>("button:not([disabled])"))?.focus();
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

  return (
    <div
      ref={dialogo}
      className="dup-warning portal-dialogo"
      role="dialog"
      aria-modal="true"
      aria-labelledby={idTitulo}
      tabIndex={-1}
    >
      <p id={idTitulo}>
        <strong>{titulo}</strong>
      </p>
      {children}
      <div className="form-actions">
        <button
          type="button"
          className="btn"
          disabled={ocupado || incompleto || !puedeGuardar}
          title={tituloSinConexion(puedeGuardar)}
          onClick={onConfirmar}
        >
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
    </div>
  );
}
