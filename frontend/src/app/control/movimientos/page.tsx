import { RequirePersonal } from "@/features/auth/require-personal";
import { MovimientosPage } from "@/features/control/movimientos-page";

export default function MovimientosRoute() {
  return (
    <RequirePersonal>
      <MovimientosPage />
    </RequirePersonal>
  );
}
