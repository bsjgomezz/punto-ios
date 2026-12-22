import { getApp, getApps, initializeApp } from "firebase/app";
import { getAuth, type Auth } from "firebase/auth";

const HOSTS_LOCALES = new Set(["localhost", "127.0.0.1", "[::1]", "::1"]);

/**
 * Dominio de autenticación de Firebase (`authDomain`).
 *
 * En producción se usa el mismo dominio de la app (`window.location.host`, p. ej. punto-ios.vercel.app) y
 * next.config.ts reenvía `/__/auth/*` a `<proyecto>.firebaseapp.com` (opción 3 de
 * https://firebase.google.com/docs/auth/web/redirect-best-practices). Así el ingreso con Google por redirección
 * funciona en iPhone (Safari y la app instalada), que bloquea el almacenamiento de otro dominio.
 *
 * Se mantiene NEXT_PUBLIC_FIREBASE_AUTH_DOMAIN: en el servidor/prerender, en localhost/127.0.0.1 y si
 * NEXT_PUBLIC_FIREBASE_AUTH_PROXY vale "0" (para desactivar el reenvío, p. ej. en un dominio cuyo
 * `https://<dominio>/__/auth/handler` no esté autorizado en el cliente OAuth de Google).
 */
export function elegirAuthDomain(
  dominioConfigurado: string,
  ubicacion: { hostname: string; host: string } | null,
  proxy: string | undefined,
): string {
  if (!ubicacion || proxy === "0") return dominioConfigurado;
  if (!ubicacion.host || HOSTS_LOCALES.has(ubicacion.hostname)) return dominioConfigurado;
  return ubicacion.host;
}

/**
 * Devuelve el Auth de Firebase. Lanza un error claro si falta la configuración
 * (variables NEXT_PUBLIC_FIREBASE_* en frontend/.env.local).
 */
export function getFirebaseAuth(): Auth {
  const apiKey = process.env.NEXT_PUBLIC_FIREBASE_API_KEY;
  const dominioConfigurado = process.env.NEXT_PUBLIC_FIREBASE_AUTH_DOMAIN;
  const projectId = process.env.NEXT_PUBLIC_FIREBASE_PROJECT_ID;

  if (!apiKey || !dominioConfigurado || !projectId) {
    throw new Error(
      "Falta la configuración de Firebase. Completá NEXT_PUBLIC_FIREBASE_API_KEY, NEXT_PUBLIC_FIREBASE_AUTH_DOMAIN y NEXT_PUBLIC_FIREBASE_PROJECT_ID en frontend/.env.local.",
    );
  }

  const authDomain = elegirAuthDomain(
    dominioConfigurado,
    typeof window === "undefined" ? null : window.location,
    process.env.NEXT_PUBLIC_FIREBASE_AUTH_PROXY,
  );

  const app = getApps().length > 0 ? getApp() : initializeApp({ apiKey, authDomain, projectId });
  const auth = getAuth(app);
  // Los correos (verificar la cuenta, cambiar la contraseña) y las páginas de Firebase, en español.
  auth.languageCode = "es";
  return auth;
}
