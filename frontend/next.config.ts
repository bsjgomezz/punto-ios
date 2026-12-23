import type { NextConfig } from "next";

/*
 * Versión de cada build (F12, S35b): la página registra /sw.js?v=<versión>, así un build nuevo instala un service
 * worker nuevo y aparece el aviso "Hay una versión nueva". Se fija una sola vez por proceso (los procesos hijos del
 * build la heredan por el entorno).
 */
const versionApp = (process.env.PUNTOIOS_VERSION ||= Date.now().toString(36));

const nextConfig: NextConfig = {
  /* config options here */
  cacheComponents: true,
  env: { PUNTOIOS_VERSION: versionApp },
  // Portal público: el link lleva el código del cliente, así que no se filtra por Referer, no se indexa ni se cachea.
  async headers() {
    return [
      {
        source: "/seguimiento/:path*",
        headers: [
          { key: "Referrer-Policy", value: "no-referrer" },
          { key: "X-Robots-Tag", value: "noindex, nofollow" },
          { key: "Cache-Control", value: "no-store" },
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
