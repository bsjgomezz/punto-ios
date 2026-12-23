"use client";

import { useCallback, useEffect, useState } from "react";
import { BackLink } from "@/components/back-link";
import { useAuth } from "@/features/auth/auth-provider";
import { esAdministrador } from "@/features/auth/permisos";
import { SessionBar } from "@/features/auth/session-bar";
import { useMe } from "@/features/auth/use-me";
import { ApiError } from "@/lib/api/client";
import { useAlSalir } from "@/lib/pantalla-conservada";
import {
  eliminarRol,
  listarCatalogoPermisos,
  listarRolesGestion,
  mensajeDeErrorDeRoles,
  type GrupoPermisos,
  type RolGestion,
} from "./api";
import { DialogoRoles } from "./dialogo-roles";
import { EditorRol } from "./editor-rol";
import { Marca } from "@/components/marca";
import { PestanasDeSeccion } from "@/features/panel/pestanas-de-seccion";
import { tituloSinConexion, usePuedeGuardar } from "@/features/pwa/use-puede-guardar";

type Editor = { clave: number; id: string | null };
type Confirmacion =
  | { kind: "salir"; accion: () => void }
  | { kind: "eliminar"; rol: RolGestion };

/** Pantalla de roles y permisos: solo lectura con `roles.ver`, edición con `roles.gestionar`. */
export function RolesPage() {
  const { user } = useAuth();
  const puedeGuardar = usePuedeGuardar();
  const estadoMe = useMe();
  const me = estadoMe.kind === "listo" ? estadoMe.me : null;
  const puedeVer = !!me?.permisos.includes("roles.ver");
  const puedeGestionar = !!me?.permisos.includes("roles.gestionar");

  const [roles, setRoles] = useState<RolGestion[] | null>(null);
  const [grupos, setGrupos] = useState<GrupoPermisos[]>([]);
  const [cargando, setCargando] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [aviso, setAviso] = useState<string | null>(null);
  useAlSalir(() => setAviso(null));
  const [editor, setEditor] = useState<Editor | null>(null);
  const [hayCambios, setHayCambios] = useState(false);
  const [confirmacion, setConfirmacion] = useState<Confirmacion | null>(null);

  const cargarDatos = useCallback(
    async (signal?: AbortSignal) => {
      if (!user) return null;
      const token = await user.getIdToken();
      const [lista, catalogo] = await Promise.all([
        listarRolesGestion(token, signal),
        listarCatalogoPermisos(token, signal),
      ]);
      setRoles(lista);
      setGrupos(catalogo);
      return lista;
    },
    [user],
  );

  useEffect(() => {
    if (!user || !puedeVer) return;
    let vivo = true;
    const controller = new AbortController();
    void Promise.resolve()
      .then(() => {
        setCargando(true);
        setError(null);
        return cargarDatos(controller.signal);
      })
      .then(() => {
        if (vivo) setCargando(false);
      })
      .catch((fallo: unknown) => {
        if (!vivo || controller.signal.aborted) return;
        setCargando(false);
        setError(
          fallo instanceof ApiError && fallo.status === 403
            ? "Tu rol no permite ver los roles y permisos."
            : "No se pudieron cargar los roles. Fijate si hay internet y si la compu del local está prendida, y probá de nuevo.",
        );
      });
    return () => {
      vivo = false;
      controller.abort();
    };
  }, [user, puedeVer, cargarDatos]);

  const refrescar = useCallback(
    async (mostrarError: boolean) => {
      setCargando(true);
      try {
        await cargarDatos();
        return true;
      } catch (fallo: unknown) {
        if (mostrarError) setError(mensajeDeErrorDeRoles(fallo));
        return false;
      } finally {
        setCargando(false);
      }
    },
    [cargarDatos],
  );

  const onCambios = useCallback((cambio: boolean) => setHayCambios(cambio), []);

  function abrirEditor(id: string | null) {
    setError(null);
    setEditor((actual) => ({ clave: (actual?.clave ?? 0) + 1, id }));
  }

  /** Si el editor tiene cambios, pide confirmación antes de descartarlos. */
  function intentar(accion: () => void) {
    if (hayCambios) {
      setConfirmacion({ kind: "salir", accion });
      return;
    }
    accion();
  }

  function descartarEditor() {
    setHayCambios(false);
    setEditor(null);
  }

  function confirmarSalida() {
    if (confirmacion?.kind !== "salir") return;
    const accion = confirmacion.accion;
    setConfirmacion(null);
    descartarEditor();
    accion();
  }

  function alGuardar(rol: RolGestion) {
    setAviso(`Listo. Se guardó el rol ${rol.nombre}.`);
    descartarEditor();
    void refrescar(true);
  }

  async function recargarTrasConflicto() {
    const id = editor?.id;
    if (!id) return;
    setCargando(true);
    try {
      const lista = await cargarDatos();
      if (lista?.some((rol) => rol.id === id)) {
        setHayCambios(false);
        abrirEditor(id);
      } else {
        descartarEditor();
        setAviso("Ese rol ya no existe. Se cerró el editor.");
      }
    } catch (fallo: unknown) {
      setError(mensajeDeErrorDeRoles(fallo));
    } finally {
      setCargando(false);
    }
  }

  function pedirEliminar(rol: RolGestion) {
    intentar(() => setConfirmacion({ kind: "eliminar", rol }));
  }

  async function confirmarEliminar() {
    if (confirmacion?.kind !== "eliminar" || !user) return;
    const rol = confirmacion.rol;
    setConfirmacion(null);
    setCargando(true);
    try {
      const token = await user.getIdToken();
      await eliminarRol(token, rol.id);
      setAviso(`Listo. Se eliminó el rol ${rol.nombre}.`);
      setError(null);
      if (editor?.id === rol.id) descartarEditor();
      await refrescar(true);
    } catch (fallo: unknown) {
      const mensaje = mensajeDeErrorDeRoles(fallo);
      await refrescar(false);
      setError(mensaje);
    } finally {
      setCargando(false);
    }
  }

  const rolEditado = editor?.id ? (roles ?? []).find((rol) => rol.id === editor.id) ?? null : null;
  const rolesCargados = roles !== null;

  return (
    <main className="shell shell-wide">
      <header className="panel-head">
        <Marca />
        <SessionBar />
      </header>

      <BackLink href="/panel">Volver al panel</BackLink>
      <PestanasDeSeccion ruta="/roles" />

      {estadoMe.kind === "cargando" && (
        <p className="gate-message" role="status">
          Cargando roles…
        </p>
      )}
      {estadoMe.kind === "error" && (
        <p className="form-error" role="alert">
          No se pudo verificar tu rol. Fijate si hay internet y si la compu del local está prendida, y probá de nuevo.
        </p>
      )}
      {me && !puedeVer && (
        <p className="form-error" role="alert">
          Tu rol no permite ver los roles y permisos.
        </p>
      )}

      {puedeVer && (
        <>
          <div className="section-head">
            <div>
              <h1 className="page-title">Roles y permisos</h1>
              <p className="hero-lead">Definí quién puede hacer qué en el local.</p>
            </div>
            {puedeGestionar && (
              <button type="button" className="btn" onClick={() => intentar(() => abrirEditor(null))}>
                Crear rol
              </button>
            )}
          </div>

          {!puedeGestionar && (
            <p className="usuarios-ayuda">Estás viendo los roles. Para cambiarlos necesitás permisos de gestión.</p>
          )}
          {aviso && (
            <p className="identity" data-state="ok" role="status">
              {aviso}
            </p>
          )}
          {error && (
            <p className="form-error" role="alert">
              {error}
            </p>
          )}

          {!rolesCargados && !error && (
            <p className="gate-message" role="status">
              Cargando roles…
            </p>
          )}

          {rolesCargados && (
            <>
              <p className="list-count" role="status">
                {roles?.length === 0
                  ? "Todavía no hay roles."
                  : `${roles?.length} ${roles?.length === 1 ? "rol" : "roles"}`}
              </p>
              <ul className="client-list roles-lista" aria-busy={cargando}>
                {roles?.map((rol) => {
                  const noEliminable =
                    rol.esDeSistema || rol.esAdministrador || rol.cantidadUsuarios > 0;
                  const motivoId = `rol-${rol.id}-motivo`;
                  return (
                    <li className="client-row rol-fila" key={rol.id}>
                      <div className="rol-encabezado">
                        {puedeGestionar ? (
                          <button
                            type="button"
                            className="link-button client-name"
                            onClick={() => intentar(() => abrirEditor(rol.id))}
                          >
                            {rol.nombre}
                          </button>
                        ) : (
                          <span className="client-name">{rol.nombre}</span>
                        )}
                        {rol.esDeSistema && <span className="rol-insignia">Del sistema</span>}
                        {rol.esAdministrador && <span className="rol-insignia">Administrador</span>}
                      </div>
                      <span className="rol-personas">
                        {rol.cantidadUsuarios === 0
                          ? "Nadie lo tiene asignado"
                          : `${rol.cantidadUsuarios} ${
                              rol.cantidadUsuarios === 1 ? "persona lo tiene" : "personas lo tienen"
                            }`}
                      </span>
                      <span className="client-meta">{rol.descripcion || "Sin descripción"}</span>
                      {puedeGestionar && (
                        <div className="rol-acciones">
                          <button type="button" className="btn btn-quiet" onClick={() => intentar(() => abrirEditor(rol.id))}>
                            Editar
                          </button>
                          <button
                            type="button"
                            className="btn btn-quiet"
                            disabled={noEliminable}
                            aria-describedby={noEliminable ? motivoId : undefined}
                            onClick={() => pedirEliminar(rol)}
                          >
                            Eliminar rol
                          </button>
                          {noEliminable && (
                            <span className="rol-ayuda" id={motivoId}>
                              {rol.esAdministrador
                                ? "No se puede eliminar: es el rol Administrador."
                                : rol.esDeSistema
                                  ? "No se puede eliminar: es un rol del sistema."
                                  : `No se puede eliminar: ${rol.cantidadUsuarios} ${
                                      rol.cantidadUsuarios === 1 ? "persona lo tiene" : "personas lo tienen"
                                    } asignado.`}
                            </span>
                          )}
                        </div>
                      )}
                    </li>
                  );
                })}
              </ul>
            </>
          )}

          {editor && puedeGestionar && (
            <EditorRol
              key={editor.clave}
              rol={rolEditado}
              grupos={grupos}
              loTengo={(codigo) => me !== null && (esAdministrador(me) || me.permisos.includes(codigo))}
              onCambios={onCambios}
              onGuardado={alGuardar}
              onDescartar={descartarEditor}
              onConflicto={() => void recargarTrasConflicto()}
            />
          )}

          {confirmacion?.kind === "salir" && (
            <DialogoRoles titulo="Cambios sin guardar" onCerrar={() => setConfirmacion(null)}>
              <p>Tenés cambios sin guardar en este rol. ¿Querés descartarlos?</p>
              <div className="form-actions">
                <button type="button" className="btn" onClick={confirmarSalida}>
                  Descartar cambios
                </button>
                <button type="button" className="btn btn-quiet" onClick={() => setConfirmacion(null)}>
                  Seguir editando
                </button>
              </div>
            </DialogoRoles>
          )}

          {confirmacion?.kind === "eliminar" && (
            <DialogoRoles titulo="Eliminar rol" onCerrar={() => setConfirmacion(null)}>
              <p>
                ¿Eliminar el rol <strong>{confirmacion.rol.nombre}</strong>? Ya no va a estar disponible para asignar.
              </p>
              <div className="form-actions">
                <button
                  type="button"
                  className="btn"
                  disabled={!puedeGuardar}
                  title={tituloSinConexion(puedeGuardar)}
                  onClick={() => void confirmarEliminar()}
                >
                  Eliminar rol
                </button>
                <button type="button" className="btn btn-quiet" onClick={() => setConfirmacion(null)}>
                  Cancelar
                </button>
              </div>
            </DialogoRoles>
          )}
        </>
      )}
    </main>
  );
}
