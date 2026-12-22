"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { useAuth } from "@/features/auth/auth-provider";
import { ApiError } from "@/lib/api/client";
import { obtenerPendientes, type Pendientes } from "./pendientes";

type Estado =
  | { kind: "cargando" }
  | ({ kind: "listo" } & Pendientes)
  | { kind: "error" }
  /** El servidor todavía no tiene esta consulta. */
  | { kind: "noDisponible" };

/**
 * "Para hacer hoy": lo que está esperando y el usuario puede resolver; cada renglón abre su pantalla ya filtrada. Se
 * vuelve a consultar al volver al panel (Next conserva la pantalla y repite el efecto) y al volver a la aplicación. Si
 * falla, el resto del panel no se entera.
 */
export function ParaHacerHoy() {
  const { user } = useAuth();
  const [estado, setEstado] = useState<Estado>({ kind: "cargando" });
  const [intento, setIntento] = useState(0);

  useEffect(() => {
    if (!user) return;
    let vigente: AbortController | null = null;

    function consultar() {
      vigente?.abort();
      const control = new AbortController();
      vigente = control;
      user!
        .getIdToken()
        .then((token) => obtenerPendientes(token, control.signal))
        .then((pendientes) => {
          if (!control.signal.aborted) setEstado({ kind: "listo", ...pendientes });
        })
        .catch((error: unknown) => {
          if (control.signal.aborted) return;
          setEstado({ kind: error instanceof ApiError && error.status === 404 ? "noDisponible" : "error" });
        });
    }

    function alVolver() {
      if (document.visibilityState === "visible") consultar();
    }

    consultar();
    document.addEventListener("visibilitychange", alVolver);
    return () => {
      vigente?.abort();
      document.removeEventListener("visibilitychange", alVolver);
    };
  }, [user, intento]);

  function reintentar() {
    setEstado({ kind: "cargando" });
    setIntento((n) => n + 1);
  }

  if (estado.kind === "noDisponible") return null;
  if (estado.kind === "listo" && estado.renglones.length === 0 && estado.hayDesconocidos) return null;

  return (
    <section className="hoy" aria-labelledby="hoy-titulo">
      <h2 id="hoy-titulo" className="hoy-titulo">
        Para hacer hoy
      </h2>

      {estado.kind === "cargando" && (
        <p className="hoy-aviso" role="status">
          Buscando lo pendiente…
        </p>
      )}

      {estado.kind === "error" && (
        <div className="hoy-aviso">
          <p role="alert">No pudimos ver qué hay pendiente.</p>
          <button type="button" className="btn btn-quiet" onClick={reintentar}>
            Reintentar
          </button>
        </div>
      )}

      {estado.kind === "listo" && estado.renglones.length === 0 && (
        <p className="hoy-aviso" data-al-dia>
          Todo al día.
        </p>
      )}

      {estado.kind === "listo" && estado.renglones.length > 0 && (
        <ul className="hoy-lista">
          {estado.renglones.map((r) => (
            <li key={r.codigo}>
              <Link href={r.href} className="hoy-renglon">
                {r.cantidad === null ? (
                  <span className="hoy-luz" aria-hidden="true" />
                ) : (
                  <>
                    <span className="hoy-cantidad">{r.cantidad.toLocaleString("es-AR")}</span>{" "}
                  </>
                )}
                <span>{r.texto}</span>
                <svg aria-hidden="true" viewBox="0 0 20 20" width="16" height="16" fill="none">
                  <path d="M7.5 4.5 13 10l-5.5 5.5" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" />
                </svg>
              </Link>
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}
