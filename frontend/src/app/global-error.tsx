"use client";

import { useEffect } from "react";
import { reintentar } from "@/features/sistema/reintentar";
import "./globals.css";

/**
 * Falló hasta el marco de la app (app/layout.tsx): esta página lo reemplaza entero, así que no usa nada de él. Por si tampoco
 * llegan los estilos, los colores de base van en línea.
 */
export default function ErrorGeneral({ error, retry }: { error: unknown; retry: () => void }) {
  useEffect(() => {
    console.error(error);
  }, [error]);

  return (
    <html lang="es">
      <body style={{ backgroundColor: "#15121c", color: "#efeaf8" }}>
        <title>Algo salió mal · Punto iOS</title>
        <main className="shell shell-narrow">
          <p className="brand">
            <span className="brand-mark" aria-hidden="true" />
            Punto iOS
          </p>
          <h1 className="page-title">Algo salió mal</h1>
          <p className="hero-lead">
            La app no se pudo mostrar. Lo que ya habías guardado no se perdió: probá de nuevo o volvé a entrar en un rato.
          </p>
          <div className="hero-actions form-actions">
            <button type="button" className="btn" onClick={() => reintentar(error, retry)}>
              Reintentar
            </button>
            {/* Con carga completa: el navegador interno de la app es parte de lo que falló. */}
            {/* eslint-disable-next-line @next/next/no-html-link-for-pages */}
            <a className="btn btn-quiet" href="/">
              Volver al inicio
            </a>
          </div>
        </main>
      </body>
    </html>
  );
}
