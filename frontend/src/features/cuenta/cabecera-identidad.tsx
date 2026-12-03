"use client";

import { useEffect, useRef, useState, type ChangeEvent } from "react";
import {
  TIPOS_DE_FOTO,
  inicialesDe,
  mensajeDeErrorDeFoto,
  obtenerFoto,
  problemaDeFoto,
  quitarFoto,
  subirFoto,
  ubicacionDe,
  type PerfilDto,
} from "./api";

type Props = {
  perfil: Pick<PerfilDto, "email" | "nombre" | "apellido" | "localidad" | "provinciaNombre" | "tieneFoto" | "fotoVersion">;
  /** Texto de la línea bajo el nombre (antes de la ubicación). */
  linea: string;
  /** Sin esto (cuenta sin perfil, p. ej. personal) no se ofrece cambiar la foto. */
  foto?: {
    obtenerToken: () => Promise<string>;
    onPerfil: (perfil: PerfilDto) => void;
  };
};

function IconoLapiz() {
  return (
    <svg aria-hidden="true" viewBox="0 0 24 24" width="16" height="16" fill="none" stroke="currentColor" strokeWidth="2">
      <path strokeLinecap="round" strokeLinejoin="round" d="M4 20h4L19 9l-4-4L4 16v4Z" />
      <path strokeLinecap="round" d="m13.5 6.5 4 4" />
    </svg>
  );
}

/** La foto se pide con el token y se muestra como blob URL, que se revoca al cambiar de versión o desmontar. */
function useFotoDePerfil(
  tieneFoto: boolean,
  version: PerfilDto["fotoVersion"],
  obtenerToken: (() => Promise<string>) | undefined,
): string | null {
  const clave = tieneFoto && obtenerToken ? String(version ?? "sin-version") : null;
  const [foto, setFoto] = useState<{ clave: string; url: string } | null>(null);

  useEffect(() => {
    if (clave === null || !obtenerToken) return;
    const control = new AbortController();
    let url: string | null = null;
    obtenerToken()
      .then((token) => obtenerFoto(token, control.signal))
      .then(
        (blob) => {
          if (control.signal.aborted) return;
          url = URL.createObjectURL(blob);
          setFoto({ clave, url });
        },
        // Sin foto o sin conexión: quedan las iniciales.
        () => undefined,
      );
    return () => {
      control.abort();
      if (url) URL.revokeObjectURL(url);
    };
  }, [clave, obtenerToken]);

  return foto && foto.clave === clave ? foto.url : null;
}

/** Lo memorable de la página: el avatar con la foto (o las iniciales), el saludo y la línea de la cuenta. */
export function CabeceraIdentidad({ perfil, linea, foto }: Props) {
  const url = useFotoDePerfil(perfil.tieneFoto, perfil.fotoVersion, foto?.obtenerToken);
  const entrada = useRef<HTMLInputElement>(null);
  const [ocupado, setOcupado] = useState<"subiendo" | "quitando" | null>(null);
  const [error, setError] = useState<string | null>(null);

  const ubicacion = ubicacionDe(perfil);
  const nombre = perfil.nombre?.trim();

  async function alElegir(evento: ChangeEvent<HTMLInputElement>) {
    const archivo = evento.target.files?.[0];
    // Se limpia para poder volver a elegir el mismo archivo después de un error.
    evento.target.value = "";
    if (!archivo || !foto || ocupado) return;
    const problema = problemaDeFoto(archivo);
    if (problema) {
      setError(problema);
      return;
    }
    setError(null);
    setOcupado("subiendo");
    try {
      foto.onPerfil(await subirFoto(await foto.obtenerToken(), archivo));
    } catch (e) {
      setError(mensajeDeErrorDeFoto(e));
    } finally {
      setOcupado(null);
    }
  }

  async function alQuitar() {
    if (!foto || ocupado) return;
    setError(null);
    setOcupado("quitando");
    try {
      foto.onPerfil(await quitarFoto(await foto.obtenerToken()));
    } catch (e) {
      setError(mensajeDeErrorDeFoto(e));
    } finally {
      setOcupado(null);
    }
  }

  return (
    <header className="cuenta-identidad">
      <div className="cuenta-avatar-columna">
        <div className="cuenta-avatar" data-subiendo={ocupado === "subiendo" ? "true" : undefined}>
          {url ? (
            // Blob URL local: next/image no aporta nada acá.
            // eslint-disable-next-line @next/next/no-img-element
            <img src={url} alt="Tu foto de perfil" className="cuenta-avatar-foto" />
          ) : (
            <span className="cuenta-avatar-iniciales" aria-hidden="true">
              {inicialesDe(perfil)}
            </span>
          )}
        </div>
        {foto ? (
          <div className="cuenta-foto-acciones">
            <input
              ref={entrada}
              type="file"
              accept={TIPOS_DE_FOTO.join(",")}
              className="cuenta-foto-entrada"
              tabIndex={-1}
              aria-hidden="true"
              onChange={alElegir}
            />
            <button
              type="button"
              className="cuenta-foto-boton"
              disabled={ocupado !== null}
              onClick={() => entrada.current?.click()}
            >
              <IconoLapiz />
              Cambiar foto
            </button>
            {perfil.tieneFoto ? (
              <button
                type="button"
                className="link-button cuenta-foto-quitar"
                disabled={ocupado !== null}
                onClick={alQuitar}
              >
                Quitar foto
              </button>
            ) : null}
            {ocupado === "subiendo" ? (
              <p className="cuenta-foto-estado" role="status">
                Subiendo…
              </p>
            ) : null}
          </div>
        ) : null}
      </div>
      <div className="cuenta-identidad-texto">
        <h1 className="cuenta-saludo">Hola{nombre ? `, ${nombre}` : ""}</h1>
        <p className="cuenta-linea">
          {linea}
          {ubicacion ? ` · ${ubicacion}` : null}
        </p>
        {error ? (
          <p className="form-error cuenta-foto-error" role="alert">
            {error}
          </p>
        ) : null}
      </div>
    </header>
  );
}
