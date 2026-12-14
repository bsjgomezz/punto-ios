import { Suspense } from "react";
import { RequirePersonal } from "@/features/auth/require-personal";
import { AccesorioDetalle } from "@/features/accesorios/accesorio-detalle";
import { SECCION_REPUESTOS } from "@/features/accesorios/seccion";

async function Detalle({ params }: PageProps<"/repuestos/[id]">) {
  const { id } = await params;
  return (
    <RequirePersonal>
      <AccesorioDetalle id={id} seccion={SECCION_REPUESTOS} />
    </RequirePersonal>
  );
}

export default function RepuestoRoute(props: PageProps<"/repuestos/[id]">) {
  return (
    <Suspense fallback={null}>
      <Detalle {...props} />
    </Suspense>
  );
}
