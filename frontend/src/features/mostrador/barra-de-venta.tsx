"use client";

import { useEffect, useState, type RefObject } from "react";
import { formatearMonto } from "@/features/reparaciones/api";
import { productosDe, totalDe, type VentaEnCurso } from "./venta-en-curso";

/** Lo que tapa la barra: la venta recién cuenta como "a la vista" cuando asoma por encima. */
const ALTO_DE_LA_BARRA = 80;

/** Si el elemento se ve en la pantalla. Sin IntersectionObserver se da por visto. */
function useALaVista(ref: RefObject<HTMLElement | null>): boolean {
  const [aLaVista, setALaVista] = useState(true);
  useEffect(() => {
    if (!ref.current || typeof IntersectionObserver === "undefined") return;
    const observador = new IntersectionObserver((entradas) => setALaVista(entradas[entradas.length - 1].isIntersecting), {
      rootMargin: `0px 0px -${ALTO_DE_LA_BARRA}px 0px`,
    });
    observador.observe(ref.current);
    return () => observador.disconnect();
  }, [ref]);
  return aLaVista;
}

/** En el teléfono la venta queda debajo de la lista: esta barra dice cómo va y lleva hasta ella. */
export function BarraDeVenta({
  venta,
  seccionRef,
  onVer,
}: {
  venta: VentaEnCurso;
  /** La sección "Esta venta". */
  seccionRef: RefObject<HTMLElement | null>;
  onVer: () => void;
}) {
  const aLaVista = useALaVista(seccionRef);
  const productos = productosDe(venta);
  if (productos === 0 || aLaVista) return null;
  return (
    <button type="button" className="vender-barra no-imprimir" onClick={onVer}>
      <span className="vender-barra-cuenta">
        {productos} {productos === 1 ? "producto" : "productos"} · <strong className="num">{formatearMonto(totalDe(venta))}</strong>
        <span className="sr-only"> · </span>
      </span>
      <span className="vender-barra-ver">Ver venta</span>
    </button>
  );
}
