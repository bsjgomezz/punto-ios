import { RequirePersonal } from "@/features/auth/require-personal";
import { CelularesPage } from "@/features/celulares/celulares-page";

export default function CelularesRoute() {
  return (
    <RequirePersonal>
      <CelularesPage />
    </RequirePersonal>
  );
}
