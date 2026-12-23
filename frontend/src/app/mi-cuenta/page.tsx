import type { Metadata } from "next";
import { Suspense } from "react";
import { MiCuenta } from "@/features/cuenta/mi-cuenta";
import "@/features/catalogo/catalogo.css";
import "@/features/cuenta/cuenta.css";
import "@/features/canjes/canje.css";
import "@/features/comentarios/comentarios.css";

export const metadata: Metadata = {
  title: "Mi cuenta — Punto iOS",
  description: "Tus datos y accesos a Punto iOS.",
  robots: { index: false, follow: false },
};

/**
 * La cuenta lee `?pestana=` con useSearchParams: es un dato de cada solicitud, así que va dentro de un Suspense
 * (Next 16 con cacheComponents). Igual la pantalla depende de la sesión del navegador.
 */
export default function MiCuentaPage() {
  return (
    <Suspense
      fallback={
        <p className="gate-message" role="status">
          Cargando tu cuenta…
        </p>
      }
    >
      <MiCuenta />
    </Suspense>
  );
}
