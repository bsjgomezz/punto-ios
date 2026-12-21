import type { Metadata } from "next";
import { Suspense } from "react";
import { PlanCanje } from "@/features/canjes/plan-canje";
import { EncabezadoPublico } from "@/features/catalogo/encabezado-publico";
import { PiePublico } from "@/features/catalogo/pie-publico";
import "@/features/catalogo/catalogo.css";
import "@/features/canjes/canje.css";

const BAJADA = "Entregá tu iPhone usado como parte de pago de uno de la tienda. Cargá sus datos y te mandamos una oferta.";

export const metadata: Metadata = {
  title: "Plan canje — Punto iOS",
  description: BAJADA,
};

/** Plan canje: mismo marco visual que el catálogo y /reparar. `PlanCanje` lee `?equipo=`, por eso va en un Suspense. */
export default function PlanCanjePage() {
  return (
    <div className="cat-pagina">
      <EncabezadoPublico />
      <main className="cat-principal">
        <div className="cat-cabecera">
          <h1 className="cat-titular cat-titular-formulario">Plan canje</h1>
          <p className="cat-bajada">{BAJADA}</p>
        </div>
        <Suspense
          fallback={
            <p className="cat-aviso" role="status">
              Cargando…
            </p>
          }
        >
          <PlanCanje />
        </Suspense>
      </main>
      <PiePublico />
    </div>
  );
}
