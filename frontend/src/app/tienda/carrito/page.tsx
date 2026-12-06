import type { Metadata } from "next";
import { BackLink } from "@/components/back-link";
import { EncabezadoPublico } from "@/features/catalogo/encabezado-publico";
import { PiePublico } from "@/features/catalogo/pie-publico";
import { PaginaCarrito } from "@/features/tienda/carrito/pagina-carrito";
import "@/features/catalogo/catalogo.css";
import "@/features/tienda/tienda.css";

export const metadata: Metadata = {
  title: "Tu carrito — Punto iOS",
  description: "Los accesorios que elegiste en la tienda de Punto iOS.",
  robots: { index: false, follow: false },
};

/** Carrito de la tienda (S23.10). No lee params ni searchParams: todo sale del navegador o de la cuenta. */
export default function CarritoPage() {
  return (
    <div className="cat-pagina">
      <EncabezadoPublico />
      <main className="cat-principal car-principal">
        <BackLink href="/tienda">Seguir comprando</BackLink>
        <PaginaCarrito />
      </main>
      <PiePublico />
    </div>
  );
}
