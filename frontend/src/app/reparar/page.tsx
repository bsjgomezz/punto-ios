import type { Metadata } from "next";
import { EncabezadoPublico } from "@/features/catalogo/encabezado-publico";
import { PiePublico } from "@/features/catalogo/pie-publico";
import { SolicitarReparacionForm } from "@/features/catalogo/solicitar-reparacion-form";
import "@/features/catalogo/catalogo.css";

export const metadata: Metadata = {
  title: "Solicitá tu reparación — Punto iOS",
  description: "Contanos qué le pasa a tu equipo y te escribimos por WhatsApp para coordinar cuándo traerlo.",
};

/** Pedido público sin cuenta (S23.4): mismo marco visual que el catálogo. */
export default function RepararPage() {
  return (
    <div className="cat-pagina">
      <EncabezadoPublico />
      <main className="cat-principal">
        <div className="cat-cabecera">
          <h1 className="cat-titular cat-titular-formulario">Solicitá tu reparación</h1>
          <p className="cat-bajada">
            Contanos qué le pasa a tu equipo y te escribimos por WhatsApp para coordinar cuándo traerlo.
          </p>
        </div>
        <SolicitarReparacionForm />
      </main>
      <PiePublico />
    </div>
  );
}
