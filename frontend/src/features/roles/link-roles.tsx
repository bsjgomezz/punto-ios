"use client";

import Link from "next/link";
import { IconoModulo } from "@/components/icono-modulo";
import { useMe } from "@/features/auth/use-me";

/** Acceso a Roles en el panel: solo aparece si el rol puede ver roles y permisos. */
export function LinkRoles() {
  const me = useMe();
  if (me.kind !== "listo" || !me.me.permisos.includes("roles.ver")) return null;

  return (
    <Link href="/roles" className="panel-link">
      <IconoModulo nombre="roles" />
      <span className="panel-link-name">Roles y permisos</span>
      <span className="panel-link-hint">Definir quién puede hacer qué</span>
    </Link>
  );
}
