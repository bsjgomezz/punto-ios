import { RequirePersonal } from "@/features/auth/require-personal";
import { TableroPage } from "@/features/control/tablero-page";

export default function ControlRoute() {
  return (
    <RequirePersonal>
      <TableroPage />
    </RequirePersonal>
  );
}
