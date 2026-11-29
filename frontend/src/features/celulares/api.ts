import type { Pagina, RegistroHistorial } from "@/features/clientes/api";
import { apiDelete, apiGet, apiGetBlob, apiPost, apiPostForm, apiPut } from "@/lib/api/client";

/** Estados de un celular en venta (mismos códigos que el backend, `EstadosDeCelular`). */
export const ESTADOS_DE_CELULAR = [
  { codigo: "borrador", nombre: "Borrador" },
  { codigo: "disponible", nombre: "Disponible" },
  { codigo: "reservado", nombre: "Reservado" },
  { codigo: "vendido", nombre: "Vendido" },
  { codigo: "oculto", nombre: "Oculto" },
  { codigo: "archivado", nombre: "Archivado" },
] as const;

/** Escala fija del estado físico (backend: `EstadosFisicos`). */
export const ESTADOS_FISICOS = [
  { codigo: "como_nuevo", nombre: "Como nuevo" },
  { codigo: "excelente", nombre: "Excelente" },
  { codigo: "muy_bueno", nombre: "Muy bueno" },
  { codigo: "bueno", nombre: "Bueno" },
  { codigo: "con_detalles", nombre: "Con detalles" },
] as const;

/** Accesorios del catálogo fijo (backend: `AccesoriosDeCelular`); lo demás va en "otros accesorios". */
export const ACCESORIOS = [
  { codigo: "caja", nombre: "Caja" },
  { codigo: "cargador", nombre: "Cargador" },
  { codigo: "cable", nombre: "Cable" },
  { codigo: "funda", nombre: "Funda" },
  { codigo: "vidrio_templado", nombre: "Vidrio templado" },
  { codigo: "auriculares", nombre: "Auriculares" },
] as const;

/** Fotos por celular como máximo (backend: `CelularEnVenta.MaximoFotos`). La primera es la portada. */
export const MAXIMO_FOTOS = 6;

export const TAMANO_PAGINA = 20;

const nombreEn = (lista: readonly { codigo: string; nombre: string }[], codigo: string) =>
  lista.find((e) => e.codigo === codigo)?.nombre ?? codigo;

export const nombreDeEstadoCelular = (codigo: string) => nombreEn(ESTADOS_DE_CELULAR, codigo);
export const nombreDeEstadoFisico = (codigo: string) => nombreEn(ESTADOS_FISICOS, codigo);
export const nombreDeAccesorio = (codigo: string) => nombreEn(ACCESORIOS, codigo);

export type FotoCelular = { id: string; creadoEn: string };

/** Ficha completa. El IMEI viene siempre enmascarado; el completo se pide aparte (queda registrado). */
export type Celular = {
  id: string;
  marca: string;
  modelo: string;
  almacenamiento: string;
  color: string | null;
  estadoFisico: string;
  saludBateria: number | null;
  imeiEnmascarado: string;
  defectos: string | null;
  accesorios: string[];
  otrosAccesorios: string | null;
  estado: string;
  /** Estados a los que se puede pasar a mano desde el actual. */
  estadosDisponibles: string[];
  /** Si se pueden cambiar los datos y las fotos (borrador, disponible u oculto). */
  editable: boolean;
  fotos: FotoCelular[];
  creadoEn: string;
};

export type CelularResumen = {
  id: string;
  marca: string;
  modelo: string;
  almacenamiento: string;
  color: string | null;
  estadoFisico: string;
  imeiEnmascarado: string;
  estado: string;
  portadaFotoId: string | null;
  cantidadFotos: number;
  creadoEn: string;
};

/** Celular que ya tiene el IMEI (viene en el 409 `imei_duplicado`). */
export type CelularDuplicado = { id: string; marca: string; modelo: string; almacenamiento: string; estado: string };

export type DatosCelular = {
  marca: string;
  modelo: string;
  almacenamiento: string;
  color?: string;
  estadoFisico: string;
  saludBateria?: number;
  defectos?: string;
  accesorios: string[];
  otrosAccesorios?: string;
};

export type NuevoCelular = DatosCelular & { imei: string };

/** Si `actualizarImei` es falso el IMEI queda como está (la pantalla no lo conoce completo). */
export type EdicionCelular = DatosCelular & { actualizarImei: boolean; imei?: string };

const ruta = (id: string) => `/api/v1/celulares/${encodeURIComponent(id)}`;

export function listarCelulares(
  token: string,
  { q, estado, page }: { q: string; estado: string; page: number },
  signal?: AbortSignal,
): Promise<Pagina<CelularResumen>> {
  const params = new URLSearchParams({ page: String(page), pageSize: String(TAMANO_PAGINA) });
  if (q.trim()) params.set("q", q.trim());
  if (estado) params.set("estado", estado);
  return apiGet<Pagina<CelularResumen>>(`/api/v1/celulares?${params}`, token, signal);
}

export function obtenerCelular(token: string, id: string, signal?: AbortSignal): Promise<Celular> {
  return apiGet<Celular>(ruta(id), token, signal);
}

export function crearCelular(token: string, datos: NuevoCelular): Promise<Celular> {
  return apiPost<Celular>("/api/v1/celulares", token, datos);
}

export function actualizarCelular(token: string, id: string, datos: EdicionCelular): Promise<Celular> {
  return apiPut<Celular>(ruta(id), token, datos);
}

export function cambiarEstadoDeCelular(token: string, id: string, nuevoEstado: string): Promise<Celular> {
  return apiPost<Celular>(`${ruta(id)}/estado`, token, { nuevoEstado });
}

/** Devuelve el IMEI completo. El backend deja registrado quién lo consultó. */
export function revelarImeiDeCelular(token: string, id: string): Promise<{ imei: string }> {
  return apiPost<{ imei: string }>(`${ruta(id)}/imei`, token, {});
}

export function historialDeCelular(token: string, id: string, signal?: AbortSignal): Promise<Pagina<RegistroHistorial>> {
  return apiGet<Pagina<RegistroHistorial>>(`${ruta(id)}/historial?pageSize=50`, token, signal);
}

export function subirFotoDeCelular(token: string, id: string, archivo: File): Promise<FotoCelular> {
  const datos = new FormData();
  datos.append("foto", archivo);
  return apiPostForm<FotoCelular>(`${ruta(id)}/fotos`, token, datos);
}

export function quitarFotoDeCelular(token: string, id: string, fotoId: string): Promise<void> {
  return apiDelete(`${ruta(id)}/fotos/${encodeURIComponent(fotoId)}`, token);
}

/** Descarga la foto y devuelve una URL de objeto local para mostrarla (hay que revocarla al dejar de usarla). */
export async function obtenerFotoDeCelularUrl(token: string, id: string, fotoId: string, signal?: AbortSignal): Promise<string> {
  const blob = await apiGetBlob(`${ruta(id)}/fotos/${encodeURIComponent(fotoId)}`, token, signal);
  return URL.createObjectURL(blob);
}
