import Link from "next/link";
import { Marca } from "@/components/marca";

/**
 * Contenido de la pantalla "Sin conexión" (F12): lo usan la página estática `/sin-conexion` (la que devuelve el service
 * worker) y las pantallas del personal que no se pueden ver con la sesión guardada sin internet.
 */
export function ContenidoSinConexion() {
  return (
    <main className="shell shell-narrow">
      <Marca />
      <h1 className="page-title">Sin conexión</h1>
      <p className="hero-lead">Esta pantalla no se guardó para verla sin internet.</p>
      <div className="hero-actions form-actions">
        <Link className="btn" href="/repuestos">
          Repuestos
        </Link>
        <Link className="btn btn-quiet" href="/accesorios">
          Accesorios
        </Link>
      </div>
    </main>
  );
}
