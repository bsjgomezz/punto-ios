import { Suspense } from "react";
import { RequirePersonal } from "@/features/auth/require-personal";
import { CanjeDetalle } from "@/features/canjes/panel/canje-detalle";
import "@/features/canjes/canje.css";

async function Detalle({ params }: PageProps<"/canjes/[id]">) {
  const { id } = await params;
  return (
    <RequirePersonal>
      <CanjeDetalle id={id} />
    </RequirePersonal>
  );
}

export default function CanjeRoute(props: PageProps<"/canjes/[id]">) {
  return (
    <Suspense fallback={null}>
      <Detalle {...props} />
    </Suspense>
  );
}
