import type { NextConfig } from "next";

/*
 * Versión de cada build (F12, S35b): la página registra /sw.js?v=<versión>, así un build nuevo instala un service
 * worker nuevo y aparece el aviso "Hay una versión nueva". Se fija una sola vez por proceso (los procesos hijos del
 * build la heredan por el entorno).
 */
const versionApp = (process.env.PUNTOIOS_VERSION ||= Date.now().toString(36));

/*
 * Cabeceras de seguridad de todas las páginas. La CSP solo lleva lo que no puede romper nada: que otro sitio no meta la app en
 * un marco, sin plugins, sin cambiar la base de los enlaces y sin mandar formularios afuera. No restringe scripts, conexiones
 * ni marcos (Firebase, Google, el backend y los scripts del <head> los necesitan) y no se manda Cross-Origin-Opener-Policy:
 * cortaría la ventana de Google.
 */
const CABECERAS_DE_SEGURIDAD = [
  { key: "X-Content-Type-Options", value: "nosniff" },
  { key: "Referrer-Policy", value: "strict-origin-when-cross-origin" },
  { key: "Permissions-Policy", value: "camera=(), microphone=(), geolocation=(), payment=(), usb=()" },
  { key: "Content-Security-Policy", value: "frame-ancestors 'self'; object-src 'none'; base-uri 'self'; form-action 'self'" },
];

const nextConfig: NextConfig = {
  poweredByHeader: false,
  cacheComponents: true,
  env: { PUNTOIOS_VERSION: versionApp },
  async headers() {
    return [
      // Menos /__/*: es el ingreso con Google, lo sirve Firebase por el proxy de abajo y va tal cual.
      { source: "/((?!__/).*)", headers: CABECERAS_DE_SEGURIDAD },
      // Portal público: el link lleva el código del cliente, así que no se filtra por Referer, no se indexa ni se cachea.
      // Después de la general: si dos reglas dan la misma cabecera, vale la última.
      {
        source: "/seguimiento/:path*",
        headers: [
          { key: "Referrer-Policy", value: "no-referrer" },
          { key: "X-Robots-Tag", value: "noindex, nofollow" },
          { key: "Cache-Control", value: "no-store" },
        ],
      },
      // Testeo de un equipo: la única página que usa la cámara, el micrófono y los sensores.
      {
        source: "/testeo",
        headers: [
          {
            key: "Permissions-Policy",
            value: "camera=(self), microphone=(self), accelerometer=(self), gyroscope=(self), geolocation=(), payment=(), usb=()",
          },
          { key: "Referrer-Policy", value: "no-referrer" },
          { key: "X-Robots-Tag", value: "noindex, nofollow" },
        ],
      },
    ];
  },
  /*
   * Ingreso con Google en el mismo dominio (opción 3 de https://firebase.google.com/docs/auth/web/redirect-best-practices):
   * /__/auth/* se reenvía tal cual (GET y POST, sin 302) a <proyecto>.firebaseapp.com. src/lib/firebase/client.ts
   * usa el dominio de la app como authDomain, así iPhone no bloquea la vuelta de Google.
   */
  async rewrites() {
    const dominio = process.env.NEXT_PUBLIC_FIREBASE_AUTH_DOMAIN?.trim().replace(/^https?:\/\//, "").replace(/\/+$/, "");
    if (!dominio) return [];
    return [{ source: "/__/auth/:path*", destination: `https://${dominio}/__/auth/:path*` }];
  },
  // Ventas y Finanzas son una sola pantalla: los enlaces guardados a /ventas siguen andando.
  async redirects() {
    return [{ source: "/ventas", destination: "/finanzas", permanent: false }];
  },
  partialPrefetching: true,
  turbopack: {
    rules: {
      "*.css": {
        loaders: ["@tailwindcss/turbopack"],
        as: "*.css",
      },
    },
  },
};

export default nextConfig;
