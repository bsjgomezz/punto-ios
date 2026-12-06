"use client";

import Link from "next/link";
import { useSesion, type EstadoSesion } from "@/features/auth/use-sesion";
import { useCarritoOpcional, useUnidadesLocales } from "@/features/tienda/carrito/carrito-provider";

/** "Carrito, 1 unidad" / "Carrito, 3 unidades"; sin unidades (o sin saber cuántas), solo "Carrito". */
export function nombreDelCarrito(unidades: number | null): string {
  if (!unidades) return "Carrito";
  return `Carrito, ${unidades} ${unidades === 1 ? "unidad" : "unidades"}`;
}

/**
 * Encabezado de las páginas públicas: marca, accesos según el tipo de sesión y el carrito. En /tienda (con
 * `CarritoProvider`) la sesión y las unidades salen del proveedor; en el resto de las páginas, de la sesión propia y del
 * carrito del navegador (con cuenta de cliente el carrito vive en el servidor: ahí no se muestra la cantidad).
 */
export function EncabezadoPublico() {
  const carrito = useCarritoOpcional();
  return carrito ? (
    <Encabezado estado={carrito.sesion} unidades={carrito.unidades} />
  ) : (
    <EncabezadoSinCarrito />
  );
}

function EncabezadoSinCarrito() {
  const { estado } = useSesion();
  const unidadesLocales = useUnidadesLocales();
  return <Encabezado estado={estado} unidades={estado === "cliente" ? null : unidadesLocales} />;
}

function Encabezado({ estado, unidades }: { estado: EstadoSesion["estado"]; unidades: number | null }) {
  const acceso =
    estado === "personal"
      ? { href: "/panel", texto: "Panel" }
      : estado === "cliente"
        ? { href: "/mi-cuenta", texto: "Mi cuenta" }
        : { href: "/ingresar", texto: "Ingresar" };

  return (
    <header className="cat-encabezado">
      <Link href="/" className="cat-logo">
        <span className="brand-mark" aria-hidden="true" />
        Punto iOS
      </Link>
      <nav aria-label="Principal">
        <ul className="cat-nav">
          <li>
            <Link href="/tienda">Accesorios</Link>
          </li>
          <li>
            <Link href="/seguimiento">Seguí tu reparación</Link>
          </li>
          <li>
            <Link href="/reparar">Solicitá tu reparación</Link>
          </li>
          <li>
            <Link href="/tienda/carrito" className="cat-nav-carrito" aria-label={nombreDelCarrito(unidades)}>
              Carrito
              {unidades ? (
                <span className="cat-nav-insignia" aria-hidden="true">
                  {unidades}
                </span>
              ) : null}
            </Link>
          </li>
          <li>
            <Link href={acceso.href} className="cat-nav-acceso">
              {acceso.texto}
            </Link>
          </li>
        </ul>
      </nav>
    </header>
  );
}
