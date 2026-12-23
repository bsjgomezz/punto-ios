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
  agregarCelular as agregarCelularLocal,
  agregarLinea,
  descontarCelulares,
  descontarLineas,
  fijarCantidad,
  leerCelulares,
  leerCelularesEnServidor,
  leerLineas,
  leerLineasEnServidor,
  MAX_CANTIDAD,
  MAX_LINEAS,
  quitarCelular as quitarCelularLocal,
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

/**
 * `cargando` mientras no se sabe el tipo de sesión; `servidor` solo con sesión de cuenta de cliente; `sin-verificar` si hay una
 * sesión abierta pero el servidor no contestó de quién es (503, 429, sin internet): su carrito puede tener cosas, así que no
 * se muestra vacío ni el del navegador como si fuera ese.
 */
export type ModoCarrito = "cargando" | "local" | "servidor" | "sin-verificar";

export type ResultadoAgregarAlCarrito = { ok: true } | { ok: false; mensaje: string };

export type ValorCarrito = {
  sesion: EstadoSesion["estado"];
  recargarSesion: () => void;
  modo: ModoCarrito;
  /** Unidades en el carrito (cada iPhone es una), o null si todavía no se sabe (carrito de la cuenta cargando). */
  unidades: number | null;
  detalle: EstadoDetalle;
  agregar: (varianteId: string, cantidad: number, tope?: number) => Promise<ResultadoAgregarAlCarrito>;
  /** Cantidad 0 = quitar. Si el servidor falla, rechaza con un Error con el mensaje para mostrar. */
  cambiarCantidad: (varianteId: string, cantidad: number) => Promise<void>;
  /** Suma un iPhone: siempre una unidad, repetirlo no cambia nada. */
  agregarCelular: (celularId: string) => Promise<ResultadoAgregarAlCarrito>;
  /** Si el servidor falla, rechaza con un Error con el mensaje para mostrar. */
  quitarCelular: (celularId: string) => Promise<void>;
  tieneCelular: (celularId: string) => boolean;
  recargar: () => Promise<void>;
  /** El pedido se creó: el servidor ya vació el carrito de la cuenta. */
  vaciarTrasPedido: () => void;
  obtenerToken: () => Promise<string>;
};

export const MENSAJE_CARRITO_LLENO = "Tu carrito ya tiene 20 productos distintos. Quitá alguno para sumar otro.";
export const MENSAJE_ERROR_CARRITO = "No pudimos actualizar el carrito. Verificá tu conexión e intentá de nuevo.";
export const MENSAJE_IPHONE_NO_DISPONIBLE = "Este iPhone ya no está disponible: se vendió o se reservó recién.";
const MENSAJE_ERROR_AL_AGREGAR = "No pudimos agregarlo al carrito. Verificá tu conexión e intentá de nuevo.";

const CarritoContext = createContext<ValorCarrito | null>(null);

// ---------- Fusión: una sola vez por cuenta, aunque el efecto corra dos veces (StrictMode) ----------

const cargasEnCurso = new Map<string, Promise<CarritoDto>>();

const estaLleno = (carrito: CarritoDto) => carrito.items.length + carrito.celulares.length >= MAX_LINEAS;

/**
 * Saca del navegador lo que ya está en la cuenta. Queda ahí, para la próxima fusión, lo que no entró porque la cuenta
 * llegó a 20 líneas y los iPhones que la respuesta no trae (una API todavía sin actualizar los ignora).
 */
function descontarFusionado(carrito: CarritoDto, lineas: LineaCarrito[], celulares: string[]) {
  const enLaCuenta = new Set(carrito.items.map((item) => item.varianteId));
  descontarLineas(estaLleno(carrito) ? lineas.filter((l) => enLaCuenta.has(l.varianteId)) : lineas);
  descontarCelulares(celulares.filter((id) => carrito.celulares.some((c) => c.celularId === id)));
}

/**
 * Trae el carrito de la cuenta. Si el navegador tiene un carrito (accesorios o iPhones), lo fusiona (`POST /carrito/fusionar`) y descuenta del
 * navegador lo fusionado; si no, `GET /carrito`. Mientras una carga está en curso para la misma cuenta, otra llamada
 * recibe la misma promesa: un segundo montaje (StrictMode, remontar el proveedor) nunca manda la fusión dos veces. Lo
 * fusionado se descuenta del navegador dentro de la misma promesa, así que una carga posterior ya no lo encuentra.
 */
