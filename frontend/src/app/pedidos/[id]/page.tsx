import { Suspense } from "react";
import { RequirePersonal } from "@/features/auth/require-personal";
import { PedidoDetalle } from "@/features/pedidos/pedido-detalle";

async function Detalle({ params }: PageProps<"/pedidos/[id]">) {
  const { id } = await params;
  return (
    <RequirePersonal>
      <PedidoDetalle id={id} />
    </RequirePersonal>
  );
}

export default function PedidoRoute(props: PageProps<"/pedidos/[id]">) {
  return (
    <Suspense fallback={null}>
      <Detalle {...props} />
    </Suspense>
  );
}
