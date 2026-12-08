import type { Metadata } from "next";
import { EncabezadoPublico } from "@/features/catalogo/encabezado-publico";
import { PiePublico } from "@/features/catalogo/pie-publico";
import { IngresarCodigo } from "@/features/portal/ingresar-codigo";
import "@/features/catalogo/catalogo.css";

export const metadata: Metadata = {
  title: "Seguimiento · Punto iOS",
  robots: { index: false, follow: false },
  referrer: "no-referrer",
};

/** Entrada al portal sin link: el cliente escribe el código que le dimos. */
export default function SeguimientoIngresarPage() {
  return (
    <div className="cat-pagina">
      <EncabezadoPublico />
      <main className="cat-principal cat-principal-angosto">
        <h1 className="page-title">Seguimiento de tus equipos</h1>
        <p className="hero-lead">
          Con tu código podés ver el estado de tus reparaciones, sin necesidad
          de crear una cuenta.
        </p>
        <IngresarCodigo />
      </main>
      <PiePublico />
    </div>
  );
}
