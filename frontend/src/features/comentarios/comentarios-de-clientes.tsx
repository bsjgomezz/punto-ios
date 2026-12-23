"use client";

import { useEffect, useRef, useState } from "react";
import { listarComentarios, type Comentario } from "./api";
import { Estrellas } from "./estrellas";
import { largoDeTexto, mesYAnio, textoDeMotivo, textoParaMostrar } from "./textos";

/** Los que se ven de entrada; el resto, con "Ver más". */
const DE_ENTRADA = 3;

type Lista = { items: Comentario[]; page: number; totalPages: number };

/**
 * Corre `mostrar` cuando agregar la sección en `lugar` no le mueve a nadie lo que está mirando: si la persona ya bajó hasta
 * el pie, espera a que ese lugar salga de la pantalla. Devuelve cómo cancelarlo.
 */
function cuandoNoMuevaNada(lugar: HTMLElement, mostrar: () => void): () => void {
  const sePuede = () => window.scrollY <= 0 || lugar.getBoundingClientRect().top >= window.innerHeight;
  if (sePuede()) {
    mostrar();
    return () => undefined;
  }
  const revisar = () => {
    if (!sePuede()) return;
    window.removeEventListener("scroll", revisar);
    mostrar();
  };
  window.addEventListener("scroll", revisar, { passive: true });
  return () => window.removeEventListener("scroll", revisar);
}

function Voz({ comentario }: { comentario: Comentario }) {
  const texto = textoParaMostrar(comentario.texto);
  const cuando = mesYAnio(comentario.mes);
  return (
    <figure className="com-voz" data-largo={largoDeTexto(texto)}>
      <blockquote>
        <p>{texto}</p>
      </blockquote>
      <figcaption>
        <span className="com-firma">{comentario.nombre}</span>
        <Estrellas cantidad={comentario.estrellas} />
        <span className="com-origen">
          {textoDeMotivo(comentario)}
          {cuando && (
            <>
              {" · "}
              <time dateTime={comentario.mes}>{cuando}</time>
            </>
          )}
        </span>
      </figcaption>
    </figure>
  );
}

/**
 * "Lo que dicen nuestros clientes", en la página de inicio. El catálogo no la espera: aparece debajo cuando llega. Sin
 * comentarios, o si falla, no hay sección ni aviso.
 */
export function ComentariosDeClientes() {
  const [lista, setLista] = useState<Lista | null>(null);
  const [todos, setTodos] = useState(false);
  const [cargando, setCargando] = useState(false);
  const [error, setError] = useState(false);
  const enCurso = useRef(false);
  const lugar = useRef<HTMLDivElement>(null);
  /** Dónde queda el foco después de "Ver más": el primero de los que aparecieron. */
  const porEnfocar = useRef<number | null>(null);

  useEffect(() => {
    const control = new AbortController();
    let cancelar = () => {};
    listarComentarios(1, control.signal).then(
      (leida) => {
        if (control.signal.aborted || !lugar.current) return;
        cancelar = cuandoNoMuevaNada(lugar.current, () => setLista(leida));
      },
      () => undefined,
    );
    return () => {
      control.abort();
      cancelar();
    };
  }, []);

  useEffect(() => {
    if (porEnfocar.current === null) return;
    const nuevo = lugar.current?.querySelectorAll<HTMLElement>("li")[porEnfocar.current];
    if (!nuevo) return;
    porEnfocar.current = null;
    nuevo.focus({ preventScroll: true });
  }, [lista, todos]);

  const visibles = lista ? (todos ? lista.items : lista.items.slice(0, DE_ENTRADA)) : [];
  const hayMas = lista !== null && (visibles.length < lista.items.length || lista.page < lista.totalPages);

  async function verMas() {
    if (!lista || enCurso.current) return;
    porEnfocar.current = visibles.length;
    if (visibles.length < lista.items.length) {
      setTodos(true);
      return;
    }
    enCurso.current = true;
    setCargando(true);
    setError(false);
    try {
      const siguiente = await listarComentarios(lista.page + 1);
      const nuevos = siguiente.items.filter((c) => !lista.items.some((otro) => otro.id === c.id));
      setLista({ ...siguiente, items: [...lista.items, ...nuevos] });
    } catch {
      setError(true);
    } finally {
      enCurso.current = false;
      setCargando(false);
    }
  }

  return (
    <div ref={lugar}>
      {visibles.length > 0 && (
        <section className="com-inicio" aria-labelledby="com-inicio-titulo">
          <div className="com-inicio-cabecera">
            <h2 id="com-inicio-titulo" className="com-inicio-titulo">
              Lo que dicen nuestros clientes
            </h2>
            <p className="com-inicio-bajada">Cada comentario sale de una compra o una reparación que ya entregamos.</p>
          </div>
          <div className="com-inicio-cuerpo">
            <ul className="com-voces">
              {visibles.map((comentario) => (
                <li key={comentario.id} tabIndex={-1}>
                  <Voz comentario={comentario} />
                </li>
              ))}
            </ul>
            {error && (
              <p className="com-inicio-error" role="alert">
                No pudimos traer más comentarios. Probá de nuevo.
              </p>
            )}
            {hayMas && (
              <button type="button" className="btn btn-quiet com-ver-mas" disabled={cargando} onClick={() => void verMas()}>
                {cargando ? "Cargando…" : "Ver más"}
              </button>
            )}
          </div>
        </section>
      )}
    </div>
  );
}
