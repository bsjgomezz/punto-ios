import { Suspense } from "react";
import { RequireAuth } from "@/features/auth/require-auth";
import { CelularDetalle } from "@/features/celulares/celular-detalle";

async function Detalle({ params }: PageProps<"/celulares/[id]">) {
  const { id } = await params;
  return (
    <RequireAuth>
      <CelularDetalle id={id} />
    </RequireAuth>
  );
}

export default function CelularRoute(props: PageProps<"/celulares/[id]">) {
  return (
    <Suspense fallback={null}>
      <Detalle {...props} />
    </Suspense>
  );
}
