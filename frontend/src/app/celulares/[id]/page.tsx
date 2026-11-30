import { Suspense } from "react";
import { RequirePersonal } from "@/features/auth/require-personal";
import { CelularDetalle } from "@/features/celulares/celular-detalle";

async function Detalle({ params }: PageProps<"/celulares/[id]">) {
  const { id } = await params;
  return (
    <RequirePersonal>
      <CelularDetalle id={id} />
    </RequirePersonal>
  );
}

export default function CelularRoute(props: PageProps<"/celulares/[id]">) {
  return (
    <Suspense fallback={null}>
      <Detalle {...props} />
    </Suspense>
  );
}
