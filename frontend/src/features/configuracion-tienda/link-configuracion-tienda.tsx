"use client";

import Link from "next/link";
import { IconoModulo } from "@/components/icono-modulo";
import { useMe } from "@/features/auth/use-me";

/** Acceso a la configuración de la tienda en el panel: solo aparece con `tienda.configurar`. */
export function LinkConfiguracionTienda() {
  const me = useMe();
  if (me.kind !== "listo" || !me.me.permisos.includes("tienda.configurar")) return null;

  return (
    <Link href="/configuracion-tienda" className="panel-link">
      <IconoModulo nombre="finanzas" />
      <span className="panel-link-name">Configuración de la tienda</span>
      <span className="panel-link-hint">Datos para cobrar por transferencia</span>
    </Link>
  );
}
