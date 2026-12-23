"use client";

import { useRouter } from "next/navigation";
import { useEffect, useLayoutEffect, useRef, useState } from "react";
import { AccesorioForm } from "@/features/accesorios/accesorio-form";
import { crearAccesorio } from "@/features/accesorios/api";
import { crearCelular } from "@/features/celulares/api";
import { CelularForm } from "@/features/celulares/celular-form";

export type ProductoNuevo = "celular" | "accesorio";

/** Lo que el rol puede cargar. */
export const productosQuePuedeCargar = (permisos: readonly string[]): ProductoNuevo[] => [
  ...(permisos.includes("celulares.gestionar") ? (["celular"] as const) : []),
  ...(permisos.includes("accesorios.gestionar") ? (["accesorio"] as const) : []),
];

const NOMBRES: Record<ProductoNuevo, string> = { celular: "Celular", accesorio: "Accesorio" };

/** "+ Nuevo": pregunta qué se va a cargar. Con una sola opción la abre directamente. */
export function BotonNuevo({ opciones, onElegir }: { opciones: ProductoNuevo[]; onElegir: (producto: ProductoNuevo) => void }) {
  const [abierto, setAbierto] = useState(false);
  const boton = useRef<HTMLButtonElement>(null);
  const caja = useRef<HTMLDivElement>(null);

  // Next conserva la pantalla: que al volver no siga abierto.
  useLayoutEffect(() => () => setAbierto(false), []);

  useEffect(() => {
    if (!abierto) return;
    function alTocar(evento: PointerEvent) {
      if (!caja.current?.contains(evento.target as Node)) setAbierto(false);
    }
    document.addEventListener("pointerdown", alTocar);
    return () => document.removeEventListener("pointerdown", alTocar);
  }, [abierto]);

  if (opciones.length === 0) return null;
  return (
    <div
      ref={caja}
      className="vender-nuevo"
      onKeyDown={(e) => {
        if (e.key !== "Escape" || !abierto) return;
        setAbierto(false);
        boton.current?.focus();
      }}
    >
      <button
        ref={boton}
        type="button"
        className="btn btn-quiet"
        aria-expanded={opciones.length > 1 ? abierto : undefined}
        aria-controls={opciones.length > 1 ? "vender-nuevo-opciones" : undefined}
        aria-label={opciones.length > 1 ? undefined : `Nuevo ${opciones[0]}`}
        onClick={() => (opciones.length === 1 ? onElegir(opciones[0]) : setAbierto((a) => !a))}
      >
        + Nuevo
      </button>
      {opciones.length > 1 && (
        <div id="vender-nuevo-opciones" className="vender-nuevo-opciones" hidden={!abierto}>
          {opciones.map((o) => (
            <button
              key={o}
              type="button"
              className="btn btn-quiet"
              onClick={() => {
                setAbierto(false);
                onElegir(o);
              }}
            >
              {NOMBRES[o]}
            </button>
          ))}
        </div>
      )}
    </div>
  );
}

/** El formulario de alta de siempre; al guardar va a la ficha nueva. */
export function FormularioNuevo({
  producto,
  puedeDefinirPrecio,
  onCerrar,
}: {
  producto: ProductoNuevo;
  puedeDefinirPrecio: boolean;
  onCerrar: () => void;
}) {
  const router = useRouter();
  const caja = useRef<HTMLDivElement>(null);

  useEffect(() => caja.current?.focus(), []);

  function abrirFicha(direccion: string) {
    // Next conserva la pantalla: al volver no tiene que estar el formulario ya guardado.
    onCerrar();
    router.push(direccion);
  }

  return (
    <div ref={caja} tabIndex={-1} className="vender-formulario">
      {producto === "celular" ? (
        <CelularForm
          titulo="Cargar celular"
          etiquetaGuardar="Guardar celular"
          puedeDefinirPrecio={puedeDefinirPrecio}
          guardar={(t, datos, imei) => crearCelular(t, { ...datos, imei })}
          onGuardado={(celular) => abrirFicha(`/celulares/${celular.id}`)}
          onCancelar={onCerrar}
        />
      ) : (
        <AccesorioForm
          titulo="Nuevo accesorio"
          etiquetaGuardar="Guardar accesorio"
          guardar={(t, datos) => crearAccesorio(t, datos)}
          onGuardado={(accesorio) => abrirFicha(`/accesorios/${accesorio.id}`)}
          onCancelar={onCerrar}
        />
      )}
    </div>
  );
}
