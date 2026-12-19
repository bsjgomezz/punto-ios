"use client";

import { useEffect, useState } from "react";
import { sendEmailVerification, type User } from "firebase/auth";
import { esFalloDeRed, guardarCopiaIdentidad, leerCopiaIdentidad } from "@/features/pwa/copia-identidad";
import { ApiError, apiGet } from "@/lib/api/client";
import { useAuth } from "./auth-provider";
import type { UsuarioActual } from "./use-me";


type State =
  | { kind: "checking" }
  | { kind: "ok"; email: string | null; rol: string | null }
  | { kind: "sin-conexion"; email: string | null; rol: string | null }
  | { kind: "rejected" }
  | { kind: "forbidden" }
  | { kind: "unreachable" };

type Envio = { kind: "inicial" } | { kind: "enviando" } | { kind: "enviado" } | { kind: "error"; mensaje: string };

function describirErrorDeEnvio(error: unknown): string {
  const code = typeof error === "object" && error !== null && "code" in error ? String((error as { code: unknown }).code) : "";
  if (code === "auth/too-many-requests") return "Ya pediste varios emails seguidos. Esperá unos minutos y probá de nuevo.";
  if (code === "auth/network-request-failed") return "No hay conexión con el servicio de acceso. Revisá tu internet.";
  return "No se pudo enviar el email de verificación. Probá de nuevo en unos minutos.";
}

/** Cuenta con email y contraseña que todavía no verificó su email: el backend la rechaza con 403. */
function emailSinVerificar(user: User | null): user is User {
  return !!user && user.emailVerified === false && (user.providerData ?? []).some((p) => p.providerId === "password");
}

/** Aviso de email sin verificar, con el botón para mandar el link de verificación. */
function AvisoEmailSinVerificar({ user }: { user: User }) {
  const [envio, setEnvio] = useState<Envio>({ kind: "inicial" });

  async function enviar() {
    setEnvio({ kind: "enviando" });
    try {
      await sendEmailVerification(user);
      setEnvio({ kind: "enviado" });
    } catch (error) {
      setEnvio({ kind: "error", mensaje: describirErrorDeEnvio(error) });
    }
  }

  return (
    <div className="identity" data-state="forbidden">
      <p role="status">
        Tu email todavía no está verificado. Te mandamos un link para verificarlo; después cerrá sesión y volvé a
        ingresar.
      </p>
      <button
        type="button"
        className="btn btn-quiet"
        disabled={envio.kind === "enviando" || envio.kind === "enviado"}
        onClick={() => void enviar()}
      >
        Enviar email de verificación
      </button>
      {envio.kind === "enviado" && <p role="status">Te enviamos el email a {user.email}.</p>}
      {envio.kind === "error" && (
        <p className="form-error" role="alert">
          {envio.mensaje}
        </p>
      )}
    </div>
  );
}

/** Confirma que el servidor reconoce la sesión (valida el token de Firebase). */
export function ServerIdentity() {
  const { user } = useAuth();
  const [state, setState] = useState<State>({ kind: "checking" });

  useEffect(() => {
    if (!user) return;
    const controller = new AbortController();

    user
      .getIdToken()
      .then((token) => apiGet<UsuarioActual>("/api/v1/me", token, controller.signal))
      .then((me) => {
        guardarCopiaIdentidad(user.uid, me);
        setState({ kind: "ok", email: me.email, rol: me.rol });
      })
      .catch((error: unknown) => {
        if (controller.signal.aborted) return;
        // Solo un fallo de red usa la copia guardada (F12, S35d); un 401/403 del servidor nunca.
        const copia = esFalloDeRed(error) ? leerCopiaIdentidad(user.uid) : null;
        if (copia) {
          setState({ kind: "sin-conexion", email: copia.email, rol: copia.rol });
        } else if (error instanceof ApiError && error.status === 401) {
          setState({ kind: "rejected" });
        } else if (error instanceof ApiError && error.status === 403) {
          setState({ kind: "forbidden" });
        } else {
          setState({ kind: "unreachable" });
        }
      });

    return () => controller.abort();
  }, [user]);

  if (state.kind === "forbidden" && emailSinVerificar(user)) {
    return <AvisoEmailSinVerificar user={user} />;
  }

  const text =
    state.kind === "ok"
      ? `El servidor reconoce tu sesión${state.email ? ` (${state.email})` : ""}${state.rol ? ` como ${state.rol}` : ""}.`
      : state.kind === "sin-conexion"
        ? `Sin conexión con el servidor: se usa tu sesión guardada${state.email ? ` (${state.email})` : ""}. Solo podés ver el stock.`
      : state.kind === "forbidden"
        ? "Tu cuenta todavía no está habilitada en Punto iOS. Pedile al administrador que te registre con este email."
        : state.kind === "rejected"
        ? "El servidor no reconoce tu sesión. Cerrá sesión y volvé a ingresar."
        : state.kind === "unreachable"
          ? "No se pudo consultar al servidor. Verificá que el backend esté corriendo."
          : "Verificando con el servidor…";

  return (
    <p className="identity" data-state={state.kind} role="status">
      {text}
    </p>
  );
}
