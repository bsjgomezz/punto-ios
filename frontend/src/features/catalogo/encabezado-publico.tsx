"use client";

import Link from "next/link";
import { useSesion } from "@/features/auth/use-sesion";

/** Encabezado de las páginas públicas: marca y accesos según el tipo de sesión. */
export function EncabezadoPublico() {
  const { estado } = useSesion();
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
            <Link href={acceso.href} className="cat-nav-acceso">
              {acceso.texto}
            </Link>
          </li>
        </ul>
      </nav>
    </header>
  );
}
