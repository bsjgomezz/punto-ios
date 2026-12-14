"use client";

import { useCallback, useEffect, useState } from "react";
import { apiGetConReintentos } from "@/lib/api/client";
import { useAuth } from "./auth-provider";

export type SesionPersonal = {
  tipo: "personal";
  nombre: string;
  rol: string;
  permisos: string[];
};

export type SesionCliente = {
  tipo: "cliente";
  email: string;
  nombre: string | null;
};

export type Sesion = SesionPersonal | SesionCliente;

export type EstadoSesion = {
  estado: "cargando" | "sin-sesion" | "error" | "personal" | "cliente";
  sesion: Sesion | null;
};

export type ResultadoSesion = EstadoSesion & { recargar: () => void };

/** Rutas del panel. `volver` solo se acepta si apunta a una de ellas. */
const RUTAS_DEL_PANEL = [
  "/panel",
  "/clientes",
  "/reparaciones",
  "/celulares",
  "/notificaciones",
  "/usuarios",
  "/estado",
  "/roles",
  "/repuestos",
  "/compras",
  "/proveedores",
];

function esSesion(valor: unknown): valor is Sesion {
  if (!valor || typeof valor !== "object") return false;
  const dato = valor as Record<string, unknown>;
  if (dato.tipo === "personal") {
    return (
      typeof dato.nombre === "string" &&
      typeof dato.rol === "string" &&
      Array.isArray(dato.permisos) &&
      dato.permisos.every((permiso) => typeof permiso === "string")
    );
  }
  if (dato.tipo === "cliente") {
    return typeof dato.email === "string" && (dato.nombre === null || typeof dato.nombre === "string");
  }
  return false;
}

/** Consulta `/sesion`. La respuesta se valida antes de decidir qué interfaz mostrar. */
export async function consultarSesion(token: string, signal?: AbortSignal): Promise<Sesion> {
  const respuesta = await apiGetConReintentos<unknown>("/api/v1/sesion", token, signal);
  if (!esSesion(respuesta)) throw new Error("La respuesta de la sesión no es válida.");
  return respuesta;
}

/** Evita redirecciones abiertas: solo rutas relativas internas del panel. */
export function rutaInternaSegura(volver: string | null | undefined): string | null {
  if (!volver || !volver.startsWith("/") || volver.startsWith("//") || volver.includes("\\")) return null;
  return RUTAS_DEL_PANEL.some(
    (ruta) => volver === ruta || volver.startsWith(`${ruta}/`) || volver.startsWith(`${ruta}?`),
  )
    ? volver
    : null;
}

/** Después de ingresar: los clientes van a su cuenta; el personal vuelve a donde iba. */
export function destinoTrasIngresar(sesion: Sesion | null, volver?: string | null): string {
  if (sesion?.tipo === "cliente") return "/mi-cuenta";
  return rutaInternaSegura(volver) ?? "/panel";
}

/**
 * Tipo de sesión del backend. Mientras Firebase o `/sesion` responden, `estado` es `cargando`.
 * Ante cualquier error (servidor caído, 401, respuesta rara) queda en `error`: nunca habilita el panel por accidente
 * y tampoco manda a ingresar, porque Firebase ya tiene la sesión y eso armaría un ida y vuelta sin fin.
 */
type ResultadoInterno = EstadoSesion & { clave: string };

export function useSesion(): ResultadoSesion {
  const { status, user } = useAuth();
  const [version, setVersion] = useState(0);
  const recargar = useCallback(() => setVersion((n) => n + 1), []);

  const fase = status === "signedIn" && user ? "con-sesion" : status === "loading" ? "cargando" : "sin-sesion";
  const clave = `${fase}|${version}`;
  const [resultado, setResultado] = useState<ResultadoInterno>(() => ({
    clave,
    estado: fase === "sin-sesion" ? "sin-sesion" : "cargando",
    sesion: null,
  }));

  // Mientras no esté la respuesta, la fase decide: nunca mostramos el panel "por si acaso".
  const vigente: ResultadoInterno =
    resultado.clave === clave
      ? resultado
      : {
          clave,
          estado: fase === "sin-sesion" ? "sin-sesion" : "cargando",
          sesion: null,
        };

  useEffect(() => {
    if (fase !== "con-sesion" || !user) return;

    const controller = new AbortController();
    let activo = true;
    user
      .getIdToken()
      .then((token: string) => consultarSesion(token, controller.signal))
      .then((sesion) => {
        if (activo) setResultado({ clave, estado: sesion.tipo, sesion });
      })
      .catch(() => {
        if (activo && !controller.signal.aborted) setResultado({ clave, estado: "error", sesion: null });
      });

    return () => {
      activo = false;
      controller.abort();
    };
  }, [clave, fase, user]);

  return { estado: vigente.estado, sesion: vigente.sesion, recargar };
}
