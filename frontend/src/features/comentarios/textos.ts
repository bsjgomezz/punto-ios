import { MENSAJE_CODIGO_INVALIDO } from "@/features/portal/api";
import { ApiError } from "@/lib/api/client";
import type { Comentario } from "./api";

export const ESTRELLAS = [1, 2, 3, 4, 5] as const;
export const LARGO_MINIMO = 10;
export const LARGO_MAXIMO = 500;

export const nombreDeEstrellas = (cantidad: number) => `${cantidad} de ${ESTRELLAS.length} estrellas`;

const MESES = [
  "enero",
  "febrero",
  "marzo",
  "abril",
  "mayo",
  "junio",
  "julio",
  "agosto",
  "septiembre",
  "octubre",
  "noviembre",
  "diciembre",
];

/** "2026-12" → "diciembre de 2026"; null si no es un mes. Sin `Date`: no depende de la zona horaria. */
export function mesYAnio(mes: string): string | null {
  const partes = /^(\d{4})-(\d{2})$/.exec(mes);
  const nombre = partes ? MESES[Number(partes[2]) - 1] : undefined;
  return partes && nombre ? `${nombre} de ${partes[1]}` : null;
}

/** "Reparación · iPhone 13" o "Compra". */
export function textoDeMotivo({ motivo, equipo }: Pick<Comentario, "motivo" | "equipo">): string {
  const nombre = motivo === "reparacion" ? "Reparación" : "Compra";
  return equipo ? `${nombre} · ${equipo}` : nombre;
}

/** Como lo guarda el servidor: sin espacios en las puntas ni repetidos y con un renglón en blanco como mucho. */
const limpiar = (texto: string) =>
  texto
    .replace(/\r\n?/g, "\n")
    .replace(/[^\S\n]+/g, " ")
    .replace(/ ?\n ?/g, "\n")
    .replace(/\n{3,}/g, "\n\n")
    .trim();

/** Con más renglones que estos se muestra de corrido: 200 letras una debajo de la otra estirarían la página. */
const RENGLONES_MAXIMOS = 8;

/** El texto para una página pública. Es siempre texto: quien lo muestra nunca lo interpreta como HTML. */
export function textoParaMostrar(texto: string): string {
  const limpio = limpiar(texto);
  return limpio.split("\n").length > RENGLONES_MAXIMOS ? limpio.replace(/\n+/g, " ") : limpio;
}

const segmentos = typeof Intl.Segmenter === "function" ? new Intl.Segmenter("es", { granularity: "grapheme" }) : null;

/** Caracteres a la vista del texto ya limpio, como los cuenta el servidor: un emoji compuesto es uno. */
export function largoVisible(texto: string): number {
  const limpio = limpiar(texto);
  return segmentos ? Array.from(segmentos.segment(limpio)).length : Array.from(limpio).length;
}

/** Qué le falta o le sobra al texto; null si se puede publicar. */
export function problemaDeTexto(texto: string): string | null {
  const largo = largoVisible(texto);
  if (largo < LARGO_MINIMO) return `Contanos un poco más: al menos ${LARGO_MINIMO} caracteres.`;
  const sobran = largo - LARGO_MAXIMO;
  if (sobran > 0) return `Te pasaste por ${sobran} ${sobran === 1 ? "carácter" : "caracteres"}: entran hasta ${LARGO_MAXIMO}.`;
  return null;
}

/** Para elegir el tamaño de la letra en la página de inicio: lo corto se lee grande. */
export function largoDeTexto(texto: string): "corto" | "medio" | "largo" {
  if (texto.length <= 90) return "corto";
  return texto.length <= 220 ? "medio" : "largo";
}

export type ErrorDeComentario = { campo: "estrellas" | "texto" | null; mensaje: string };

export const SIN_ESTRELLAS = "Elegí cuántas estrellas nos das.";

const POR_CODIGO: Record<string, ErrorDeComentario> = {
  estrellas_invalidas: { campo: "estrellas", mensaje: SIN_ESTRELLAS },
  texto_invalido: { campo: "texto", mensaje: `Escribí un comentario de ${LARGO_MINIMO} a ${LARGO_MAXIMO} caracteres.` },
  texto_con_enlaces: { campo: "texto", mensaje: "No se pueden poner enlaces ni emails. Sacalos y publicalo de nuevo." },
  compra_inexistente: { campo: null, mensaje: "Esto ya no se puede comentar. Actualizá la página y fijate de nuevo." },
  ya_comentado: { campo: null, mensaje: "Ya habías dejado un comentario por esto. Actualizá la página para verlo." },
  codigo_invalido: { campo: null, mensaje: MENSAJE_CODIGO_INVALIDO },
};

const UNA_HORA = 3600;

/** 429: sirve igual para el límite por minuto y para los últimos minutos del tope diario. */
function mensajeDeEspera(segundos: unknown): string {
  const minutos = typeof segundos === "number" && segundos > 0 ? Math.ceil(segundos / 60) : null;
  const cuando = minutos === null ? "en unos minutos" : `en ${minutos} ${minutos === 1 ? "minuto" : "minutos"}`;
  return `Todavía no lo podemos publicar: probá de nuevo ${cuando}. Lo que escribiste sigue acá.`;
}

export function errorAlPublicar(error: unknown): ErrorDeComentario {
  if (error instanceof ApiError) {
    const { codigo, title, reintentarEnSegundos } = error.problem ?? {};
    const conocido = codigo ? POR_CODIGO[codigo] : undefined;
    if (conocido) return conocido;
    // Al tope por día lo explica el texto del servidor: contado en minutos no se entiende.
    const esperaLarga = typeof reintentarEnSegundos === "number" && reintentarEnSegundos > UNA_HORA;
    if (error.status === 429 && !esperaLarga) return { campo: null, mensaje: mensajeDeEspera(reintentarEnSegundos) };
    // Los errores de negocio (traen `codigo`) vienen explicados en castellano; los del framework, en inglés.
    if (codigo && title?.trim()) return { campo: null, mensaje: title };
  }
  return { campo: null, mensaje: "No pudimos publicar tu comentario. Lo que escribiste sigue acá: probá de nuevo." };
}
