"use client";

import Link from "next/link";
import { TrazoModulo } from "@/components/icono-modulo";
import { usePermisosDeSesion } from "@/features/auth/permisos-de-sesion";
import { AJUSTES, pestanasPermitidas } from "./secciones";

/** Ruedita de la barra de arriba: abre la primera pantalla de Ajustes que el usuario puede ver; sin ninguna no aparece. */
export function EnlaceAjustes() {
  const permisos = usePermisosDeSesion();
  const primera = permisos ? pestanasPermitidas(AJUSTES, permisos)[0] : undefined;
  if (!primera) return null;

  return (
    <Link href={primera.ruta} className="notif-boton" aria-label={AJUSTES.nombre} title={AJUSTES.nombre}>
      <TrazoModulo nombre={AJUSTES.icono} tamano={20} />
    </Link>
  );
}
