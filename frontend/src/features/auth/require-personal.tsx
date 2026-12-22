"use client";

import { useEffect, useRef, type ReactNode } from "react";
import { usePathname, useRouter } from "next/navigation";
import { AvisoConexion } from "@/features/pwa/aviso-conexion";
import { ContenidoSinConexion } from "@/features/pwa/contenido-sin-conexion";
import { useConexion } from "@/features/pwa/use-conexion";
import { PermisosDeSesionContext } from "./permisos-de-sesion";
import { SesionNoVerificada } from "./sesion-no-verificada";
import { useSesion } from "./use-sesion";

/** Únicas pantallas que se ven con la sesión guardada sin conexión (F12, S35d): las listas de stock. */
const RUTAS_SIN_CONEXION = ["/accesorios", "/repuestos"];

/**
 * Protege TODAS las pantallas internas. Mientras se averigua el tipo de sesión no se muestra nada del panel:
 * ni el menú, ni los datos, ni un marco. La seguridad real la aplica el backend con el token.
 * Arriba de cada pantalla del personal va la franja de conexión (S35c) y adentro ya se saben los permisos.
 */
export function RequirePersonal({ children }: { children: ReactNode }) {
  const router = useRouter();
  const pathname = usePathname();
  const { estado, sesion, recargar } = useSesion();
  const conexion = useConexion();
  const sinConexion = estado === "personal" && sesion?.tipo === "personal" && sesion.sinConexion === true;

  useEffect(() => {
    if (estado === "sin-sesion") {
      router.replace(`/ingresar?volver=${encodeURIComponent(pathname || "/panel")}`);
    } else if (estado === "cliente") {
      router.replace("/mi-cuenta");
    }
  }, [estado, pathname, router]);

  // Con la sesión guardada, al volver la conexión se confirma de nuevo con el servidor (una vez por regreso).
  const conexionAnterior = useRef(conexion);
  useEffect(() => {
    const volvio = conexionAnterior.current !== "en-linea" && conexion === "en-linea";
    conexionAnterior.current = conexion;
    if (volvio && sinConexion) recargar();
  }, [conexion, sinConexion, recargar]);

  if (estado === "error") {
    return (
      <>
        <AvisoConexion />
        <SesionNoVerificada onReintentar={recargar} />
      </>
    );
  }

  if (estado !== "personal") {
    return (
      <p className="gate-message" role="status">
        Verificando tu sesión…
      </p>
    );
  }

  if (sinConexion && !RUTAS_SIN_CONEXION.includes(pathname ?? "")) {
    return (
      <>
        <AvisoConexion />
        <ContenidoSinConexion />
      </>
    );
  }

  return (
    <>
      <AvisoConexion />
      <PermisosDeSesionContext.Provider value={sesion?.tipo === "personal" ? sesion.permisos : null}>
        {children}
      </PermisosDeSesionContext.Provider>
    </>
  );
}
