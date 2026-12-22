"use client";

import { useEffect, useState } from "react";
import type { ComprobanteDto } from "./api";
// De acá sale el alto mínimo de 44 px del enlace al PDF.
import "@/features/canjes/canje.css";

type Props = {
  comprobante: ComprobanteDto;
  /** Descarga el archivo con el token; se cancela al desmontar. Tiene que ser estable (`useCallback`). */
  cargar: (signal: AbortSignal) => Promise<Blob>;
};

/** Un comprobante de transferencia: la imagen en miniatura o un enlace al PDF; los dos se abren en otra pestaña. */
export function VistaDeComprobante({ comprobante, cargar }: Props) {
  const [url, setUrl] = useState<string | null>(null);
  const [fallo, setFallo] = useState(false);

  useEffect(() => {
    let objectUrl: string | null = null;
    const control = new AbortController();
    cargar(control.signal).then(
      (blob) => {
        if (control.signal.aborted) return;
        objectUrl = URL.createObjectURL(blob);
        setUrl(objectUrl);
        setFallo(false);
      },
      () => {
        if (!control.signal.aborted) setFallo(true);
      },
    );
    return () => {
      control.abort();
      if (objectUrl) URL.revokeObjectURL(objectUrl);
    };
  }, [cargar]);

  if (fallo) return <span className="cat-campo-hint">No pudimos cargar el comprobante.</span>;

  if (comprobante.tipoContenido === "application/pdf") {
    return url ? (
      <a href={url} target="_blank" rel="noreferrer" className="btn btn-quiet cj-boton">
        Ver comprobante (PDF)
      </a>
    ) : (
      <span className="cat-campo-hint" aria-busy="true">
        Cargando…
      </span>
    );
  }

  // La miniatura ocupa todo el ancho de quien la contiene (como en una galería): acá va suelta, con el suyo.
  const ancho = { display: "block", width: "5.5rem" };
  if (!url) {
    return (
      <span style={ancho}>
        <span className="foto-miniatura" aria-busy="true" />
      </span>
    );
  }
  return (
    <a href={url} target="_blank" rel="noreferrer" style={ancho}>
      {/* eslint-disable-next-line @next/next/no-img-element -- es una blob: URL autenticada, next/image no aplica */}
      <img src={url} alt="Ver comprobante" className="foto-miniatura" />
    </a>
  );
}
