"use client";

import { useRouter } from "next/navigation";
import { useEffect, useState, type FormEvent } from "react";
import { BackLink } from "@/components/back-link";
import { useAuth } from "@/features/auth/auth-provider";
import { SessionBar } from "@/features/auth/session-bar";
import { useMe } from "@/features/auth/use-me";
import type { Pagina } from "@/features/clientes/api";
import { ApiError } from "@/lib/api/client";
import { ESTADOS_DE_CELULAR, crearCelular, listarCelulares, type CelularResumen } from "./api";
import { CelularForm } from "./celular-form";
import { ListaCelulares } from "./lista-celulares";

type Resultado =
  | { clave: string; kind: "listo"; pagina: Pagina<CelularResumen> }
  | { clave: string; kind: "sinPermiso" }
  | { clave: string; kind: "error" };

/** Celulares en venta: búsqueda, filtro por estado, listado paginado y alta de una ficha nueva. */
export function CelularesPage() {
  const { user } = useAuth();
  const me = useMe();
  const router = useRouter();
  const puedeCargar = me.kind === "listo" && me.me.permisos.includes("celulares.gestionar");

  const [texto, setTexto] = useState("");
  const [consulta, setConsulta] = useState({ q: "", estado: "", page: 1 });
  const [resultado, setResultado] = useState<Resultado | null>(null);
  const [token, setToken] = useState<string | null>(null);
  const [cargando, setCargando] = useState(false);

  const clave = `${consulta.q}|${consulta.estado}|${consulta.page}`;
  const actualizando = resultado?.clave !== clave;

  useEffect(() => {
    if (!user) return;
    const controller = new AbortController();

    user
      .getIdToken()
      .then((t) => {
        setToken(t);
        return listarCelulares(t, consulta, controller.signal);
      })
      .then((pagina) => setResultado({ clave, kind: "listo", pagina }))
      .catch((error: unknown) => {
        if (controller.signal.aborted) return;
        setResultado({ clave, kind: error instanceof ApiError && error.status === 403 ? "sinPermiso" : "error" });
      });

    return () => controller.abort();
  }, [user, consulta, clave]);

  function buscar(evento: FormEvent) {
    evento.preventDefault();
    setConsulta((c) => ({ ...c, q: texto, page: 1 }));
  }

  function limpiar() {
    setTexto("");
    setConsulta((c) => ({ ...c, q: "", page: 1 }));
  }

  const pagina = resultado?.kind === "listo" ? resultado.pagina : null;
  const filtrando = consulta.q !== "" || consulta.estado !== "";

  return (
    <main className="shell shell-wide">
      <header className="panel-head">
        <p className="brand">
          <span className="brand-mark" aria-hidden="true" />
          Punto iOS
        </p>
        <SessionBar />
      </header>

      <BackLink href="/panel">Volver al panel</BackLink>

      <div className="section-head">
        <h1 className="page-title">Celulares</h1>
        {puedeCargar && !cargando && (
          <button type="button" className="btn" onClick={() => setCargando(true)}>
            Cargar celular
          </button>
        )}
      </div>

      {cargando && (
        <CelularForm
          titulo="Cargar celular"
          etiquetaGuardar="Guardar celular"
          guardar={(t, datos, imei) => crearCelular(t, { ...datos, imei })}
          onGuardado={(celular) => router.push(`/celulares/${celular.id}`)}
          onCancelar={() => setCargando(false)}
        />
      )}

      <div className="toolbar">
        <form className="search" role="search" onSubmit={buscar}>
          <label htmlFor="busqueda-celulares" className="sr-only">
            Buscar celulares
          </label>
          <input
            id="busqueda-celulares"
            type="search"
            value={texto}
            onChange={(e) => setTexto(e.target.value)}
            placeholder="Modelo, marca, color o últimos 4 del IMEI"
          />
          <button type="submit" className="btn btn-quiet">
            Buscar
          </button>
          {consulta.q && (
            <button type="button" className="btn btn-quiet" onClick={limpiar}>
              Quitar filtro
            </button>
          )}
        </form>

        <div className="field">
          <label htmlFor="filtro-estado-celular">Estado</label>
          <select
            id="filtro-estado-celular"
            value={consulta.estado}
            onChange={(e) => setConsulta((c) => ({ ...c, estado: e.target.value, page: 1 }))}
          >
            <option value="">Todos los estados</option>
            {ESTADOS_DE_CELULAR.map((e) => (
              <option key={e.codigo} value={e.codigo}>
                {e.nombre}
              </option>
            ))}
          </select>
        </div>
      </div>

      {resultado?.kind === "sinPermiso" && (
        <p className="form-error" role="alert">
          Tu rol no permite ver los celulares en venta.
        </p>
      )}
      {resultado?.kind === "error" && (
        <p className="form-error" role="alert">
          No se pudo cargar la lista. Verificá que el backend esté corriendo e intentá de nuevo.
        </p>
      )}
      {!resultado && (
        <p className="gate-message" role="status">
          Cargando celulares…
        </p>
      )}

      {pagina && (
        <>
          <p className="list-count" role="status">
            {pagina.totalCount === 0
              ? filtrando
                ? "Ningún celular coincide con la búsqueda."
                : "Todavía no hay celulares cargados."
              : `${pagina.totalCount} ${pagina.totalCount === 1 ? "celular" : "celulares"}`}
          </p>

          <div aria-busy={actualizando}>
            <ListaCelulares celulares={pagina.items} token={token} />
          </div>

          {pagina.totalPages > 1 && (
            <nav className="pager" aria-label="Páginas de celulares">
              <button
                type="button"
                className="btn btn-quiet"
                disabled={pagina.page <= 1 || actualizando}
                onClick={() => setConsulta((c) => ({ ...c, page: c.page - 1 }))}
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
                onClick={() => setConsulta((c) => ({ ...c, page: c.page + 1 }))}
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