export function cargarCarritoDeLaCuenta(clave: string, obtenerToken: () => Promise<string>): Promise<CarritoDto> {
  const enCurso = cargasEnCurso.get(clave);
  if (enCurso) return enCurso;
  const promesa = (async () => {
    const token = await obtenerToken();
    const lineas = leerLineas();
    const celulares = leerCelulares();
    if (lineas.length === 0 && celulares.length === 0) return obtenerCarrito(token);
    const carrito = await fusionarCarrito(token, lineas, celulares);
    descontarFusionado(carrito, lineas, celulares);
    return carrito;
  })().finally(() => cargasEnCurso.delete(clave));
  cargasEnCurso.set(clave, promesa);
  return promesa;
}

// ---------- Proyección optimista ----------

const BLOQUEANTES = new Set(["sin_stock", "no_disponible"]);

/**
 * El carrito con las cantidades y los iPhones que eligió la persona, mientras el servidor confirma (precios del último
 * conocido).
 */
export function proyectarCarrito(carrito: CarritoDto, lineas: LineaCarrito[], celulares: string[]): CarritoDto {
  const cantidades = new Map(lineas.map((l) => [l.varianteId, l.cantidad]));
  const items = carrito.items
    .filter((item) => cantidades.has(item.varianteId))
    .map((item) => {
      const pedida = cantidades.get(item.varianteId) ?? item.cantidad;
      const cantidad = item.cantidadMaxima > 0 ? Math.min(pedida, item.cantidadMaxima) : pedida;
      return { ...item, cantidad, subtotal: item.precio * cantidad };
    });
  const iphones = carrito.celulares.filter((c) => celulares.includes(c.celularId));
  const total =
    items.reduce((suma, item) => (BLOQUEANTES.has(item.problema ?? "") ? suma : suma + item.subtotal), 0) +
    iphones.reduce((suma, c) => (c.problema === null ? suma + c.precio : suma), 0);
  const hayProblemas = [...items, ...iphones].some((fila) => fila.problema !== null);
  return { items, total, hayProblemas, celulares: iphones };
}

/** Lo que tiene que quedar en la cuenta. */
type Deseado = { lineas: LineaCarrito[]; celulares: string[] };

const NADA: Deseado = { lineas: [], celulares: [] };

function deseadoDe(carrito: CarritoDto): Deseado {
  return {
    lineas: carrito.items.map(({ varianteId, cantidad }) => ({ varianteId, cantidad })),
    celulares: carrito.celulares.map((c) => c.celularId),
  };
}

