import { Suspense } from "react";
import { RequirePersonal } from "@/features/auth/require-personal";
import { ClienteDetalle } from "@/features/clientes/cliente-detalle";

async function Detalle({ params }: PageProps<"/clientes/[id]">) {
  const { id } = await params;
  return (
    <RequirePersonal>
      <ClienteDetalle id={id} />
    </RequirePersonal>
  );
}

export default function ClienteRoute(props: PageProps<"/clientes/[id]">) {
  return (
    <Suspense fallback={null}>
      <Detalle {...props} />
    </Suspense>
  );
}
