"use client";

import { useEffect, useState } from "react";
import { useAuth } from "@/features/auth/auth-provider";
import type { EstadoMe } from "@/features/auth/use-me";
import { listarUsuarios } from "@/features/usuarios/api";

/**
 * Los DTO de finanzas traen solo el id del usuario (quién abrió o cerró la caja). Para mostrar un nombre: el propio
 * usuario se reconoce por `me`; los demás, si el rol puede ver usuarios (`usuarios.ver`), con la primera página del
 * listado (un local chico entra entero). Si no se sabe, `nombre()` devuelve "Otra persona".
 */
export function useNombresDeUsuarios(me: EstadoMe) {
  const { user } = useAuth();
  const [otros, setOtros] = useState<Map<string, string>>(() => new Map());
  const puedeVerUsuarios = me.kind === "listo" && me.me.permisos.includes("usuarios.ver");

  useEffect(() => {
    if (!user || !puedeVerUsuarios) return;
    const controller = new AbortController();
    user
      .getIdToken()
      .then((t) => listarUsuarios(t, 1, controller.signal))
      .then((pagina) => setOtros(new Map(pagina.items.map((u) => [u.id, u.nombre]))))
      .catch(() => {});
    return () => controller.abort();
  }, [user, puedeVerUsuarios]);

  return function nombre(usuarioId: string | null | undefined): string {
    if (!usuarioId) return "—";
    if (me.kind === "listo" && me.me.usuarioId === usuarioId) return me.me.nombre ?? "Vos";
    return otros.get(usuarioId) ?? "Otra persona";
  };
}