const sumarUnidades = (lineas: { cantidad: number }[], celulares: unknown[]) =>
  lineas.reduce((suma, l) => suma + l.cantidad, celulares.length);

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
  const modo: ModoCarrito =
    sesion === "cliente" && user ? "servidor" : sesion === "cargando" ? "cargando" : sesion === "error" ? "sin-verificar" : "local";
  const uid = user ? (user.uid ?? "cliente") : null;

  // ----- Navegador -----
  const lineasLocales = useSyncExternalStore(suscribir, leerLineas, leerLineasEnServidor);
  const celularesLocales = useSyncExternalStore(suscribir, leerCelulares, leerCelularesEnServidor);
  const localVacio = lineasLocales.length === 0 && celularesLocales.length === 0;
  const [intentoLocal, setIntentoLocal] = useState(0);
  const claveLocal = `${JSON.stringify([lineasLocales, celularesLocales])}|${intentoLocal}`;
  const [local, setLocal] = useState<EstadoLocal>({ clave: "", error: false, carrito: null });

  useEffect(() => {
    if (modo !== "local" || localVacio) return;
    const control = new AbortController();
    consultarCarritoPublico(lineasLocales, celularesLocales, control.signal).then(
      (carrito) => {
        if (!control.signal.aborted) setLocal({ clave: claveLocal, error: false, carrito });
      },
      () => {
        if (!control.signal.aborted) setLocal((previo) => ({ clave: claveLocal, error: true, carrito: previo.carrito }));
      },
    );
    return () => control.abort();
  }, [modo, localVacio, lineasLocales, celularesLocales, claveLocal]);

  // ----- Cuenta de cliente -----
  const [servidor, setServidor] = useState<EstadoServidor>({
    uid: null,
    aplicado: 0,
    esperando: 0,
    carrito: null,
    error: false,
  });
  const secuencia = useRef(0);
  /** Lo último pedido para la cuenta (incluye cambios que el servidor todavía no confirmó); null antes de leerla. */
  const deseado = useRef<Deseado | null>(null);
  const cola = useRef<Promise<unknown>>(Promise.resolve());

  const aplicar = useCallback((cuenta: string, numero: number, carrito: CarritoDto) => {
    setServidor((previo) => {
      if (previo.uid === cuenta && numero < previo.esperando) return previo;
      deseado.current = deseadoDe(carrito);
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
    if (modo === "sin-verificar") return recargarSesion();
    if (modo !== "servidor" || !uid) return;
    const numero = ++secuencia.current;
    setServidor((previo) => (previo.uid === uid ? { ...previo, error: false, esperando: numero } : previo));
    try {
      aplicar(uid, numero, await cargarCarritoDeLaCuenta(uid, obtenerToken));
    } catch {
      setServidor((previo) => ({ ...previo, uid, error: true, esperando: previo.aplicado }));
    }
  }, [modo, uid, obtenerToken, aplicar, recargarSesion]);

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
        aplicar(uid, numero, await fusionarCarrito(token, [{ varianteId, cantidad: Math.min(cantidad, tope) }], []));
        return { ok: true };
      } catch {
        setServidor((previo) => (previo.esperando === numero ? { ...previo, esperando: previo.aplicado } : previo));
        return { ok: false, mensaje: MENSAJE_ERROR_AL_AGREGAR };
      }
    },
    [modo, uid, obtenerToken, aplicar],
  );

  /** De a un cambio por vez: el PUT reemplaza todo el carrito, así que el orden importa. */
  const encolar = useCallback(
    (pedir: (token: string) => Promise<CarritoDto>): Promise<CarritoDto> => {
      const envio = cola.current.then(async () => pedir(await obtenerToken()));
      cola.current = envio.catch(() => undefined);
      return envio;
    },
    [obtenerToken],
  );

  /** Muestra el cambio enseguida y lo manda; si falla, relee el carrito y rechaza con el mensaje para mostrar. */
  const reemplazar = useCallback(
    async (cuenta: string, nuevo: Deseado, pedir: (token: string) => Promise<CarritoDto>) => {
      deseado.current = nuevo;
      const numero = ++secuencia.current;
      setServidor((previo) => ({
        ...previo,
        esperando: numero,
        carrito: previo.carrito ? proyectarCarrito(previo.carrito, nuevo.lineas, nuevo.celulares) : previo.carrito,
      }));
      try {
        aplicar(cuenta, numero, await encolar(pedir));
      } catch {
        await recargar();
        throw new Error(MENSAJE_ERROR_CARRITO);
      }
    },
    [aplicar, encolar, recargar],
  );

  const cambiarCantidad = useCallback(
    async (varianteId: string, cantidad: number) => {
      if (modo !== "servidor" || !uid) {
        fijarCantidad(varianteId, cantidad);
        return;
      }
      const { lineas: previas, celulares } = deseado.current ?? NADA;
      const lineas = previas
        .map((l) => (l.varianteId === varianteId ? { varianteId, cantidad } : l))
        .filter((l) => l.cantidad > 0);
      // Cantidad 0 = quitar (contrato del PUT).
      const cuerpo = lineas.some((l) => l.varianteId === varianteId) ? lineas : [...lineas, { varianteId, cantidad: 0 }];
      // Sin iPhones a la vista no se manda la lista: así no se borra uno agregado desde otro dispositivo.
      await reemplazar(uid, { lineas, celulares }, (token) =>
        reemplazarCarrito(token, cuerpo, celulares.length > 0 ? celulares : undefined),
      );
    },
    [modo, uid, reemplazar],
  );

  const agregarCelular = useCallback(
    async (celularId: string): Promise<ResultadoAgregarAlCarrito> => {
      if (modo !== "servidor" || !uid) {
        return agregarCelularLocal(celularId).ok ? { ok: true } : { ok: false, mensaje: MENSAJE_CARRITO_LLENO };
      }
      const previo = deseado.current;
      // Un cambio de cantidad que salga mientras tanto ya lo lleva en su PUT.
      const sumado = previo !== null && !previo.celulares.includes(celularId);
      if (sumado) deseado.current = { ...previo, celulares: [...previo.celulares, celularId] };
      const numero = ++secuencia.current;
      setServidor((previo) => ({ ...previo, esperando: Math.max(previo.esperando, numero) }));
      try {
        const carrito = await encolar((token) => fusionarCarrito(token, [], [celularId]));
        aplicar(uid, numero, carrito);
        const enLaCuenta = carrito.celulares.find((c) => c.celularId === celularId);
        if (!enLaCuenta && estaLleno(carrito)) return { ok: false, mensaje: MENSAJE_CARRITO_LLENO };
        if (!enLaCuenta) return { ok: false, mensaje: MENSAJE_IPHONE_NO_DISPONIBLE };
        descontarCelulares([celularId]);
        return enLaCuenta.problema === null ? { ok: true } : { ok: false, mensaje: MENSAJE_IPHONE_NO_DISPONIBLE };
      } catch {
        if (sumado && deseado.current) {
          const { lineas, celulares } = deseado.current;
          deseado.current = { lineas, celulares: celulares.filter((id) => id !== celularId) };
        }
        setServidor((previo) => (previo.esperando === numero ? { ...previo, esperando: previo.aplicado } : previo));
        return { ok: false, mensaje: MENSAJE_ERROR_AL_AGREGAR };
      }
    },
    [modo, uid, aplicar, encolar],
  );

  const quitarCelular = useCallback(
    async (celularId: string) => {
      // También con cuenta: si había quedado uno sin fusionar, no vuelve solo.
      quitarCelularLocal(celularId);
      if (modo !== "servidor" || !uid) return;
      // Sin haber leído la cuenta no hay qué reemplazar: un PUT vaciaría los accesorios.
      const { lineas, celulares } = deseado.current ?? NADA;
      if (!celulares.includes(celularId)) return;
      const quedan = celulares.filter((id) => id !== celularId);
      await reemplazar(uid, { lineas, celulares: quedan }, (token) => reemplazarCarrito(token, lineas, quedan));
    },
    [modo, uid, reemplazar],
  );

  const vaciarTrasPedido = useCallback(() => {
    if (!uid) return;
    deseado.current = NADA;
    const numero = ++secuencia.current;
    setServidor({ uid, aplicado: numero, esperando: numero, carrito: CARRITO_VACIO, error: false });
  }, [uid]);

  // ----- Lo que se ve -----
  let detalle: EstadoDetalle;
  let unidades: number | null;
  if (modo === "cargando") {
    detalle = { tipo: "cargando" };
    unidades = sumarUnidades(lineasLocales, celularesLocales);
  } else if (modo === "sin-verificar") {
    detalle = { tipo: "error" };
    unidades = null;
  } else if (modo === "local") {
    unidades = sumarUnidades(lineasLocales, celularesLocales);
    if (localVacio) detalle = { tipo: "listo", carrito: CARRITO_VACIO, actualizando: false };
    else if (local.clave === claveLocal && local.carrito && !local.error) {
      detalle = { tipo: "listo", carrito: local.carrito, actualizando: false };
    } else if (local.clave === claveLocal && local.error && !local.carrito) detalle = { tipo: "error" };
    else if (local.carrito) {
      detalle = {
        tipo: "listo",
        carrito: proyectarCarrito(local.carrito, lineasLocales, celularesLocales),
        actualizando: local.clave !== claveLocal,
      };
    } else detalle = { tipo: "cargando" };
  } else if (servidor.uid !== uid || !servidor.carrito) {
    detalle = servidor.uid === uid && servidor.error ? { tipo: "error" } : { tipo: "cargando" };
    unidades = null;
  } else {
    detalle = { tipo: "listo", carrito: servidor.carrito, actualizando: servidor.esperando > servidor.aplicado };
    unidades = sumarUnidades(servidor.carrito.items, servidor.carrito.celulares);
  }

  const tieneCelular = (celularId: string) =>
    modo === "servidor"
      ? servidor.uid === uid && (servidor.carrito?.celulares.some((c) => c.celularId === celularId) ?? false)
      : celularesLocales.includes(celularId);

  const valor: ValorCarrito = {
    sesion,
    recargarSesion,
    modo,
    unidades,
    detalle,
    agregar,
    cambiarCantidad,
    agregarCelular,
    quitarCelular,
    tieneCelular,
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

/** Unidades del carrito del navegador (con los iPhones), para el encabezado fuera de /tienda (sin proveedor). */
export function useUnidadesLocales(): number {
  const lineas = useSyncExternalStore(suscribir, leerLineas, leerLineasEnServidor);
  const celulares = useSyncExternalStore(suscribir, leerCelulares, leerCelularesEnServidor);
  return sumarUnidades(lineas, celulares);
}
