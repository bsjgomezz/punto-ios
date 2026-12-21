"use client";

import { useEffect, useState } from "react";

type Props = {
  /** Descarga la imagen con el token; se cancela al desmontar. */
  cargar: (signal: AbortSignal) => Promise<Blob>;
  alt: string;
  /** Envuelve la imagen en un enlace que la abre en grande (no usar dentro de otro enlace). */
  ampliable?: boolean;
};

/** Imagen privada del canje: blob: URL que se revoca al desmontar, igual que `MiniaturaCelular`. */
export function ImagenPrivada({ cargar, alt, ampliable = false }: Props) {
  const [url, setUrl] = useState<string | null>(null);

  useEffect(() => {
    let objectUrl: string | null = null;
    const controller = new AbortController();
    cargar(controller.signal)
      .then((blob) => {
        if (controller.signal.aborted) return;
        objectUrl = URL.createObjectURL(blob);
        setUrl(objectUrl);
      })
      .catch(() => {});
    return () => {
      controller.abort();
      if (objectUrl) URL.revokeObjectURL(objectUrl);
    };
  }, [cargar]);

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
