import { Suspense } from "react";
import { RequirePersonal } from "@/features/auth/require-personal";
import { CompraDetalle } from "@/features/compras/compra-detalle";

async function Detalle({ params }: PageProps<"/compras/[id]">) {
  const { id } = await params;
  return (
    <RequirePersonal>
      <CompraDetalle id={id} />
    </RequirePersonal>
  );
}

export default function CompraRoute(props: PageProps<"/compras/[id]">) {
  return (
    <Suspense fallback={null}>
      <Detalle {...props} />
    </Suspense>
  );
}
