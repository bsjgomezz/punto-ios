import { RequirePersonal } from "@/features/auth/require-personal";
import { FinanzasPage } from "@/features/finanzas/finanzas-page";

export default function FinanzasRoute() {
  return (
    <RequirePersonal>
      <FinanzasPage />
    </RequirePersonal>
  );
}
