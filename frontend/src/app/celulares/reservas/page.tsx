import { RequirePersonal } from "@/features/auth/require-personal";
import { ReservasPage } from "@/features/celulares/reservas-page";

export default function ReservasRoute() {
  return (
    <RequirePersonal>
      <ReservasPage />
    </RequirePersonal>
  );
}
