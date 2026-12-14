import { RequirePersonal } from "@/features/auth/require-personal";
import { ComprasPage } from "@/features/compras/compras-page";

export default function ComprasRoute() {
  return (
    <RequirePersonal>
      <ComprasPage />
    </RequirePersonal>
  );
}
