"use client";

import { useEffect, useState } from "react";
import { BackLink } from "@/components/back-link";
import { useAuth } from "@/features/auth/auth-provider";
import { SessionBar } from "@/features/auth/session-bar";
import { useMe, type UsuarioActual } from "@/features/auth/use-me";
import type { Pagina } from "@/features/clientes/api";
import { ApiError } from "@/lib/api/client";
import { useAlSalir } from "@/lib/pantalla-conservada";
import { listarRoles, listarUsuarios, puedeCambiarA, rolesQuePuedeDar, type Rol, type Usuario } from "./api";
import { FilaUsuario } from "./fila-usuario";
import { RegistrarUsuarioForm } from "./registrar-usuario-form";
import { Marca } from "@/components/marca";
import { PestanasDeSeccion } from "@/features/panel/pestanas-de-seccion";

type Resultado =
  | { clave: string; kind: "listo"; pagina: Pagina<Usuario> }
  | { clave: string; kind: "sinPermiso" }
  | { clave: string; kind: "error" };

function esUsuarioActual(usuario: Usuario, me: UsuarioActual | null): boolean {
  if (!me) return false;
  if (me.usuarioId) return me.usuarioId === usuario.id;
  return !!me.email && me.email.toLowerCase() === usuario.email.toLowerCase();
}

export function UsuariosPage() {
  const { user } = useAuth();
  const estadoMe = useMe();
  const me = estadoMe.kind === "listo" ? estadoMe.me : null;
  const puedeVer = !!me?.permisos.includes("usuarios.ver");
  const puedeGestionar = !!me?.permisos.includes("usuarios.gestionar");

  const [page, setPage] = useState(1);
  const [recarga, setRecarga] = useState(0);
  const [resultado, setResultado] = useState<Resultado | null>(null);
  const [roles, setRoles] = useState<Rol[]>([]);
  const [errorRoles, setErrorRoles] = useState<string | null>(null);
  const [aviso, setAviso] = useState<string | null>(null);
  useAlSalir(() => setAviso(null));

  const clave = `${page}|${recarga}`;
  const cargando = resultado?.clave !== clave;

  useEffect(() => {
    if (!user || !puedeVer) return;
    const controller = new AbortController();

    user
      .getIdToken()
      .then((token) => listarUsuarios(token, page, controller.signal))
      .then((pagina) => setResultado({ clave, kind: "listo", pagina }))
      .catch((error: unknown) => {
        if (controller.signal.aborted) return;
        setResultado({ clave, kind: error instanceof ApiError && error.status === 403 ? "sinPermiso" : "error" });
      });

    return () => controller.abort();
  }, [user, puedeVer, page, clave]);

  useEffect(() => {
    if (!user || !puedeGestionar) return;
    const controller = new AbortController();

    user
      .getIdToken()
      .then((token) => listarRoles(token, controller.signal))
      .then((lista) => {
        setRoles(lista);
        setErrorRoles(null);
      })
      .catch(() => {
        if (controller.signal.aborted) return;
        setErrorRoles("No se pudieron cargar los roles. Recargá la página para intentar de nuevo.");
      });

    return () => controller.abort();
  }, [user, puedeGestionar]);

  function alCrear(usuario: Usuario) {
    setAviso(`Listo. ${usuario.nombre} ya puede ingresar con ${usuario.email}.`);
    setRecarga((n) => n + 1);
  }

  function alActualizar(usuario: Usuario) {
    setResultado((r) =>
      r?.kind === "listo"
        ? { ...r, pagina: { ...r.pagina, items: r.pagina.items.map((u) => (u.id === usuario.id ? usuario : u)) } }
        : r,
    );
  }

  function alEliminar(usuario: Usuario) {
    setAviso(`Listo. Se eliminó el acceso de ${usuario.email}.`);
    setResultado((r) =>
      r?.kind === "listo"
        ? {
            ...r,
            pagina: {
              ...r.pagina,
              items: r.pagina.items.filter((u) => u.id !== usuario.id),
              totalCount: Math.max(0, r.pagina.totalCount - 1),
            },
          }
        : r,
    );
  }

  const pagina = resultado?.kind === "listo" ? resultado.pagina : null;
  const rolesOfrecidos = me ? rolesQuePuedeDar(roles, me) : [];

  return (
    <main className="shell shell-wide">
      <header className="panel-head">
        <Marca />
        <SessionBar />
      </header>

      <BackLink href="/panel">Volver al panel</BackLink>
      <PestanasDeSeccion ruta="/usuarios" />

      {estadoMe.kind === "cargando" && (
        <p className="gate-message" role="status">
          Cargando usuarios…
        </p>
      )}
      {estadoMe.kind === "error" && (
        <p className="form-error" role="alert">
          No se pudo verificar tu rol. Fijate si hay internet y si la compu del local está prendida, y probá de nuevo.
        </p>
      )}
      {me && !puedeVer && (
        <p className="form-error" role="alert">
          Tu rol no permite ver los usuarios.
        </p>
      )}

      {puedeVer && (
        <>
          <h1 className="page-title">Usuarios</h1>
          <p className="hero-lead">Registrá al personal del local y elegí qué puede hacer cada uno.</p>

          {puedeGestionar && (
            <>
              <RegistrarUsuarioForm
                roles={rolesOfrecidos}
                errorRoles={errorRoles}
                onCreado={alCrear}
              />
              {aviso && (
                <p className="identity" data-state="ok" role="status">
                  {aviso}
                </p>
              )}
              <p className="usuarios-ayuda">
                La persona tiene que ingresar con ese mismo email (con Google o con email y contraseña). Si usa
                contraseña, primero tiene que verificar su email.
              </p>
            </>
          )}

          {resultado?.kind === "sinPermiso" && (
            <p className="form-error" role="alert">
              Tu rol no permite ver los usuarios.
            </p>
          )}
          {resultado?.kind === "error" && (
            <p className="form-error" role="alert">
              No se pudo cargar la lista. Fijate si hay internet y si la compu del local está prendida, y probá de nuevo.
            </p>
          )}

          {pagina && (
            <>
              <p className="list-count" role="status">
                {pagina.totalCount === 0
                  ? "Todavía no hay usuarios registrados."
                  : `${pagina.totalCount} ${pagina.totalCount === 1 ? "usuario" : "usuarios"}`}
              </p>

              <ul className="client-list" aria-busy={cargando}>
                {pagina.items.map((u) => (
                  <FilaUsuario
                    key={u.id}
                    usuario={u}
                    roles={rolesOfrecidos}
                    puedeGestionar={puedeGestionar && me !== null && puedeCambiarA(u, me, esUsuarioActual(u, me))}
                    esVos={esUsuarioActual(u, me)}
                    onActualizado={alActualizar}
                    onEliminado={alEliminar}
                  />
                ))}
              </ul>

              {pagina.totalPages > 1 && (
                <nav className="pager" aria-label="Páginas de usuarios">
                  <button
                    type="button"
                    className="btn btn-quiet"
                    disabled={pagina.page <= 1 || cargando}
                    onClick={() => setPage((p) => p - 1)}
                  >
                    Anterior
                  </button>
                  <span>
                    Página {pagina.page} de {pagina.totalPages}
                  </span>
                  <button
                    type="button"
                    className="btn btn-quiet"
                    disabled={pagina.page >= pagina.totalPages || cargando}
                    onClick={() => setPage((p) => p + 1)}
                  >
                    Siguiente
                  </button>
                </nav>
              )}
            </>
          )}

          {!resultado && (
            <p className="gate-message" role="status">
              Cargando usuarios…
            </p>
          )}
        </>
      )}
    </main>
  );
}
