import {
  ApiError,
  apiDelete,
  apiGet,
  apiGetBlob,
  apiPost,
  apiPut,
  apiPutForm,
} from "@/lib/api/client";
import { MENSAJE_CODIGO_INVALIDO, mensajeDeErrorDelPortal, type PortalData } from "@/features/portal/api";

/** Perfil de la cuenta de cliente (S23.8). Nunca trae teléfono, notas ni ids de la ficha vinculada. */
export type PerfilDto = {
  email: string;
  nombre: string | null;
  apellido: string | null;
  telefono: string | null;
  localidad: string | null;
  /** Código del catálogo de provincias (p. ej. "santa_fe"). */
  provincia: string | null;
  provinciaNombre: string | null;
  tieneFoto: boolean;
  /** Versión de la foto (ticks de la última actualización); null sin foto. */
  fotoVersion: number | string | null;
  vinculada: boolean;
  /** Nombre de pila de la ficha vinculada, para "Vinculada con la ficha de {nombre}". */
  clienteNombre: string | null;
};

export type DatosPerfil = {
  nombre: string;
  apellido: string;
  telefono: string | null;
  localidad: string | null;
  provincia: string | null;
};

export type Provincia = { codigo: string; nombre: string };

const BASE = "/api/v1/mi-cuenta";

export function obtenerPerfil(token: string, signal?: AbortSignal): Promise<PerfilDto> {
  return apiGet<PerfilDto>(`${BASE}/perfil`, token, signal);
}

export function guardarPerfil(token: string, datos: DatosPerfil): Promise<PerfilDto> {
  return apiPut<PerfilDto>(`${BASE}/perfil`, token, datos);
}

export function obtenerProvincias(token: string, signal?: AbortSignal): Promise<Provincia[]> {
  return apiGet<Provincia[]>(`${BASE}/provincias`, token, signal);
}

/** Sube (o reemplaza) la foto de perfil: multipart con el campo `archivo`. */
export function subirFoto(token: string, archivo: File): Promise<PerfilDto> {
  const datos = new FormData();
  datos.append("archivo", archivo);
  return apiPutForm<PerfilDto>(`${BASE}/foto`, token, datos);
}

export function quitarFoto(token: string): Promise<PerfilDto> {
  return apiDelete<PerfilDto>(`${BASE}/foto`, token);
}

/** La foto se pide con el token (no es pública): se muestra con un blob URL. */
export function obtenerFoto(token: string, signal?: AbortSignal): Promise<Blob> {
  return apiGetBlob(`${BASE}/foto`, token, signal);
}

export function vincularReparaciones(token: string, codigo: string): Promise<PerfilDto> {
  return apiPost<PerfilDto>(`${BASE}/vincular`, token, { codigo: codigo.trim() });
}

export function desvincularReparaciones(token: string): Promise<PerfilDto> {
  return apiDelete<PerfilDto>(`${BASE}/vincular`, token);
}

/** El mismo `PortalDto` del portal, para la ficha vinculada a la cuenta. 404 `sin_vincular` si no hay ficha. */
export function obtenerReparaciones(token: string, signal?: AbortSignal): Promise<PortalData> {
  return apiGet<PortalData>(`${BASE}/reparaciones`, token, signal);
}

/** Igual que el portal pero sin el código: la ficha sale de la cuenta. */
export function responderPresupuesto(
  token: string,
  numeroOrden: number,
  versionPresupuesto: number,
  aprobado: boolean,
): Promise<PortalData> {
  return apiPost<PortalData>(`${BASE}/presupuesto/respuesta`, token, { numeroOrden, versionPresupuesto, aprobado });
}

export function codigoDeError(error: unknown): string | null {
  if (!(error instanceof ApiError)) return null;
  const codigo = error.problem?.codigo;
  return typeof codigo === "string" ? codigo : null;
}

/** El texto del servidor solo si es un error de negocio (trae `codigo`); los errores del framework vienen en inglés. */
function textoDelServidor(error: unknown): string | null {
  if (!(error instanceof ApiError) || !codigoDeError(error)) return null;
  const titulo = error.problem?.title;
  return typeof titulo === "string" && titulo.trim() ? titulo : null;
}

export const MENSAJE_CONEXION = "No pudimos guardar los cambios. Verificá tu conexión e intentá de nuevo.";

// ---------- Datos ----------

export type CampoPerfil = "nombre" | "apellido" | "telefono" | "localidad" | "provincia";

export const LIMITES_PERFIL = { nombre: 60, apellido: 60, telefono: 30, localidad: 80 } as const;

const CAMPO_POR_CODIGO: Record<string, CampoPerfil> = {
  nombre_invalido: "nombre",
  apellido_invalido: "apellido",
  telefono_invalido: "telefono",
  localidad_invalida: "localidad",
  provincia_invalida: "provincia",
};

