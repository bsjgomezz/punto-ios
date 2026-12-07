"use client";

import { useId, type ReactNode } from "react";
import { parsearMonto } from "@/features/accesorios/monto";
import { formatearMonto } from "@/features/reparaciones/api";

/**
 * Campo de monto en pesos. Se escribe como en Argentina ("40.000", "1.500,50") y debajo muestra cómo se va a guardar,
 * así un punto de miles nunca se confunde con decimales. `descripcion` (opcional) va debajo del campo, antes de esa
 * ayuda, y también la anuncia el lector de pantalla.
 */
export function CampoMonto({
  id,
  name,
  etiqueta,
  valor,
  onCambio,
  requerido = false,
  deshabilitado = false,
  descripcion,
}: {
  id: string;
  name?: string;
  etiqueta: string;
  valor: string;
  onCambio: (valor: string) => void;
  requerido?: boolean;
  deshabilitado?: boolean;
  descripcion?: ReactNode;
}) {
  const idAyuda = useId();
  const idDescripcion = useId();
  const monto = parsearMonto(valor);
  const ayuda =
    monto === undefined
      ? null
      : Number.isNaN(monto)
        ? { error: true, texto: 'Escribilo como "40.000" o "1.500,50".' }
        : { error: false, texto: `Se guarda como ${formatearMonto(monto)}` };
  const describidoPor = [descripcion ? idDescripcion : null, ayuda ? idAyuda : null].filter(Boolean).join(" ");

  return (
    <div className="field">
      <label htmlFor={id}>{etiqueta}</label>
      <span className="presupuesto-monto">
        <span className="presupuesto-monto-signo" aria-hidden="true">
          $
        </span>
        <input
          id={id}
          name={name}
          className="presupuesto-monto-input"
          type="text"
          inputMode="decimal"
          autoComplete="off"
          required={requerido}
          disabled={deshabilitado}
          value={valor}
          placeholder="Ej.: 40.000"
          aria-describedby={describidoPor || undefined}
          aria-invalid={ayuda?.error || undefined}
          onChange={(e) => onCambio(e.target.value)}
        />
      </span>
      {descripcion && (
        <p id={idDescripcion} className="monto-ayuda">
          {descripcion}
        </p>
      )}
      {ayuda && (
        <p id={idAyuda} className="monto-ayuda" data-error={ayuda.error || undefined}>
          {ayuda.texto}
        </p>
      )}
    </div>
  );
}
