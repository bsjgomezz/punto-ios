"use client";

import { useEffect, useRef, useState } from "react";
import { DialogoConfirmacion } from "@/features/cuenta/dialogo-confirmacion";
import { useAlSalir } from "@/lib/pantalla-conservada";
import type { DatosDeComentario } from "./api";
import { Estrellas } from "./estrellas";
import { FormularioComentario } from "./formulario-comentario";
import { textoParaMostrar } from "./textos";
import type { ComentariosDelCliente, Entrada } from "./use-mis-comentarios";

const SIN_BORRADOR: DatosDeComentario = { estrellas: 0, texto: "" };

const AVISOS = {
  publicado: "¡Gracias! Ya se ve en la página.",
  "ya-estaba": "Ya habías dejado este comentario.",
} as const;

/**
 * El comentario de una compra o reparación entregada: "Contanos cómo te fue", el formulario ahí mismo y, una vez publicado,
 * lo que escribió con "Borrar" (si desde ahí se puede).
 */
export function Comentar({ entrada, mis }: { entrada: Entrada; mis: ComentariosDelCliente }) {
  const [abierto, setAbierto] = useState(false);
  const [borrador, setBorrador] = useState(SIN_BORRADOR);
  const [aviso, setAviso] = useState<keyof typeof AVISOS | null>(null);
  useAlSalir(() => setAviso(null));
  const [confirmando, setConfirmando] = useState(false);
  const [borrando, setBorrando] = useState(false);
  const [errorAlBorrar, setErrorAlBorrar] = useState(false);
  const enCurso = useRef(false);

  // Lo que se tocó desaparece al cambiar de paso: el foco pasa a lo que quedó en su lugar.
  const contenedor = useRef<HTMLDivElement>(null);
  const enfocar = useRef(false);
  useEffect(() => {
    if (!enfocar.current) return;
    enfocar.current = false;
    contenedor.current?.querySelector<HTMLElement>("[data-foco]")?.focus();
  });

  async function publicar(datos: DatosDeComentario) {
    const resultado = await mis.publicar(entrada, datos);
    enfocar.current = true;
    setAviso(resultado);
    setAbierto(false);
    setBorrador(SIN_BORRADOR);
  }

  async function borrar() {
    if (enCurso.current || !mis.borrar) return;
    enCurso.current = true;
    setBorrando(true);
    setErrorAlBorrar(false);
    try {
      await mis.borrar(entrada);
    } catch {
      setErrorAlBorrar(true);
    } finally {
      enCurso.current = false;
      enfocar.current = true;
      setBorrando(false);
      setConfirmando(false);
    }
  }

  const { comentario } = entrada;
  if (!comentario) {
    return (
      <div ref={contenedor} className="com-comentar">
        {abierto ? (
          <FormularioComentario
            nombrePublico={mis.nombrePublico}
            borrador={borrador}
            onBorrador={setBorrador}
            onPublicar={publicar}
            onCerrar={() => {
              enfocar.current = true;
              setAbierto(false);
            }}
          />
        ) : (
          <button type="button" className="btn btn-quiet com-abrir" data-foco onClick={() => setAbierto(true)}>
            Contanos cómo te fue
            <span className="sr-only">: {entrada.titulo}</span>
          </button>
        )}
      </div>
    );
  }

  const quitado = comentario.quitadoPorElLocal;
  const mensaje = quitado ? "El local quitó este comentario." : aviso && AVISOS[aviso];
  return (
    <div ref={contenedor} className="com-comentar com-hecho" data-quitado={quitado || undefined}>
      {mensaje && (
        <p className="com-aviso" role="status" tabIndex={-1} data-foco>
          {mensaje}
        </p>
      )}
      <Estrellas cantidad={comentario.estrellas} />
      <p className="com-texto">{textoParaMostrar(comentario.texto)}</p>
      {errorAlBorrar && (
        <p className="form-error" role="alert">
          No pudimos borrar tu comentario. Probá de nuevo.
        </p>
      )}
      {mis.borrar &&
        comentario.id !== null &&
        !quitado &&
        (confirmando ? (
          <DialogoConfirmacion
            titulo="¿Borrar tu comentario?"
            textoConfirmar="Sí, borrar"
            ocupado={borrando}
            textoOcupado="Borrando…"
            onConfirmar={() => void borrar()}
            onVolver={() => {
              enfocar.current = true;
              setConfirmando(false);
            }}
          >
            <p>Se quita de la página ahora. Después podés escribir otro.</p>
          </DialogoConfirmacion>
        ) : (
          <button
            type="button"
            className="link-button com-borrar"
            data-foco
            onClick={() => {
              // El "¡Gracias!" ya cumplió: de acá en más el foco vuelve a este botón.
              setAviso(null);
              setErrorAlBorrar(false);
              setConfirmando(true);
            }}
          >
            Borrar <span className="sr-only">tu comentario</span>
          </button>
        ))}
    </div>
  );
}

/** El comentario de la compra o reparación que cumple `es`. Nada si no se puede comentar o si todavía no se sabe. */
export function ComentarioDe({ mis, es }: { mis: ComentariosDelCliente | null; es: (entrada: Entrada) => boolean }) {
  const entrada = mis?.entradas.find(es);
  return mis && entrada ? <Comentar entrada={entrada} mis={mis} /> : null;
}
