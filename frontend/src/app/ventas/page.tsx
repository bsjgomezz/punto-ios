import { RequirePersonal } from "@/features/auth/require-personal";
import { VentasPage } from "@/features/ventas/ventas-page";

export default function VentasRoute() {
  return (
    <RequirePersonal>
      <VentasPage />
    </RequirePersonal>
  );
}
