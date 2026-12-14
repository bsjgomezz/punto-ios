import type { Pagina } from "@/features/clientes/api";
import { ApiError, apiGet, apiPost, apiPut } from "@/lib/api/client";

export type Proveedor = { id: string; nombre: string };

/** Proveedor con todos sus datos (S29b): teléfono, nota y si está activo (baja lógica). */
export type ProveedorCompleto = Proveedor & { telefono: string | null; nota: string | null; activo: boolean };

export type DatosProveedor = { nombre: string; telefono?: string; nota?: string };

/** Límites del dominio (backend: `Proveedor`). */
export const LIMITES_PROVEEDOR = { nombreMax: 100, telefonoMax: 30, notaMax: 500 } as const;

export const TAMANO_PAGINA_PROVEEDORES = 20;

/** Tamaño máximo de página del backend: alcanza para los selectores de proveedor de compras. */
export const PROVEEDORES_PARA_ELEGIR = 100;

/** Sin espacios al principio ni al final y los de adentro reducidos a uno (como lo guarda el backend). */
export function limpiarNombreDeProveedor(nombre: string): string {
  return nombre.trim().split(/\s+/).filter(Boolean).join(" ");
}

/**
 * Misma forma de comparar que el backend (`Proveedor.NormalizarNombre`): sin espacios de más, en minúsculas y sin
 * tildes ni diéresis ("Repuestos  Ñandú " y "repuestos nandu" son el mismo).
 */
export function normalizarNombreDeProveedor(nombre: string): string {
  return limpiarNombreDeProveedor(nombre)
    .toLowerCase()
    .normalize("NFD")
    .replace(/[\u0300-\u036f]/g, "")
    .normalize("NFC");
}

/** Hasta 20 proveedores cuyo nombre contiene `buscar` (sin importar mayúsculas ni tildes); vacío: los primeros 20. */
export function buscarProveedores(token: string, buscar: string, signal?: AbortSignal): Promise<Proveedor[]> {
  return apiGet<Proveedor[]>(`/api/v1/proveedores?buscar=${encodeURIComponent(buscar)}`, token, signal);
}

/**
 * Da de alta el proveedor. Si ya existía uno con el mismo nombre normalizado, el backend responde 409
 * `proveedor_existente` con el existente: se devuelve ese (con `existente: true`) para elegirlo en vez de duplicarlo.
 */
export async function crearProveedor(token: string, nombre: string): Promise<{ proveedor: Proveedor; existente: boolean }> {
  try {
    return { proveedor: await apiPost<Proveedor>("/api/v1/proveedores", token, { nombre }), existente: false };
  } catch (error) {
    const existente = error instanceof ApiError && error.problem?.codigo === "proveedor_existente" ? error.problem.proveedor : undefined;
    if (esProveedor(existente)) return { proveedor: existente, existente: true };
    throw error;
  }
}

function esProveedor(valor: unknown): valor is Proveedor {
  return (
    typeof valor === "object" &&
    valor !== null &&
    typeof (valor as Proveedor).id === "string" &&
    typeof (valor as Proveedor).nombre === "string"
  );
}

/**
 * Listado paginado por orden alfabético (pide `compras.ver`). `buscar`: parte del nombre; `incluirInactivos`: también los
 * dados de baja.
 */
export function listarProveedores(
  token: string,
  filtros: { buscar: string; incluirInactivos: boolean; page: number; pageSize?: number },
  signal?: AbortSignal,
): Promise<Pagina<ProveedorCompleto>> {
  const params = new URLSearchParams({
    page: String(filtros.page),
    pageSize: String(filtros.pageSize ?? TAMANO_PAGINA_PROVEEDORES),
  });
  if (filtros.buscar.trim()) params.set("buscar", filtros.buscar.trim());
  if (filtros.incluirInactivos) params.set("incluirInactivos", "true");
  return apiGet<Pagina<ProveedorCompleto>>(`/api/v1/proveedores/listado?${params}`, token, signal);
}

/** Alta completa desde la pantalla de proveedores. 409 `proveedor_existente` si el nombre ya es de otro. */
export function darDeAltaProveedor(token: string, datos: DatosProveedor): Promise<ProveedorCompleto> {
  return apiPost<ProveedorCompleto>("/api/v1/proveedores", token, datos);
}

/** Reemplazo total: teléfono y nota vacíos se borran. */
export function actualizarProveedor(token: string, id: string, datos: DatosProveedor): Promise<ProveedorCompleto> {
  return apiPut<ProveedorCompleto>(`/api/v1/proveedores/${encodeURIComponent(id)}`, token, datos);
}

/** Baja lógica (409 `proveedor_ya_inactivo`). */
export function darDeBajaProveedor(token: string, id: string): Promise<ProveedorCompleto> {
  return apiPost<ProveedorCompleto>(`/api/v1/proveedores/${encodeURIComponent(id)}/baja`, token, {});
}

/** Vuelve a dar de alta un proveedor dado de baja (409 `proveedor_ya_activo`). */
export function reactivarProveedor(token: string, id: string): Promise<ProveedorCompleto> {
  return apiPost<ProveedorCompleto>(`/api/v1/proveedores/${encodeURIComponent(id)}/alta`, token, {});
}
