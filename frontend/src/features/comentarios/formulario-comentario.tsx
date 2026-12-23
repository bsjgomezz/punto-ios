"use client";

import { useEffect, useId, useRef, useState, type FormEvent } from "react";
import { MOTIVO_SIN_CONEXION, tituloSinConexion, usePuedeGuardar } from "@/features/pwa/use-puede-guardar";
import type { DatosDeComentario } from "./api";
import { ElegirEstrellas } from "./estrellas";
import { LARGO_MAXIMO, SIN_ESTRELLAS, errorAlPublicar, largoVisible, problemaDeTexto, type ErrorDeComentario } from "./textos";

/** El contador se muestra recién cuando queda esto: antes solo distrae. */
const CONTADOR_DESDE = 100;

/** Lo que se le avisa al lector de pantalla: dos veces como mucho, no en cada letra. */
function avisoDeLargo(quedan: number): string {
  if (quedan < 0) return `Pasaste el máximo de ${LARGO_MAXIMO} caracteres.`;
  return quedan <= 50 ? "Quedan menos de 50 caracteres." : "";
}

/**
 * Estrellas y texto de un comentario. Es el mismo en Mi cuenta y en el seguimiento; lo escrito lo guarda quien lo usa, así
 * no se pierde al cerrarlo ni si falla.
 */
export function FormularioComentario({
  nombrePublico,
  borrador,
  onBorrador,
  onPublicar,
  onCerrar,
}: {
  nombrePublico: string;
  borrador: DatosDeComentario;
  onBorrador: (borrador: DatosDeComentario) => void;
  /** Si falla, rechaza con el error del servidor. */
  onPublicar: (datos: DatosDeComentario) => Promise<void>;
  onCerrar: () => void;
}) {
  const id = useId();
  const puedeGuardar = usePuedeGuardar();
  const [error, setError] = useState<ErrorDeComentario | null>(null);
  const [enviando, setEnviando] = useState(false);
  // El segundo toque puede llegar antes de que el botón se desactive.
  const enCurso = useRef(false);
  const primera = useRef<HTMLInputElement>(null);
  const texto = useRef<HTMLTextAreaElement>(null);

  useEffect(() => primera.current?.focus(), []);

  const quedan = LARGO_MAXIMO - largoVisible(borrador.texto);

  function cambiar(cambios: Partial<DatosDeComentario>) {
    onBorrador({ ...borrador, ...cambios });
    setError(null);
  }

  function marcar(nuevo: ErrorDeComentario) {
    setError(nuevo);
    if (nuevo.campo === "estrellas") primera.current?.focus();
    if (nuevo.campo === "texto") texto.current?.focus();
  }

  async function enviar(evento: FormEvent) {
    evento.preventDefault();
    if (enCurso.current || !puedeGuardar) return;
    if (borrador.estrellas === 0) return marcar({ campo: "estrellas", mensaje: SIN_ESTRELLAS });
    const problema = problemaDeTexto(borrador.texto);
    if (problema) return marcar({ campo: "texto", mensaje: problema });

    enCurso.current = true;
    setEnviando(true);
    setError(null);
    try {
      await onPublicar({ estrellas: borrador.estrellas, texto: borrador.texto.trim() });
    } catch (e) {
      marcar(errorAlPublicar(e));
    } finally {
      enCurso.current = false;
      setEnviando(false);
    }
  }

  const errorDeTexto = error?.campo === "texto" ? error.mensaje : null;

  return (
    <form className="com-form" onSubmit={enviar} noValidate>
      <ElegirEstrellas
        valor={borrador.estrellas}
        onElegir={(estrellas) => cambiar({ estrellas })}
        error={error?.campo === "estrellas" ? error.mensaje : null}
        primera={primera}
      />

      <div className="field com-campo">
        <label htmlFor={id}>Tu comentario</label>
        <textarea
          ref={texto}
          id={id}
          rows={4}
          value={borrador.texto}
          readOnly={enviando}
          aria-invalid={errorDeTexto ? true : undefined}
          aria-describedby={errorDeTexto ? `${id}-error ${id}-ayuda` : `${id}-ayuda`}
          onChange={(e) => cambiar({ texto: e.target.value })}
        />
        {errorDeTexto && (
          <p id={`${id}-error`} className="com-error">
            {errorDeTexto}
          </p>
        )}
        <div className="com-ayuda">
          <p id={`${id}-ayuda`}>El trato, la atención, cómo quedó: lo que quieras contar.</p>
          {quedan <= CONTADOR_DESDE && (
            <p className="com-contador" data-pasado={quedan < 0 || undefined} aria-hidden="true">
              {quedan < 0 ? `Te pasaste por ${-quedan}` : `Te quedan ${quedan}`}
            </p>
          )}
        </div>
        <p className="sr-only" aria-live="polite">
          {avisoDeLargo(quedan)}
        </p>
      </div>

      {error && !error.campo && (
        <p className="form-error" role="alert">
          {error.mensaje}
        </p>
      )}

      <p className="com-nombre">
        Se publica como <strong>{nombrePublico}</strong>
      </p>
      <div className="form-actions">
        <button type="submit" className="btn" disabled={enviando || !puedeGuardar} title={tituloSinConexion(puedeGuardar)}>
          {enviando ? "Publicando…" : "Publicar"}
        </button>
        <button type="button" className="btn btn-quiet" disabled={enviando} onClick={onCerrar}>
          Ahora no
        </button>
      </div>
      {!puedeGuardar && <p className="com-nombre">{MOTIVO_SIN_CONEXION}</p>}
    </form>
  );
}
