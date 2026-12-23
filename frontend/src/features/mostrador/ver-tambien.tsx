"use client";

import Link from "next/link";
import { pantallasDeAdentro } from "@/features/panel/secciones";

/** Los listados completos, ya filtrados (los leen `/celulares` y `/accesorios` con `useLlegadaFiltrada`). */
export const VER_TAMBIEN: Record<string, { texto: string; href: string }[]> = {
  "/celulares": [
    { texto: "Celulares reservados", href: "/celulares?estado=reservado" },
    { texto: "Vendidos", href: "/celulares?estado=vendido" },
    { texto: "Ocultos", href: "/celulares?estado=oculto" },
    { texto: "Para volver a publicar", href: "/celulares?pendiente=publicar" },
    { texto: "Todos los celulares", href: "/celulares?ver=todos" },
  ],
  "/accesorios": [{ texto: "Todos los accesorios", href: "/accesorios?ver=todos" }],
};

/** Lo que no está para vender ahora. Solo los listados que el rol puede ver. */
export function VerTambien({ permisos }: { permisos: readonly string[] }) {
  const enlaces = pantallasDeAdentro("/mostrador", permisos).flatMap((p) => VER_TAMBIEN[p.ruta] ?? []);
  if (enlaces.length === 0) return null;
  return (
    <nav className="vender-ver-tambien" aria-labelledby="vender-ver-tambien">
      <h2 id="vender-ver-tambien">Ver también</h2>
      <ul>
        {enlaces.map(({ texto, href }) => (
          <li key={href}>
            <Link href={href} className="btn btn-quiet">
              {texto}
            </Link>
          </li>
        ))}
      </ul>
    </nav>
  );
}
