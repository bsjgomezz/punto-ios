import type { Metadata } from "next";
import { ContenidoSinConexion } from "@/features/pwa/contenido-sin-conexion";

export const metadata: Metadata = {
  title: "Sin conexión · Punto iOS",
  robots: { index: false, follow: false },
};

/**
 * Página estática que el service worker guarda al instalarse (F12, S35b) y muestra cuando no hay red y la pantalla
 * pedida no se guardó antes.
 */
export default function SinConexionPage() {
  return <ContenidoSinConexion />;
}
