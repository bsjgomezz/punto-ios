import type { Metadata } from "next";
import { Suspense } from "react";
import { EncabezadoPublico } from "@/features/catalogo/encabezado-publico";
import { PiePublico } from "@/features/catalogo/pie-publico";
import { PortalSeguimiento } from "@/features/portal/portal-seguimiento";
import "@/features/catalogo/catalogo.css";
import "@/features/comentarios/comentarios.css";

export const metadata: Metadata = {
  title: "Seguimiento · Punto iOS",
  robots: { index: false, follow: false },
  referrer: "no-referrer",
};

function decodificar(valor: string): string {
  try {
    return decodeURIComponent(valor).trim();
  } catch {
    return valor.trim();
  }
}

async function Portal({ params }: PageProps<"/seguimiento/[codigo]">) {
  const { codigo } = await params;
  return <PortalSeguimiento codigo={decodificar(codigo)} />;
}

/** Destino del link que reciben los clientes: portal público, sin cuenta. */
export default function SeguimientoRoute(
  props: PageProps<"/seguimiento/[codigo]">,
) {
  return (
    <div className="cat-pagina">
      <EncabezadoPublico />
      <main className="cat-principal cat-principal-angosto">
        <Suspense
          fallback={
            <p className="gate-message" role="status">
              Cargando tus equipos…
            </p>
          }
        >
          <Portal {...props} />
        </Suspense>
      </main>
      <PiePublico />
    </div>
  );
}
