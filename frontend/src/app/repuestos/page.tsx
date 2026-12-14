import { RequirePersonal } from "@/features/auth/require-personal";
import { AccesoriosPage } from "@/features/accesorios/accesorios-page";
import { SECCION_REPUESTOS } from "@/features/accesorios/seccion";

export default function RepuestosRoute() {
  return (
    <RequirePersonal>
      <AccesoriosPage seccion={SECCION_REPUESTOS} />
    </RequirePersonal>
  );
}
