"use client";

import Link from "next/link";
import { IconoModulo } from "@/components/icono-modulo";
import { useMe } from "@/features/auth/use-me";

/** Acceso a Accesorios en el panel: solo aparece si el rol puede ver los accesorios y su stock. */
export function LinkAccesorios() {
  const me = useMe();
  if (me.kind !== "listo" || !me.me.permisos.includes("accesorios.ver")) return null;

  return (
    <Link href="/accesorios" className="panel-link">
      <IconoModulo nombre="accesorios" />
      <span className="panel-link-name">Accesorios</span>
      <span className="panel-link-hint">Productos, variantes y stock</span>
    </Link>
  );
}
