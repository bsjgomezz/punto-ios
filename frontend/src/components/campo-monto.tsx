"use client";

import { useId, type ReactNode } from "react";
import { parsearMonto } from "@/features/accesorios/monto";
import { formatearMonto } from "@/features/reparaciones/api";

/** Qué se entendió de un monto escrito: cómo se guarda, o cómo escribirlo si no se entiende. null con el campo vacío. */
function leerMonto(texto: string): { error: boolean; texto: string } | null {
  const monto = parsearMonto(texto);
  if (monto === undefined) return null;
  return Number.isNaN(monto)
    ? { error: true, texto: 'Escribilo como "40.000" o "1.500,50".' }
    : { error: false, texto: `Se guarda como ${formatearMonto(monto)}` };
}

const enMinuscula = (texto: string) => texto.charAt(0).toLowerCase() + texto.slice(1);

/**
 * La misma ayuda de `CampoMonto`, para un monto que va en un renglón con otros campos (sin etiqueta a la vista): dice de cuál
 * habla. El campo la señala con `aria-describedby={id}`.
 */
export function AyudaDeMonto({ id, de, valor }: { id: string; de: string; valor: string }) {
  const ayuda = leerMonto(valor);
  if (!ayuda) return null;
  return (
    <p id={id} className="monto-ayuda" data-error={ayuda.error || undefined}>
      {`${de}: ${enMinuscula(ayuda.texto)}`}
    </p>
  );
}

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
  const ayuda = leerMonto(valor);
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
