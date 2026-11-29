"use client";

import { useRef, useState } from "react";
import { urlDeFoto, type EquipoPublico } from "./api";
import { textoAlternativoDeFoto } from "./equipo";

function sinMovimiento(): boolean {
  return typeof window !== "undefined" && typeof window.matchMedia === "function"
    ? window.matchMedia("(prefers-reduced-motion: reduce)").matches
    : false;
}

/**
 * Fotos de la ficha en su orden: una tira con scroll-snap (se desliza con el dedo), contador "1 / 4" y miniaturas para
 * saltar a cada foto. La primera se carga enseguida; el resto, al acercarse.
 */
export function Galeria({ equipo }: { equipo: EquipoPublico }) {
  const pista = useRef<HTMLDivElement>(null);
  const [actual, setActual] = useState(0);
  const total = equipo.fotoIds.length;

  if (total === 0) {
    return (
      <div className="cat-galeria">
        <div className="cat-galeria-foto">
          <span className="cat-foto-vacia">Sin foto</span>
        </div>
      </div>
    );
  }

  function alDesplazar() {
    const el = pista.current;
    if (!el || el.clientWidth === 0) return;
    const indice = Math.min(total - 1, Math.max(0, Math.round(el.scrollLeft / el.clientWidth)));
    setActual(indice);
  }

  function irA(indice: number) {
    const el = pista.current;
    setActual(indice);
    if (el && typeof el.scrollTo === "function") {
      el.scrollTo({ left: indice * el.clientWidth, behavior: sinMovimiento() ? "auto" : "smooth" });
    }
  }

  return (
    <div className="cat-galeria">
      <div className="cat-galeria-marco">
        <div
          ref={pista}
          className="cat-galeria-pista"
          onScroll={alDesplazar}
          tabIndex={0}
          role="region"
          aria-label={total > 1 ? "Fotos del equipo. Deslizá para ver más." : "Foto del equipo"}
        >
          {equipo.fotoIds.map((fotoId, i) => (
            <div key={fotoId} className="cat-galeria-foto">
              {/* eslint-disable-next-line @next/next/no-img-element -- foto pública del backend, sin optimizador de imágenes */}
              <img
                src={urlDeFoto(equipo.id, fotoId)}
                alt={textoAlternativoDeFoto(equipo, i, total)}
                loading={i === 0 ? "eager" : "lazy"}
                decoding="async"
              />
            </div>
          ))}
        </div>
        {total > 1 && (
          <p className="cat-galeria-contador" aria-hidden="true">
            {actual + 1} / {total}
          </p>
        )}
      </div>

      {total > 1 && (
        <ul className="cat-galeria-miniaturas" aria-label="Elegir foto">
          {equipo.fotoIds.map((fotoId, i) => (
            <li key={fotoId}>
              <button
                type="button"
                className="cat-galeria-miniatura"
                aria-label={`Ver foto ${i + 1} de ${total}`}
                aria-current={i === actual ? "true" : undefined}
                onClick={() => irA(i)}
              >
                {/* eslint-disable-next-line @next/next/no-img-element -- miniatura de la misma foto pública */}
                <img src={urlDeFoto(equipo.id, fotoId)} alt="" loading="lazy" decoding="async" />
              </button>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}
