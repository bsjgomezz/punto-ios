import { RequirePersonal } from "@/features/auth/require-personal";
import { UsuariosPage } from "@/features/usuarios/usuarios-page";

export default function UsuariosRoute() {
  return (
    <RequirePersonal>
      <UsuariosPage />
    </RequirePersonal>
  );
}
