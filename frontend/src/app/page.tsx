import type { Metadata } from "next";
import { CatalogoPublico } from "@/features/catalogo/catalogo-publico";
import { EncabezadoPublico } from "@/features/catalogo/encabezado-publico";
import { PiePublico } from "@/features/catalogo/pie-publico";
import { ComentariosDeClientes } from "@/features/comentarios/comentarios-de-clientes";
import { CarritoProvider } from "@/features/tienda/carrito/carrito-provider";
import "@/features/catalogo/catalogo.css";
import "@/features/comentarios/comentarios.css";

export const metadata: Metadata = {
  title: "Punto iOS — iPhones revisados en San Justo",
  description: "Celulares revisados en nuestro taller de San Justo, Santa Fe. Consultá por WhatsApp.",
};

/**
 * Página inicial: catálogo público de celulares (S23), sin cuenta. Los iPhones se agregan al carrito de la tienda.
 * Debajo, los comentarios de clientes. El sistema sigue en /ingresar y /panel.
 */
export default function CatalogoPage() {
  return (
    <CarritoProvider>
      <div className="cat-pagina cat-pagina-amplia">
        <EncabezadoPublico />
        <main className="cat-principal">
          {/* En su propio bloque: la barra de filtros queda fija mientras se ve el catálogo, no sobre los comentarios. */}
          <div>
            <CatalogoPublico />
          </div>
          <ComentariosDeClientes />
        </main>
        <PiePublico />
      </div>
    </CarritoProvider>
  );
}
