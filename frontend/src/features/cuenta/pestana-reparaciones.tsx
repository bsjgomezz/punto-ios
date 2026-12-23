"use client";

import { useCallback, useRef, useState, type FormEvent } from "react";
import { useFuenteDeLaCuenta } from "@/features/comentarios/use-mis-comentarios";
import { VistaPortal } from "@/features/portal/portal-seguimiento";
import { DialogoConfirmacion } from "./dialogo-confirmacion";
import {
  codigoDeError,
  desvincularReparaciones,
  mensajeDeErrorAlDesvincular,
  mensajeDeErrorAlVincular,
  obtenerReparaciones,
  responderPresupuesto,
  vincularReparaciones,
  type PerfilDto,
} from "./api";

type Props = {
  perfil: PerfilDto;
  obtenerToken: () => Promise<string>;
  onPerfil: (perfil: PerfilDto) => void;
  /** El servidor dijo `sin_vincular`: la cuenta se desvinculó por otro lado; hay que volver a leer el perfil. */
  onSinVincular: () => void;
};

/** Mismo campo, formato y normalización (recortar) que /seguimiento; el formato lo valida el backend. */
function VincularReparaciones({ obtenerToken, onPerfil }: Pick<Props, "obtenerToken" | "onPerfil">) {
  const [codigo, setCodigo] = useState("");
  const [error, setError] = useState<string | null>(null);
  const [enviando, setEnviando] = useState(false);

  async function enviar(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    if (enviando) return;
    const limpio = codigo.trim();
    if (!limpio) {
      setError("Ingresá el código que te enviamos.");
      return;
    }
    setError(null);
    setEnviando(true);
    try {
      onPerfil(await vincularReparaciones(await obtenerToken(), limpio));
    } catch (e) {
      setError(mensajeDeErrorAlVincular(e));
    } finally {
      setEnviando(false);
    }
  }

  return (
    <section className="cuenta-vincular" aria-labelledby="cuenta-vincular-titulo">
      <h2 id="cuenta-vincular-titulo" className="cuenta-seccion-titulo">
        Vinculá tus reparaciones
      </h2>
      <p className="cuenta-texto">
        Escribí una sola vez el código de seguimiento que te dimos en el local y vas a ver tus equipos acá, sin volver a
        buscarlo.
      </p>
      <form className="cuenta-vincular-form" onSubmit={enviar} noValidate>
        <div className="field">
          <label htmlFor="cuenta-codigo">Código de seguimiento</label>
          <input
            id="cuenta-codigo"
            name="codigo"
            type="text"
            autoComplete="off"
            autoCapitalize="characters"
            spellCheck={false}
            value={codigo}
            onChange={(e) => setCodigo(e.target.value)}
            aria-invalid={error ? true : undefined}
            aria-describedby={error ? "cuenta-codigo-error" : undefined}
          />
        </div>
        <div className="form-actions">
          <button type="submit" className="btn" disabled={enviando}>
            {enviando ? "Vinculando…" : "Vincular"}
          </button>
        </div>
      </form>
      {error ? (
        <p id="cuenta-codigo-error" className="form-error" role="alert">
          {error}
        </p>
      ) : null}
    </section>
  );
}

function ReparacionesVinculadas({ perfil, obtenerToken, onPerfil, onSinVincular }: Props) {
  const [confirmando, setConfirmando] = useState(false);
  const [desvinculando, setDesvinculando] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const botonDesvincular = useRef<HTMLButtonElement>(null);
  const fuenteDeComentarios = useFuenteDeLaCuenta(obtenerToken);

  const avisarSiSinVincular = useCallback(
    (e: unknown) => {
      if (codigoDeError(e) === "sin_vincular") onSinVincular();
    },
    [onSinVincular],
  );

  const consultar = useCallback(
    async (signal?: AbortSignal) => {
      try {
        return await obtenerReparaciones(await obtenerToken(), signal);
      } catch (e) {
        avisarSiSinVincular(e);
        throw e;
      }
    },
    [obtenerToken, avisarSiSinVincular],
  );

  const responder = useCallback(
    async (numeroOrden: number, versionPresupuesto: number, aprobado: boolean) => {
      try {
        return await responderPresupuesto(await obtenerToken(), numeroOrden, versionPresupuesto, aprobado);
      } catch (e) {
        avisarSiSinVincular(e);
        throw e;
      }
    },
    [obtenerToken, avisarSiSinVincular],
  );

  function cerrarConfirmacion() {
    setConfirmando(false);
    // El foco vuelve al botón que abrió la confirmación.
    requestAnimationFrame(() => botonDesvincular.current?.focus());
  }

  async function desvincular() {
    if (desvinculando) return;
    setDesvinculando(true);
    setError(null);
    try {
      onPerfil(await desvincularReparaciones(await obtenerToken()));
    } catch (e) {
      setError(mensajeDeErrorAlDesvincular(e));
      setDesvinculando(false);
      setConfirmando(false);
    }
  }

  return (
    <>
      {perfil.clienteNombre ? (
        <p className="cuenta-nota cuenta-vinculada">Vinculada con la ficha de {perfil.clienteNombre}</p>
      ) : null}
      <div className="cuenta-portal">
        <VistaPortal
          consultar={consultar}
          responder={responder}
          conSaludo={false}
          fuenteDeComentarios={fuenteDeComentarios}
        />
      </div>
      <div className="cuenta-desvincular">
        {confirmando ? (
          <DialogoConfirmacion
            titulo="¿Desvincular tus reparaciones de esta cuenta?"
            textoConfirmar="Sí, desvincular"
            ocupado={desvinculando}
            textoOcupado="Desvinculando…"
            onConfirmar={desvincular}
            onVolver={cerrarConfirmacion}
          >
            <p>Vas a dejar de verlas acá. Podés volver a vincularlas con tu código de seguimiento.</p>
          </DialogoConfirmacion>
        ) : (
          <button
            ref={botonDesvincular}
            type="button"
            className="link-button cuenta-enlace-discreto"
            onClick={() => setConfirmando(true)}
          >
            Desvincular
          </button>
        )}
        {error ? (
          <p className="form-error" role="alert">
            {error}
          </p>
        ) : null}
      </div>
    </>
  );
}

export function PestanaReparaciones(props: Props) {
  return props.perfil.vinculada ? (
    <ReparacionesVinculadas {...props} />
  ) : (
    <VincularReparaciones obtenerToken={props.obtenerToken} onPerfil={props.onPerfil} />
  );
}
