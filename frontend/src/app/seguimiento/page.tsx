import type { Metadata } from "next";
import { IngresarCodigo } from "@/features/portal/ingresar-codigo";

export const metadata: Metadata = {
  title: "Seguimiento · Punto iOS",
  robots: { index: false, follow: false },
  referrer: "no-referrer",
};

/** Entrada al portal sin link: el cliente escribe el código que le dimos. */
export default function SeguimientoIngresarPage() {
  return (
    <main className="shell shell-narrow">
      <p className="brand">
        <span className="brand-mark" aria-hidden="true" />
        Punto iOS
      </p>
      <h1 className="page-title">Seguimiento de tus equipos</h1>
      <p className="hero-lead">Con tu código podés ver el estado de tus reparaciones, sin necesidad de crear una cuenta.</p>
      <IngresarCodigo />
    </main>
  );
}
