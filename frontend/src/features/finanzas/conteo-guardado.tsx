"use client";

import { useEffect, useId, useRef } from "react";
import { formatearMonto } from "@/features/reparaciones/api";
import type { Conteo } from "./api";
import { fraseDe } from "./conteo";

/** Cómo dio la cuenta que se acaba de guardar. Recibe el foco: se ve y lo lee el lector de pantalla. */
export function ConteoGuardado({ conteo: c }: { conteo: Conteo }) {
  const id = useId();
  const seccion = useRef<HTMLElement>(null);
  useEffect(() => seccion.current?.focus(), [c.id]);
  const contado = <span className="fin-nowrap">{formatearMonto(c.contado)}</span>;

  return (
    <section ref={seccion} tabIndex={-1} className="fin-bloque caja-guardado" aria-labelledby={`${id}-titulo`} aria-describedby={`${id}-texto`}>
      <h2 id={`${id}-titulo`} className="caja-frase">
        Guardado. {c.esInicial ? <>Empezás con {contado}</> : fraseDe(c.diferencia)}
      </h2>
      <div id={`${id}-texto`} className="fin-texto">
        {c.esInicial ? (
          <p>Desde ahora la app lleva la cuenta sola.</p>
        ) : c.diferencia === 0 ? (
          <p>Contaste {contado}, lo mismo que tenía que haber.</p>
        ) : (
          <p>
            Contaste {contado}{" "}
            {c.esperado < 0 ? (
              "y la app tenía anotado que salió más de lo que entró"
            ) : (
              <>
                y tenía que haber <span className="fin-nowrap">{formatearMonto(c.esperado)}</span>
              </>
            )}
            . Ya quedó anotado: ahora la cuenta sigue desde lo que contaste.
          </p>
        )}
        {c.nota && <p className="caja-nota">Nota: {c.nota}</p>}
      </div>
    </section>
  );
}
