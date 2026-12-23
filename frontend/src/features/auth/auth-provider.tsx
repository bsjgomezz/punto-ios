"use client";

import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useMemo,
  useRef,
  useState,
  type ReactNode,
} from "react";
import {
  browserLocalPersistence,
  browserSessionPersistence,
  createUserWithEmailAndPassword,
  getRedirectResult,
  GoogleAuthProvider,
  onAuthStateChanged,
  sendPasswordResetEmail,
  setPersistence,
  signInWithEmailAndPassword,
  signInWithPopup,
  signInWithRedirect,
  signOut as firebaseSignOut,
  type Auth,
  type User,
} from "firebase/auth";
import { conservarVentaDe } from "@/features/mostrador/venta-guardada";
import { borrarCopiasDelUsuario } from "@/features/pwa/copia-stock";
import { olvidarBorradorDelPedido } from "@/features/tienda/carrito/borrador-del-pedido";
import { getFirebaseAuth } from "@/lib/firebase/client";
import { mandarCorreoDeConfirmacion } from "./confirmar-email";
import {
  borrarMarcaIngresoGoogle,
  interpretarMarca,
  leerMarcaCruda,
  marcarIngresoGoogle,
  usarRedireccionParaGoogle,
} from "./ingreso-google";
import { crearMemoriaDeSesion, MemoriaDeSesionContext } from "./memoria-de-sesion";

export type AuthStatus = "loading" | "signedIn" | "signedOut";

/** Resultado de volver de Google por redirección: el ID Token y lo que se eligió antes de irse. */
export type IngresoGoogleCompletado = { token: string; volver: string | null; remember: boolean };

/** Errores de la ventana emergente que se resuelven yendo a Google por redirección. */
const ERRORES_PARA_REDIRIGIR = new Set(["auth/popup-blocked", "auth/operation-not-supported-in-this-environment"]);

function codigoDeError(error: unknown): string {
  return typeof error === "object" && error !== null && "code" in error ? String((error as { code: unknown }).code) : "";
}

type AuthContextValue = {
  status: AuthStatus;
  user: User | null;
  /** Mensaje cuando falta la configuración de Firebase; null si está todo bien. */
  configError: string | null;
  /** `remember`: true mantiene la sesión abierta en este dispositivo; false la cierra al cerrar el navegador. */
  /** Devuelve el ID Token flamante para poder consultar el tipo de sesión justo después de ingresar. */
  signIn: (email: string, password: string, remember: boolean) => Promise<string>;
  /**
   * Crea la cuenta con email y contraseña, deja la sesión abierta y manda el correo de verificación. `volver`: a dónde lleva el
   * enlace del correo después de confirmar (p. ej. al carrito).
   */
  signUp: (email: string, password: string, remember: boolean, volver?: string | null) => Promise<string>;
  /**
   * Con Google no hay registro aparte: si la cuenta no existe, Firebase la crea al ingresar.
   * En la compu abre una ventana y devuelve el ID Token. En celulares y en la app instalada (o si la ventana se
   * bloquea) se va a Google por redirección: devuelve null y la página se va; el ingreso se termina al volver con
   * `completarIngresoConGoogle`.
   */
  signInWithGoogle: (remember: boolean, volver?: string | null) => Promise<string | null>;
  /**
   * Termina un ingreso con Google por redirección (una sola consulta aunque se llame varias veces a la vez).
   * Devuelve null si no se volvió de Google con una cuenta. Solo lanza errores de una redirección que empezamos.
   */
  completarIngresoConGoogle: () => Promise<IngresoGoogleCompletado | null>;
  /**
   * Manda el correo de Firebase para crear una contraseña nueva. Si no hay una cuenta con ese email termina
   * bien igual: la pantalla no puede servir para averiguar quién tiene cuenta.
   */
  recuperarContrasena: (email: string) => Promise<void>;
  signOut: () => Promise<void>;
};

const AuthContext = createContext<AuthContextValue | null>(null);

type Boot = { auth: Auth; error: null } | { auth: null; error: string };

function boot(): Boot | null {
  if (typeof window === "undefined") return null;
  try {
    return { auth: getFirebaseAuth(), error: null };
  } catch (error) {
    return { auth: null, error: error instanceof Error ? error.message : String(error) };
  }
}

