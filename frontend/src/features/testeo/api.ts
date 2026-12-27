import { ApiError, apiGet, apiPost, apiPostPublico } from "@/lib/api/client";
import { urlPortal } from "@/features/clientes/seguimiento";
import { PRUEBAS, type Resultado, type Resultados } from "./pruebas";

/** Fichas desde las que se testea: el tramo de la ruta de la API. */
export type FichaDelEquipo = "reparaciones" | "canjes" | "celulares";

export type TesteoIniciado = { id: string; codigo: string; venceEn: string };

export type Testeo = {
  id: string;
  completadoEn: string;
  iniciadoPor: string | null;
  pruebas: { codigo: string; nombre: string; resultado: Resultado }[];
  notas: string | null;
};

export type TesteoAbierto = { equipo: string; venceEn: string };

const ruta = (ficha: FichaDelEquipo, id: string) => `/api/v1/${ficha}/${encodeURIComponent(id)}/testeos`;

/** Los completados de la ficha, del más nuevo al más viejo. */
export function listarTesteos(token: string, ficha: FichaDelEquipo, id: string, signal?: AbortSignal) {
  return apiGet<{ items: Testeo[]; totalCount: number }>(ruta(ficha, id), token, signal);
}

export function iniciarTesteo(token: string, ficha: FichaDelEquipo, id: string) {
  return apiPost<TesteoIniciado>(ruta(ficha, id), token, {});
}

export function abrirTesteo(codigo: string, signal?: AbortSignal) {
  return apiPostPublico<TesteoAbierto>("/api/v1/publico/testeos/consulta", { codigo }, signal);
}

export function guardarTesteo(codigo: string, resultados: Resultados, notas: string) {
  return apiPostPublico<TesteoAbierto>("/api/v1/publico/testeos/resultado", {
    codigo,
    resultados: PRUEBAS.map((p) => ({ codigo: p.codigo, resultado: resultados[p.codigo] ?? "sin_probar" })),
    notas: notas.trim() || null,
  });
}

export const codigoDeError = (error: unknown) => (error instanceof ApiError ? error.problem?.codigo : undefined);

/** El código va después del `#`: el navegador no se lo manda al servidor y no queda en sus registros. */
export const enlaceDeTesteo = (codigo: string) => `${urlPortal()}/testeo#${codigo}`;

/** "ABCDE-FGHJK", para leerlo y escribirlo a mano. */
export const codigoALaVista = (codigo: string) => `${codigo.slice(0, 5)}-${codigo.slice(5)}`;
