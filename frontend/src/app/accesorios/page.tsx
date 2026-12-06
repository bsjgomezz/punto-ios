import { RequirePersonal } from "@/features/auth/require-personal";
import { AccesoriosPage } from "@/features/accesorios/accesorios-page";

export default function AccesoriosRoute() {
  return (
    <RequirePersonal>
      <AccesoriosPage />
    </RequirePersonal>
  );
}
