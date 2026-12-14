"use client";

import Link from "next/link";
import { IconoModulo } from "@/components/icono-modulo";
import { useMe } from "@/features/auth/use-me";

/** Acceso a Repuestos en el panel: solo aparece si el rol puede consultar el stock del taller. */
export function LinkRepuestos() {
  const me = useMe();
  if (me.kind !== "listo" || !me.me.permisos.includes("repuestos.ver")) return null;

  return (
    <Link href="/repuestos" className="panel-link">
      <IconoModulo nombre="repuestos" />
      <span className="panel-link-name">Repuestos</span>
      <span className="panel-link-hint">Stock del taller</span>
    </Link>
  );
}
