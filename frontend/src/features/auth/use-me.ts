"use client";

import { useEffect, useState } from "react";
import { esFalloDeRed, guardarCopiaIdentidad, leerCopiaIdentidad } from "@/features/pwa/copia-identidad";
import { apiGetConReintentos } from "@/lib/api/client";
import { useAuth } from "./auth-provider";
import { permisosVigentes } from "./permisos";

export type UsuarioActual = {
  uid: string;
  email: string | null;
  emailVerificado: boolean;
  nombre: string | null;
  usuarioId: string | null;
  rol: string | null;
  permisos: string[];
  /** true si viene de la copia guardada porque no hubo red (F12): solo habilita ver el stock. */
  sinConexion?: boolean;
};

export type EstadoMe =
  | { kind: "cargando" }
  | { kind: "listo"; me: UsuarioActual }
  | { kind: "error"; status: number | null };

/**
 * Perfil del usuario en el servidor (rol y permisos). La UI lo usa solo para mostrar u ocultar acciones.
 * Cada respuesta buena se guarda; si el pedido falla por red se usa esa copia (`sinConexion: true`), nunca ante un 401/403.
 */
export function useMe(): EstadoMe {
  const { user } = useAuth();
  const [estado, setEstado] = useState<EstadoMe>({ kind: "cargando" });

  useEffect(() => {
    if (!user) return;
    const controller = new AbortController();

    user
      .getIdToken()
      .then((token) => apiGetConReintentos<UsuarioActual>("/api/v1/me", token, controller.signal))
      .then((me) => {
        guardarCopiaIdentidad(user.uid, me);
        setEstado({ kind: "listo", me: { ...me, permisos: permisosVigentes(me) } });
      })
      .catch((error: unknown) => {
        if (controller.signal.aborted) return;
        const copia = esFalloDeRed(error) ? leerCopiaIdentidad(user.uid) : null;
        if (copia) {
          setEstado({ kind: "listo", me: copia });
          return;
        }
        const status = typeof error === "object" && error !== null && "status" in error ? Number((error as { status: unknown }).status) : null;
        setEstado({ kind: "error", status });
      });

    return () => controller.abort();
  }, [user]);

  return estado;
}
