"use client";

import type { ReactNode } from "react";
import { BackLink } from "@/components/back-link";
import { useAuth } from "@/features/auth/auth-provider";
import { useVentaEnCurso } from "./venta-guardada";

/** El botón de volver de una ficha: con una venta a medio cargar lleva a ella; si no, a `href`. */
export function VolverDeLaFicha({ href, children }: { href: string; children: ReactNode }) {
  const { user } = useAuth();
  const hayVenta = useVentaEnCurso(user?.uid).lineas.length > 0;
  return hayVenta ? <BackLink href="/mostrador">Volver a la venta</BackLink> : <BackLink href={href}>{children}</BackLink>;
}
