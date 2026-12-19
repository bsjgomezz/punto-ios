import { RequirePersonal } from "@/features/auth/require-personal";
import { GastosPage } from "@/features/finanzas/gastos-page";

export default function GastosRoute() {
  return (
    <RequirePersonal>
      <GastosPage />
    </RequirePersonal>
  );
}
