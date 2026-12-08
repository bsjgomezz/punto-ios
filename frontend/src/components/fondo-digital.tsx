"use client";

import { useEffect, useRef } from "react";
import { animacionesActivas } from "@/lib/animaciones";
import "./fondo-digital.css";

/**
 * Fondo "Digital Grid Dynamic" de las páginas públicas (catálogo, tienda, fichas, Mi cuenta, Solicitá tu reparación).
 * Se monta una sola vez en el layout y solo se ve donde hay una `.cat-pagina` (CSS `body:has(.cat-pagina)`): el panel
 * del personal no lo muestra ni paga su costo.
 *
 * Todo el movimiento es CSS con transform/opacity (compositor). El único JavaScript es el parallax del mouse: escribe
 * dos variables en este elemento, como mucho una vez por cuadro, y solo con un puntero fino y sin "reducir movimiento".
 */
export function FondoDigital() {
  const raiz = useRef<HTMLDivElement>(null);

  useEffect(() => {
    const elemento = raiz.current;
    if (!elemento || typeof window.matchMedia !== "function") return;
    const punteroFino = window.matchMedia("(pointer: fine)");
    const menosMovimiento = window.matchMedia("(prefers-reduced-motion: reduce)");
    if (!punteroFino.matches || menosMovimiento.matches) return;

    let cuadro = 0;
    let x = 0;
    let y = 0;
    const aplicar = () => {
      cuadro = 0;
      elemento.style.setProperty("--fd-mx", x.toFixed(3));
      elemento.style.setProperty("--fd-my", y.toFixed(3));
    };
    const mover = (evento: PointerEvent) => {
      if (!animacionesActivas()) return; // apagadas desde el botón del encabezado
      // De -1 a 1 respecto del centro de la ventana.
      x = (evento.clientX / window.innerWidth) * 2 - 1;
      y = (evento.clientY / window.innerHeight) * 2 - 1;
      if (!cuadro) cuadro = window.requestAnimationFrame(aplicar);
    };
    window.addEventListener("pointermove", mover, { passive: true });
    return () => {
      window.removeEventListener("pointermove", mover);
      if (cuadro) window.cancelAnimationFrame(cuadro);
    };
  }, []);

  return (
    <div ref={raiz} className="fd-raiz" aria-hidden="true">
      <div className="fd-cielo" />
      <div className="fd-horizonte" />
      <div className="fd-escena">
        <div className="fd-piso">
          <div className="fd-grilla" />
          <span className="fd-pulso fd-pulso-1" />
          <span className="fd-pulso fd-pulso-2" />
          <span className="fd-pulso fd-pulso-3" />
          <span className="fd-pulso fd-pulso-4" />
          <span className="fd-pulso-h fd-pulso-h-1" />
          <span className="fd-pulso-h fd-pulso-h-2" />
        </div>
      </div>
      <div className="fd-destello fd-destello-1" />
      <div className="fd-destello fd-destello-2" />
      <div className="fd-destello fd-destello-3" />
      <div className="fd-vineta" />
    </div>
  );
}
