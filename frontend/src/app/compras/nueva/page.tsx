import { RequirePersonal } from "@/features/auth/require-personal";
import { NuevaCompraPage } from "@/features/compras/nueva-compra-page";

export default function NuevaCompraRoute() {
  return (
    <RequirePersonal>
      <NuevaCompraPage />
    </RequirePersonal>
  );
}
