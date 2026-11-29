import { RequireAuth } from "@/features/auth/require-auth";
import { CelularesPage } from "@/features/celulares/celulares-page";

export default function CelularesRoute() {
  return (
    <RequireAuth>
      <CelularesPage />
    </RequireAuth>
  );
}
