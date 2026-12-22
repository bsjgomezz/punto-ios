"use client";

import Link from "next/link";
import { IconoModulo } from "@/components/icono-modulo";
import { useMe } from "@/features/auth/use-me";
import { PERMISOS_FINANZAS } from "@/features/finanzas/api";

/** Acceso a Ventas en el panel: solo aparece con el permiso finanzas.ver. */
export function LinkVentas() {
  const me = useMe();
  if (me.kind !== "listo" || !me.me.permisos.includes(PERMISOS_FINANZAS.ver)) return null;

  return (
    <Link href="/ventas" className="panel-link">
      <IconoModulo nombre="ventas" />
      <span className="panel-link-name">Ventas</span>
      <span className="panel-link-hint">Qué vendiste cada día, en el local y por la web, y cuánto te dejó</span>
    </Link>
  );
}
