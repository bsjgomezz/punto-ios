import { ApiError, apiDelete, apiGet, apiPatch, apiPost, rechazoDelEnvio } from "@/lib/api/client";
import { esAdministrador } from "@/features/auth/permisos";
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
  /** Campos nuevos de la gestión de roles; opcionales para no romper listados antiguos. */
  esAdministrador?: boolean;
  cantidadUsuarios?: number;
  version?: string;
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
      case "solo_administrador":
        return "Solo un Administrador puede eliminar a otro Administrador.";
    }
  }
  return "No se pudo eliminar el usuario. Fijate si hay internet y si la compu del local está prendida, y probá de nuevo.";
}

/** Cuenta de Firebase que todavía no pertenece al personal. */
export type CuentaCliente = {
  id: string;
  email: string;
  emailVerificado: boolean;
  nombre: string | null;
  creadaEn: string;
  ultimoIngresoEn: string | null;
};

export const TAMANO_PAGINA_CUENTAS_CLIENTE = 20;

/** Cuentas de clientes, con búsqueda y paginado. El backend excluye a quienes ya son personal. */
export function listarCuentasCliente(
  token: string,
  filtros: { buscar?: string; pagina?: number },
  signal?: AbortSignal,
): Promise<Pagina<CuentaCliente>> {
  const params = new URLSearchParams({
    buscar: filtros.buscar ?? "",
    pagina: String(filtros.pagina ?? 1),
    tamano: String(TAMANO_PAGINA_CUENTAS_CLIENTE),
  });
  return apiGet<Pagina<CuentaCliente>>(`/api/v1/usuarios/cuentas-cliente?${params}`, token, signal);
}

/** Crea un usuario del personal a partir de una cuenta de cliente. */
export function pasarCuentaAPersonal(
  token: string,
  cuentaId: string,
  datos: { rolId: string; nombre?: string },
): Promise<Usuario> {
  return apiPost<Usuario>(`/api/v1/usuarios/desde-cuenta/${encodeURIComponent(cuentaId)}`, token, datos);
}

/** Explica en castellano por qué no se pudo pasar la cuenta a personal. */
export function mensajeDeErrorAlPasarCuenta(error: unknown): string {
  if (error instanceof ApiError) {
    switch (error.problem?.codigo) {
      case "cuenta_inexistente":
        return "Esa cuenta ya no existe. Recargá la lista para ver las cuentas actuales.";
      case "ya_es_personal":
        return "Esa persona ya es personal. Recargá la lista de usuarios.";
      case "rol_inexistente":
        return "Ese rol ya no existe. Elegí otro rol e intentá de nuevo.";
      case "email_sin_verificar":
        return "Esa persona todavía no confirmó su email. Pedile que abra el enlace que le llegó por correo y probá de nuevo.";
      case "solo_administrador":
        return "Solo un Administrador puede dar el rol Administrador.";
      case "rol_con_mas_permisos":
        return "Ese rol tiene permisos que vos no tenés. Elegí otro o pedíselo a un Administrador.";
    }
  }
  return rechazoDelEnvio(error) ?? "No se pudo pasar la cuenta a personal. Intentá de nuevo.";
}

/**
 * Los roles que esta persona puede dar: el servidor rechaza el Administrador si no lo es, y los que tienen permisos que no
 * tiene. No se ofrece lo que va a dar error.
 */
export function rolesQuePuedeDar(roles: Rol[], quien: { rol: string | null; permisos: string[] }): Rol[] {
  if (esAdministrador(quien)) return roles;
  return roles.filter((r) => !esAdministrador({ rol: r.nombre }) && r.permisos.every((p) => quien.permisos.includes(p)));
}

/** Solo un Administrador cambia, activa, desactiva o elimina a otro; y nadie se cambia a sí mismo. */
export const puedeCambiarA = (usuario: Usuario, quien: { rol: string | null }, esVos: boolean) =>
  !esVos && (!esAdministrador(usuario) || esAdministrador(quien));

export function listarRoles(token: string, signal?: AbortSignal): Promise<Rol[]> {
  return apiGet<Rol[]>("/api/v1/roles", token, signal);
}
