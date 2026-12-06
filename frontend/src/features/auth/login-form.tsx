"use client";

import { useRef, useState, useSyncExternalStore, type FormEvent } from "react";
import { PasswordInput } from "@/components/password-input";
import { describeAuthError } from "./auth-errors";
import { useAuth } from "./auth-provider";
import { irConCargaCompleta } from "./navegacion";
import { readRememberedEmail, writeRememberedEmail } from "./remembered-email";
import { consultarSesion, destinoTrasIngresar, rutaInternaSegura, type Sesion } from "./use-sesion";

const noSubscribe = () => () => {};

/** Mínimo que exige Firebase para una contraseña. */
const LARGO_MINIMO_CONTRASENA = 6;

type Modo = "ingresar" | "registrarse";

/** Si /sesion falla, el panel igual está protegido por RequirePersonal: no bloqueamos el ingreso por eso. */
const ERROR_SESION = "No pudimos verificar tu cuenta con el servidor. Probá de nuevo en unos minutos.";

async function sesionTrasIngresar(token: string): Promise<Sesion | null> {
  try {
    return await consultarSesion(token);
  } catch {
    return null;
  }
}

/**
 * Un cliente vuelve a la página pública de donde vino (p. ej. `/tienda/carrito`, S23.10): solo rutas internas ("/…",
 * nunca "//…" ni con "\\"), que no sean del panel ni `/ingresar`. Si no, a su cuenta. El personal sigue igual.
 */
export function destinoAlIngresar(sesion: Sesion, volver?: string | null): string {
  if (sesion.tipo !== "cliente") return destinoTrasIngresar(sesion, volver);
  if (!volver || !volver.startsWith("/") || volver.startsWith("//") || volver.includes("\\")) return "/mi-cuenta";
  if (volver === "/ingresar" || volver.startsWith("/ingresar?") || volver.startsWith("/ingresar/")) return "/mi-cuenta";
  if (rutaInternaSegura(volver) !== null) return "/mi-cuenta";
  return volver;
}

export function LoginForm({ volver }: { volver?: string } = {}) {
  const { signIn, signUp, signInWithGoogle, configError } = useAuth();
  const [modo, setModo] = useState<Modo>("ingresar");
  const [error, setError] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);
  const formRef = useRef<HTMLFormElement>(null);
  const rememberedEmail = useSyncExternalStore(noSubscribe, readRememberedEmail, () => "");
  const registrando = modo === "registrarse";

  function cambiarModo() {
    setModo(registrando ? "ingresar" : "registrarse");
    setError(null);
  }

  async function onSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const data = new FormData(event.currentTarget);
    const email = String(data.get("email") ?? "").trim();
    const password = String(data.get("password") ?? "");
    const remember = data.get("remember") === "on";

    if (!email || !password) {
      setError("Ingresá tu email y tu contraseña.");
      return;
    }
    if (registrando) {
      if (password.length < LARGO_MINIMO_CONTRASENA) {
        setError(`La contraseña tiene que tener al menos ${LARGO_MINIMO_CONTRASENA} caracteres.`);
        return;
      }
      if (password !== String(data.get("confirmacion") ?? "")) {
        setError("Las contraseñas no coinciden.");
        return;
      }
    }

    setError(null);
    setSubmitting(true);
    try {
      const token = registrando
        ? await signUp(email, password, remember)
        : await signIn(email, password, remember);
      writeRememberedEmail(remember ? email : null);
      const sesion = await sesionTrasIngresar(token);
      if (!sesion) {
        setError(ERROR_SESION);
        setSubmitting(false);
        return;
      }
      irConCargaCompleta(destinoAlIngresar(sesion, volver));
    } catch (caught) {
      setError(describeAuthError(caught));
      setSubmitting(false);
    }
  }

  async function onGoogle() {
    const remember = formRef.current?.elements.namedItem("remember") instanceof HTMLInputElement
      ? (formRef.current.elements.namedItem("remember") as HTMLInputElement).checked
      : true;
    setError(null);
    setSubmitting(true);
    try {
      const token = await signInWithGoogle(remember);
      if (!remember) writeRememberedEmail(null);
      const sesion = await sesionTrasIngresar(token);
      if (!sesion) {
        setError(ERROR_SESION);
        setSubmitting(false);
        return;
      }
      irConCargaCompleta(destinoAlIngresar(sesion, volver));
    } catch (caught) {
      setError(describeAuthError(caught));
      setSubmitting(false);
    }
  }

  const textoBoton = registrando
    ? submitting ? "Creando cuenta…" : "Crear cuenta"
    : submitting ? "Ingresando…" : "Ingresar";

  return (
    <form
      className="board form"
      ref={formRef}
      onSubmit={onSubmit}
      noValidate
      aria-label={registrando ? "Crear cuenta" : "Ingresar"}
    >
      {configError ? (
        <p className="form-error" role="alert">
          {configError}
        </p>
      ) : null}

      <div className="field">
        <label htmlFor="email">Email</label>
        <input
          id="email"
          name="email"
          type="email"
          autoComplete="email"
          inputMode="email"
          key={rememberedEmail}
          defaultValue={rememberedEmail}
        />
      </div>

      <div className="field">
        <label htmlFor="password">Contraseña</label>
        <PasswordInput
          id="password"
          name="password"
          autoComplete={registrando ? "new-password" : "current-password"}
        />
      </div>

      {registrando ? (
        <div className="field">
          <label htmlFor="confirmacion">Repetí la contraseña</label>
          <PasswordInput id="confirmacion" name="confirmacion" autoComplete="new-password" />
        </div>
      ) : null}

      <label className="remember">
        <input type="checkbox" name="remember" defaultChecked />
        Recordarme en este dispositivo
      </label>

      {registrando ? (
        <p className="form-hint">
          Te vamos a mandar un correo para verificar el email. Para usar el sistema, el administrador del local
          tiene que habilitar tu cuenta.
        </p>
      ) : null}

      {error ? (
        <p className="form-error" role="alert">
          {error}
        </p>
      ) : null}

      <button type="submit" className="btn" disabled={submitting}>
        {textoBoton}
      </button>

      <p className="form-divider">o</p>

      <button type="button" className="btn btn-quiet" onClick={onGoogle} disabled={submitting}>
        Continuar con Google
      </button>

      <p className="form-switch">
        {registrando ? "¿Ya tenés cuenta?" : "¿No tenés cuenta?"}{" "}
        <button type="button" className="link-button" onClick={cambiarModo} disabled={submitting}>
          {registrando ? "Ingresá" : "Creá una"}
        </button>
      </p>
    </form>
  );
}