/** Textos propios por si el servidor no manda el suyo; también los usa la validación previa del formulario. */
export const MENSAJES_DE_CAMPO: Record<CampoPerfil, string> = {
  nombre: "Escribí tu nombre (hasta 60 caracteres).",
  apellido: "Escribí tu apellido (hasta 60 caracteres).",
  telefono: "Revisá el teléfono: tiene que tener al menos 8 números.",
  localidad: "La localidad puede tener hasta 80 caracteres.",
  provincia: "Elegí una provincia de la lista.",
};

/** Error de guardado ubicado en su campo, o general si no corresponde a ninguno. */
export function errorDeGuardado(error: unknown): { campo: CampoPerfil | null; mensaje: string } {
  const codigo = codigoDeError(error);
  const campo = codigo ? (CAMPO_POR_CODIGO[codigo] ?? null) : null;
  if (campo) return { campo, mensaje: textoDelServidor(error) ?? MENSAJES_DE_CAMPO[campo] };
  if (error instanceof ApiError && error.status === 429) return { campo: null, mensaje: mensajeDeErrorDelPortal(error) };
  return { campo: null, mensaje: textoDelServidor(error) ?? MENSAJE_CONEXION };
}

// ---------- Foto ----------

export const TIPOS_DE_FOTO = ["image/jpeg", "image/png", "image/webp"] as const;
export const TAMANO_MAXIMO_FOTO = 5 * 1024 * 1024;
export const MENSAJE_FOTO_INVALIDA = "La foto tiene que ser JPG, PNG o WebP.";
export const MENSAJE_FOTO_MUY_GRANDE = "La foto no puede pesar más de 5 MB.";

/** Control previo en el navegador (el servidor igual detecta el formato por contenido). null si está bien. */
export function problemaDeFoto(archivo: File): string | null {
  if (!(TIPOS_DE_FOTO as readonly string[]).includes(archivo.type)) return MENSAJE_FOTO_INVALIDA;
  if (archivo.size > TAMANO_MAXIMO_FOTO) return MENSAJE_FOTO_MUY_GRANDE;
  return null;
}

export function mensajeDeErrorDeFoto(error: unknown): string {
  const codigo = codigoDeError(error);
  if (codigo === "foto_invalida") return textoDelServidor(error) ?? MENSAJE_FOTO_INVALIDA;
  if (codigo === "foto_muy_grande") return textoDelServidor(error) ?? MENSAJE_FOTO_MUY_GRANDE;
  if (error instanceof ApiError && error.status === 429) return mensajeDeErrorDelPortal(error);
  if (error instanceof ApiError && error.status === 413) return MENSAJE_FOTO_MUY_GRANDE;
  return textoDelServidor(error) ?? "No pudimos cambiar la foto. Verificá tu conexión e intentá de nuevo.";
}

// ---------- Vincular ----------

export const MENSAJE_CLIENTE_YA_VINCULADO = "Ese código ya está vinculado a otra cuenta. Pedí ayuda en el local.";

export function mensajeDeErrorAlVincular(error: unknown): string {
  // 429: el texto propio dice cuánto esperar (con `reintentarEnSegundos`).
  if (error instanceof ApiError && error.status === 429) return mensajeDeErrorDelPortal(error);
  const codigo = codigoDeError(error);
  const delServidor = textoDelServidor(error);
  if (codigo === "codigo_invalido") return delServidor ?? MENSAJE_CODIGO_INVALIDO;
  if (codigo === "cliente_ya_vinculado") return delServidor ?? MENSAJE_CLIENTE_YA_VINCULADO;
  if (codigo === "cuenta_ya_vinculada") return delServidor ?? "Tu cuenta ya está vinculada con otra ficha.";
  return delServidor ?? "No pudimos vincular tus reparaciones. Verificá tu conexión e intentá de nuevo.";
}

export function mensajeDeErrorAlDesvincular(error: unknown): string {
  if (error instanceof ApiError && error.status === 429) return mensajeDeErrorDelPortal(error);
  return textoDelServidor(error) ?? "No pudimos desvincular tus reparaciones. Verificá tu conexión e intentá de nuevo.";
}

// ---------- Presentación ----------

/** Iniciales para el avatar: nombre y apellido; si no hay, la primera letra del email. */
export function inicialesDe(perfil: Pick<PerfilDto, "nombre" | "apellido" | "email">): string {
  const letras = [perfil.nombre, perfil.apellido]
    .map((parte) => parte?.trim().charAt(0) ?? "")
    .join("");
  const base = letras || perfil.email.trim().charAt(0);
  return base.toLocaleUpperCase("es-AR");
}

/** "San Justo, Santa Fe", "San Justo" o "Santa Fe"; null si no cargó ninguno. */
export function ubicacionDe(perfil: Pick<PerfilDto, "localidad" | "provinciaNombre">): string | null {
  const partes = [perfil.localidad?.trim(), perfil.provinciaNombre?.trim()].filter((parte): parte is string => !!parte);
  return partes.length > 0 ? partes.join(", ") : null;
}
