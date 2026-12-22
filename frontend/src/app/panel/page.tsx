import { Marca } from "@/components/marca";
import { RequirePersonal } from "@/features/auth/require-personal";
import { ServerIdentity } from "@/features/auth/server-identity";
import { SessionBar } from "@/features/auth/session-bar";
import { TuCuenta } from "@/features/auth/tu-cuenta";
import { ParaHacerHoy } from "@/features/panel/para-hacer-hoy";
import { SeccionesDelPanel } from "@/features/panel/secciones-del-panel";

/** Inicio del personal: lo que hay para hacer, las secciones que cada uno puede ver y, con menos peso, su cuenta. */
export default function PanelPage() {
  return (
    <RequirePersonal>
      <main className="shell shell-wide">
        <header className="panel-head">
          <Marca />
          <SessionBar />
        </header>

        <div className="panel-layout">
          <div>
            <h1 className="page-title">Panel</h1>
            <ParaHacerHoy />
            <SeccionesDelPanel />
            <ServerIdentity />
          </div>

          <TuCuenta />
        </div>
      </main>
    </RequirePersonal>
  );
}
