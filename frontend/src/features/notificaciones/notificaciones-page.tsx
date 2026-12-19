"use client";

import { useEffect, useState } from "react";
import { BackLink } from "@/components/back-link";
import { useAuth } from "@/features/auth/auth-provider";
import { SessionBar } from "@/features/auth/session-bar";
import { listarNotificaciones, marcarTodasLeidas, type Notificacion } from "./api";
import { ItemNotificacion } from "./item-notificacion";
import {
  fijarCantidadNoLeidas,
  marcarLeidaEnSegundoPlano,
  refrescarContadorNotificaciones,
  useCantidadNoLeidas,
} from "./use-contador-notificaciones";
import { Marca } from "@/components/marca";
import { tituloSinConexion, usePuedeGuardar } from "@/features/pwa/use-puede-guardar";

type Filtro = "todas" | "sinLeer";

/** `clave` = filtro, página y recarga del pedido; si no coincide con la actual, la lista está cargando. */
type Lista =
  | { clave: string; kind: "listo"; items: Notificacion[]; totalPages: number; total: number }
  | { clave: string; kind: "error" };

/** Todas las notificaciones del usuario, con filtro de no leídas y paginado de a 20. */
export function NotificacionesPage() {
  const { user } = useAuth();
  const puedeGuardar = usePuedeGuardar();
  const cantidad = useCantidadNoLeidas() ?? 0;
  const [filtro, setFiltro] = useState<Filtro>("todas");
  const [pagina, setPagina] = useState(1);
  const [recarga, setRecarga] = useState(0);
  const [lista, setLista] = useState<Lista | null>(null);
  const [marcando, setMarcando] = useState(false);
  const [errorAlMarcar, setErrorAlMarcar] = useState(false);
  const clave = `${filtro}|${pagina}|${recarga}`;

  useEffect(() => {
    if (!user) return;
    const controller = new AbortController();
    user
      .getIdToken()
      .then((token) => listarNotificaciones(token, { soloNoLeidas: filtro === "sinLeer", page: pagina }, controller.signal))
      .then((r) => {
        if (!controller.signal.aborted) setLista({ clave, kind: "listo", items: r.items, totalPages: r.totalPages, total: r.totalCount });
      })
      .catch(() => {
        if (!controller.signal.aborted) setLista({ clave, kind: "error" });
      });
    return () => controller.abort();
  }, [user, filtro, pagina, clave]);

  function cambiarFiltro(valor: Filtro) {
    setFiltro(valor);
    setPagina(1);
  }

  function abrir(notificacion: Notificacion) {
    if (notificacion.leidaEn !== null || !user) return;
    const ahora = new Date().toISOString();
    setLista((l) =>
      l?.kind === "listo" ? { ...l, items: l.items.map((n) => (n.id === notificacion.id ? { ...n, leidaEn: ahora } : n)) } : l,
    );
    marcarLeidaEnSegundoPlano(() => user.getIdToken(), notificacion.id);
  }

  async function marcarTodas() {
    if (!user) return;
    setMarcando(true);
    setErrorAlMarcar(false);
    try {
      await marcarTodasLeidas(await user.getIdToken());
      fijarCantidadNoLeidas(0);
      setRecarga((r) => r + 1);
    } catch {
      setErrorAlMarcar(true);
    } finally {
      setMarcando(false);
      refrescarContadorNotificaciones();
    }
  }

  const cargando = lista === null || lista.clave !== clave;
  const hayNoLeidasEnLista = lista?.kind === "listo" && lista.items.some((n) => n.leidaEn === null);

  return (
    <main className="shell">
      <header className="panel-head">
        <Marca />
        <SessionBar />
      </header>

      <BackLink href="/panel">Volver al panel</BackLink>

      <h1 className="page-title">Notificaciones</h1>

      <div className="toolbar">
        <div className="notif-filtro" role="group" aria-label="Qué notificaciones mostrar">
          <button type="button" aria-pressed={filtro === "todas"} onClick={() => cambiarFiltro("todas")}>
            Todas
          </button>
          <button type="button" aria-pressed={filtro === "sinLeer"} onClick={() => cambiarFiltro("sinLeer")}>
            Sin leer
          </button>
        </div>
        {(cantidad > 0 || hayNoLeidasEnLista) && (
          <button
            type="button"
            className="btn btn-quiet"
            disabled={marcando || !puedeGuardar}
            title={tituloSinConexion(puedeGuardar)}
            onClick={() => void marcarTodas()}
          >
            Marcar todas como leídas
          </button>
        )}
      </div>

      {errorAlMarcar && (
        <p className="form-error notif-error" role="alert">
          No se pudieron marcar las notificaciones como leídas. Intentá de nuevo.
        </p>
      )}

      {cargando && (
        <p className="gate-message" role="status">
          Cargando notificaciones…
        </p>
      )}

      {!cargando && lista.kind === "error" && (
        <div className="notif-error">
          <p className="form-error" role="alert">
            No se pudieron cargar las notificaciones.
          </p>
          <button type="button" className="btn btn-quiet btn-small" onClick={() => setRecarga((r) => r + 1)}>
            Reintentar
          </button>
        </div>
      )}

      {!cargando && lista.kind === "listo" && (
        <>
          <p className="list-count" role="status">
            {lista.total === 0
              ? filtro === "sinLeer"
                ? "No tenés notificaciones sin leer."
                : "No tenés notificaciones."
              : `${lista.total} ${lista.total === 1 ? "notificación" : "notificaciones"}`}
          </p>
          {lista.items.length > 0 && (
            <ul className="notif-lista notif-lista-pagina">
              {lista.items.map((n) => (
                <ItemNotificacion key={n.id} notificacion={n} onAbrir={abrir} />
              ))}
            </ul>
          )}
          {lista.totalPages > 1 && (
            <nav className="pager" aria-label="Páginas de notificaciones">
              <button type="button" className="btn btn-quiet" disabled={pagina <= 1} onClick={() => setPagina((p) => p - 1)}>
                Anterior
              </button>
              <span>
                Página {pagina} de {lista.totalPages}
              </span>
              <button
                type="button"
                className="btn btn-quiet"
                disabled={pagina >= lista.totalPages}
                onClick={() => setPagina((p) => p + 1)}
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
