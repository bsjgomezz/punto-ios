import { API_BASE_URL } from "./config";

/** Cuerpo de error del backend (ProblemDetails) con el código de negocio en `codigo`. */
export type ProblemDetails = { title?: string; codigo?: string; [clave: string]: unknown };

export class ApiError extends Error {
  constructor(
    public readonly status: number,
    public readonly problem?: ProblemDetails,
  ) {
    super(problem?.title ?? `El servidor respondió ${status}.`);
    this.name = "ApiError";
  }
}

async function request<T>(
  method: "GET" | "POST" | "PUT" | "PATCH" | "DELETE",
  path: string,
  token: string | null,
  body?: unknown,
  signal?: AbortSignal,
): Promise<T> {
  // token null = pedido anónimo (portal público): no se manda Authorization.
  const headers: Record<string, string> = token === null ? {} : { Authorization: `Bearer ${token}` };
  if (body !== undefined) headers["Content-Type"] = "application/json";

  const response = await fetch(`${API_BASE_URL}${path}`, {
    method,
    headers,
    body: body === undefined ? undefined : JSON.stringify(body),
    cache: "no-store",
    signal,
  });

  if (!response.ok) {
    const problem = (await response.json().catch(() => undefined)) as ProblemDetails | undefined;
    throw new ApiError(response.status, problem);
  }
  // 204 No Content (p. ej. un DELETE) o cuerpo vacío: no hay JSON que leer.
  if (response.status === 204 || response.headers?.get("content-length") === "0") return undefined as T;
  return (await response.json()) as T;
}

/** GET autenticado: envía el Firebase ID Token en `Authorization: Bearer`. */
export function apiGet<T>(path: string, token: string, signal?: AbortSignal): Promise<T> {
  return request<T>("GET", path, token, undefined, signal);
}

/** POST autenticado con cuerpo JSON. */
export function apiPost<T>(path: string, token: string, body: unknown, signal?: AbortSignal): Promise<T> {
  return request<T>("POST", path, token, body, signal);
}

/** PUT autenticado con cuerpo JSON. */
export function apiPut<T>(path: string, token: string, body: unknown, signal?: AbortSignal): Promise<T> {
  return request<T>("PUT", path, token, body, signal);
}

/** PATCH autenticado con cuerpo JSON (cambios parciales). */
export function apiPatch<T>(path: string, token: string, body: unknown, signal?: AbortSignal): Promise<T> {
  return request<T>("PATCH", path, token, body, signal);
}

/** DELETE autenticado. Con 204 No Content resuelve `undefined`. */
export function apiDelete<T = void>(path: string, token: string, signal?: AbortSignal): Promise<T> {
  return request<T>("DELETE", path, token, undefined, signal);
}

/** GET anónimo (catálogo público): no manda el header Authorization. */
export function apiGetPublico<T>(path: string, signal?: AbortSignal): Promise<T> {
  return request<T>("GET", path, null, undefined, signal);
}

/** POST anónimo con cuerpo JSON (portal público): no manda el header Authorization. */
export function apiPostPublico<T>(path: string, body: unknown, signal?: AbortSignal): Promise<T> {
  return request<T>("POST", path, null, body, signal);
}

/** POST autenticado con `multipart/form-data` (subida de archivos). */
export function apiPostForm<T>(path: string, token: string, datos: FormData, signal?: AbortSignal): Promise<T> {
  return enviarFormulario<T>("POST", path, token, datos, signal);
}

/** PUT autenticado con `multipart/form-data` (reemplazar un archivo). */
export function apiPutForm<T>(path: string, token: string, datos: FormData, signal?: AbortSignal): Promise<T> {
  return enviarFormulario<T>("PUT", path, token, datos, signal);
}

async function enviarFormulario<T>(
  method: "POST" | "PUT",
  path: string,
  token: string,
  datos: FormData,
  signal?: AbortSignal,
): Promise<T> {
  // Sin Content-Type: el navegador arma el multipart con su boundary.
  const response = await fetch(`${API_BASE_URL}${path}`, {
    method,
    headers: { Authorization: `Bearer ${token}` },
    body: datos,
    cache: "no-store",
    signal,
  });
  if (!response.ok) {
    const problem = (await response.json().catch(() => undefined)) as ProblemDetails | undefined;
    throw new ApiError(response.status, problem);
  }
  return (await response.json()) as T;
}

/** GET autenticado de un archivo binario (p. ej. una foto). */
export async function apiGetBlob(path: string, token: string, signal?: AbortSignal): Promise<Blob> {
  const response = await fetch(`${API_BASE_URL}${path}`, {
    headers: { Authorization: `Bearer ${token}` },
    cache: "no-store",
    signal,
  });
  if (!response.ok) {
    const problem = (await response.json().catch(() => undefined)) as ProblemDetails | undefined;
    throw new ApiError(response.status, problem);
  }
  return await response.blob();
}
