import { RequireAuth } from "@/features/auth/require-auth";
import { NotificacionesPage } from "@/features/notificaciones/notificaciones-page";

export default function NotificacionesRoute() {
  return (
    <RequireAuth>
      <NotificacionesPage />
    </RequireAuth>
  );
}
