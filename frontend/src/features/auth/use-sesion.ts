"use client";

import { useCallback, useEffect, useState } from "react";
import { esFalloDeRed, leerCopiaIdentidad } from "@/features/pwa/copia-identidad";
import { apiGetConReintentos } from "@/lib/api/client";
import { rutaPropia } from "@/lib/ruta-propia";
import { useAuth } from "./auth-provider";
import { useMemoriaDeSesion } from "./memoria-de-sesion";

export type SesionPersonal = {
  tipo: "personal";
  nombre: string;
  rol: string;
  permisos: string[];
  /**
   * true si el servidor no respondió por falta de red y la sesión sale de la última identidad guardada (F12, S35d).
   * Con ella solo se ven las listas de Accesorios y Repuestos; el resto muestra la pantalla de sin conexión.
   */
  sinConexion?: boolean;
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
  "/accesorios",
  "/caja",
  "/canjes",
  "/comentarios",
  "/configuracion-tienda",
  "/control",
  "/finanzas",
  "/mostrador",
  "/pedidos",
  "/ventas",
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

const empiezaCon = (direccion: string, ruta: string) =>
  direccion === ruta || ["/", "?", "#"].some((sigue) => direccion.startsWith(ruta + sigue));

/** ¿Es una pantalla del personal? */
export const esRutaDelPanel = (direccion: string) => RUTAS_DEL_PANEL.some((ruta) => empiezaCon(direccion, ruta));

/** Evita redirecciones abiertas: solo rutas de este sitio y del panel. */
export function rutaInternaSegura(volver: unknown): string | null {
  const direccion = rutaPropia(volver);
  return direccion !== null && esRutaDelPanel(direccion) ? direccion : null;
}

/** Después de ingresar: los clientes van a su cuenta; el personal vuelve a donde iba. */
export function destinoTrasIngresar(sesion: Sesion | null, volver?: string | null): string {
  if (sesion?.tipo === "cliente") return "/mi-cuenta";
  return rutaInternaSegura(volver) ?? "/panel";
}

/**
 * Un cliente vuelve a la página pública de donde vino (p. ej. `/tienda/carrito`, S23.10): solo de este sitio, que no sea del
 * panel ni `/ingresar`. Si no, a su cuenta.
 */
export function destinoDelCliente(volver?: string | null): string {
  const direccion = rutaPropia(volver);
  if (direccion === null || empiezaCon(direccion, "/ingresar") || rutaInternaSegura(direccion) !== null) return "/mi-cuenta";
  return direccion;
}

/** Sesión del personal armada con la última identidad guardada de ese uid (F12, S35d); null si no hay. */
function sesionSinConexion(uid: string | null | undefined): SesionPersonal | null {
  const copia = leerCopiaIdentidad(uid);
  if (!copia?.rol) return null;
  return {
    tipo: "personal",
    nombre: copia.nombre ?? copia.email ?? "",
    rol: copia.rol,
    permisos: copia.permisos,
    sinConexion: true,
  };
}

/**
 * Tipo de sesión del backend. Mientras Firebase o `/sesion` responden, `estado` es `cargando`.
 * Ante cualquier error (servidor caído, 401, respuesta rara) queda en `error`: nunca habilita el panel por accidente
 * y tampoco manda a ingresar, porque Firebase ya tiene la sesión y eso armaría un ida y vuelta sin fin.
 * Única excepción (F12): si falla por red y hay una identidad del personal guardada para ese uid, queda `personal`
 * con `sinConexion: true`, que solo deja ver el stock.
 * La sesión del personal ya confirmada se reusa un rato (`crearMemoriaDeSesion`); `recargar` siempre consulta.
 */
type ResultadoInterno = EstadoSesion & { clave: string };

export function useSesion(): ResultadoSesion {
  const { status, user } = useAuth();
  const memoria = useMemoriaDeSesion();
  const [version, setVersion] = useState(0);
  const recargar = useCallback(() => {
    memoria?.olvidar();
    setVersion((n) => n + 1);
  }, [memoria]);

  const fase = status === "signedIn" && user ? "con-sesion" : status === "loading" ? "cargando" : "sin-sesion";
  // Con el uid: si en otra pestaña ingresa otra persona, Firebase cambia la cuenta acá sin pasar por "sin sesión" y la
  // respuesta de la anterior no puede valer ni un instante.
  const clave = `${fase}|${user?.uid ?? ""}|${version}`;
  const [resultado, setResultado] = useState<ResultadoInterno>(() => {
    const guardada = fase === "con-sesion" ? memoria?.leer(user?.uid) : null;
    if (guardada) return { clave, estado: "personal", sesion: guardada };
    return { clave, estado: fase === "sin-sesion" ? "sin-sesion" : "cargando", sesion: null };
  });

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
    const guardada = memoria?.leer(user.uid);
    const consulta = guardada
      ? Promise.resolve<Sesion>(guardada)
      : user
          .getIdToken()
          .then((token: string) => consultarSesion(token, controller.signal))
          .then((sesion) => {
            if (activo && sesion.tipo === "personal") memoria?.guardar(user.uid, sesion);
            return sesion;
          });
    consulta
      .then((sesion) => {
        if (activo) setResultado({ clave, estado: sesion.tipo, sesion });
      })
      .catch((error: unknown) => {
        if (!activo || controller.signal.aborted) return;
        const copia = esFalloDeRed(error) ? sesionSinConexion(user.uid) : null;
        setResultado(copia ? { clave, estado: "personal", sesion: copia } : { clave, estado: "error", sesion: null });
      });

    return () => {
      activo = false;
      controller.abort();
    };
  }, [clave, fase, memoria, user]);

  return { estado: vigente.estado, sesion: vigente.sesion, recargar };
}
