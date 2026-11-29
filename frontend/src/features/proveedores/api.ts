import { ApiError, apiGet, apiPost } from "@/lib/api/client";

export type Proveedor = { id: string; nombre: string };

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
