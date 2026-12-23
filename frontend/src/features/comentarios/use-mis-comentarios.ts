"use client";

import { useCallback, useEffect, useMemo, useState } from "react";
import { ApiError } from "@/lib/api/client";
import {
  borrarMiComentario,
  comentarDesdeElPortal,
  consultarComentariosDelPortal,
  obtenerMisComentarios,
  publicarMiComentario,
  type ComentarioHecho,
  type DatosDeComentario,
  type MisComentarios,
  type TipoDeCompra,
} from "./api";

/** Una compra o reparación entregada, con su comentario si ya lo hizo. */
export type Entrada = {
  clave: string;
  tipo: TipoDeCompra;
  id: string;
  titulo: string;
  numero: number | null;
  /** Cuándo se entregó; null si ya la comentó (el servidor manda la fecha del comentario). */
  fecha: string | null;
  comentario: (Pick<ComentarioHecho, "estrellas" | "texto" | "quitadoPorElLocal"> & { id: string | null }) | null;
};

/** De dónde salen los comentarios del cliente: su cuenta o el código de seguimiento. Tiene que ser estable (useMemo). */
export type FuenteDeComentarios = {
  consultar: () => Promise<MisComentarios>;
  publicar: (entrada: Pick<Entrada, "tipo" | "id">, datos: DatosDeComentario) => Promise<unknown>;
  /** Solo con la cuenta: con el código no se puede borrar. */
  borrar?: (id: string) => Promise<void>;
};

export type ComentariosDelCliente = {
  nombrePublico: string;
  entradas: Entrada[];
  /** "ya-estaba": había uno hecho desde otro lado y es el que quedó a la vista. */
  publicar: (entrada: Entrada, datos: DatosDeComentario) => Promise<"publicado" | "ya-estaba">;
  /** null si desde acá no se puede. */
  borrar: ((entrada: Entrada) => Promise<void>) | null;
};

const claveDe = (tipo: TipoDeCompra, id: string) => `${tipo}:${id}`;

function aEntradas({ paraComentar, hechos }: MisComentarios): Entrada[] {
  return [
    ...paraComentar.map(
      ({ tipo, id, titulo, numero, fecha }): Entrada => ({ clave: claveDe(tipo, id), tipo, id, titulo, numero, fecha, comentario: null }),
    ),
    ...hechos.map(
      ({ id, tipo, referenciaId, titulo, numero, estrellas, texto, quitadoPorElLocal }): Entrada => ({
        clave: claveDe(tipo, referenciaId),
        tipo,
        id: referenciaId,
        titulo,
        numero,
        fecha: null,
        comentario: { id, estrellas, texto, quitadoPorElLocal },
      }),
    ),
  ];
}

const codigoDe = (error: unknown) => (error instanceof ApiError ? error.problem?.codigo : undefined);

/** El id del comentario recién publicado, si la respuesta lo trae. */
function idDelComentario(respuesta: unknown): string | null {
  const { id, estrellas } = (respuesta ?? {}) as Partial<ComentarioHecho>;
  return typeof id === "string" && typeof estrellas === "number" ? id : null;
}

/**
 * Lo que el cliente puede comentar y lo que ya comentó. null mientras carga, si falla o si el servidor todavía no tiene
 * comentarios: en esos casos la pantalla queda como estaba, sin avisos. Con `fuente` null no consulta.
 */
export function useMisComentarios(fuente: FuenteDeComentarios | null): ComentariosDelCliente | null {
  const [mis, setMis] = useState<{ nombrePublico: string; entradas: Entrada[] } | null>(null);

  /** Cambia el comentario de una compra sin mover las demás de lugar. */
  const fijar = useCallback((clave: string, comentario: Entrada["comentario"]) => {
    setMis((m) => m && { ...m, entradas: m.entradas.map((e) => (e.clave === clave ? { ...e, comentario } : e)) });
  }, []);

  useEffect(() => {
    if (!fuente) return;
    let vigente = true;
    fuente.consultar().then(
      (respuesta) => {
        if (vigente) setMis({ nombrePublico: respuesta.nombrePublico, entradas: aEntradas(respuesta) });
      },
      () => undefined,
    );
    return () => {
      vigente = false;
    };
  }, [fuente]);

  return useMemo(() => {
    if (!fuente || !mis) return null;
    const { borrar } = fuente;
    const releer = async (clave: string) => aEntradas(await fuente.consultar()).find((e) => e.clave === clave)?.comentario ?? null;
    return {
      ...mis,
      publicar: async ({ clave, tipo, id }, datos) => {
        try {
          const nuevo = idDelComentario(await fuente.publicar({ tipo, id }, datos));
          fijar(clave, { id: nuevo, ...datos, quitadoPorElLocal: false });
          // Sin el id no se podría borrar: se vuelve a pedir, sin demorar el "¡Gracias!".
          if (nuevo === null && borrar) releer(clave).then((c) => c && fijar(clave, c), () => undefined);
          return "publicado";
        } catch (error) {
          if (codigoDe(error) !== "ya_comentado") throw error;
          const existente = await releer(clave).catch(() => null);
          if (!existente) throw error;
          fijar(clave, existente);
          return "ya-estaba";
        }
      },
      borrar: borrar
        ? async ({ clave, comentario }) => {
            if (!comentario?.id) return;
            try {
              await borrar(comentario.id);
            } catch (error) {
              // Cambió mientras tanto: lo quitó el local, o ya lo había borrado él desde otro lado.
              if (codigoDe(error) === "quitado_por_el_local") return fijar(clave, { ...comentario, quitadoPorElLocal: true });
              if (codigoDe(error) !== "comentario_inexistente") throw error;
            }
            fijar(clave, null);
          }
        : null,
    };
  }, [fuente, mis, fijar]);
}

/** Con la sesión del cliente (Mi cuenta). */
export function useFuenteDeLaCuenta(obtenerToken: () => Promise<string>): FuenteDeComentarios {
  return useMemo(
    () => ({
      consultar: async () => obtenerMisComentarios(await obtenerToken()),
      publicar: async (entrada, datos) => publicarMiComentario(await obtenerToken(), entrada, datos),
      borrar: async (id) => borrarMiComentario(await obtenerToken(), id),
    }),
    [obtenerToken],
  );
}

/** Con el código de seguimiento, sin cuenta: solo reparaciones, y sin borrar. */
export function useFuenteDelPortal(codigo: string): FuenteDeComentarios {
  return useMemo(
    () => ({
      consultar: () => consultarComentariosDelPortal(codigo),
      publicar: ({ id }, datos) => comentarDesdeElPortal(codigo, id, datos),
    }),
    [codigo],
  );
}
