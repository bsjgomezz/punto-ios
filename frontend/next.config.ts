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
