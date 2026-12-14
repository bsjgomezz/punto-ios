"use client";

import Link from "next/link";
import { IconoModulo } from "@/components/icono-modulo";
import { useMe } from "@/features/auth/use-me";

/** Acceso a Compras en el panel: solo aparece con el permiso compras.ver. */
export function LinkCompras() {
  const me = useMe();
  if (me.kind !== "listo" || !me.me.permisos.includes("compras.ver")) return null;

  return (
    <Link href="/compras" className="panel-link">
      <IconoModulo nombre="compras" />
      <span className="panel-link-name">Compras</span>
      <span className="panel-link-hint">Compras a proveedores</span>
    </Link>
  );
}
