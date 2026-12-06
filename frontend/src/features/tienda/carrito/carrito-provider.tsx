"use client";

import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useRef,
  useState,
  useSyncExternalStore,
  type ReactNode,
} from "react";
import { useAuth } from "@/features/auth/auth-provider";
import { useSesion, type EstadoSesion } from "@/features/auth/use-sesion";
import {
  agregarLinea,
  descontarLineas,
  fijarCantidad,
  leerLineas,
  leerLineasEnServidor,
  MAX_CANTIDAD,
  suscribir,
} from "./almacen-local";
import {
  CARRITO_VACIO,
  consultarCarritoPublico,
  fusionarCarrito,
  obtenerCarrito,
  reemplazarCarrito,
  type CarritoDto,
  type LineaCarrito,
} from "./api";

export type EstadoDetalle =
  | { tipo: "cargando" }
  | { tipo: "error" }
  | { tipo: "listo"; carrito: CarritoDto; actualizando: boolean };

/** `cargando` mientras no se sabe el tipo de sesión; `servidor` solo con sesión de cuenta de cliente. */
export type ModoCarrito = "cargando" | "local" | "servidor";

export type ResultadoAgregarAlCarrito = { ok: true } | { ok: false; mensaje: string };

export type ValorCarrito = {
  sesion: EstadoSesion["estado"];
  recargarSesion: () => void;
  modo: ModoCarrito;
  /** Unidades en el carrito, o null si todavía no se sabe (carrito de la cuenta cargando). */
  unidades: number | null;
  detalle: EstadoDetalle;
  agregar: (varianteId: string, cantidad: number, tope?: number) => Promise<ResultadoAgregarAlCarrito>;
  /** Cantidad 0 = quitar. Si el servidor falla, rechaza con un Error con el mensaje para mostrar. */
  cambiarCantidad: (varianteId: string, cantidad: number) => Promise<void>;
  recargar: () => Promise<void>;
  /** El pedido se creó: el servidor ya vació el carrito de la cuenta. */
  vaciarTrasPedido: () => void;
  obtenerToken: () => Promise<string>;
};

export const MENSAJE_CARRITO_LLENO = "Tu carrito ya tiene 20 productos distintos. Quitá alguno para sumar otro.";
export const MENSAJE_ERROR_CARRITO = "No pudimos actualizar el carrito. Verificá tu conexión e intentá de nuevo.";

const CarritoContext = createContext<ValorCarrito | null>(null);

// ---------- Fusión: una sola vez por cuenta, aunque el efecto corra dos veces (StrictMode) ----------

const cargasEnCurso = new Map<string, Promise<CarritoDto>>();

/**
 * Trae el carrito de la cuenta. Si el navegador tiene un carrito, lo fusiona (`POST /carrito/fusionar`) y descuenta del
 * navegador lo fusionado; si no, `GET /carrito`. Mientras una carga está en curso para la misma cuenta, otra llamada
 * recibe la misma promesa: un segundo montaje (StrictMode, remontar el proveedor) nunca manda la fusión dos veces. Lo
 * fusionado se descuenta del navegador dentro de la misma promesa, así que una carga posterior ya no lo encuentra.
 */
export function cargarCarritoDeLaCuenta(clave: string, obtenerToken: () => Promise<string>): Promise<CarritoDto> {
  const enCurso = cargasEnCurso.get(clave);
  if (enCurso) return enCurso;
  const promesa = (async () => {
    const token = await obtenerToken();
    const locales = leerLineas();
    if (locales.length === 0) return obtenerCarrito(token);
    const carrito = await fusionarCarrito(token, locales);
    descontarLineas(locales);
    return carrito;
  })().finally(() => cargasEnCurso.delete(clave));
  cargasEnCurso.set(clave, promesa);
  return promesa;
}

// ---------- Proyección optimista ----------

const BLOQUEANTES = new Set(["sin_stock", "no_disponible"]);

/** El carrito con las cantidades que eligió la persona, mientras el servidor confirma (precios del último conocido). */
export function proyectarCarrito(carrito: CarritoDto, lineas: LineaCarrito[]): CarritoDto {
  const cantidades = new Map(lineas.map((l) => [l.varianteId, l.cantidad]));
  const items = carrito.items
    .filter((item) => cantidades.has(item.varianteId))
    .map((item) => {
      const pedida = cantidades.get(item.varianteId) ?? item.cantidad;
      const cantidad = item.cantidadMaxima > 0 ? Math.min(pedida, item.cantidadMaxima) : pedida;
      return { ...item, cantidad, subtotal: item.precio * cantidad };
    });
  const total = items.reduce((suma, item) => (BLOQUEANTES.has(item.problema ?? "") ? suma : suma + item.subtotal), 0);
  return { items, total, hayProblemas: items.some((item) => item.problema !== null) };
}

