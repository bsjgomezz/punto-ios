import { apiGet, apiPatch, apiPost } from "@/lib/api/client";
import type { Pagina } from "@/features/clientes/api";

export type Usuario = {
  id: string;
  email: string;
  nombre: string;
  activo: boolean;
  rolId: string;
  rol: string;
  /** false mientras la persona no ingresó nunca (no hay cuenta de Firebase asociada). */
  vinculado: boolean;
  creadoEn: string;
  ultimoIngresoEn: string | null;
};

export type Rol = {
  id: string;
  nombre: string;
  descripcion: string;
  esDeSistema: boolean;
  permisos: string[];
};

export type NuevoUsuario = { email: string; nombre: string; rolId: string };

export type CambioUsuario = { rolId?: string; activo?: boolean };

export const TAMANO_PAGINA_USUARIOS = 20;

export function listarUsuarios(token: string, page: number, signal?: AbortSignal): Promise<Pagina<Usuario>> {
  const params = new URLSearchParams({ page: String(page), pageSize: String(TAMANO_PAGINA_USUARIOS) });
  return apiGet<Pagina<Usuario>>(`/api/v1/usuarios?${params}`, token, signal);
}

export function crearUsuario(token: string, usuario: NuevoUsuario): Promise<Usuario> {
  return apiPost<Usuario>("/api/v1/usuarios", token, usuario);
}

export function actualizarUsuario(token: string, id: string, cambio: CambioUsuario): Promise<Usuario> {
  return apiPatch<Usuario>(`/api/v1/usuarios/${encodeURIComponent(id)}`, token, cambio);
}

export function listarRoles(token: string, signal?: AbortSignal): Promise<Rol[]> {
  return apiGet<Rol[]>("/api/v1/roles", token, signal);
}
