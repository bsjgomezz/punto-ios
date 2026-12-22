import { RequirePersonal } from "@/features/auth/require-personal";
import { UsoPage } from "@/features/control/uso-page";

export default function UsoRoute() {
  return (
    <RequirePersonal>
      <UsoPage />
    </RequirePersonal>
  );
}
