"use client";

import { useEffect, useState, type ReactNode } from "react";
import { BackLink } from "@/components/back-link";
import { Marca } from "@/components/marca";
import { useAuth } from "@/features/auth/auth-provider";
import { SessionBar } from "@/features/auth/session-bar";
import { useMe } from "@/features/auth/use-me";
import { PestanasDeSeccion } from "@/features/panel/pestanas-de-seccion";
import type { RutaDePestana } from "@/features/panel/secciones";
import { ApiError } from "@/lib/api/client";
import { PERMISOS_CONTROL } from "./api";

/*
 * Lo que comparten las tres pantallas del control del taller: el tablero (/control), el uso de repuestos (/control/uso) y
 * los movimientos de stock (/control/movimientos).
 */

export const PAGE_SIZE = 20;

type ConsultaDeControl<T> = {
  perfil: "cargando" | "permitido" | "sinPermiso";
  datos: T | null;
  error: string | null;
  reintentar: () => void;
};

/**
 * Pide los datos cuando el usuario puede verlos y cada vez que cambia `consultar`, que tiene que ser estable mientras no
 * cambien los filtros (useCallback). Mientras no llega la respuesta de esa consulta, `datos` y `error` son null.
 */
export function useConsultaDeControl<T>(consultar: (token: string) => Promise<T>): ConsultaDeControl<T> {
  const { user } = useAuth();
  const me = useMe();
  const puedeVer = me.kind === "listo" && me.me.permisos.includes(PERMISOS_CONTROL.ver);
  const [intento, setIntento] = useState(0);
  const [resultado, setResultado] = useState<{ de: unknown; intento: number; datos: T | null; error: string | null } | null>(null);

  useEffect(() => {
    if (!user || !puedeVer) return;
    let vigente = true;
    user
      .getIdToken()
      .then((token) => consultar(token))
      .then((datos) => {
        if (vigente) setResultado({ de: consultar, intento, datos, error: null });
      })
      .catch((e: unknown) => {
        if (vigente) setResultado({ de: consultar, intento, datos: null, error: mensajeError(e) });
      });
    return () => {
      vigente = false;
    };
  }, [user, puedeVer, consultar, intento]);

  const actual = resultado?.de === consultar && resultado.intento === intento ? resultado : null;
  return {
    perfil: me.kind === "cargando" ? "cargando" : puedeVer ? "permitido" : "sinPermiso",
    datos: actual?.datos ?? null,
    error: actual?.error ?? null,
    reintentar: () => setIntento((n) => n + 1),
  };
}

/** Barra, pestañas y título de una pantalla del control; el contenido solo aparece si el usuario puede verlo. */
export function MarcoControl({
  ruta,
  titulo,
  bajada,
  consulta: { perfil, error, reintentar },
  children,
}: {
  ruta: RutaDePestana;
  titulo: string;
  bajada: string;
  consulta: ConsultaDeControl<unknown>;
  children: ReactNode;
}) {
  return (
    <main className="shell shell-wide">
      <header className="panel-head">
        <Marca />
        <SessionBar />
      </header>

      <BackLink href="/panel">Volver al panel</BackLink>
      <PestanasDeSeccion ruta={ruta} />
      <h1 className="page-title">{titulo}</h1>

      {perfil === "cargando" && <p className="muted">Cargando…</p>}
      {perfil === "sinPermiso" && (
        <p className="form-error" role="alert">No tenés permiso para ver el control del taller.</p>
      )}
      {perfil === "permitido" && (
        <>
          <p className="hero-lead">{bajada}</p>
          {error && (
            <div className="form-error" role="alert">
              <p>{error}</p>
              <button type="button" className="btn btn-quiet" onClick={reintentar}>Reintentar</button>
            </div>
          )}
          {children}
        </>
      )}
    </main>
  );
}

export function Paginacion({ page, totalPages, onChange }: { page: number; totalPages: number; onChange: (p: number) => void }) {
  if (totalPages <= 1) return null;
  return (
    <nav className="pager" aria-label="Paginación">
      <button type="button" className="btn btn-quiet" onClick={() => onChange(page - 1)} disabled={page <= 1}>
        Anterior
      </button>
      <span className="control-num">Página {page} de {totalPages}</span>
      <button type="button" className="btn btn-quiet" onClick={() => onChange(page + 1)} disabled={page >= totalPages}>
        Siguiente
      </button>
    </nav>
  );
}

export function SkeletonFilas() {
  return (
    <ul className="orden-lista control-lista" aria-hidden="true">
      {[0, 1, 2, 3, 4].map((i) => (
        <li key={i} className="orden-row control-fila control-skeleton">
          <div className="control-skel-line" />
          <div className="control-skel-line control-skel-line-lg" />
          <div className="control-skel-line" />
        </li>
      ))}
    </ul>
  );
}

function mensajeError(e: unknown) {
  if (e instanceof ApiError) return e.message;
  if (e instanceof Error) return e.message;
  return "No se pudo cargar el control del taller.";
}
