"use client";

import Link from "next/link";
import { usePermisosDeSesion } from "@/features/auth/permisos-de-sesion";
import { pestanaMarcada, pestanasPermitidas, seccionDe, type RutaDePestana } from "./secciones";

/**
 * Pestañas de la sección a la que pertenece `ruta`, para las pantallas de lista (las fichas no las llevan). Son enlaces a
 * las pantallas que el usuario puede ver; con una sola no se muestran. En una pantalla que se abre desde otra pestaña
 * queda marcada esa otra, pero no como página actual (`aria-current="true"`).
 */
export function PestanasDeSeccion({ ruta }: { ruta: RutaDePestana }) {
  const permisos = usePermisosDeSesion();
  if (!permisos) return null;
  const seccion = seccionDe(ruta);
  const pestanas = pestanasPermitidas(seccion, permisos);
  if (pestanas.length < 2) return null;
  const marcada = pestanaMarcada(ruta, permisos);

  return (
    <nav className="seccion-pestanas" aria-label={seccion.nombre}>
      {pestanas.map((p) => (
        <Link
          key={p.ruta}
          href={p.ruta}
          className="seccion-pestana"
          aria-current={p.ruta !== marcada ? undefined : p.ruta === ruta ? "page" : "true"}
        >
          {p.nombre}
        </Link>
      ))}
    </nav>
  );
}
