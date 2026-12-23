import { RequirePersonal } from "@/features/auth/require-personal";
import { ComentariosPage } from "@/features/comentarios/comentarios-page";
import "@/features/comentarios/comentarios.css";

export default function ComentariosRoute() {
  return (
    <RequirePersonal>
      <ComentariosPage />
    </RequirePersonal>
  );
}
