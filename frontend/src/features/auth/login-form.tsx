"use client";

import { useEffect, useRef, useState, useSyncExternalStore, type FormEvent } from "react";
import { PasswordInput } from "@/components/password-input";
import { describeAuthError } from "./auth-errors";
import { useAuth } from "./auth-provider";
import { hayIngresoGooglePendiente } from "./ingreso-google";
import { irConCargaCompleta } from "./navegacion";
import { readRememberedEmail, writeRememberedEmail } from "./remembered-email";
import { consultarSesion, destinoTrasIngresar, rutaInternaSegura, type Sesion } from "./use-sesion";

const noSubscribe = () => () => {};

/** Mínimo que exige Firebase para una contraseña. */
const LARGO_MINIMO_CONTRASENA = 6;

type Modo = "ingresar" | "registrarse" | "recuperar";

/** Qué se está enviando: cada botón muestra "Ingresando…" solo por lo suyo. */
type Enviando = "email" | "google" | null;

/**
 * Si Google no termina en este tiempo (ventana que no abre, redirección que no sale), se libera el formulario.
 * No se cancela el ingreso de Firebase: si después termina bien, igual se entra.
 */
export const ESPERA_MAXIMA_GOOGLE_MS = 60_000;
const ERROR_GOOGLE_DEMORADO = "No se pudo abrir el ingreso con Google. Probá de nuevo.";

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
  const { signIn, signUp, recuperarContrasena, signInWithGoogle, completarIngresoConGoogle, configError } = useAuth();
  const [modo, setModo] = useState<Modo>("ingresar");
  const [error, setError] = useState<string | null>(null);
  const [enviando, setEnviando] = useState<Enviando>(null);
  /** Email al que se mandó el correo para cambiar la contraseña. */
  const [correoEnviado, setCorreoEnviado] = useState<string | null>(null);
  const [redireccionResuelta, setRedireccionResuelta] = useState(false);
  const formRef = useRef<HTMLFormElement>(null);
  /** Cada intento con Google tiene un número; uno vencido o abandonado ya no toca el formulario. */
  const intentoGoogle = useRef(0);
  const temporizadorGoogle = useRef<ReturnType<typeof setTimeout> | null>(null);
  const rememberedEmail = useSyncExternalStore(noSubscribe, readRememberedEmail, () => "");
  // Solo hay espera al abrir si esta pestaña se fue a Google por redirección; si no, el formulario queda libre.
  const redireccionPendiente = useSyncExternalStore(noSubscribe, hayIngresoGooglePendiente, () => false);
  const registrando = modo === "registrarse";
  const recuperando = modo === "recuperar";
  const esperandoGoogle = enviando === "google" || (redireccionPendiente && !redireccionResuelta);
  const ocupado = enviando !== null || esperandoGoogle;

  function cancelarEsperaGoogle() {
    if (temporizadorGoogle.current !== null) clearTimeout(temporizadorGoogle.current);
    temporizadorGoogle.current = null;
  }

  // Nunca trabado en "Ingresando…": al volver con Atrás (bfcache) o al volver a mostrarse la pantalla (Next conserva
  // el estado con cacheComponents), el formulario arranca libre.
  useEffect(() => {
    function alMostrarse(event: PageTransitionEvent) {
      if (!event.persisted) return;
      intentoGoogle.current += 1;
      cancelarEsperaGoogle();
      setEnviando(null);
    }
    window.addEventListener("pageshow", alMostrarse);
    return () => {
      window.removeEventListener("pageshow", alMostrarse);
      intentoGoogle.current += 1;
      cancelarEsperaGoogle();
      setEnviando(null);
    };
  }, []);

  // Vuelta de Google por redirección (celulares y app instalada).
  useEffect(() => {
    let vigente = true;
    completarIngresoConGoogle()
      .then(async (resultado) => {
        if (!vigente || !resultado) return;
        setError(null);
        setEnviando("google");
        if (!resultado.remember) writeRememberedEmail(null);
        const sesion = await sesionTrasIngresar(resultado.token);
        if (!vigente) return;
        if (!sesion) {
          setError(ERROR_SESION);
          setEnviando(null);
          return;
        }
        irConCargaCompleta(destinoAlIngresar(sesion, resultado.volver ?? volver));
      })
      .catch((caught: unknown) => {
        if (!vigente) return;
        setError(describeAuthError(caught));
        setEnviando(null);
      })
      .finally(() => {
        if (vigente) setRedireccionResuelta(true);
      });
    return () => {
      vigente = false;
    };
  }, [completarIngresoConGoogle, volver]);

  function cambiarModo(nuevo: Modo) {
    setModo(nuevo);
    setError(null);
    setCorreoEnviado(null);
    // Los botones del modo anterior desaparecen: el foco pasa al email, que conserva lo escrito.
    formRef.current?.querySelector<HTMLInputElement>("#email")?.focus();
  }

  async function mandarCorreo(email: string) {
    setCorreoEnviado(null);
    if (!email) {
      setError("Ingresá tu email.");
      return;
    }
    setError(null);
    setEnviando("email");
    try {
      await recuperarContrasena(email);
      setCorreoEnviado(email);
    } catch (caught) {
      setError(describeAuthError(caught, "No se pudo mandar el correo. Probá de nuevo."));
    } finally {
      setEnviando(null);
    }
  }

  async function onSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const data = new FormData(event.currentTarget);
    const email = String(data.get("email") ?? "").trim();
    const password = String(data.get("password") ?? "");
    const remember = data.get("remember") === "on";

    if (recuperando) {
      await mandarCorreo(email);
      return;
    }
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
    setEnviando("email");
    try {
      const token = registrando
        ? await signUp(email, password, remember)
        : await signIn(email, password, remember);
      writeRememberedEmail(remember ? email : null);
      const sesion = await sesionTrasIngresar(token);
      if (!sesion) {
        setError(ERROR_SESION);
        setEnviando(null);
        return;
      }
      irConCargaCompleta(destinoAlIngresar(sesion, volver));
    } catch (caught) {
      setError(describeAuthError(caught));
      setEnviando(null);
    }
  }

  async function onGoogle() {
    const remember = formRef.current?.elements.namedItem("remember") instanceof HTMLInputElement
      ? (formRef.current.elements.namedItem("remember") as HTMLInputElement).checked
      : true;
    const intento = ++intentoGoogle.current;
    const sigueVigente = () => intentoGoogle.current === intento;
    setError(null);
    setEnviando("google");
    cancelarEsperaGoogle();
    temporizadorGoogle.current = setTimeout(() => {
      temporizadorGoogle.current = null;
      if (!sigueVigente()) return;
      intentoGoogle.current += 1;
      setEnviando(null);
      setError(ERROR_GOOGLE_DEMORADO);
    }, ESPERA_MAXIMA_GOOGLE_MS);
    try {
      const token = await signInWithGoogle(remember, volver ?? null);
      // null: se fue a Google por redirección y la página se está yendo; el ingreso se termina al volver.
      if (token === null) return;
      if (sigueVigente()) cancelarEsperaGoogle();
      if (!remember) writeRememberedEmail(null);
      const sesion = await sesionTrasIngresar(token);
      if (!sesion) {
        if (sigueVigente()) {
          setError(ERROR_SESION);
          setEnviando(null);
        }
        return;
      }
      // Aunque la espera ya se haya vencido, si Google terminó bien se entra igual.
      irConCargaCompleta(destinoAlIngresar(sesion, volver));
    } catch (caught) {
      if (!sigueVigente()) return;
      cancelarEsperaGoogle();
      setError(describeAuthError(caught));
      setEnviando(null);
    }
  }

  const enviandoEmail = enviando === "email";
  const textoBoton = recuperando
    ? enviandoEmail ? "Mandando…" : correoEnviado ? "Mandar otra vez" : "Mandar correo"
    : registrando
    ? enviandoEmail ? "Creando cuenta…" : "Crear cuenta"
    : enviandoEmail ? "Ingresando…" : "Ingresar";

  return (
    <form
      className="board form"
      ref={formRef}
      onSubmit={onSubmit}
      noValidate
      aria-label={recuperando ? "Recuperar contraseña" : registrando ? "Crear cuenta" : "Ingresar"}
    >
      {configError ? (
        <p className="form-error" role="alert">
          {configError}
        </p>
      ) : null}

      {recuperando ? (
        <p className="form-hint">Escribí el email de tu cuenta y te mandamos un correo para crear una contraseña nueva.</p>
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

      {recuperando ? null : (
        <div className="field">
          <label htmlFor="password">Contraseña</label>
          <PasswordInput
            id="password"
            name="password"
            autoComplete={registrando ? "new-password" : "current-password"}
          />
        </div>
      )}

      {modo === "ingresar" ? (
        <p className="form-switch form-olvide">
          <button type="button" className="link-button" onClick={() => cambiarModo("recuperar")} disabled={ocupado}>
            ¿Olvidaste tu contraseña?
          </button>
        </p>
      ) : null}

      {registrando ? (
        <div className="field">
          <label htmlFor="confirmacion">Repetí la contraseña</label>
          <PasswordInput id="confirmacion" name="confirmacion" autoComplete="new-password" />
        </div>
      ) : null}

      {recuperando ? null : (
        <label className="remember">
          <input type="checkbox" name="remember" defaultChecked />
          Recordarme en este dispositivo
        </label>
      )}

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

      {/* La región ya está en la página cuando llega el aviso: así los lectores de pantalla lo leen. */}
      {recuperando ? (
        <div role="status">
          {correoEnviado ? (
            <p className="form-hint">
              Si hay una cuenta con {correoEnviado}, te llega un correo con el enlace para crear una contraseña nueva. Puede
              tardar unos minutos: revisá también el correo no deseado.
            </p>
          ) : null}
        </div>
      ) : null}

      <button type="submit" className="btn" disabled={ocupado}>
        {textoBoton}
      </button>

      {recuperando ? (
        <p className="form-switch">
          <button type="button" className="link-button" onClick={() => cambiarModo("ingresar")} disabled={ocupado}>
            Volver a ingresar
          </button>
        </p>
      ) : (
        <>
          <p className="form-divider">o</p>

          <button type="button" className="btn btn-quiet" onClick={onGoogle} disabled={ocupado}>
            {esperandoGoogle ? "Ingresando con Google…" : "Continuar con Google"}
          </button>

          <p className="form-switch">
            {registrando ? "¿Ya tenés cuenta?" : "¿No tenés cuenta?"}{" "}
            <button
              type="button"
              className="link-button"
              onClick={() => cambiarModo(registrando ? "ingresar" : "registrarse")}
              disabled={ocupado}
            >
              {registrando ? "Ingresá" : "Creá una"}
            </button>
          </p>
        </>
      )}
    </form>
  );
}
