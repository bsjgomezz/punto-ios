"use client";

import Link from "next/link";
import { useEffect, useState, type FormEvent } from "react";
import { BackLink } from "@/components/back-link";
import { Marca } from "@/components/marca";
import { useAuth } from "@/features/auth/auth-provider";
import { SessionBar } from "@/features/auth/session-bar";
import type { Pagina } from "@/features/clientes/api";
import { AvisoDeFiltro } from "@/features/panel/aviso-de-filtro";
import { PestanasDeSeccion } from "@/features/panel/pestanas-de-seccion";
import { useLlegadaFiltrada } from "@/features/panel/use-llegada-filtrada";
import { formatearMonto } from "@/features/reparaciones/api";
import { ApiError } from "@/lib/api/client";
import { listarCanjes, type CanjePanelResumen, type FiltrosCanjes } from "../api";
import { FILTROS_DE_CANJE, formatearPlazo, nombreDeEstadoDeCanje } from "../textos";

type Resultado =
  | { clave: string; kind: "listo"; pagina: Pagina<CanjePanelResumen> }
  | { clave: string; kind: "sinPermiso" }
  | { clave: string; kind: "error" };

/** Lo que abre "Para hacer hoy". */
const LLEGADAS = ["estado=nueva"] as const;

/** Solicitudes de canje: filtro por estado (activas de entrada) o por plazo finalizado, búsqueda y listado paginado. */
export function CanjesPage() {
  const { user } = useAuth();

  const [texto, setTexto] = useState("");
  const [consulta, setConsulta] = useState<FiltrosCanjes>({ estado: FILTROS_DE_CANJE[0].valor, q: "", page: 1 });
  const [resultado, setResultado] = useState<Resultado | null>(null);
  const { filtro, soltar } = useLlegadaFiltrada("/canjes", LLEGADAS, () => {
    setTexto("");
    setConsulta({ estado: "nueva", q: "", page: 1 });
  });

  const clave = `${consulta.estado}|${consulta.q}|${consulta.page}`;
  const actualizando = resultado?.clave !== clave;

  useEffect(() => {
    if (!user) return;
    const controller = new AbortController();

    user
      .getIdToken()
      .then((t) => listarCanjes(t, consulta, controller.signal))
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

  function verTodo() {
    setTexto("");
    setConsulta({ estado: "", q: "", page: 1 });
    soltar();
  }

  function filtrarPorEstado(estado: string) {
    setConsulta((c) => ({ ...c, estado, page: 1 }));
    soltar();
  }

  const pagina = resultado?.kind === "listo" ? resultado.pagina : null;

  return (
    <main className="shell shell-wide">
      <header className="panel-head">
        <Marca />
        <SessionBar />
      </header>

      <BackLink href="/panel">Volver al panel</BackLink>
      <PestanasDeSeccion ruta="/canjes" />

      <div className="section-head">
        <h1 className="page-title">Canjes</h1>
      </div>

      {filtro && (
        <AvisoDeFiltro texto="Estás viendo solo los canjes para cotizar." verTodo="Ver todos los canjes" onVerTodo={verTodo} />
      )}

      <div className="toolbar">
        <form className="search" role="search" onSubmit={buscar}>
          <label htmlFor="busqueda-canjes" className="sr-only">
            Buscar canjes
          </label>
          <input
            id="busqueda-canjes"
            type="search"
            value={texto}
            onChange={(e) => setTexto(e.target.value)}
            placeholder="Número, nombre, teléfono o IMEI"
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
          <label htmlFor="filtro-estado-canje">Estado</label>
          <select
            id="filtro-estado-canje"
            value={consulta.estado}
            onChange={(e) => filtrarPorEstado(e.target.value)}
          >
            {FILTROS_DE_CANJE.map((f) => (
              <option key={f.valor} value={f.valor}>
                {f.nombre}
              </option>
            ))}
          </select>
        </div>
      </div>

      {resultado?.kind === "sinPermiso" && (
        <p className="form-error" role="alert">
          Tu rol no permite ver los canjes.
        </p>
      )}
      {resultado?.kind === "error" && (
        <p className="form-error" role="alert">
          No se pudo cargar la lista. Fijate si hay internet y si la compu del local está prendida, y probá de nuevo.
        </p>
      )}
      {!resultado && (
        <p className="gate-message" role="status">
          Cargando canjes…
        </p>
      )}

      {pagina && (
        <>
          <p className="list-count" role="status">
            {pagina.totalCount === 0
              ? consulta.q
                ? "Ningún canje coincide con la búsqueda."
                : filtro
                  ? "No hay canjes para cotizar."
                  : "No hay canjes para mostrar."
              : `${pagina.totalCount} ${pagina.totalCount === 1 ? "canje" : "canjes"}`}
          </p>

          <div aria-busy={actualizando}>
            <ul className="client-list">
              {pagina.items.map((c) => {
                // El plazo solo cuenta mientras la oferta espera respuesta (cotizada).
                const plazo = c.estado === "cotizada" && c.ofertaVigente ? c.ofertaVigente.plazoHasta : null;
                return (
                  <li key={c.id}>
                    <Link className="orden-row pedido-row" href={`/canjes/${c.id}`}>
                      <span className="orden-row-cuerpo">
                        <span className="client-name">
                          <span className="sr-only">Canje</span> {c.numero}{" "}
                          <span className="client-meta">· {c.cliente.nombre}</span>
                        </span>{" "}
                        <span className="client-meta">
                          {c.modeloNombre} {c.almacenamiento} · batería {c.porcentajeBateria} %
                          {c.ofertaVigente && ` · oferta ${formatearMonto(c.ofertaVigente.monto)}`}
                          {c.plazoFinalizado ? (
                            <>
                              {" · "}
                              <span className="pedido-vence" data-vencido>
                                Plazo finalizado
                              </span>
                            </>
                          ) : (
                            plazo && (
                              <>
                                {" · "}
                                <span className="pedido-vence">hasta el {formatearPlazo(plazo)}</span>
                              </>
                            )
                          )}
                        </span>
                      </span>{" "}
                      <span className="estado-chip canje-estado" data-estado={c.estado}>
                        {nombreDeEstadoDeCanje(c.estado)}
                      </span>
                    </Link>
                  </li>
                );
              })}
            </ul>
          </div>

          {pagina.totalPages > 1 && (
            <nav className="pager" aria-label="Páginas de canjes">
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
