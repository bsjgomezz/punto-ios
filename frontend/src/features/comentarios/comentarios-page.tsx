"use client";

import { useEffect, useRef, useState, type FormEvent } from "react";
import { BackLink } from "@/components/back-link";
import { Marca } from "@/components/marca";
import { useAuth } from "@/features/auth/auth-provider";
import { SessionBar } from "@/features/auth/session-bar";
import type { Pagina } from "@/features/clientes/api";
import { PestanasDeSeccion } from "@/features/panel/pestanas-de-seccion";
import { ApiError } from "@/lib/api/client";
import {
  borrarComentario,
  listarComentariosDelLocal,
  mostrarComentario,
  type ComentarioDelLocal,
  type EstadoDeLista,
} from "./api";
import { FilaDeComentario } from "./fila-de-comentario";

type Resultado =
  | { clave: string; kind: "listo"; pagina: Pagina<ComentarioDelLocal> }
  | { clave: string; kind: "sinPermiso" | "error" };

const LISTAS: { estado: EstadoDeLista; nombre: string; vacia: string; uno: string; varios: string }[] = [
  {
    estado: "visibles",
    nombre: "Publicados",
    vacia: "Todavía no hay comentarios. Cuando un cliente deje uno, lo vas a ver acá.",
    uno: "comentario publicado",
    varios: "comentarios publicados",
  },
  {
    estado: "borrados",
    nombre: "Borrados",
    vacia: "No hay comentarios borrados.",
    uno: "comentario borrado",
    varios: "comentarios borrados",
  },
];

