"use client";

import { useEffect, useState, type FormEvent } from "react";
import { useAuth } from "@/features/auth/auth-provider";
import { ApiError } from "@/lib/api/client";
import {
  crearUsuario,
  descartarSolicitud,
  listarSolicitudes,
  type Rol,
  type SolicitudAcceso,
  type Usuario,
} from "./api";

type Props = {
  roles: Rol[];
  /** Mensaje si no se pudieron cargar los roles; null si están bien. */
  errorRoles: string | null;
  onCreado: (usuario: Usuario) => void;
};

/** Texto de cada cuenta pendiente en el desplegable. */
function etiquetaSolicitud(s: SolicitudAcceso): string {
  return `${s.email}${s.nombre ? ` — ${s.nombre}` : ""}${s.emailVerificado ? "" : " (sin verificar)"}`;
}

/**
 * Alta de un usuario del personal: nombre, email y rol. Si hay cuentas pendientes de habilitar (gente que ya
 * inició sesión y no está registrada), se puede elegir una para completar el email y el nombre, o descartarla.
 */
export function RegistrarUsuarioForm({ roles, errorRoles, onCreado }: Props) {
  const { user } = useAuth();
  const [nombre, setNombre] = useState("");
  const [email, setEmail] = useState("");
  const [rolId, setRolId] = useState("");
  const [enviando, setEnviando] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const [solicitudes, setSolicitudes] = useState<SolicitudAcceso[]>([]);
  const [recargaSolicitudes, setRecargaSolicitudes] = useState(0);
  const [solicitudId, setSolicitudId] = useState("");
  const [descartando, setDescartando] = useState(false);
  const [errorSolicitud, setErrorSolicitud] = useState<string | null>(null);

  const rolElegido = roles.find((r) => r.id === rolId) ?? null;
  // Si la elegida ya no está (se registró o se descartó), el desplegable vuelve a "Elegí una cuenta…".
  const solicitudElegida = solicitudes.find((s) => s.id === solicitudId) ?? null;

  useEffect(() => {
    if (!user) return;
    const controller = new AbortController();

    user
      .getIdToken()
      .then((token) => listarSolicitudes(token, controller.signal))
      .then((lista) => setSolicitudes(Array.isArray(lista) ? lista : []))
      .catch(() => {
        // Es una ayuda: si no se pudo cargar, el formulario sigue funcionando sin el desplegable.
        if (controller.signal.aborted) return;
        setSolicitudes([]);
      });

    return () => controller.abort();
  }, [user, recargaSolicitudes]);

  function elegirSolicitud(id: string) {
    setSolicitudId(id);
    setErrorSolicitud(null);
    const elegida = solicitudes.find((s) => s.id === id);
    if (!elegida) return;
    setEmail(elegida.email);
    if (elegida.nombre && !nombre.trim()) setNombre(elegida.nombre);
  }

  async function descartar() {
    if (!user || !solicitudElegida) return;
    const id = solicitudElegida.id;

    setDescartando(true);
    setErrorSolicitud(null);
    try {
      const token = await user.getIdToken();
      await descartarSolicitud(token, id);
      setSolicitudes((lista) => lista.filter((s) => s.id !== id));
      setSolicitudId("");
    } catch (e) {
      if (e instanceof ApiError && e.status === 404) {
        // Ya no estaba pendiente (la descartó o la registró otra persona): se saca de la lista igual.
        setSolicitudes((lista) => lista.filter((s) => s.id !== id));
        setSolicitudId("");
      } else {
        setErrorSolicitud("No se pudo descartar la cuenta. Verificá que el backend esté corriendo e intentá de nuevo.");
      }
    } finally {
      setDescartando(false);
    }
  }

  async function onSubmit(evento: FormEvent) {
    evento.preventDefault();
    if (!user) return;
    const datos = { nombre: nombre.trim(), email: email.trim(), rolId };
    if (!datos.nombre || !datos.email || !datos.rolId) {
      setError("Completá el nombre, el email y el rol.");
      return;
    }

    setEnviando(true);
    setError(null);
    try {
      const token = await user.getIdToken();
      const creado = await crearUsuario(token, datos);
      setNombre("");
      setEmail("");
      setRolId("");
      setSolicitudId("");
      setErrorSolicitud(null);
      setRecargaSolicitudes((n) => n + 1);
      onCreado(creado);
    } catch (e) {
      setError(
        e instanceof ApiError && e.problem?.title
          ? e.problem.title
          : "No se pudo registrar el usuario. Verificá que el backend esté corriendo e intentá de nuevo.",
      );
    } finally {
      setEnviando(false);
    }
  }

  return (
    <form className="client-form" onSubmit={onSubmit} aria-label="Registrar usuario" noValidate>
      <h2 className="client-form-title">Registrar usuario</h2>

      {solicitudes.length > 0 && (
        <div className="field">
          <label htmlFor="usuario-solicitud">Cuentas pendientes de habilitar</label>
          <div className="usuarios-controles">
            <select
              id="usuario-solicitud"
              value={solicitudElegida ? solicitudElegida.id : ""}
              onChange={(e) => elegirSolicitud(e.target.value)}
            >
              <option value="">Elegí una cuenta…</option>
              {solicitudes.map((s) => (
                <option key={s.id} value={s.id}>
                  {etiquetaSolicitud(s)}
                </option>
              ))}
            </select>
            <button
              type="button"
              className="btn btn-quiet btn-small"
              onClick={descartar}
              disabled={!solicitudElegida || descartando}
            >
              {descartando ? "Descartando…" : "Descartar"}
            </button>
          </div>
          <p className="usuarios-ayuda">
            Las cuentas sin verificar se pueden registrar, pero la persona tiene que verificar su email antes de poder
            ingresar.
          </p>
          {errorSolicitud && (
            <p className="form-error" role="alert">
              {errorSolicitud}
            </p>
          )}
        </div>
      )}

      <div className="form-grid">
        <div className="field">
          <label htmlFor="usuario-nombre">Nombre</label>
          <input id="usuario-nombre" value={nombre} onChange={(e) => setNombre(e.target.value)} autoComplete="off" />
        </div>
        <div className="field">
          <label htmlFor="usuario-email">Email</label>
          <input id="usuario-email" type="email" value={email} onChange={(e) => setEmail(e.target.value)} autoComplete="off" />
        </div>
        <div className="field field-wide">
          <label htmlFor="usuario-rol">Rol</label>
          <select id="usuario-rol" value={rolId} onChange={(e) => setRolId(e.target.value)}>
            <option value="">Elegí un rol</option>
            {roles.map((r) => (
              <option key={r.id} value={r.id}>
                {r.nombre}
              </option>
            ))}
          </select>
          {rolElegido && <p className="usuarios-ayuda">{rolElegido.descripcion}</p>}
        </div>
      </div>

      {errorRoles && (
        <p className="form-error" role="alert">
          {errorRoles}
        </p>
      )}
      {error && (
        <p className="form-error" role="alert">
          {error}
        </p>
      )}

      <div className="form-actions">
        <button type="submit" className="btn" disabled={enviando}>
          {enviando ? "Registrando…" : "Registrar usuario"}
        </button>
      </div>
    </form>
  );
}
