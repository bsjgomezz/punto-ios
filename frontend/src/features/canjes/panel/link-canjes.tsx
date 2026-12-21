"use client";

import Link from "next/link";
import { IconoModulo } from "@/components/icono-modulo";
import { useMe } from "@/features/auth/use-me";

/** Acceso a Canjes en el panel: solo aparece si el rol puede ver las solicitudes de canje. */
export function LinkCanjes() {
  const me = useMe();
  if (me.kind !== "listo" || !me.me.permisos.includes("canjes.ver")) return null;

  return (
    <Link href="/canjes" className="panel-link">
      <IconoModulo nombre="celulares" />
      <span className="panel-link-name">Canjes</span>
      <span className="panel-link-hint">Solicitudes de canje de iPhones para cotizar</span>
    </Link>
  );
}
