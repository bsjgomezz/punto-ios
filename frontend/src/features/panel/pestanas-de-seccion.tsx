"use client";

import Link from "next/link";
import { usePermisosDeSesion } from "@/features/auth/permisos-de-sesion";
import { pestanasPermitidas, seccionDe, type RutaDePestana } from "./secciones";

/**
 * Pestañas de la sección a la que pertenece `ruta`, para las pantallas de lista (las fichas no las llevan). Son enlaces a
 * las pantallas que el usuario puede ver; con una sola no se muestran.
 */
export function PestanasDeSeccion({ ruta }: { ruta: RutaDePestana }) {
  const permisos = usePermisosDeSesion();
  if (!permisos) return null;
  const seccion = seccionDe(ruta);
  const pestanas = pestanasPermitidas(seccion, permisos);
  if (pestanas.length < 2) return null;

  return (
    <nav className="seccion-pestanas" aria-label={seccion.nombre}>
      {pestanas.map((p) => (
        <Link key={p.ruta} href={p.ruta} className="seccion-pestana" aria-current={p.ruta === ruta ? "page" : undefined}>
          {p.nombre}
        </Link>
      ))}
    </nav>
  );
}
