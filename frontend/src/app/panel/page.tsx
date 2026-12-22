import Link from "next/link";
import { IconoModulo } from "@/components/icono-modulo";
import { LinkAccesorios } from "@/features/accesorios/link-accesorios";
import { RequirePersonal } from "@/features/auth/require-personal";
import { ServerIdentity } from "@/features/auth/server-identity";
import { SessionBar } from "@/features/auth/session-bar";
import { TuCuenta } from "@/features/auth/tu-cuenta";
import { LinkCanjes } from "@/features/canjes/panel/link-canjes";
import { LinkCelulares } from "@/features/celulares/link-celulares";
import { LinkCompras } from "@/features/compras/link-compras";
import { LinkConfiguracionTienda } from "@/features/configuracion-tienda/link-configuracion-tienda";
import { LinkControl } from "@/features/control/link-control";
import { LinkCaja, LinkFinanzas, LinkGastos } from "@/features/finanzas/link-caja";
import { LinkMostrador } from "@/features/mostrador/link-mostrador";
import { LinkPedidos } from "@/features/pedidos/link-pedidos";
import { LinkProveedores } from "@/features/proveedores/link-proveedores";
import { LinkRepuestos } from "@/features/repuestos/link-repuestos";
import { LinkRoles } from "@/features/roles/link-roles";
import { LinkUsuarios } from "@/features/usuarios/link-usuarios";
import { LinkVentas } from "@/features/ventas/link-ventas";
import { Marca } from "@/components/marca";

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
            <p className="hero-lead">
              Recibí equipos, seguí las reparaciones y encontrá a tus clientes.
            </p>

            <nav className="panel-nav" aria-label="Secciones">
              <Link href="/clientes" className="panel-link">
                <IconoModulo nombre="clientes" />
                <span className="panel-link-name">Clientes</span>
                <span className="panel-link-hint">Buscar y registrar clientes</span>
              </Link>
              <Link href="/reparaciones" className="panel-link">
                <IconoModulo nombre="reparaciones" />
                <span className="panel-link-name">Reparaciones</span>
                <span className="panel-link-hint">Recibir equipos y ver las órdenes</span>
              </Link>
              <LinkMostrador />
              <LinkCaja />
              <LinkCelulares />
              <LinkAccesorios />
              <LinkRepuestos />
              <LinkCompras />
              <LinkProveedores />
              <LinkVentas />
              <LinkFinanzas />
              <LinkGastos />
              <LinkControl />
              <LinkPedidos />
              <LinkCanjes />
              <Link href="/notificaciones" className="panel-link">
                <IconoModulo nombre="notificaciones" />
                <span className="panel-link-name">Notificaciones</span>
                <span className="panel-link-hint">Avisos de presupuestos y reparaciones</span>
              </Link>
              <LinkConfiguracionTienda />
              <LinkUsuarios />
              <LinkRoles />
            </nav>

            <ServerIdentity />
          </div>

          <TuCuenta />
        </div>
      </main>
    </RequirePersonal>
  );
}
