"use client";

import { useEffect, useRef } from "react";
import { animacionesActivas } from "@/lib/animaciones";
import "./fondo-cintas.css";

/**
 * Fondo "cintas de neón" de las páginas públicas (catálogo, tienda, fichas, Mi cuenta, Solicitá tu reparación): la
 * imagen de cintas violetas en movimiento constante. Se monta una sola vez en el layout y solo se ve donde hay una
 * `.cat-pagina` (CSS `body:has(.cat-pagina)`): el panel del personal no lo muestra ni paga su costo.
 *
 * Todo el movimiento es CSS con transform/opacity (compositor). El JavaScript solo hace dos cosas:
 *  - pausa las animaciones mientras la pestaña está oculta (`data-oculto`), para no gastar batería;
 *  - el parallax del mouse: escribe dos variables, como mucho una vez por cuadro, solo con puntero fino, sin "reducir
 *    movimiento" y con las animaciones prendidas.
 */
export function FondoCintas() {
  const raiz = useRef<HTMLDivElement>(null);

  // Pestaña oculta: animaciones en pausa.
  useEffect(() => {
    const elemento = raiz.current;
    if (!elemento) return;
    const sincronizar = () => {
      if (document.visibilityState === "hidden") elemento.setAttribute("data-oculto", "");
      else elemento.removeAttribute("data-oculto");
    };
    sincronizar();
    document.addEventListener("visibilitychange", sincronizar);
    return () => document.removeEventListener("visibilitychange", sincronizar);
  }, []);

  // Parallax del mouse (solo en la capa de la imagen base).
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
      elemento.style.setProperty("--fc-mx", x.toFixed(3));
      elemento.style.setProperty("--fc-my", y.toFixed(3));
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
    <div ref={raiz} className="fc-raiz" aria-hidden="true">
      <div className="fc-base">
        <div className="fc-imagen fc-deriva" />
      </div>
      <div className="fc-imagen fc-flujo" />
      <div className="fc-barrido" />
      <div className="fc-vineta" />
    </div>
  );
}
