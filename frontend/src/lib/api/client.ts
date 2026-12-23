import { API_BASE_URL } from "./config";

/** Cuerpo de error del backend (ProblemDetails) con el código de negocio en `codigo`. */
export type ProblemDetails = { title?: string; codigo?: string; [clave: string]: unknown };

export class ApiError extends Error {
  constructor(
    public readonly status: number,
    public readonly problem?: ProblemDetails,
  ) {
    super(problem?.title ?? (status === 413 ? "Lo que mandaste es demasiado grande." : `El servidor respondió ${status}.`));
    this.name = "ApiError";
  }
}

/**
 * Rechazos que puede dar cualquier pantalla y que no se arreglan reintentando: demasiado grande (413) o con caracteres que no
 * se pueden usar (`texto_invalido`). El texto para mostrar, o null si es otra cosa. Para los mensajes que, si no reconocen el
 * código, le echan la culpa a la conexión.
 */
export function rechazoDelEnvio(error: unknown): string | null {
  if (!(error instanceof ApiError)) return null;
  return error.status === 413 || error.problem?.codigo === "texto_invalido" ? error.message : null;
}

/**
 * Sin los caracteres de control que a veces trae un texto pegado (menos el tab y el salto de línea): en una dirección o en un
 * filtro no buscan nada, y el servidor rechaza el pedido entero (400 `texto_invalido`).
 */
const sinControles = (path: string) => path.replace(/%(?:0[0-8bcef]|1[0-9a-f]|7f|c2%[89][0-9a-f])/gi, "");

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

  const response = await fetch(`${API_BASE_URL}${sinControles(path)}`, {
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

/** Espera `ms` o corta antes si se aborta. */
function esperar(ms: number, signal?: AbortSignal): Promise<void> {
  return new Promise((resolve, reject) => {
    if (signal?.aborted) return reject(signal.reason);
    const id = setTimeout(resolve, ms);
    signal?.addEventListener("abort", () => {
      clearTimeout(id);
      reject(signal.reason);
    }, { once: true });
  });
}

/** Un fallo vale reintentarlo si es de red (el túnel al backend a veces corta) o un 5xx. Nunca un 4xx. */
function esTransitorio(error: unknown): boolean {
  if (error instanceof ApiError) return error.status >= 500;
  return error instanceof TypeError;
}

/**
 * GET autenticado que reintenta los fallos transitorios (red o 5xx), hasta 3 intentos con 0,6 s y 1,5 s de espera.
 * Para consultas de arranque como la sesión, donde un corte suelto dejaba al usuario afuera.
 */
export async function apiGetConReintentos<T>(
  path: string,
  token: string,
  signal?: AbortSignal,
  esperas: readonly number[] = [600, 1500],
): Promise<T> {
  for (let intento = 0; ; intento++) {
    try {
      return await apiGet<T>(path, token, signal);
    } catch (error) {
      if (signal?.aborted || intento >= esperas.length || !esTransitorio(error)) throw error;
      await esperar(esperas[intento], signal);
    }
  }
}
