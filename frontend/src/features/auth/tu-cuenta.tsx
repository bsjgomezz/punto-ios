"use client";

import { useAuth } from "./auth-provider";
import { nombreDePermiso } from "./permisos";
import { useMe } from "./use-me";

/**
 * Tarjeta "Tu cuenta" del panel: con qué cuenta se ingresó (nombre que le dio el administrador, email y rol) y qué
 * puede hacer, plegado: es para consultar cada tanto. Si la cuenta no está habilitada (403) muestra solo el email de la sesión.
 */
export function TuCuenta() {
  const { user } = useAuth();
  const me = useMe();
  const emailDeSesion = user?.email ?? null;

  return (
    <aside className="tu-cuenta" aria-labelledby="tu-cuenta-titulo">
      <h2 id="tu-cuenta-titulo">Tu cuenta</h2>
      {me.kind === "cargando" && (
        <p className="list-count" role="status">
          Cargando tu cuenta…
        </p>
      )}

      {me.kind === "listo" && (
        <dl>
          <div>
            <dt>Nombre</dt>
            <dd>{me.me.nombre ?? "—"}</dd>
          </div>
          <div>
            <dt>Email</dt>
            <dd>{me.me.email ?? emailDeSesion ?? "—"}</dd>
          </div>
          <div>
            <dt>Rol</dt>
            <dd>{me.me.rol ?? "—"}</dd>
          </div>
          <div>
            <dt>Permisos</dt>
            <dd>
              {me.me.permisos.length === 0 ? (
                "Sin permisos"
              ) : (
                <details>
                  <summary>{me.me.permisos.length === 1 ? "Ver 1 permiso" : `Ver ${me.me.permisos.length} permisos`}</summary>
                  <ul aria-label="Permisos">
                    {me.me.permisos.map((codigo) => (
                      <li key={codigo}>{nombreDePermiso(codigo)}</li>
                    ))}
                  </ul>
                </details>
              )}
            </dd>
          </div>
        </dl>
      )}

      {me.kind === "error" && (
        <>
          <dl>
            <div>
              <dt>Email</dt>
              <dd>{emailDeSesion ?? "—"}</dd>
            </div>
          </dl>
          <p className="tu-cuenta-aviso">{me.status === 403 ? "Cuenta no habilitada" : "No se pudo consultar tu cuenta."}</p>
        </>
      )}
    </aside>
  );
}
