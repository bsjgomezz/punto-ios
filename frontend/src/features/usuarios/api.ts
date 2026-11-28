import { ApiError, apiDelete, apiGet, apiPatch, apiPost } from "@/lib/api/client";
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

/**
 * Borra la cuenta de acceso (solo si el usuario no tiene actividad registrada). Libera el email: si la persona
 * vuelve a necesitar acceso, hay que registrarla de nuevo.
 */
export function eliminarUsuario(token: string, id: string): Promise<void> {
  return apiDelete(`/api/v1/usuarios/${encodeURIComponent(id)}`, token);
}

/** Mensaje para mostrar en la fila cuando no se pudo eliminar un usuario. */
export function mensajeDeErrorAlEliminar(error: unknown): string {
  if (error instanceof ApiError) {
    switch (error.problem?.codigo) {
      case "usuario_con_historial":
        return "Este usuario ya tiene actividad registrada. Desactivalo en lugar de eliminarlo.";
      case "no_podes_eliminarte":
        return "No podés eliminar tu propia cuenta.";
      case "ultimo_administrador":
        return "No se puede dejar el sistema sin un administrador activo.";
      case "usuario_inexistente":
        return "Este usuario ya no existe. Recargá la página para ver la lista actualizada.";
    }
  }
  return "No se pudo eliminar el usuario. Verificá que el backend esté corriendo e intentá de nuevo.";
}

/**
 * Cuenta pendiente de habilitar: alguien que inició sesión con Firebase y todavía no está registrado como usuario.
 * El backend no lista las que ya tienen un usuario con ese email.
 */
export type SolicitudAcceso = {
  id: string;
  email: string;
  /** Sin verificar se puede registrar, pero la persona no entra hasta verificar su email. */
  emailVerificado: boolean;
  nombre: string | null;
  creadaEn: string;
  ultimaVezEn: string;
};

/** Cuentas pendientes de habilitar, las más recientes primero (como mucho 100). */
export function listarSolicitudes(token: string, signal?: AbortSignal): Promise<SolicitudAcceso[]> {
  return apiGet<SolicitudAcceso[]>("/api/v1/usuarios/solicitudes", token, signal);
}

/** Descarta una cuenta pendiente. Si esa persona vuelve a intentar ingresar, aparece de nuevo. */
export function descartarSolicitud(token: string, id: string): Promise<void> {
  return apiDelete(`/api/v1/usuarios/solicitudes/${encodeURIComponent(id)}`, token);
}

export function listarRoles(token: string, signal?: AbortSignal): Promise<Rol[]> {
  return apiGet<Rol[]>("/api/v1/roles", token, signal);
}
