import type { Metadata } from "next";
import Link from "next/link";
import { RequirePersonal } from "@/features/auth/require-personal";
import { StatusBoard } from "@/features/sistema/status-board";
import { Marca } from "@/components/marca";

export const metadata: Metadata = {
  title: "Estado del sistema · Punto iOS",
  robots: { index: false, follow: false },
};

/** Estado del servidor y de la base (era la página inicial antes del catálogo público, S23). */
export default function EstadoPage() {
  return (
    <RequirePersonal>
      <main className="shell">
      <Marca>Taller y local de iPhone</Marca>
      <h1 className="hero-title">Punto iOS</h1>
      <p className="hero-lead">
        Reparaciones, ventas, stock y caja del local, en un solo lugar.
      </p>
      <p className="hero-actions">
        <Link className="btn" href="/ingresar">
          Ingresar
        </Link>
      </p>

      <StatusBoard />

      <p className="footnote">
        Esta pantalla confirma que el servidor y la base de datos responden.
      </p>
      </main>
    </RequirePersonal>
  );
}
