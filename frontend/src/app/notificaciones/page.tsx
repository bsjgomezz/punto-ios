import { RequirePersonal } from "@/features/auth/require-personal";
import { NotificacionesPage } from "@/features/notificaciones/notificaciones-page";

export default function NotificacionesRoute() {
  return (
    <RequirePersonal>
      <NotificacionesPage />
    </RequirePersonal>
  );
}
