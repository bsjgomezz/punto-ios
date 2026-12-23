import type { Pagina } from "@/features/clientes/api";
import { apiDelete, apiGet, apiGetPublico, apiPost, apiPostPublico } from "@/lib/api/client";

// ---------- Página de inicio ----------

/** Comentario publicado. El texto es texto plano escrito por un cliente: nunca se interpreta como HTML. */
export type Comentario = {
  id: string;
  /** Nombre e inicial del apellido: "Ana P.". */
  nombre: string;
  estrellas: number;
  texto: string;
  /** "2026-12" */
  mes: string;
  motivo: "reparacion" | "compra";
  equipo: string | null;
};

/** El máximo que entrega el servidor por página. */
const POR_PAGINA = 12;

const esObjeto = (valor: unknown): valor is Record<string, unknown> => typeof valor === "object" && valor !== null;

const sonEstrellas = (valor: unknown) => typeof valor === "number" && Number.isInteger(valor) && valor >= 1 && valor <= 5;

const esComentario = (valor: unknown): valor is Comentario =>
  esObjeto(valor) &&
  typeof valor.id === "string" &&
  typeof valor.nombre === "string" &&
  typeof valor.texto === "string" &&
  typeof valor.mes === "string" &&
  sonEstrellas(valor.estrellas);

/** Los comentarios publicados, el más nuevo primero. Sin sesión, como el resto del catálogo. */
export async function listarComentarios(
  page: number,
  signal?: AbortSignal,
): Promise<Pick<Pagina<Comentario>, "items" | "page" | "totalPages">> {
  const consulta = new URLSearchParams({ page: String(page), pageSize: String(POR_PAGINA) });
  const respuesta = await apiGetPublico<Partial<Pagina<unknown>> | null>(`/api/v1/publico/comentarios?${consulta}`, signal);
  if (!Array.isArray(respuesta?.items)) throw new Error("La respuesta de los comentarios no es válida.");
  return { items: respuesta.items.filter(esComentario), page, totalPages: respuesta.totalPages ?? page };
}

// ---------- El cliente: con su cuenta o con el código de seguimiento ----------

export type TipoDeCompra = "reparacion" | "pedido" | "venta" | "celular";

/** Una compra o reparación entregada que todavía no comentó. */
export type ParaComentar = {
  tipo: TipoDeCompra;
  id: string;
  /** "Reparación · iPhone 13" o lo que compró. */
  titulo: string;
  fecha: string;
  /** Número de orden en una reparación (ubica su fila); null en el resto. */
  numero: number | null;
};

export type ComentarioHecho = {
  id: string;
  tipo: TipoDeCompra;
  /** El `id` de la compra o reparación que comentó. */
  referenciaId: string;
  titulo: string;
  numero: number | null;
  estrellas: number;
  texto: string;
  fecha: string;
  quitadoPorElLocal: boolean;
};

export type MisComentarios = {
  /** Cómo va a aparecer su nombre: "Ana P.". */
  nombrePublico: string;
  paraComentar: ParaComentar[];
  hechos: ComentarioHecho[];
};

export type DatosDeComentario = { estrellas: number; texto: string };

const MI_CUENTA = "/api/v1/mi-cuenta/comentarios";
const PORTAL = "/api/v1/portal/comentarios";

function validar(respuesta: MisComentarios): MisComentarios {
  if (typeof respuesta?.nombrePublico !== "string" || !Array.isArray(respuesta.paraComentar) || !Array.isArray(respuesta.hechos)) {
    throw new Error("La respuesta de los comentarios no es válida.");
  }
  return respuesta;
}

export async function obtenerMisComentarios(token: string, signal?: AbortSignal): Promise<MisComentarios> {
  return validar(await apiGet<MisComentarios>(MI_CUENTA, token, signal));
}

export function publicarMiComentario(
  token: string,
  { tipo, id }: Pick<ParaComentar, "tipo" | "id">,
  datos: DatosDeComentario,
): Promise<unknown> {
  return apiPost<unknown>(MI_CUENTA, token, { tipo, id, ...datos });
}

export function borrarMiComentario(token: string, id: string): Promise<void> {
  return apiDelete(`${MI_CUENTA}/${encodeURIComponent(id)}`, token);
}

/** Consultas en vuelo por código: el límite del portal es muy estricto y en desarrollo el efecto corre dos veces. */
const enVuelo = new Map<string, Promise<MisComentarios>>();

/** El código viaja en el cuerpo, nunca en la dirección. */
export function consultarComentariosDelPortal(codigo: string): Promise<MisComentarios> {
  const clave = codigo.trim();
  const pendiente = enVuelo.get(clave);
  if (pendiente) return pendiente;
  const consulta = apiPostPublico<MisComentarios>(`${PORTAL}/consulta`, { codigo: clave })
    .then(validar)
    .finally(() => enVuelo.delete(clave));
  enVuelo.set(clave, consulta);
  return consulta;
}

export function comentarDesdeElPortal(codigo: string, id: string, datos: DatosDeComentario): Promise<unknown> {
  return apiPostPublico<unknown>(PORTAL, { codigo: codigo.trim(), id, ...datos });
}

// ---------- El local (Ajustes → Comentarios), con `comentarios.gestionar` ----------

export type EstadoDeLista = "visibles" | "borrados";

export type ComentarioDelLocal = {
  id: string;
  nombre: string;
  estrellas: number;
  texto: string;
  fecha: string;
  motivo: Comentario["motivo"];
  equipo: string | null;
  /** `id`: el de la pantalla que la muestra (en `celular`, la ficha del celular). `numero`: "1042", "PED-000012" o null. */
  referencia: { tipo: TipoDeCompra; id: string; numero: string | null };
  estado: "visible" | "borrado";
  borradoPor: string | null;
  borradoEn: string | null;
};

const DEL_LOCAL = "/api/v1/comentarios";

export function listarComentariosDelLocal(
  token: string,
  { estado, q, page }: { estado: EstadoDeLista; q: string; page: number },
  signal?: AbortSignal,
): Promise<Pagina<ComentarioDelLocal>> {
  const consulta = new URLSearchParams({ estado, page: String(page), pageSize: "20" });
  if (q.trim()) consulta.set("q", q.trim());
  return apiGet<Pagina<ComentarioDelLocal>>(`${DEL_LOCAL}?${consulta}`, token, signal);
}

/** Lo saca de la página de inicio. Repetirlo no falla. */
export function borrarComentario(token: string, id: string): Promise<ComentarioDelLocal> {
  return apiPost<ComentarioDelLocal>(`${DEL_LOCAL}/${encodeURIComponent(id)}/borrar`, token, {});
}

/** Deshace `borrarComentario`. */
export function mostrarComentario(token: string, id: string): Promise<ComentarioDelLocal> {
  return apiPost<ComentarioDelLocal>(`${DEL_LOCAL}/${encodeURIComponent(id)}/mostrar`, token, {});
}
