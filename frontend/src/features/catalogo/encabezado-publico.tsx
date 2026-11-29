"use client";

import Link from "next/link";
import { useAuth } from "@/features/auth/auth-provider";

/** Encabezado de las páginas públicas: marca y accesos (seguimiento, y "Panel" si ya hay sesión o "Ingresar" si no). */
export function EncabezadoPublico() {
  const { status } = useAuth();
  return (
    <header className="cat-encabezado">
      <Link href="/" className="cat-logo">
        <span className="brand-mark" aria-hidden="true" />
        Punto iOS
      </Link>
      <nav aria-label="Principal">
        <ul className="cat-nav">
          <li>
            <Link href="/seguimiento">Seguí tu reparación</Link>
          </li>
          <li>
            {status === "signedIn" ? (
              <Link href="/panel" className="cat-nav-acceso">
                Panel
              </Link>
            ) : (
              <Link href="/ingresar" className="cat-nav-acceso">
                Ingresar
              </Link>
            )}
          </li>
        </ul>
      </nav>
    </header>
  );
}
