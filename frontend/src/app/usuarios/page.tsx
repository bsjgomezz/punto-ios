import { RequireAuth } from "@/features/auth/require-auth";
import { UsuariosPage } from "@/features/usuarios/usuarios-page";

export default function UsuariosRoute() {
  return (
    <RequireAuth>
      <UsuariosPage />
    </RequireAuth>
  );
}
