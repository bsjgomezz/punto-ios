import { Suspense } from "react";
import { RequirePersonal } from "@/features/auth/require-personal";
import { AccesorioDetalle } from "@/features/accesorios/accesorio-detalle";

async function Detalle({ params }: PageProps<"/accesorios/[id]">) {
  const { id } = await params;
  return (
    <RequirePersonal>
      <AccesorioDetalle id={id} />
    </RequirePersonal>
  );
}

export default function AccesorioRoute(props: PageProps<"/accesorios/[id]">) {
  return (
    <Suspense fallback={null}>
      <Detalle {...props} />
    </Suspense>
  );
}
