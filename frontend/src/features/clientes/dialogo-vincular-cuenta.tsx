"use client";

import { useEffect, useRef, useState, type FormEvent, useLayoutEffect } from "react";
import { useAuth } from "@/features/auth/auth-provider";
import { ApiError } from "@/lib/api/client";
import { buscarClientes, vincularCuentaWeb, type Cliente, type CuentaWeb } from "./api";
import { tituloSinConexion, usePuedeGuardar } from "@/features/pwa/use-puede-guardar";

type Props = {
  cuenta: CuentaWeb;
  onVinculada: (ficha: Cliente) => void;
  onCerrar: () => void;
};

type Busqueda =
  | { kind: "listo"; fichas: Cliente[] }
  | { kind: "error" };

const FOCUSABLES =
  'button:not([disabled]), a[href], input:not([disabled]), select:not([disabled]), [tabindex]:not([tabindex="-1"])';

/**
 * "Vincular con una ficha": busca la ficha del cliente (misma búsqueda que Clientes) y, tras confirmar, la une con la
 * cuenta web. Mismo patrón accesible que los otros diálogos: el foco entra, Tab no sale y Escape cierra.
 */
export function DialogoVincularCuenta({ cuenta, onVinculada, onCerrar }: Props) {
  const { user } = useAuth();
  const puedeGuardar = usePuedeGuardar();
  const dialogo = useRef<HTMLDivElement>(null);
  const onCerrarRef = useRef(onCerrar);
  const ocupadoRef = useRef(false);

  const [texto, setTexto] = useState("");
  const [consulta, setConsulta] = useState<string | null>(null);
  const [busqueda, setBusqueda] = useState<{ q: string; resultado: Busqueda } | null>(null);
  const [elegida, setElegida] = useState<Cliente | null>(null);
  const [enviando, setEnviando] = useState(false);
  const [error, setError] = useState<string | null>(null);

  // Layout: las refs quedan al día en el mismo commit, antes de que llegue un Escape.
  useLayoutEffect(() => {
    onCerrarRef.current = onCerrar;
    ocupadoRef.current = enviando;
  }, [onCerrar, enviando]);

  useEffect(() => {
    function alTeclear(event: KeyboardEvent) {
      if (event.key === "Escape") {
        event.preventDefault();
        if (!ocupadoRef.current) onCerrarRef.current();
        return;
      }
      if (event.key !== "Tab" || !dialogo.current) return;
      const focusables = Array.from(dialogo.current.querySelectorAll<HTMLElement>(FOCUSABLES));
      if (focusables.length === 0) {
        event.preventDefault();
        dialogo.current.focus();
        return;
      }
      const primero = focusables[0];
      const ultimo = focusables[focusables.length - 1];
      const activo = document.activeElement;
      if (!dialogo.current.contains(activo)) {
        event.preventDefault();
        primero.focus();
      } else if (event.shiftKey && activo === primero) {
        event.preventDefault();
        ultimo.focus();
      } else if (!event.shiftKey && activo === ultimo) {
        event.preventDefault();
        primero.focus();
      }
    }
    document.addEventListener("keydown", alTeclear);
    return () => document.removeEventListener("keydown", alTeclear);
  }, []);

  // Al abrir y al pasar a la confirmación (o volver de ella), el foco entra en el primer control.
  useEffect(() => {
    dialogo.current?.querySelector<HTMLElement>("input, button:not([disabled])")?.focus();
  }, [elegida]);

  useEffect(() => {
    if (!user || consulta === null) return;
    const controller = new AbortController();
    user
      .getIdToken()
      .then((token) => buscarClientes(token, { q: consulta, page: 1 }, controller.signal))
      .then((pagina) => setBusqueda({ q: consulta, resultado: { kind: "listo", fichas: pagina.items } }))
      .catch(() => {
        if (!controller.signal.aborted) setBusqueda({ q: consulta, resultado: { kind: "error" } });
      });
    return () => controller.abort();
  }, [user, consulta]);

  function buscar(evento: FormEvent) {
    evento.preventDefault();
    evento.stopPropagation();
    setConsulta(texto.trim());
  }

  async function confirmar() {
    if (!user || !elegida) return;
    setEnviando(true);
    setError(null);
    try {
      const token = await user.getIdToken();
      await vincularCuentaWeb(token, elegida.id, cuenta.id);
      onVinculada(elegida);
    } catch (e) {
      setError(
        e instanceof ApiError && e.status === 403
          ? "Tu rol no permite unir cuentas web con fichas."
          : e instanceof ApiError && e.problem?.title
            ? e.problem.title
            : "No se pudo unir la cuenta con la ficha. Verificá la conexión e intentá de nuevo.",
      );
      setEnviando(false);
    }
  }

  const cargando = consulta !== null && busqueda?.q !== consulta;
  const resultado = busqueda?.resultado ?? null;

  return (
    <div
      ref={dialogo}
      className="dup-warning portal-dialogo"
      role="dialog"
      aria-modal="true"
      aria-label="Vincular con una ficha"
      tabIndex={-1}
    >
      <h3>Vincular con una ficha</h3>

      {elegida ? (
        <>
          <p>
            ¿Unir la cuenta {cuenta.email} con la ficha de {elegida.apellido}, {elegida.nombre}? Va a poder ver sus
            reparaciones desde su cuenta.
          </p>
          {error && (
            <p className="form-error" role="alert">
              {error}
            </p>
          )}
          <div className="form-actions">
            <button
              type="button"
              className="btn"
              disabled={enviando || !puedeGuardar}
              title={tituloSinConexion(puedeGuardar)}
              onClick={() => void confirmar()}
            >
              {enviando ? "Uniendo…" : "Sí, unir"}
            </button>
            <button
              type="button"
              className="btn btn-quiet"
              disabled={enviando}
              onClick={() => {
                setError(null);
                setElegida(null);
              }}
            >
              Volver
            </button>
          </div>
        </>
      ) : (
        <>
          <p>
            Cuenta web: <strong>{cuenta.email}</strong>
          </p>
          <form className="search" role="search" onSubmit={buscar}>
            <label htmlFor="vincular-busqueda" className="sr-only">
              Buscar ficha
            </label>
            <input
              id="vincular-busqueda"
              type="search"
              value={texto}
              onChange={(e) => setTexto(e.target.value)}
              placeholder="Nombre, apellido, email o teléfono"
            />
            <button type="submit" className="btn btn-quiet">
              Buscar
            </button>
          </form>

          {cargando && (
            <p className="list-count" role="status">
              Buscando fichas…
            </p>
          )}
          {!cargando && resultado?.kind === "error" && (
            <p className="form-error" role="alert">
              No se pudieron buscar las fichas. Intentá de nuevo.
            </p>
          )}
          {!cargando && resultado?.kind === "listo" && resultado.fichas.length === 0 && (
            <p className="list-count" role="status">
              Ninguna ficha coincide con la búsqueda.
            </p>
          )}
          {!cargando && resultado?.kind === "listo" && resultado.fichas.length > 0 && (
            <ul className="client-list" aria-label="Fichas encontradas">
              {resultado.fichas.map((f) => (
                <li key={f.id} className="client-row">
                  <span className="client-name">
                    {f.apellido}, {f.nombre}
                  </span>
                  <span className="client-phone">{f.telefono}</span>
                  {f.email && <span className="client-meta">{f.email}</span>}
                  {f.cuentaWeb ? (
                    <span className="client-meta">Ya está unida a la cuenta web {f.cuentaWeb.email}.</span>
                  ) : (
                    <div className="usuarios-controles">
                      <button type="button" className="btn btn-quiet" onClick={() => setElegida(f)}>
                        Elegir esta ficha
                      </button>
                    </div>
                  )}
                </li>
              ))}
            </ul>
          )}

          <div className="form-actions">
            <button type="button" className="btn btn-quiet" onClick={onCerrar}>
              Cancelar
            </button>
          </div>
        </>
      )}
    </div>
  );
}
