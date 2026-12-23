import { RequirePersonal } from "@/features/auth/require-personal";
import { VentasDeHoyPage } from "@/features/mostrador/ventas-de-hoy-page";

export default function VentasDeHoyRoute() {
  return (
    <RequirePersonal>
      <VentasDeHoyPage />
    </RequirePersonal>
  );
}
