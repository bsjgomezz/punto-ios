"use client";

import Link from "next/link";
import { IconoModulo } from "@/components/icono-modulo";
import { useMe } from "@/features/auth/use-me";
import { PERMISOS_MOSTRADOR } from "./api";

/** Acceso al Mostrador en el panel: solo aparece con el permiso ventas_mostrador.registrar. */
export function LinkMostrador() {
  const me = useMe();
  if (me.kind !== "listo" || !me.me.permisos.includes(PERMISOS_MOSTRADOR.registrar)) return null;

  return (
    <Link href="/mostrador" className="panel-link">
      <IconoModulo nombre="mostrador" />
      <span className="panel-link-name">Mostrador</span>
      <span className="panel-link-hint">Venta rápida de accesorios y repuestos</span>
    </Link>
  );
}
