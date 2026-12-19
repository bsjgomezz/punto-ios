import { RequirePersonal } from "@/features/auth/require-personal";
import { CajaPage } from "@/features/finanzas/caja-page";

export default function CajaRoute() {
  return (
    <RequirePersonal>
      <CajaPage />
    </RequirePersonal>
  );
}
