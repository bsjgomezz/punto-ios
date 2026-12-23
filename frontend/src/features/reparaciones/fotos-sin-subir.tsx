"use client";

import { useEffect, useRef, useState } from "react";
import { useAuth } from "@/features/auth/auth-provider";
import { tituloSinConexion, usePuedeGuardar } from "@/features/pwa/use-puede-guardar";
import { subirFoto, type Orden } from "./api";

/** Sube las fotos de una orden ya creada. Devuelve las que no subieron (vacío: subieron todas). */
export async function subirLasFotos(token: string, ordenId: string, fotos: File[]): Promise<File[]> {
  const resultados = await Promise.allSettled(fotos.map((archivo) => subirFoto(token, ordenId, archivo)));
  return fotos.filter((_, i) => resultados[i].status === "rejected");
}

type Props = {
  orden: Orden;
  /** Las que no subieron. */
  fotos: File[];
  /** Cuántas se habían elegido. */
  total: number;
  /** Subieron todas o se sigue sin ellas. */
  onListo: () => void;
};

/** El equipo se recibió pero hay fotos que no subieron: cuáles son, reintentar solo esas o seguir sin ellas. */
export function FotosSinSubir({ orden, fotos, total, onListo }: Props) {
  const { user } = useAuth();
  const puedeGuardar = usePuedeGuardar();
  const [faltan, setFaltan] = useState(fotos);
  const [subiendo, setSubiendo] = useState(false);
  const titulo = useRef<HTMLHeadingElement>(null);

  // Reemplaza a un formulario largo que se mandó desde abajo: el aviso tiene que quedar a la vista.
  useEffect(() => titulo.current?.focus(), []);

  async function reintentar() {
    if (!user) return;
    setSubiendo(true);
    try {
      const otraVez = await subirLasFotos(await user.getIdToken(), orden.id, faltan);
      if (otraVez.length === 0) return onListo();
      setFaltan(otraVez);
    } catch {
      // Sin sesión fresca no subió ninguna: siguen faltando las mismas.
    }
    setSubiendo(false);
  }

  const cuantas = faltan.length === 1 ? "1 foto no subió" : `${faltan.length} fotos no subieron`;
  return (
    <section className="client-form" aria-label="Fotos sin subir">
      <h2 ref={titulo} tabIndex={-1} className="client-form-title">Equipo recibido: orden {orden.numero}</h2>
      <p className="form-error" role="alert">
        {cuantas} (de {total}). La orden ya quedó guardada: no hace falta cargarla de nuevo.
      </p>
      <ul className="fotos-previas">
        {faltan.map((archivo, i) => (
          <li key={`${archivo.name}-${i}`} className="foto-previa">
            <span className="client-meta">{archivo.name}</span>
          </li>
        ))}
      </ul>
      <div className="form-actions">
        <button
          type="button"
          className="btn"
          disabled={subiendo || !puedeGuardar}
          title={tituloSinConexion(puedeGuardar)}
          onClick={() => void reintentar()}
        >
          {subiendo ? "Subiendo…" : "Reintentar"}
        </button>
        <button type="button" className="btn btn-quiet" disabled={subiendo} onClick={onListo}>
          Ir a la orden sin esas fotos
        </button>
      </div>
    </section>
  );
}
