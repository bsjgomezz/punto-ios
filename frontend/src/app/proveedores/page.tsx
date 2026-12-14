import { RequirePersonal } from "@/features/auth/require-personal";
import { ProveedoresPage } from "@/features/proveedores/proveedores-page";

export default function ProveedoresRoute() {
  return (
    <RequirePersonal>
      <ProveedoresPage />
    </RequirePersonal>
  );
}
