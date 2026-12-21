import { RequirePersonal } from "@/features/auth/require-personal";
import { CanjesPage } from "@/features/canjes/panel/canjes-page";
import "@/features/canjes/canje.css";

export default function CanjesRoute() {
  return (
    <RequirePersonal>
      <CanjesPage />
    </RequirePersonal>
  );
}
