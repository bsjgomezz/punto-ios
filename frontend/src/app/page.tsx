import type { Metadata } from "next";
import { CatalogoPublico } from "@/features/catalogo/catalogo-publico";
import { EncabezadoPublico } from "@/features/catalogo/encabezado-publico";
import { PiePublico } from "@/features/catalogo/pie-publico";
import "@/features/catalogo/catalogo.css";

export const metadata: Metadata = {
  title: "Punto iOS — iPhones revisados en San Justo",
  description: "Celulares revisados en nuestro taller de San Justo, Santa Fe. Consultá por WhatsApp.",
};

/** Página inicial: catálogo público de celulares (S23), sin cuenta. El sistema sigue en /ingresar y /panel. */
export default function CatalogoPage() {
  return (
    <div className="cat-pagina cat-pagina-amplia">
      <EncabezadoPublico />
      <main className="cat-principal">
        <CatalogoPublico />
      </main>
      <PiePublico />
    </div>
  );
}
