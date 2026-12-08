"use client";

import Link from "next/link";
import { IconoModulo } from "@/components/icono-modulo";
import { useMe } from "@/features/auth/use-me";

/** Acceso a Celulares en el panel: solo aparece si el rol puede ver los celulares en venta. */
export function LinkCelulares() {
  const me = useMe();
  if (me.kind !== "listo" || !me.me.permisos.includes("celulares.ver")) return null;

  return (
    <Link href="/celulares" className="panel-link">
      <IconoModulo nombre="celulares" />
      <span className="panel-link-name">Celulares</span>
      <span className="panel-link-hint">Fichas de los celulares en venta</span>
    </Link>
  );
}
