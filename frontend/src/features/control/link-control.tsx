"use client";

import Link from "next/link";
import { IconoModulo } from "@/components/icono-modulo";
import { useMe } from "@/features/auth/use-me";
import { PERMISOS_CONTROL } from "./api";

export function LinkControl() {
  const me = useMe();
  if (me.kind !== "listo" || !me.me.permisos.includes(PERMISOS_CONTROL.ver)) return null;

  return (
    <Link href="/control" className="panel-link">
      <IconoModulo nombre="control" />
      <span className="panel-link-name">Control del taller</span>
      <span className="panel-link-hint">Tablero, uso de repuestos e historial de stock</span>
    </Link>
  );
}
