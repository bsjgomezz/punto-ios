"use client";

import { useEffect, useRef, useState, type FormEvent, useLayoutEffect } from "react";
import { useAuth } from "@/features/auth/auth-provider";
import type { Pagina } from "@/features/clientes/api";
import { ApiError } from "@/lib/api/client";
import {
  crearUsuario,
  listarCuentasCliente,
  mensajeDeErrorAlPasarCuenta,
  pasarCuentaAPersonal,
  type CuentaCliente,
  type Rol,
  type Usuario,
} from "./api";
import { tituloSinConexion, usePuedeGuardar } from "@/features/pwa/use-puede-guardar";

type Props = {
  roles: Rol[];
  /** Mensaje si no se pudieron cargar los roles; null si están bien. */
  errorRoles: string | null;
  onCreado: (usuario: Usuario) => void;
};

/** Diálogo accesible para elegir el rol y, opcionalmente, el nombre de la persona que pasa a personal. */
function DialogoPasarAPersonal({
  cuenta,
  roles,
  errorRoles,
  error,
  enviando,
  onConfirmar,
  onCerrar,
}: {
  cuenta: CuentaCliente;
  roles: Rol[];
  errorRoles: string | null;
  error: string | null;
  enviando: boolean;
  onConfirmar: (rolId: string, nombre: string) => void;
  onCerrar: () => void;
}) {
  const dialogo = useRef<HTMLDivElement>(null);
  const puedeGuardar = usePuedeGuardar();
  const onCerrarRef = useRef(onCerrar);
  const [rolId, setRolId] = useState("");
  const [nombre, setNombre] = useState(cuenta.nombre ?? "");
  // Layout: las refs quedan al día en el mismo commit, antes de que llegue un Escape.
  useLayoutEffect(() => {
    onCerrarRef.current = onCerrar;
  }, [onCerrar]);

  // Al abrir, el foco entra; Tab y Shift+Tab no salen; Escape cierra sin enviar.
  useEffect(() => {
    dialogo.current?.querySelector<HTMLElement>("select, input, button:not([disabled])")?.focus();
    function alTeclear(event: KeyboardEvent) {
      if (event.key === "Escape") {
        event.preventDefault();
        onCerrarRef.current();
        return;
      }
      if (event.key !== "Tab" || !dialogo.current) return;
      const focusables = Array.from(
        dialogo.current.querySelectorAll<HTMLElement>(
          'button:not([disabled]), a[href], input:not([disabled]), select:not([disabled]), [tabindex]:not([tabindex="-1"])',
        ),
      );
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

  return (
    <div
      ref={dialogo}
      className="dup-warning portal-dialogo"
      role="dialog"
      aria-modal="true"
      aria-label="Pasar a personal"
      tabIndex={-1}
    >
      <h3>Pasar a personal</h3>
      <p>
        <strong>{cuenta.email}</strong>
        {cuenta.nombre ? ` — ${cuenta.nombre}` : ""}
      </p>
      <p>Esta persona va a poder entrar al panel con los permisos del rol que elijas.</p>
      {cuenta.emailVerificado ? null : (
        <p className="form-error" role="alert">
          Todavía no verificó su email: asegurate de que sea la persona correcta
        </p>
      )}

      <div className="field">
        <label htmlFor="pasar-rol">Rol</label>
        <select id="pasar-rol" value={rolId} onChange={(e) => setRolId(e.target.value)}>
          <option value="">Elegí un rol</option>
          {roles.map((rol) => (
            <option key={rol.id} value={rol.id}>
              {rol.nombre}
            </option>
          ))}
        </select>
      </div>
      <div className="field">
        <label htmlFor="pasar-nombre">Nombre (opcional)</label>
        <input id="pasar-nombre" value={nombre} onChange={(e) => setNombre(e.target.value)} autoComplete="off" />
      </div>

      {errorRoles && <p className="form-error">{errorRoles}</p>}
      {error && (
        <p className="form-error" role="alert">
          {error}
        </p>
      )}

      <div className="form-actions">
        <button
          type="button"
          className="btn"
          disabled={enviando || !rolId || !puedeGuardar}
          title={tituloSinConexion(puedeGuardar)}
          onClick={() => onConfirmar(rolId, nombre.trim())}
        >
          {enviando ? "Pasando…" : "Pasar a personal"}
        </button>
        <button type="button" className="btn btn-quiet" onClick={onCerrar} disabled={enviando}>
          Cancelar
        </button>
      </div>
    </div>
  );
}

/**
 * Alta de personal por email y nombre, más la sección "Cuentas de clientes": gente que ya ingresó con Firebase
 * y que el administrador puede pasar al panel eligiéndole un rol.
 */
export function RegistrarUsuarioForm({ roles, errorRoles, onCreado }: Props) {
  const { user } = useAuth();
  const puedeGuardar = usePuedeGuardar();
  const [nombre, setNombre] = useState("");
  const [email, setEmail] = useState("");
  const [rolId, setRolId] = useState("");
  const [enviando, setEnviando] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const [buscar, setBuscar] = useState("");
  const [paginaCuentas, setPaginaCuentas] = useState<Pagina<CuentaCliente> | null>(null);
  const [pagina, setPagina] = useState(1);
  const [recargaCuentas, setRecargaCuentas] = useState(0);
  const [errorCuentas, setErrorCuentas] = useState<string | null>(null);
  const [cuentaSeleccionada, setCuentaSeleccionada] = useState<CuentaCliente | null>(null);
  const [errorDialogo, setErrorDialogo] = useState<string | null>(null);
  const [enviandoDialogo, setEnviandoDialogo] = useState(false);

  const rolElegido = roles.find((r) => r.id === rolId) ?? null;

  useEffect(() => {
    if (!user) return;
    const controller = new AbortController();

    user
      .getIdToken()
      .then((token) => listarCuentasCliente(token, { buscar: buscar.trim(), pagina }, controller.signal))
      .then((paginaDeCuentas) => {
        if (controller.signal.aborted) return;
        setPaginaCuentas(paginaDeCuentas);
        setErrorCuentas(null);
      })
      .catch(() => {
        if (controller.signal.aborted) return;
        setErrorCuentas("No se pudieron cargar las cuentas de clientes. Intentá de nuevo.");
      });

    return () => controller.abort();
  }, [user, buscar, pagina, recargaCuentas]);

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
      setRecargaCuentas((n) => n + 1);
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

  function abrirDialogo(cuenta: CuentaCliente) {
    setCuentaSeleccionada(cuenta);
    setErrorDialogo(null);
  }

  async function confirmarPase(rol: string, nombreOpcional: string) {
    if (!user || !cuentaSeleccionada) return;
    const cuenta = cuentaSeleccionada;
    setEnviandoDialogo(true);
    setErrorDialogo(null);
    try {
      const token = await user.getIdToken();
      const creado = await pasarCuentaAPersonal(token, cuenta.id, {
        rolId: rol,
        ...(nombreOpcional ? { nombre: nombreOpcional } : {}),
      });
      setCuentaSeleccionada(null);
      setRecargaCuentas((n) => n + 1);
      onCreado(creado);
    } catch (e) {
      setErrorDialogo(mensajeDeErrorAlPasarCuenta(e));
    } finally {
      setEnviandoDialogo(false);
    }
  }

  const cuentas = paginaCuentas?.items ?? [];

  return (
    <>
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
          <button type="submit" className="btn" disabled={enviando || !puedeGuardar} title={tituloSinConexion(puedeGuardar)}>
            {enviando ? "Registrando…" : "Registrar usuario"}
          </button>
        </div>
      </form>

      <section className="client-form cuentas-clientes" aria-labelledby="cuentas-clientes-titulo">
        <h2 id="cuentas-clientes-titulo" className="client-form-title">
          Cuentas de clientes
        </h2>
        <p className="usuarios-ayuda">
          Personas que ya ingresaron con su cuenta y todavía no son personal.
        </p>

        <div className="field">
          <label htmlFor="buscar-cuenta">Buscar cuenta de cliente</label>
          <input
            id="buscar-cuenta"
            type="search"
            value={buscar}
            onChange={(e) => {
              setBuscar(e.target.value);
              setPagina(1);
            }}
            placeholder="Buscar por email o nombre"
          />
        </div>

        {errorCuentas && (
          <p className="form-error" role="alert">
            {errorCuentas}
          </p>
        )}
        {!paginaCuentas && !errorCuentas && (
          <p className="list-count" role="status">
            Cargando cuentas…
          </p>
        )}
        {paginaCuentas && cuentas.length === 0 && (
          <p className="list-count">No hay cuentas de clientes por acá.</p>
        )}

        {cuentas.length > 0 && (
          <ul className="client-list">
            {cuentas.map((cuenta) => (
              <li key={cuenta.id}>
                <div>
                  <strong>{cuenta.email}</strong>
                  <p>{cuenta.nombre ?? "Sin nombre"}</p>
                  <p className="usuarios-ayuda">
                    {cuenta.emailVerificado ? "Verificó su email" : "Todavía no verificó su email"}
                  </p>
                </div>
                <button type="button" className="btn btn-quiet btn-small" onClick={() => abrirDialogo(cuenta)}>
                  Pasar a personal
                </button>
              </li>
            ))}
          </ul>
        )}

        {paginaCuentas && paginaCuentas.totalPages > 1 && (
          <nav className="pager" aria-label="Páginas de cuentas de clientes">
            <button
              type="button"
              className="btn btn-quiet"
              disabled={paginaCuentas.page <= 1}
              onClick={() => setPagina((n) => n - 1)}
            >
              Anterior
            </button>
            <span>
              Página {paginaCuentas.page} de {paginaCuentas.totalPages}
            </span>
            <button
              type="button"
              className="btn btn-quiet"
              disabled={paginaCuentas.page >= paginaCuentas.totalPages}
              onClick={() => setPagina((n) => n + 1)}
            >
              Siguiente
            </button>
          </nav>
        )}
      </section>

      {cuentaSeleccionada && (
        <DialogoPasarAPersonal
          cuenta={cuentaSeleccionada}
          roles={roles}
          errorRoles={errorRoles}
          error={errorDialogo}
          enviando={enviandoDialogo}
          onConfirmar={confirmarPase}
          onCerrar={() => setCuentaSeleccionada(null)}
        />
      )}
    </>
  );
}
