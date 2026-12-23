"use client";

import Link from "next/link";
import { useEffect, useLayoutEffect, useRef, useState, type ReactNode } from "react";
import { useCarritoOpcional } from "@/features/tienda/carrito/carrito-provider";
import type { EquipoPublico } from "./api";
import { nombreCompleto } from "./equipo";
import { ErrorALaVista } from "./error-a-la-vista";
// En este orden: tienda.css (botón de agregar, barra del celular y aviso) se apoya en catalogo.css.
import "./catalogo.css";
import "@/features/tienda/tienda.css";

export type EstadoDeAgregar = {
  /** Se puede comprar: hay carrito en la página y el equipo está disponible y con precio. */
  visible: boolean;
  enElCarrito: boolean;
  agregando: boolean;
  aviso: "agregado" | { error: string } | null;
  agregar: () => Promise<void>;
};

/**
 * "Agregar al carrito" de un equipo. Un solo estado para todos sus botones: la ficha tiene uno en la página y otro en la
 * barra del celular.
 */
export function useAgregarEquipo(equipo: EquipoPublico): EstadoDeAgregar {
  const carrito = useCarritoOpcional();
  const [agregando, setAgregando] = useState(false);
  const [aviso, setAviso] = useState<EstadoDeAgregar["aviso"]>(null);
  /** Dos toques seguidos pueden llegar antes de que el botón se desactive. */
  const enCurso = useRef(false);
  const visible = carrito !== null && equipo.estado === "disponible" && equipo.precioVenta !== null;
  const enElCarrito = visible && carrito.tieneCelular(equipo.id);

  // Al salir, Next conserva la página oculta: si se vuelve, el aviso de antes ya no corresponde.
  useLayoutEffect(() => () => setAviso(null), []);

  async function agregar() {
    if (!visible || enElCarrito || enCurso.current) return;
    enCurso.current = true;
    setAgregando(true);
    setAviso(null);
    const resultado = await carrito.agregarCelular(equipo.id);
    enCurso.current = false;
    setAgregando(false);
    setAviso(resultado.ok ? "agregado" : { error: resultado.mensaje });
  }

  return {
    visible,
    enElCarrito,
    agregando,
    // Se quitó del carrito después de agregarlo (acá o en otra pestaña).
    aviso: aviso === "agregado" && !enElCarrito ? null : aviso,
    agregar,
  };
}

/** Botón para agregar el equipo o, si ya está en el carrito, el enlace para verlo. */
export function BotonAgregarEquipo({
  equipo,
  estado,
  grande = false,
}: {
  equipo: EquipoPublico;
  estado: EstadoDeAgregar;
  grande?: boolean;
}) {
  const { visible, enElCarrito, agregando, agregar } = estado;
  const enlace = useRef<HTMLAnchorElement>(null);
  const tocado = useRef(false);

  // Al agregarlo, el botón tocado deja lugar al enlace: el foco pasa ahí, salvo que la persona ya esté en otra cosa.
  useEffect(() => {
    if (!tocado.current || agregando) return;
    tocado.current = false;
    if (enElCarrito && document.activeElement === document.body) enlace.current?.focus({ preventScroll: true });
  }, [agregando, enElCarrito]);

  if (!visible) return null;
  const completo = nombreCompleto(equipo);
  // cj-boton: 44 px de alto en la barra del celular (el grande ya los pasa).
  const clase = grande ? "tie-agregar" : "tie-agregar cj-boton";

  if (enElCarrito) {
    return (
      <Link
        ref={enlace}
        href="/tienda/carrito"
        className={`btn btn-quiet ${clase}`}
        data-grande={grande || undefined}
        aria-label={`Ver carrito: ${completo} ya está agregado`}
      >
        Ver carrito
      </Link>
    );
  }

  return (
    <button
      type="button"
      className={`btn ${clase}`}
      data-grande={grande || undefined}
      disabled={agregando}
      aria-label={`Agregar al carrito: ${completo}`}
      onClick={() => {
        tocado.current = true;
        void agregar();
      }}
    >
      {agregando ? "Agregando…" : "Agregar al carrito"}
    </button>
  );
}

/**
 * Resultado de agregar. La región queda siempre montada para que el lector de pantalla anuncie lo que aparece. En la
 * ficha (`enFicha`) también dice si el equipo ya estaba en el carrito.
 */
export function AvisoDeAgregado({ estado, enFicha = false }: { estado: EstadoDeAgregar; enFicha?: boolean }) {
  const { visible, enElCarrito, aviso } = estado;
  if (!visible) return null;
  return (
    <div className="tie-aviso-carrito" role="status">
      {aviso === "agregado" && <p className="tie-agregado">Agregado al carrito.</p>}
      {aviso !== null && aviso !== "agregado" && (
        <ErrorALaVista className={enFicha ? "tie-solo-en-pagina" : undefined}>{aviso.error}</ErrorALaVista>
      )}
      {aviso === null && enFicha && enElCarrito && <p className="tie-agregado">Ya está en tu carrito.</p>}
    </div>
  );
}

/**
 * El error de agregar un equipo o un accesorio, pegado arriba de la barra del celular: ahí está el botón, y el aviso de la
 * página queda fuera de la pantalla. Según el ancho, tienda.css oculta este (con la barra) o el de la página
 * (`tie-solo-en-pagina`): se ve y se anuncia uno solo. La región queda siempre montada, como la de la página.
 * `children`: lo que se avisa ahí mismo cuando salió bien.
 */
export function ErrorEnLaBarra({ mensaje, children }: { mensaje: string | null; children?: ReactNode }) {
  return (
    <div className="tie-barra-error" role="status">
      {mensaje !== null ? <p className="form-error">{mensaje}</p> : children}
    </div>
  );
}
