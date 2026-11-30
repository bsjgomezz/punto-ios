import { RequirePersonal } from "@/features/auth/require-personal";
import { ReparacionesPage } from "@/features/reparaciones/reparaciones-page";

export default function ReparacionesRoute() {
  return (
    <RequirePersonal>
      <ReparacionesPage />
    </RequirePersonal>
  );
}
