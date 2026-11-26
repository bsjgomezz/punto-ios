import Link from "next/link";
import { RequireAuth } from "@/features/auth/require-auth";
import { ServerIdentity } from "@/features/auth/server-identity";
import { SessionBar } from "@/features/auth/session-bar";
import { LinkUsuarios } from "@/features/usuarios/link-usuarios";

export default function PanelPage() {
  return (
    <RequireAuth>
      <main className="shell">
        <header className="panel-head">
          <p className="brand">
            <span className="brand-mark" aria-hidden="true" />
            Punto iOS
          </p>
          <SessionBar />
        </header>

        <h1 className="page-title">Panel</h1>
        <p className="hero-lead">
          Recibí equipos, seguí las reparaciones y encontrá a tus clientes.
        </p>

        <nav className="panel-nav" aria-label="Secciones">
          <Link href="/clientes" className="panel-link">
            <span className="panel-link-name">Clientes</span>
            <span className="panel-link-hint">Buscar y registrar clientes</span>
          </Link>
          <Link href="/reparaciones" className="panel-link">
            <span className="panel-link-name">Reparaciones</span>
            <span className="panel-link-hint">Recibir equipos y ver las órdenes</span>
          </Link>
          <Link href="/notificaciones" className="panel-link">
            <span className="panel-link-name">Notificaciones</span>
            <span className="panel-link-hint">Avisos de presupuestos y reparaciones</span>
          </Link>
          <LinkUsuarios />
        </nav>

        <ServerIdentity />
      </main>
    </RequireAuth>
  );
}
