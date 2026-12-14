"use client";

import Link from "next/link";
import { IconoModulo } from "@/components/icono-modulo";
import { useMe } from "@/features/auth/use-me";

/** Acceso a Proveedores en el panel: solo aparece con el permiso compras.ver. */
export function LinkProveedores() {
  const me = useMe();
  if (me.kind !== "listo" || !me.me.permisos.includes("compras.ver")) return null;

  return (
    <Link href="/proveedores" className="panel-link">
      <IconoModulo nombre="proveedores" />
      <span className="panel-link-name">Proveedores</span>
      <span className="panel-link-hint">Datos de tus proveedores</span>
    </Link>
  );
}
