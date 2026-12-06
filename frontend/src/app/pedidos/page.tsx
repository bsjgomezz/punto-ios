import { RequirePersonal } from "@/features/auth/require-personal";
import { PedidosPage } from "@/features/pedidos/pedidos-page";

export default function PedidosRoute() {
  return (
    <RequirePersonal>
      <PedidosPage />
    </RequirePersonal>
  );
}
