import { RequirePersonal } from "@/features/auth/require-personal";
import { MostradorPage } from "@/features/mostrador/mostrador-page";

export default function MostradorRoute() {
  return (
    <RequirePersonal>
      <MostradorPage />
    </RequirePersonal>
  );
}
