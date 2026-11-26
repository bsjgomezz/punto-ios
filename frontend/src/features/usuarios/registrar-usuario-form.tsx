"use client";

import { useState, type FormEvent } from "react";
import { useAuth } from "@/features/auth/auth-provider";
import { ApiError } from "@/lib/api/client";
import { crearUsuario, type Rol, type Usuario } from "./api";

type Props = {
  roles: Rol[];
  /** Mensaje si no se pudieron cargar los roles; null si están bien. */
  errorRoles: string | null;
  onCreado: (usuario: Usuario) => void;
};

/** Alta de un usuario del personal: nombre, email y rol. */
export function RegistrarUsuarioForm({ roles, errorRoles, onCreado }: Props) {
  const { user } = useAuth();
  const [nombre, setNombre] = useState("");
  const [email, setEmail] = useState("");
  const [rolId, setRolId] = useState("");
  const [enviando, setEnviando] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const rolElegido = roles.find((r) => r.id === rolId) ?? null;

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
