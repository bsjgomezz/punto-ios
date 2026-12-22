"use client";

import Link from "next/link";
import { IconoModulo } from "@/components/icono-modulo";
import { usePermisosDeSesion } from "@/features/auth/permisos-de-sesion";
import { pistaDeSeccion, seccionesPermitidas } from "./secciones";

/** Tarjetas del panel: cada sección abre la primera de sus pantallas que el usuario puede ver. */
export function SeccionesDelPanel() {
  const permisos = usePermisosDeSesion();
  if (!permisos) return null;

  return (
    <nav className="panel-nav" aria-label="Secciones">
      {seccionesPermitidas(permisos).map(({ seccion, pestanas }) => (
        <Link key={seccion.nombre} href={pestanas[0].ruta} className="panel-link">
          <IconoModulo nombre={seccion.icono} />
          <span className="panel-link-name">{seccion.nombre}</span>
          <span className="panel-link-hint">{pistaDeSeccion(seccion, pestanas)}</span>
        </Link>
      ))}
    </nav>
  );
}
