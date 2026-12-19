"use client";

import Link from "next/link";
import { IconoModulo } from "@/components/icono-modulo";
import { useMe } from "@/features/auth/use-me";
import { PERMISOS_FINANZAS } from "./api";

/** Acceso a la caja del día en el panel: solo aparece con el permiso caja.operar. */
export function LinkCaja() {
  const me = useMe();
  if (me.kind !== "listo" || !me.me.permisos.includes(PERMISOS_FINANZAS.caja)) return null;

  return (
    <Link href="/caja" className="panel-link">
      <IconoModulo nombre="caja" />
      <span className="panel-link-name">Caja</span>
      <span className="panel-link-hint">Abrir, ver el efectivo y cerrar la caja del día</span>
    </Link>
  );
}

/** Acceso a gastos y retiros en el panel: solo aparece con el permiso finanzas.ver. */
export function LinkGastos() {
  const me = useMe();
  if (me.kind !== "listo" || !me.me.permisos.includes(PERMISOS_FINANZAS.ver)) return null;

  return (
    <Link href="/finanzas/gastos" className="panel-link">
      <IconoModulo nombre="gastos" />
      <span className="panel-link-name">Gastos y retiros</span>
      <span className="panel-link-hint">Cargar gastos, retiros y transferencias entre cuentas</span>
    </Link>
  );
}

/** Acceso al resumen de finanzas en el panel: solo aparece con el permiso finanzas.ver. */
export function LinkFinanzas() {
  const me = useMe();
  if (me.kind !== "listo" || !me.me.permisos.includes(PERMISOS_FINANZAS.ver)) return null;

  return (
    <Link href="/finanzas" className="panel-link">
      <IconoModulo nombre="finanzas" />
      <span className="panel-link-name">Finanzas</span>
      <span className="panel-link-hint">Ganancia del período, ventas, gastos y saldo de cada cuenta</span>
    </Link>
  );
}
