import type { Metadata } from "next";
import { Suspense } from "react";
import { PortalSeguimiento } from "@/features/portal/portal-seguimiento";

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
export default function SeguimientoRoute(props: PageProps<"/seguimiento/[codigo]">) {
  return (
    <main className="shell shell-narrow">
      <p className="brand">
        <span className="brand-mark" aria-hidden="true" />
        Punto iOS
      </p>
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
  );
}
