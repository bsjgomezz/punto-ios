import { RequirePersonal } from "@/features/auth/require-personal";
import { ClientesPage } from "@/features/clientes/clientes-page";

export default function ClientesRoute() {
  return (
    <RequirePersonal>
      <ClientesPage />
    </RequirePersonal>
  );
}
