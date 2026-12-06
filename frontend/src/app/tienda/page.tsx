import type { Metadata } from "next";
import { Suspense } from "react";
import { EncabezadoPublico } from "@/features/catalogo/encabezado-publico";
import { PiePublico } from "@/features/catalogo/pie-publico";
import { CabeceraTienda, GrillaCargando, TiendaPublica } from "@/features/tienda/tienda-publica";
import "@/features/catalogo/catalogo.css";
import "@/features/tienda/tienda.css";

export const metadata: Metadata = {
  title: "Accesorios para iPhone — Punto iOS",
  description: "Cargadores, cables, fundas y vidrios templados para tu iPhone en San Justo, Santa Fe. Consultá por WhatsApp.",
};

/**
 * Tienda pública de accesorios (S23.9), sin cuenta. Lee `?modelo=` con useSearchParams: es un dato de cada solicitud,
 * así que va dentro de un Suspense (Next 16 con cacheComponents); mientras tanto se ve el título y la grilla vacía. Los
 * datos se piden desde el navegador, como en el catálogo de celulares.
 */
export default function TiendaPage() {
  return (
    <div className="cat-pagina cat-pagina-amplia">
      <EncabezadoPublico />
      <main className="cat-principal">
        <Suspense
          fallback={
            <>
              <CabeceraTienda />
              <GrillaCargando />
            </>
          }
        >
          <TiendaPublica />
        </Suspense>
      </main>
      <PiePublico />
    </div>
  );
}
