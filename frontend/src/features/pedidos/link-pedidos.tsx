"use client";

import Link from "next/link";
import { useMe } from "@/features/auth/use-me";

/** Acceso a Pedidos en el panel: solo aparece si el rol puede ver los pedidos de la tienda. */
export function LinkPedidos() {
  const me = useMe();
  if (me.kind !== "listo" || !me.me.permisos.includes("pedidos.ver")) return null;

  return (
    <Link href="/pedidos" className="panel-link">
      <span className="panel-link-name">Pedidos</span>
      <span className="panel-link-hint">Pedidos de la tienda para preparar y entregar</span>
    </Link>
  );
}