/** Ajustes → Comentarios: los que se ven en la página de inicio, para borrar el que no va, y los borrados, para volver atrás. */
export function ComentariosPage() {
  const { user } = useAuth();
  const [texto, setTexto] = useState("");
  const [consulta, setConsulta] = useState<{ estado: EstadoDeLista; q: string; page: number }>({ estado: "visibles", q: "", page: 1 });
  const [recarga, setRecarga] = useState(0);
  const [resultado, setResultado] = useState<Resultado | null>(null);
  const [mensaje, setMensaje] = useState<string | null>(null);
  const avisoRef = useRef<HTMLParagraphElement>(null);

  // La lista que se ve es la de la pestaña elegida: al cambiar, la anterior no queda a la vista mientras carga.
  const claveDeLista = `${consulta.estado}|`;
  const clave = `${claveDeLista}${consulta.q}|${consulta.page}|${recarga}`;
  const actual = resultado?.clave.startsWith(claveDeLista) ? resultado : null;
  const actualizando = resultado?.clave !== clave;

  useEffect(() => {
    if (!user) return;
    const control = new AbortController();
    user
      .getIdToken()
      .then((token) => listarComentariosDelLocal(token, consulta, control.signal))
      .then((pagina) => {
        if (control.signal.aborted) return;
        // Se fue el último de esta página: se vuelve a la anterior.
        if (pagina.items.length === 0 && consulta.page > 1) setConsulta((c) => ({ ...c, page: c.page - 1 }));
        else setResultado({ clave, kind: "listo", pagina });
      })
      .catch((error: unknown) => {
        if (control.signal.aborted) return;
        setResultado({ clave, kind: error instanceof ApiError && error.status === 403 ? "sinPermiso" : "error" });
      });
    return () => control.abort();
  }, [user, consulta, clave]);

  // La fila que se tocó se va de la lista: el foco pasa a lo que pasó.
  useEffect(() => {
    if (mensaje) avisoRef.current?.focus();
  }, [mensaje]);
  // Next conserva la pantalla al salir: al volver, el aviso de la otra vez ya no va.
  useEffect(() => () => setMensaje(null), []);

  function cambiarConsulta(cambios: Partial<typeof consulta>) {
    setMensaje(null);
    setConsulta((c) => ({ ...c, page: 1, ...cambios }));
  }

  function buscar(evento: FormEvent) {
    evento.preventDefault();
    cambiarConsulta({ q: texto });
  }

  /** Corre la acción en el servidor, saca la fila de la lista y la vuelve a pedir. */
  async function mover({ id, nombre }: ComentarioDelLocal, accion: typeof borrarComentario, exito: string) {
    let aviso = exito;
    try {
      await accion(await user!.getIdToken(), id);
    } catch (error) {
      if (!(error instanceof ApiError) || error.problem?.codigo !== "comentario_inexistente") throw error;
      aviso = `El comentario de ${nombre} ya no está: lo borró el cliente.`;
    }
    setResultado((r) =>
      r?.kind === "listo"
        ? {
            ...r,
            pagina: { ...r.pagina, items: r.pagina.items.filter((c) => c.id !== id), totalCount: r.pagina.totalCount - 1 },
          }
        : r,
    );
    setMensaje(aviso);
    setRecarga((n) => n + 1);
  }

  const lista = LISTAS.find((l) => l.estado === consulta.estado)!;
  const pagina = actual?.kind === "listo" ? actual.pagina : null;

  return (
    <main className="shell shell-wide">
      <header className="panel-head">
        <Marca />
        <SessionBar />
      </header>

      <BackLink href="/panel">Volver al panel</BackLink>
      <PestanasDeSeccion ruta="/comentarios" />

      <div className="section-head">
        <h1 className="page-title">Comentarios</h1>
      </div>
      <p className="client-meta">Los publicados se ven en la página de inicio, con el nombre y la inicial del apellido.</p>

      <div className="toolbar com-herramientas">
        <div className="ven-opciones" role="group" aria-label="Qué comentarios mostrar">
          {LISTAS.map(({ estado, nombre }) => (
            <button
              key={estado}
              type="button"
              className="ven-opcion"
              aria-pressed={consulta.estado === estado}
              onClick={() => cambiarConsulta({ estado })}
            >
              {nombre}
            </button>
          ))}
        </div>
        <form className="search" role="search" onSubmit={buscar}>
          <label htmlFor="busqueda-comentarios" className="sr-only">
            Buscar comentarios
          </label>
          <input
            id="busqueda-comentarios"
            type="search"
            value={texto}
            onChange={(e) => setTexto(e.target.value)}
            placeholder="Nombre, palabra o número"
          />
          <button type="submit" className="btn btn-quiet">
            Buscar
          </button>
          {consulta.q && (
            <button
              type="button"
              className="btn btn-quiet"
              onClick={() => {
                setTexto("");
                cambiarConsulta({ q: "" });
              }}
            >
              Quitar filtro
            </button>
          )}
        </form>
      </div>

      {mensaje && (
        <p ref={avisoRef} className="identity" data-state="ok" role="status" tabIndex={-1}>
          {mensaje}
        </p>
      )}

      {!actual && (
        <p className="gate-message" role="status">
          Cargando comentarios…
        </p>
      )}
      {actual?.kind === "sinPermiso" && (
        <p className="form-error" role="alert">
          Tu rol no permite ver los comentarios.
        </p>
      )}
      {actual?.kind === "error" && (
        <div className="notif-error">
          <p className="form-error" role="alert">
            No se pudieron cargar los comentarios.
          </p>
          <button type="button" className="btn btn-quiet" onClick={() => setRecarga((n) => n + 1)}>
            Reintentar
          </button>
        </div>
      )}

      {pagina && (
        <>
          <p className="list-count" role="status">
            {pagina.totalCount > 0
              ? `${pagina.totalCount} ${pagina.totalCount === 1 ? lista.uno : lista.varios}`
              : consulta.q
                ? "Ningún comentario coincide con la búsqueda."
                : lista.vacia}
          </p>

          <ul className="com-filas" aria-busy={actualizando}>
            {pagina.items.map((comentario) => (
              <FilaDeComentario
                key={comentario.id}
                comentario={comentario}
                onBorrar={(c) =>
                  mover(
                    c,
                    borrarComentario,
                    `Listo: el comentario de ${c.nombre} ya no se ve en la página. Si fue un error, está en Borrados.`,
                  )
                }
                onMostrar={(c) => mover(c, mostrarComentario, `Listo: el comentario de ${c.nombre} se ve de nuevo en la página.`)}
              />
            ))}
          </ul>

          {pagina.totalPages > 1 && (
            <nav className="pager" aria-label="Páginas de comentarios">
              <button
                type="button"
                className="btn btn-quiet"
                disabled={pagina.page <= 1 || actualizando}
                onClick={() => cambiarConsulta({ page: pagina.page - 1 })}
              >
                Anterior
              </button>
              <span>
                Página {pagina.page} de {pagina.totalPages}
              </span>
              <button
                type="button"
                className="btn btn-quiet"
                disabled={pagina.page >= pagina.totalPages || actualizando}
                onClick={() => cambiarConsulta({ page: pagina.page + 1 })}
              >
                Siguiente
              </button>
            </nav>
          )}
        </>
      )}
    </main>
  );
}
