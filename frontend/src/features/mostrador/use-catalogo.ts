"use client";

import { useEffect, useState } from "react";
import type { User } from "firebase/auth";
import { ApiError } from "@/lib/api/client";
import {
  esServidorAnterior,
  listarAccesoriosParaVender,
  listarCelularesParaVender,
  type CelularParaVender,
  type Listado,
  type VarianteParaVender,
} from "./api";
import { mensajeDeError } from "./mensajes";

export type Filtro = "todo" | "celulares" | "accesorios";

/** Cuántos se muestran al principio: pocos en Todo, para que los accesorios no queden lejos de los celulares. */
const AL_PRINCIPIO: Record<Filtro, number> = { todo: 6, celulares: 20, accesorios: 20 };

/** Cuántos se muestran después de "Ver más". */
const masQue = (cantidad: number) => (cantidad < 20 ? 20 : cantidad < 100 ? cantidad + 20 : cantidad + 100);

type Resultado<T> = { clave: string } & (
  /** `token`: para bajar las fotos. */
  | ({ kind: "listo"; token: string } & Listado<T>)
  | { kind: "error"; mensaje: string }
  /** Un servidor anterior no sabe responder esto: todavía no vende celulares, o necesita un texto para buscar. */
  | { kind: "noDisponible" }
);

export type Lista<T> = {
  /** Lo último que respondió el servidor; mientras llega lo nuevo se sigue viendo lo anterior. */
  resultado: Resultado<T> | null;
  actualizando: boolean;
};

type Leer<T> = (token: string, q: string, cantidad: number, signal: AbortSignal) => Promise<Listado<T>>;

const esTextoObligatorio = (error: unknown) => error instanceof ApiError && error.problem?.codigo === "texto_invalido";

/** `leer` tiene que ser estable. Cada consulta nueva corta la anterior: una respuesta vieja nunca pisa a la nueva. */
function useLista<T>(user: User | null, activa: boolean, q: string, cantidad: number, recarga: number, leer: Leer<T>): Lista<T> {
  const clave = `${q}|${cantidad}|${recarga}`;
  const [resultado, setResultado] = useState<Resultado<T> | null>(null);

  // Next conserva la pantalla y repite el efecto al volver: lo que se vendió mientras tanto deja de estar.
  useEffect(() => {
    if (!user || !activa) return;
    const control = new AbortController();
    user
      .getIdToken()
      .then(async (token) => {
        const listado = await leer(token, q, cantidad, control.signal);
        if (!control.signal.aborted) setResultado({ clave, kind: "listo", token, ...listado });
      })
      .catch((error: unknown) => {
        if (control.signal.aborted) return;
        const falta = esServidorAnterior(error) || esTextoObligatorio(error);
        setResultado(falta ? { clave, kind: "noDisponible" } : { clave, kind: "error", mensaje: mensajeDeError(error) });
      });
    return () => control.abort();
  }, [user, activa, q, cantidad, clave, leer]);

  return { resultado, actualizando: activa && resultado?.clave !== clave };
}

export type Catalogo = {
  filtro: Filtro;
  filtrar: (filtro: Filtro) => void;
  /** null = no se muestran: el rol no los vende o el servidor todavía no. */
  celulares: Lista<CelularParaVender> | null;
  accesorios: Lista<VarianteParaVender> | null;
  verMas: (grupo: "celulares" | "accesorios") => void;
};

/** Lo que hay para vender que coincide con `q`. `recarga` cambia cuando hay que volver a preguntar. */
export function useCatalogo(user: User | null, vendeCelulares: boolean, q: string, recarga: number): Catalogo {
  const [filtroElegido, filtrar] = useState<Filtro>("todo");
  // "Ver más" vale para la búsqueda en la que se tocó.
  const [mas, setMas] = useState({ q: "", celulares: 0, accesorios: 0 });
  const pedidos = mas.q === q ? mas : { celulares: 0, accesorios: 0 };

  const cantidad = (grupo: "celulares" | "accesorios", filtro: Filtro) => Math.max(pedidos[grupo], AL_PRINCIPIO[filtro]);
  const celulares = useLista(
    user,
    vendeCelulares && filtroElegido !== "accesorios",
    q,
    cantidad("celulares", filtroElegido),
    recarga,
    listarCelularesParaVender,
  );
  const hayCelulares = vendeCelulares && celulares.resultado?.kind !== "noDisponible";
  const filtro = hayCelulares ? filtroElegido : "accesorios";
  const accesorios = useLista(
    user,
    filtro !== "celulares",
    q,
    cantidad("accesorios", filtro),
    recarga,
    listarAccesoriosParaVender,
  );

  return {
    filtro,
    filtrar,
    celulares: hayCelulares ? celulares : null,
    accesorios: filtro === "celulares" ? null : accesorios,
    verMas: (grupo) => setMas({ ...pedidos, q, [grupo]: masQue(cantidad(grupo, filtro)) }),
  };
}
