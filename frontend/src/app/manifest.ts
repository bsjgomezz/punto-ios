import type { MetadataRoute } from "next";
import { COLOR_FONDO_APP, DESCRIPCION_APP, NOMBRE_APP } from "@/features/pwa/app";

/** Manifest de la app instalable (F12, S35a): arranca en el panel y usa el ícono A. */
export default function manifest(): MetadataRoute.Manifest {
  return {
    name: NOMBRE_APP,
    short_name: NOMBRE_APP,
    description: DESCRIPCION_APP,
    start_url: "/panel",
    scope: "/",
    display: "standalone",
    lang: "es",
    background_color: COLOR_FONDO_APP,
    theme_color: COLOR_FONDO_APP,
    icons: [
      { src: "/icons/icon-192.png", sizes: "192x192", type: "image/png", purpose: "any" },
      { src: "/icons/icon-512.png", sizes: "512x512", type: "image/png", purpose: "any" },
      { src: "/icons/icon-maskable-512.png", sizes: "512x512", type: "image/png", purpose: "maskable" },
    ],
  };
}