function lineasDe(carrito: CarritoDto): LineaCarrito[] {
  return carrito.items.map(({ varianteId, cantidad }) => ({ varianteId, cantidad }));
}

const sumarUnidades = (lineas: { cantidad: number }[]) => lineas.reduce((suma, l) => suma + l.cantidad, 0);

// ---------- Proveedor ----------

type EstadoLocal = { clave: string; error: boolean; carrito: CarritoDto | null };

type EstadoServidor = {
  uid: string | null;
  /** Número de la última respuesta aplicada y de la última pedida: si hay una más nueva en camino, `actualizando`. */
  aplicado: number;
  esperando: number;
  carrito: CarritoDto | null;
  error: boolean;
};

/**
 * Carrito de la tienda (S23.10). Sin sesión de cliente vive en el navegador; con sesión de cuenta de cliente, en el
 * servidor (al detectar la sesión se fusiona el del navegador). Se monta en el layout de /tienda.
 */
export function CarritoProvider({ children }: { children: ReactNode }) {
  const { estado: sesion, recargar: recargarSesion } = useSesion();
  const { user } = useAuth();
  const modo: ModoCarrito = sesion === "cliente" && user ? "servidor" : sesion === "cargando" ? "cargando" : "local";
  const uid = user ? (user.uid ?? "cliente") : null;

  // ----- Navegador -----
  const lineasLocales = useSyncExternalStore(suscribir, leerLineas, leerLineasEnServidor);
  const [intentoLocal, setIntentoLocal] = useState(0);
  const claveLocal = `${JSON.stringify(lineasLocales)}|${intentoLocal}`;
  const [local, setLocal] = useState<EstadoLocal>({ clave: "", error: false, carrito: null });

  useEffect(() => {
    if (modo !== "local" || lineasLocales.length === 0) return;
    const control = new AbortController();
    consultarCarritoPublico(lineasLocales, control.signal).then(
      (carrito) => {
        if (!control.signal.aborted) setLocal({ clave: claveLocal, error: false, carrito });
      },
      () => {
        if (!control.signal.aborted) setLocal((previo) => ({ clave: claveLocal, error: true, carrito: previo.carrito }));
      },
    );
    return () => control.abort();
  }, [modo, lineasLocales, claveLocal]);

  // ----- Cuenta de cliente -----
  const [servidor, setServidor] = useState<EstadoServidor>({
    uid: null,
    aplicado: 0,
    esperando: 0,
    carrito: null,
    error: false,
  });
  const secuencia = useRef(0);
  /** Últimas líneas pedidas para la cuenta (incluye cambios que el servidor todavía no confirmó). */
  const lineasDeseadas = useRef<LineaCarrito[]>([]);
  const cola = useRef<Promise<unknown>>(Promise.resolve());

  const aplicar = useCallback((cuenta: string, numero: number, carrito: CarritoDto) => {
    setServidor((previo) => {
      if (previo.uid === cuenta && numero < previo.esperando) return previo;
      lineasDeseadas.current = lineasDe(carrito);
      return {
        uid: cuenta,
        aplicado: numero,
        esperando: Math.max(numero, previo.uid === cuenta ? previo.esperando : 0),
        carrito,
        error: false,
      };
    });
  }, []);

  const obtenerToken = useCallback(
    () => (user ? user.getIdToken() : Promise.reject(new Error("No hay una sesión abierta."))),
    [user],
  );

  useEffect(() => {
    if (modo !== "servidor" || !uid) return;
    let activo = true;
    const numero = ++secuencia.current;
    cargarCarritoDeLaCuenta(uid, obtenerToken).then(
      (carrito) => {
        if (activo) aplicar(uid, numero, carrito);
      },
      () => {
        if (activo) setServidor((previo) => ({ ...previo, uid, error: true, esperando: previo.aplicado }));
      },
    );
    return () => {
      activo = false;
    };
  }, [modo, uid, obtenerToken, aplicar]);

  const recargar = useCallback(async () => {
    if (modo === "local") {
      setIntentoLocal((n) => n + 1);
      return;
    }
    if (modo !== "servidor" || !uid) return;
    const numero = ++secuencia.current;
    setServidor((previo) => (previo.uid === uid ? { ...previo, error: false, esperando: numero } : previo));
    try {
      aplicar(uid, numero, await cargarCarritoDeLaCuenta(uid, obtenerToken));
    } catch {
      setServidor((previo) => ({ ...previo, uid, error: true, esperando: previo.aplicado }));
    }
  }, [modo, uid, obtenerToken, aplicar]);

  const agregar = useCallback(
    async (varianteId: string, cantidad: number, tope: number = MAX_CANTIDAD): Promise<ResultadoAgregarAlCarrito> => {
      if (modo !== "servidor" || !uid) {
        const resultado = agregarLinea(varianteId, cantidad, tope);
        return resultado.ok ? { ok: true } : { ok: false, mensaje: MENSAJE_CARRITO_LLENO };
      }
      const numero = ++secuencia.current;
      setServidor((previo) => ({ ...previo, esperando: Math.max(previo.esperando, numero) }));
      try {
        const token = await obtenerToken();
        aplicar(uid, numero, await fusionarCarrito(token, [{ varianteId, cantidad: Math.min(cantidad, tope) }]));
        return { ok: true };
      } catch {
        setServidor((previo) => (previo.esperando === numero ? { ...previo, esperando: previo.aplicado } : previo));
        return { ok: false, mensaje: "No pudimos agregarlo al carrito. Verificá tu conexión e intentá de nuevo." };
      }
    },
    [modo, uid, obtenerToken, aplicar],
  );

  const cambiarCantidad = useCallback(
    async (varianteId: string, cantidad: number) => {
      if (modo !== "servidor" || !uid) {
        fijarCantidad(varianteId, cantidad);
        return;
      }
      const lineas = lineasDeseadas.current
        .map((l) => (l.varianteId === varianteId ? { varianteId, cantidad } : l))
        .filter((l) => l.cantidad > 0);
      lineasDeseadas.current = lineas;
      const numero = ++secuencia.current;
      setServidor((previo) => ({
        ...previo,
        esperando: numero,
        carrito: previo.carrito ? proyectarCarrito(previo.carrito, lineas) : previo.carrito,
      }));
      // De a un cambio por vez: el PUT reemplaza todo el carrito, así que el orden importa.
      const envio = cola.current.then(async () => {
        const token = await obtenerToken();
        // Cantidad 0 = quitar (contrato del PUT).
        const cuerpo = lineas.some((l) => l.varianteId === varianteId) ? lineas : [...lineas, { varianteId, cantidad: 0 }];
        return reemplazarCarrito(token, cuerpo);
      });
      cola.current = envio.catch(() => undefined);
      try {
        aplicar(uid, numero, await envio);
      } catch {
        await recargar();
        throw new Error(MENSAJE_ERROR_CARRITO);
      }
    },
    [modo, uid, obtenerToken, aplicar, recargar],
  );

  const vaciarTrasPedido = useCallback(() => {
    if (!uid) return;
    lineasDeseadas.current = [];
    const numero = ++secuencia.current;
    setServidor({ uid, aplicado: numero, esperando: numero, carrito: CARRITO_VACIO, error: false });
  }, [uid]);

  // ----- Lo que se ve -----
  let detalle: EstadoDetalle;
  let unidades: number | null;
  if (modo === "cargando") {
    detalle = { tipo: "cargando" };
    unidades = sumarUnidades(lineasLocales);
  } else if (modo === "local") {
    unidades = sumarUnidades(lineasLocales);
    if (lineasLocales.length === 0) detalle = { tipo: "listo", carrito: CARRITO_VACIO, actualizando: false };
    else if (local.clave === claveLocal && local.carrito && !local.error) {
      detalle = { tipo: "listo", carrito: local.carrito, actualizando: false };
    } else if (local.clave === claveLocal && local.error && !local.carrito) detalle = { tipo: "error" };
    else if (local.carrito) {
      detalle = {
        tipo: "listo",
        carrito: proyectarCarrito(local.carrito, lineasLocales),
        actualizando: local.clave !== claveLocal,
      };
    } else detalle = { tipo: "cargando" };
  } else if (servidor.uid !== uid || !servidor.carrito) {
    detalle = servidor.uid === uid && servidor.error ? { tipo: "error" } : { tipo: "cargando" };
    unidades = null;
  } else {
    detalle = { tipo: "listo", carrito: servidor.carrito, actualizando: servidor.esperando > servidor.aplicado };
    unidades = sumarUnidades(servidor.carrito.items);
  }

  const valor: ValorCarrito = {
    sesion,
    recargarSesion,
    modo,
    unidades,
    detalle,
    agregar,
    cambiarCantidad,
    recargar,
    vaciarTrasPedido,
    obtenerToken,
  };

  return <CarritoContext.Provider value={valor}>{children}</CarritoContext.Provider>;
}

/** El carrito de la tienda. Solo dentro de `CarritoProvider` (layout de /tienda). */
export function useCarrito(): ValorCarrito {
  const valor = useContext(CarritoContext);
  if (!valor) throw new Error("useCarrito debe usarse dentro de <CarritoProvider>.");
  return valor;
}

/** El carrito si hay un proveedor arriba (páginas de /tienda), o null en el resto de las páginas públicas. */
export function useCarritoOpcional(): ValorCarrito | null {
  return useContext(CarritoContext);
}

/** Unidades del carrito del navegador, para el encabezado fuera de /tienda (sin proveedor). */
export function useUnidadesLocales(): number {
  return sumarUnidades(useSyncExternalStore(suscribir, leerLineas, leerLineasEnServidor));
}
