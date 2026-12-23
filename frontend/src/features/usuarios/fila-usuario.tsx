"use client";

import { useState } from "react";
import { useAuth } from "@/features/auth/auth-provider";
import { ApiError } from "@/lib/api/client";
import {
  actualizarUsuario,
  eliminarUsuario,
  mensajeDeErrorAlEliminar,
  type CambioUsuario,
  type Rol,
  type Usuario,
} from "./api";
import { tituloSinConexion, usePuedeGuardar } from "@/features/pwa/use-puede-guardar";

const formatoFecha = new Intl.DateTimeFormat("es-AR", { dateStyle: "medium", timeStyle: "short" });

type Props = {
  usuario: Usuario;
  /** Los que puede dar quien mira. */
  roles: Rol[];
  /** Puede cambiar a este usuario: nunca a sí mismo, ni a un Administrador si no lo es. */
  puedeGestionar: boolean;
  esVos: boolean;
  onActualizado: (usuario: Usuario) => void;
  onEliminado: (usuario: Usuario) => void;
};

/**
 * Un usuario de la lista, con cambio de rol, activación y eliminación si se lo puede cambiar.
 */
export function FilaUsuario({ usuario, roles, puedeGestionar, esVos, onActualizado, onEliminado }: Props) {
  const { user } = useAuth();
  const puedeGuardar = usePuedeGuardar();
  const sinConexion = tituloSinConexion(puedeGuardar);
  const [guardando, setGuardando] = useState(false);
  const [confirmando, setConfirmando] = useState(false);
  const [confirmandoEliminar, setConfirmandoEliminar] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function guardar(cambio: CambioUsuario) {
    if (!user) return;
    setGuardando(true);
    setError(null);
    try {
      const token = await user.getIdToken();
      onActualizado(await actualizarUsuario(token, usuario.id, cambio));
      setConfirmando(false);
    } catch (e) {
      setError(
        e instanceof ApiError && e.problem?.title
          ? e.problem.title
          : "No se pudo guardar el cambio. Fijate si hay internet y si la compu del local está prendida, y probá de nuevo.",
      );
    } finally {
      setGuardando(false);
    }
  }

  async function eliminar() {
    if (!user) return;
    setGuardando(true);
    setError(null);
    try {
      const token = await user.getIdToken();
      await eliminarUsuario(token, usuario.id);
      onEliminado(usuario);
    } catch (e) {
      setError(mensajeDeErrorAlEliminar(e));
      setConfirmandoEliminar(false);
    } finally {
      setGuardando(false);
    }
  }

  // Si el rol actual no vino en la lista de roles, se agrega para que el select lo muestre.
  const opciones: Pick<Rol, "id" | "nombre">[] = roles.some((r) => r.id === usuario.rolId)
    ? roles
    : [{ id: usuario.rolId, nombre: usuario.rol }, ...roles];
  const conControles = puedeGestionar && roles.length > 0;

  return (
    <li className="client-row">
      <span className="client-name">
        {usuario.nombre}
        {esVos && " (vos)"}
      </span>
      <span className="client-phone">{usuario.activo ? "Activo" : "Desactivado"}</span>
      <span className="client-meta">{usuario.email}</span>
      {!usuario.vinculado && <span className="client-meta">Todavía no ingresó</span>}
      {!conControles && <span className="client-meta">Rol: {usuario.rol}</span>}
      <span className="client-meta">
        Último ingreso: {usuario.ultimoIngresoEn ? formatoFecha.format(new Date(usuario.ultimoIngresoEn)) : "Nunca"}
      </span>

      {conControles && !confirmando && !confirmandoEliminar && (
        <div className="usuarios-controles">
          <select
            aria-label={`Rol de ${usuario.nombre}`}
            value={usuario.rolId}
            disabled={guardando || !puedeGuardar}
            title={sinConexion}
            onChange={(e) => {
              if (e.target.value !== usuario.rolId) void guardar({ rolId: e.target.value });
            }}
          >
            {opciones.map((r) => (
              <option key={r.id} value={r.id}>
                {r.nombre}
              </option>
            ))}
          </select>
          {usuario.activo ? (
            <button
              type="button"
              className="btn btn-quiet"
              disabled={guardando}
              onClick={() => {
                setError(null);
                setConfirmando(true);
              }}
            >
              Desactivar
            </button>
          ) : (
            <button
              type="button"
              className="btn btn-quiet"
              disabled={guardando || !puedeGuardar}
              title={sinConexion}
              onClick={() => void guardar({ activo: true })}
            >
              Activar
            </button>
          )}
          <button
            type="button"
            className="btn btn-quiet"
            disabled={guardando}
            onClick={() => {
              setError(null);
              setConfirmandoEliminar(true);
            }}
          >
            Eliminar
          </button>
        </div>
      )}

      {conControles && confirmando && (
        <div className="usuarios-controles">
          <p>¿Desactivar a {usuario.nombre}? No va a poder ingresar hasta que lo actives de nuevo.</p>
          <div className="form-actions">
            <button
              type="button"
              className="btn"
              disabled={guardando || !puedeGuardar}
              title={sinConexion}
              onClick={() => void guardar({ activo: false })}
            >
              Sí, desactivar
            </button>
            <button type="button" className="btn btn-quiet" disabled={guardando} onClick={() => setConfirmando(false)}>
              Volver
            </button>
          </div>
        </div>
      )}

      {conControles && confirmandoEliminar && (
        <div className="usuarios-controles">
          <p>
            ¿Eliminar a {usuario.email}? Se borra su acceso. Si vuelve a necesitarlo, hay que registrarlo de nuevo.
          </p>
          <div className="form-actions">
            <button type="button" className="btn" disabled={guardando || !puedeGuardar} title={sinConexion} onClick={() => void eliminar()}>
              Sí, eliminar
            </button>
            <button
              type="button"
              className="btn btn-quiet"
              disabled={guardando}
              onClick={() => setConfirmandoEliminar(false)}
            >
              Cancelar
            </button>
          </div>
        </div>
      )}

      {error && (
        <p className="form-error usuarios-error" role="alert">
          {error}
        </p>
      )}
    </li>
  );
}
