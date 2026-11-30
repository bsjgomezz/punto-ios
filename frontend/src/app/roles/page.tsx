import { RequirePersonal } from "@/features/auth/require-personal";
import { RolesPage } from "@/features/roles/roles-page";
import "@/features/roles/roles.css";

export default function RolesRoute() {
  return (
    <RequirePersonal>
      <RolesPage />
    </RequirePersonal>
  );
}
