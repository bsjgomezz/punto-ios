"use client";

import Link from "next/link";
import { IconoModulo } from "@/components/icono-modulo";
import { useMe } from "@/features/auth/use-me";

/** Acceso a Usuarios en el panel: solo aparece si el rol puede ver usuarios. */
export function LinkUsuarios() {
  const me = useMe();
  if (me.kind !== "listo" || !me.me.permisos.includes("usuarios.ver")) return null;

  return (
    <Link href="/usuarios" className="panel-link">
      <IconoModulo nombre="usuarios" />
      <span className="panel-link-name">Usuarios</span>
      <span className="panel-link-hint">Registrar al personal y asignar roles</span>
    </Link>
  );
}
