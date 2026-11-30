import { Suspense } from "react";
import { RequirePersonal } from "@/features/auth/require-personal";
import { OrdenDetalle } from "@/features/reparaciones/orden-detalle";

async function Detalle({ params }: PageProps<"/reparaciones/[id]">) {
  const { id } = await params;
  return (
    <RequirePersonal>
      <OrdenDetalle id={id} />
    </RequirePersonal>
  );
}

export default function OrdenRoute(props: PageProps<"/reparaciones/[id]">) {
  return (
    <Suspense fallback={null}>
      <Detalle {...props} />
    </Suspense>
  );
}
