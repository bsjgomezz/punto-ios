import { RequirePersonal } from "@/features/auth/require-personal";
import { ControlPage } from "@/features/control/control-page";

export default function ControlRoute() {
  return (
    <RequirePersonal>
      <ControlPage />
    </RequirePersonal>
  );
}
