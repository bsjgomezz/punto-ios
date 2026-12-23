import { nombreDePermiso } from "@/features/auth/permisos";
import { ApiError, apiDelete, apiGet, apiPost, apiPut, rechazoDelEnvio } from "@/lib/api/client";

/** Contrato de `GET /api/v1/roles`. `version` es el token de concurrencia (xmin) como texto. */
export type RolGestion = {
  id: string;
  nombre: string;
  descripcion: string;
  esDeSistema: boolean;
  esAdministrador: boolean;
  permisos: string[];
  cantidadUsuarios: number;
  version: string;
};

export type PermisoCatalogo = {
  codigo: string;
  descripcion: string;
  grupo: string;
};

/** Catálogo agrupado de `GET /api/v1/roles/permisos`, en el orden del backend. */
export type GrupoPermisos = {
  nombre: string;
  permisos: PermisoCatalogo[];
};

export type DatosRol = {
  nombre: string;
  descripcion: string;
  permisos: string[];
};

export type DatosActualizacionRol = DatosRol & { version: string };

export function listarRolesGestion(token: string, signal?: AbortSignal): Promise<RolGestion[]> {
  return apiGet<RolGestion[]>("/api/v1/roles", token, signal);
}

export function listarCatalogoPermisos(token: string, signal?: AbortSignal): Promise<GrupoPermisos[]> {
  return apiGet<GrupoPermisos[]>("/api/v1/roles/permisos", token, signal);
}

export function crearRol(token: string, datos: DatosRol, signal?: AbortSignal): Promise<RolGestion> {
  return apiPost<RolGestion>("/api/v1/roles", token, datos, signal);
}

export function actualizarRol(
  token: string,
  id: string,
  datos: DatosActualizacionRol,
  signal?: AbortSignal,
): Promise<RolGestion> {
  return apiPut<RolGestion>(`/api/v1/roles/${encodeURIComponent(id)}`, token, datos, signal);
}

export function eliminarRol(token: string, id: string, signal?: AbortSignal): Promise<void> {
  return apiDelete(`/api/v1/roles/${encodeURIComponent(id)}`, token, signal);
}

export const MENSAJE_ROL_MODIFICADO =
  "Otra persona cambió este rol mientras lo editabas. Recargá para ver los cambios.";

export function esConflictoDeRol(error: unknown): boolean {
  return error instanceof ApiError && error.problem?.codigo === "rol_modificado";
}

function cantidadUsuariosDe(error: ApiError): number | null {
  const bruta = error.problem?.cantidadUsuarios;
  const cantidad = typeof bruta === "number" ? bruta : Number(bruta);
  return Number.isFinite(cantidad) && cantidad > 0 ? Math.trunc(cantidad) : null;
}

/** Explica en castellano por qué no se pudo crear, editar o eliminar un rol. */
export function mensajeDeErrorDeRoles(error: unknown): string {
  if (error instanceof ApiError) {
    switch (error.problem?.codigo) {
      case "rol_modificado":
        return MENSAJE_ROL_MODIFICADO;
      case "rol_con_usuarios": {
        const cantidad = cantidadUsuariosDe(error);
        return cantidad === null
          ? "No se puede eliminar: todavía hay personas que tienen este rol asignado."
          : `No se puede eliminar: ${cantidad} ${cantidad === 1 ? "persona la tiene" : "personas lo tienen"} asignado.`;
      }
      case "rol_de_sistema":
        return "Este rol es del sistema y no se puede eliminar.";
      case "rol_administrador_protegido":
        return "El rol Administrador siempre tiene todos los permisos y su nombre no se puede cambiar.";
      case "rol_duplicado":
        return "Ya existe un rol con ese nombre. Elegí otro.";
      case "rol_invalido":
        return "Revisá el nombre (entre 2 y 50 caracteres) y la descripción (hasta 200 caracteres).";
      case "permiso_inexistente":
        return "Uno de los permisos ya no existe. Recargá la pantalla y volvé a elegirlos.";
      case "rol_inexistente":
        return "Ese rol ya no existe. Recargá la lista para ver los roles actuales.";
      case "permiso_que_no_tenes": {
        const permiso = error.problem?.permiso;
        return typeof permiso === "string"
          ? `No podés dar un permiso que vos no tenés: "${nombreDePermiso(permiso)}". Pedíselo a un Administrador.`
          : "No podés dar un permiso que vos no tenés. Pedíselo a un Administrador.";
      }
    }
  }
  return rechazoDelEnvio(error) ?? "No se pudo guardar el rol. Fijate si hay internet y si la compu del local está prendida, y probá de nuevo.";
}
