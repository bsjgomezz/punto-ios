"use client";

import {
  createContext,
  useContext,
  useEffect,
  useMemo,
  useState,
  type ReactNode,
} from "react";
import {
  browserLocalPersistence,
  browserSessionPersistence,
  createUserWithEmailAndPassword,
  GoogleAuthProvider,
  onAuthStateChanged,
  sendEmailVerification,
  setPersistence,
  signInWithEmailAndPassword,
  signInWithPopup,
  signOut as firebaseSignOut,
  type Auth,
  type User,
} from "firebase/auth";
import { borrarCopiasDelUsuario } from "@/features/pwa/copia-stock";
import { getFirebaseAuth } from "@/lib/firebase/client";

export type AuthStatus = "loading" | "signedIn" | "signedOut";

type AuthContextValue = {
  status: AuthStatus;
  user: User | null;
  /** Mensaje cuando falta la configuración de Firebase; null si está todo bien. */
  configError: string | null;
  /** `remember`: true mantiene la sesión abierta en este dispositivo; false la cierra al cerrar el navegador. */
  /** Devuelve el ID Token flamante para poder consultar el tipo de sesión justo después de ingresar. */
  signIn: (email: string, password: string, remember: boolean) => Promise<string>;
  /** Crea la cuenta con email y contraseña, deja la sesión abierta y manda el correo de verificación. */
  signUp: (email: string, password: string, remember: boolean) => Promise<string>;
  /** Con Google no hay registro aparte: si la cuenta no existe, Firebase la crea al ingresar. */
  signInWithGoogle: (remember: boolean) => Promise<string>;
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
  const [session, setSession] = useState<{ status: AuthStatus; user: User | null }>({
    status: "loading",
    user: null,
  });

  const auth = initial?.auth ?? null;
  const configError = initial?.error ?? null;

  useEffect(() => {
    if (!auth) return;
    return onAuthStateChanged(auth, (user) => {
      setSession({ status: user ? "signedIn" : "signedOut", user });
    });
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
      signUp: async (email, password, remember) => {
        if (!auth) throw new Error(configError ?? "Firebase no está disponible.");
        await setPersistence(auth, remember ? browserLocalPersistence : browserSessionPersistence);
        const credencial = await createUserWithEmailAndPassword(auth, email, password);
        // Si el correo no sale (cuota, red), la cuenta igual queda creada: el aviso del panel permite reenviarlo.
        await sendEmailVerification(credencial.user).catch(() => undefined);
        return credencial.user.getIdToken();
      },
      signInWithGoogle: async (remember) => {
        if (!auth) throw new Error(configError ?? "Firebase no está disponible.");
        await setPersistence(auth, remember ? browserLocalPersistence : browserSessionPersistence);
        const credencial = await signInWithPopup(auth, new GoogleAuthProvider());
        return credencial.user.getIdToken();
      },
      signOut: async () => {
        // Privacidad (F12, S35d): el stock y la identidad guardados para verlos sin internet se van con la sesión.
        const uid = auth?.currentUser?.uid ?? session.user?.uid;
        if (uid) borrarCopiasDelUsuario(uid);
        if (auth) await firebaseSignOut(auth);
      },
    }),
    [auth, configError, session],
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth(): AuthContextValue {
  const context = useContext(AuthContext);
  if (!context) throw new Error("useAuth debe usarse dentro de <AuthProvider>.");
  return context;
}