export function AuthProvider({ children }: { children: ReactNode }) {
  const [initial] = useState(boot);
  const [memoria] = useState(crearMemoriaDeSesion);
  const [session, setSession] = useState<{ status: AuthStatus; user: User | null }>({
    status: "loading",
    user: null,
  });

  const auth = initial?.auth ?? null;
  const configError = initial?.error ?? null;
  const completandoGoogle = useRef<Promise<IngresoGoogleCompletado | null> | null>(null);

  useEffect(() => {
    if (!auth) return;
    return onAuthStateChanged(auth, (user) => {
      if (!user) memoria.olvidar();
      // La venta a medio cargar es de quien la empezó.
      conservarVentaDe(user?.uid ?? null);
      setSession({ status: user ? "signedIn" : "signedOut", user });
    });
  }, [auth, memoria]);

  // Estable (no cambia con la sesión): la pantalla de ingreso lo usa una sola vez al abrirse.
  const completarIngresoConGoogle = useCallback((): Promise<IngresoGoogleCompletado | null> => {
    if (!auth) return Promise.resolve(null);
    completandoGoogle.current ??= (async () => {
      const cruda = leerMarcaCruda();
      const marca = interpretarMarca(cruda);
      try {
        const credencial = await getRedirectResult(auth);
        if (!credencial) return null;
        const remember = marca?.remember ?? true;
        // Sin "Recordarme": la sesión pasa a la del navegador (se cierra al cerrarlo).
        if (!remember) await setPersistence(auth, browserSessionPersistence);
        return { token: await credencial.user.getIdToken(), volver: marca?.volver ?? null, remember };
      } catch (error) {
        // Un error sin redirección nuestra (p. ej. abrir /ingresar sin internet) no se muestra.
        if (marca) throw error;
        return null;
      } finally {
        if (cruda !== null) borrarMarcaIngresoGoogle(cruda);
        completandoGoogle.current = null;
      }
    })();
    return completandoGoogle.current;
  }, [auth]);

  const value = useMemo<AuthContextValue>(
    () => ({
      status: configError ? "signedOut" : session.status,
      user: session.user,
      configError,
      signIn: async (email, password, remember) => {
        if (!auth) throw new Error(configError ?? "Firebase no está disponible.");
        await setPersistence(auth, remember ? browserLocalPersistence : browserSessionPersistence);
        const credencial = await signInWithEmailAndPassword(auth, email, password);
        return credencial.user.getIdToken();
      },
      signUp: async (email, password, remember, volver = null) => {
        if (!auth) throw new Error(configError ?? "Firebase no está disponible.");
        await setPersistence(auth, remember ? browserLocalPersistence : browserSessionPersistence);
        const credencial = await createUserWithEmailAndPassword(auth, email, password);
        // Si el correo no sale (cuota, red), la cuenta igual queda creada: el aviso del panel permite reenviarlo.
        await mandarCorreoDeConfirmacion(credencial.user, volver).catch(() => undefined);
        return credencial.user.getIdToken();
      },
      signInWithGoogle: async (remember, volver = null) => {
        if (!auth) throw new Error(configError ?? "Firebase no está disponible.");
        await setPersistence(auth, remember ? browserLocalPersistence : browserSessionPersistence);
        const proveedor = new GoogleAuthProvider();

        const redirigir = async (): Promise<null> => {
          // Al volver se recarga la página y Firebase olvida setPersistence: el "Recordarme" viaja en la marca.
          marcarIngresoGoogle({ remember, volver: volver ?? null });
          try {
            await signInWithRedirect(auth, proveedor);
          } catch (error) {
            borrarMarcaIngresoGoogle();
            throw error;
          }
          return null;
        };

        if (usarRedireccionParaGoogle()) return redirigir();
        try {
          const credencial = await signInWithPopup(auth, proveedor);
          return credencial.user.getIdToken();
        } catch (error) {
          if (ERRORES_PARA_REDIRIGIR.has(codigoDeError(error))) return redirigir();
          throw error;
        }
      },
      completarIngresoConGoogle,
      recuperarContrasena: async (email) => {
        if (!auth) throw new Error(configError ?? "Firebase no está disponible.");
        try {
          // Al terminar, la página de Firebase ofrece volver a ingresar.
          await sendPasswordResetEmail(auth, email, { url: `${window.location.origin}/ingresar` });
        } catch (error) {
          const codigo = codigoDeError(error);
          if (codigo === "auth/user-not-found") return;
          // Un dominio sin autorizar en Firebase (p. ej. una vista previa de Vercel): sin el enlace de vuelta.
          if (codigo !== "auth/unauthorized-continue-uri") throw error;
          await sendPasswordResetEmail(auth, email).catch((otro: unknown) => {
            if (codigoDeError(otro) !== "auth/user-not-found") throw otro;
          });
        }
      },
      signOut: async () => {
        // Privacidad (F12, S35d): el stock y la identidad guardados para verlos sin internet se van con la sesión.
        const uid = auth?.currentUser?.uid ?? session.user?.uid;
        if (uid) borrarCopiasDelUsuario(uid);
        olvidarBorradorDelPedido();
        if (auth) await firebaseSignOut(auth);
      },
    }),
    [auth, configError, session, completarIngresoConGoogle],
  );

  return (
    <AuthContext.Provider value={value}>
      <MemoriaDeSesionContext.Provider value={memoria}>{children}</MemoriaDeSesionContext.Provider>
    </AuthContext.Provider>
  );
}

export function useAuth(): AuthContextValue {
  const context = useContext(AuthContext);
  if (!context) throw new Error("useAuth debe usarse dentro de <AuthProvider>.");
  return context;
}
