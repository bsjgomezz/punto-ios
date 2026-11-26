"use client";

import Link from "next/link";
import { useEffect, useId, useRef, useState } from "react";
import { useAuth } from "@/features/auth/auth-provider";
import { listarNotificaciones, marcarTodasLeidas, TAMANO_BANDEJA, type Notificacion } from "./api";
import { ItemNotificacion } from "./item-notificacion";
import { fijarCantidadNoLeidas, marcarLeidaEnSegundoPlano, useContadorNotificaciones } from "./use-contador-notificaciones";

/** `carga` identifica a qué apertura (o reintento) corresponde la respuesta: si no coincide, está cargando. */
type EstadoBandeja = { carga: number; kind: "listo"; items: Notificacion[] } | { carga: number; kind: "error" };

const textoInsignia = (cantidad: number) => (cantidad > 9 ? "9+" : String(cantidad));

const marcarComoLeida = (n: Notificacion, ahora: string): Notificacion => (n.leidaEn === null ? { ...n, leidaEn: ahora } : n);

/** Campanita de la barra de sesión: contador de no leídas y bandeja con las últimas notificaciones. */
export function CampanaNotificaciones() {
  const { user } = useAuth();
  const { cantidad, refrescar } = useContadorNotificaciones();
  const [abierta, setAbierta] = useState(false);
  const [carga, setCarga] = useState(0);
  const [bandeja, setBandeja] = useState<EstadoBandeja | null>(null);
  const contenedorRef = useRef<HTMLDivElement>(null);
  const botonRef = useRef<HTMLButtonElement>(null);
  const idBandeja = useId();
  const idTitulo = useId();

  // Cada apertura recarga la lista. Si el contador sube con la bandeja abierta, la lista no se recarga sola.
  useEffect(() => {
    if (!abierta || !user) return;
    const controller = new AbortController();
    user
      .getIdToken()
      .then((token) => listarNotificaciones(token, { pageSize: TAMANO_BANDEJA }, controller.signal))
      .then((pagina) => {
        if (!controller.signal.aborted) setBandeja({ carga, kind: "listo", items: pagina.items });
      })
      .catch(() => {
        if (!controller.signal.aborted) setBandeja({ carga, kind: "error" });
      });
    return () => controller.abort();
  }, [abierta, carga, user]);

  // Escape (devuelve el foco a la campanita) y clic afuera cierran la bandeja.
  useEffect(() => {
    if (!abierta) return;
    function alTeclear(evento: KeyboardEvent) {
      if (evento.key !== "Escape") return;
      setAbierta(false);
      botonRef.current?.focus();
    }
    function alPresionar(evento: MouseEvent) {
      if (contenedorRef.current && !contenedorRef.current.contains(evento.target as Node)) setAbierta(false);
    }
    document.addEventListener("keydown", alTeclear);
    document.addEventListener("mousedown", alPresionar);
    return () => {
      document.removeEventListener("keydown", alTeclear);
      document.removeEventListener("mousedown", alPresionar);
    };
  }, [abierta]);

  function alternar() {
    if (abierta) {
      setAbierta(false);
      return;
    }
    setCarga((c) => c + 1);
    setAbierta(true);
  }

  /** Optimista: marca leída localmente y en el contador, cierra y deja que el link navegue. */
  function abrir(notificacion: Notificacion) {
    setAbierta(false);
    if (notificacion.leidaEn !== null || !user) return;
    const ahora = new Date().toISOString();
    setBandeja((b) =>
      b?.kind === "listo" ? { ...b, items: b.items.map((n) => (n.id === notificacion.id ? marcarComoLeida(n, ahora) : n)) } : b,
    );
    marcarLeidaEnSegundoPlano(() => user.getIdToken(), notificacion.id);
  }

  async function marcarTodas() {
    if (!user) return;
    const ahora = new Date().toISOString();
    setBandeja((b) => (b?.kind === "listo" ? { ...b, items: b.items.map((n) => marcarComoLeida(n, ahora)) } : b));
    fijarCantidadNoLeidas(0);
    try {
      await marcarTodasLeidas(await user.getIdToken());
    } catch {
      // Si falló, se vuelve a pedir la lista para no mostrar como leídas las que no lo están.
      setCarga((c) => c + 1);
    } finally {
      refrescar();
    }
  }

  const cargando = bandeja === null || bandeja.carga !== carga;

  return (
    <div className="notif" ref={contenedorRef}>
      <button
        ref={botonRef}
        type="button"
        className="notif-boton"
        aria-label={cantidad > 0 ? `Notificaciones: ${cantidad} sin leer` : "Notificaciones"}
        aria-expanded={abierta}
        aria-controls={idBandeja}
        onClick={alternar}
      >
        <svg aria-hidden="true" viewBox="0 0 24 24" width="20" height="20" fill="none">
          <path
            d="M6 9.5a6 6 0 0 1 12 0c0 3.6 1 5.6 1.9 6.7.3.4 0 .8-.4.8H4.5c-.5 0-.7-.4-.4-.8C5 15.1 6 13.1 6 9.5Z"
            stroke="currentColor"
            strokeWidth="1.8"
            strokeLinejoin="round"
          />
          <path d="M10 20a2.2 2.2 0 0 0 4 0" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" />
        </svg>
        {cantidad > 0 && (
          <span className="notif-insignia" aria-hidden="true">
            {textoInsignia(cantidad)}
          </span>
        )}
      </button>

      {abierta && (
        <section id={idBandeja} className="notif-bandeja" aria-labelledby={idTitulo}>
          <div className="notif-cabecera">
            <h2 id={idTitulo} className="notif-bandeja-titulo">
              Notificaciones
            </h2>
            {cantidad > 0 && (
              <button type="button" className="link-button notif-accion" onClick={() => void marcarTodas()}>
                Marcar todas como leídas
              </button>
            )}
          </div>

          {cargando ? (
            <p className="notif-estado" role="status">
              Cargando…
            </p>
          ) : bandeja.kind === "error" ? (
            <div className="notif-estado">
              <p className="form-error" role="alert">
                No se pudieron cargar las notificaciones.
              </p>
              <button type="button" className="btn btn-quiet btn-small" onClick={() => setCarga((c) => c + 1)}>
                Reintentar
              </button>
            </div>
          ) : bandeja.items.length === 0 ? (
            <p className="notif-estado">No tenés notificaciones.</p>
          ) : (
            <ul className="notif-lista">
              {bandeja.items.map((n) => (
                <ItemNotificacion key={n.id} notificacion={n} onAbrir={abrir} />
              ))}
            </ul>
          )}

          <p className="notif-pie">
            <Link href="/notificaciones" onClick={() => setAbierta(false)}>
              Ver todas
            </Link>
          </p>
        </section>
      )}
    </div>
  );
}
