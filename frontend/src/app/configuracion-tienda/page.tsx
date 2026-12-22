import { RequirePersonal } from "@/features/auth/require-personal";
import { DatosParaTransferirPage } from "@/features/configuracion-tienda/datos-para-transferir-page";

export default function ConfiguracionTiendaRoute() {
  return (
    <RequirePersonal>
      <DatosParaTransferirPage />
    </RequirePersonal>
  );
}
