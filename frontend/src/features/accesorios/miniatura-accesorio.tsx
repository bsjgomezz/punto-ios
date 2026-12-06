"use client";

import { useEffect, useState } from "react";
import { obtenerFotoDeAccesorioUrl } from "./api";

type Props = {
  token: string;
  productoId: string;
  fotoId: string;
  alt: string;
  /** Envuelve la foto en un enlace que la abre en grande (no usar dentro de otro enlace). */
  ampliable?: boolean;
};

/** Foto de un accesorio: se descarga con el token (blob: URL) y se revoca al desmontar, igual que las de celulares. */
export function MiniaturaAccesorio({ token, productoId, fotoId, alt, ampliable = false }: Props) {
  const [url, setUrl] = useState<string | null>(null);

  useEffect(() => {
    let objectUrl: string | null = null;
    const controller = new AbortController();
    obtenerFotoDeAccesorioUrl(token, productoId, fotoId, controller.signal)
      .then((u) => {
        objectUrl = u;
        setUrl(u);
      })
      .catch(() => {});
    return () => {
      controller.abort();
      if (objectUrl) URL.revokeObjectURL(objectUrl);
    };
  }, [token, productoId, fotoId]);

  if (!url) return <span className="foto-miniatura" aria-busy="true" />;
  // eslint-disable-next-line @next/next/no-img-element -- es una blob: URL autenticada, next/image no aplica
  const imagen = <img src={url} alt={alt} className="foto-miniatura" />;
  return ampliable ? (
    <a href={url} target="_blank" rel="noreferrer">
      {imagen}
    </a>
  ) : (
    imagen
  );
}
