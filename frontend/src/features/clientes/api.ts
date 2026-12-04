import { apiDelete, apiGet, apiPost, apiPut } from "@/lib/api/client";

export type Cliente = {
  id: string;
  nombre: string;
  apellido: string;
  telefono: string;
  email: string | null;
  direccion: string | null;
  observaciones: string | null;
  creadoEn: string;
  /** Fecha en que se generó el código de seguimiento vigente (el código en sí nunca viene acá). */
  codigoSeguimientoGeneradoEn?: string | null;
  /** Cuenta web unida a la ficha (el cliente ve sus reparaciones desde ahí). */
  cuentaWeb?: { id: string; email: string } | null;
  /** Si la ficha se anuló por duplicada: cuándo y por cuál se reemplazó. Solo lectura. */
  anulada?: { en: string; reemplazadaPorId: string | null; reemplazadaPorNombre: string | null } | null;
};

/** Valores con los que arranca el formulario de cliente (una ficha al editar, una cuenta web al crear su ficha). */
export type ValoresCliente = {
  nombre?: string | null;
  apellido?: string | null;
  telefono?: string | null;
  email?: string | null;
  direccion?: string | null;
  observaciones?: string | null;
};

export type Coincidencia = Pick<Cliente, "id" | "nombre" | "apellido" | "telefono">;

export type Pagina<T> = { items: T[]; page: number; pageSize: number; totalCount: number; totalPages: number };

export type NuevoCliente = {
  nombre: string;
  apellido: string;
  telefono: string;
  email?: string;
  direccion?: string;
  observaciones?: string;
  permitirDuplicado?: boolean;
  /** Cuenta web a la que se une la ficha nueva ("Crear ficha" desde una cuenta web). */
  cuentaWebId?: string;
  /** Ficha duplicada que se anula; sus equipos, reparaciones y código pasan a la nueva (exige `clientes.anular`). */
  anularClienteId?: string;
  /** Equipo que trae el cliente; se guarda junto con el cliente (solo en el alta). */
  equipo?: EquipoNuevo;
};

export type EquipoNuevo = {
  marca: string;
  modelo: string;
  almacenamiento?: string;
  color?: string;
  imeiSerie?: string;
};

export const TAMANO_PAGINA = 20;

export function buscarClientes(
  token: string,
  { q, page }: { q: string; page: number },
  signal?: AbortSignal,
): Promise<Pagina<Cliente>> {
  const params = new URLSearchParams({ page: String(page), pageSize: String(TAMANO_PAGINA) });
  if (q.trim()) params.set("q", q.trim());
  return apiGet<Pagina<Cliente>>(`/api/v1/clientes?${params}`, token, signal);
}

export function crearCliente(token: string, cliente: NuevoCliente): Promise<Cliente> {
  return apiPost<Cliente>("/api/v1/clientes", token, cliente);
}

export type CambioDeCampo = { campo: string; anterior: string | null; nuevo: string | null };

export type RegistroHistorial = {
  id: string;
  accion: "creado" | "editado" | string;
  usuarioId: string | null;
  usuario: string | null;
  fecha: string;
  cambios: CambioDeCampo[];
};

export type DatosCliente = NuevoCliente;

export function obtenerCliente(token: string, id: string, signal?: AbortSignal): Promise<Cliente> {
  return apiGet<Cliente>(`/api/v1/clientes/${encodeURIComponent(id)}`, token, signal);
}

export function actualizarCliente(token: string, id: string, datos: DatosCliente): Promise<Cliente> {
  return apiPut<Cliente>(`/api/v1/clientes/${encodeURIComponent(id)}`, token, datos);
}

export function historialDeCliente(token: string, id: string, signal?: AbortSignal): Promise<Pagina<RegistroHistorial>> {
  return apiGet<Pagina<RegistroHistorial>>(
    `/api/v1/clientes/${encodeURIComponent(id)}/historial?pageSize=50`,
    token,
    signal,
  );
}

/** Cuenta web (registro en la web) que todavía no tiene ficha en el local. */
export type CuentaWeb = {
  id: string;
  email: string;
  nombre: string | null;
  apellido: string | null;
  telefono: string | null;
  localidad: string | null;
  provinciaNombre: string | null;
  creadaEn: string;
};

export function listarCuentasWeb(
  token: string,
  { buscar, page }: { buscar: string; page: number },
  signal?: AbortSignal,
): Promise<Pagina<CuentaWeb>> {
  const params = new URLSearchParams({ page: String(page), pageSize: String(TAMANO_PAGINA) });
  if (buscar.trim()) params.set("buscar", buscar.trim());
  return apiGet<Pagina<CuentaWeb>>(`/api/v1/clientes/cuentas-web?${params}`, token, signal);
}

export function obtenerCuentaWeb(token: string, id: string, signal?: AbortSignal): Promise<CuentaWeb> {
  return apiGet<CuentaWeb>(`/api/v1/clientes/cuentas-web/${encodeURIComponent(id)}`, token, signal);
}

/** Une una ficha existente con una cuenta web. */
export function vincularCuentaWeb(token: string, clienteId: string, cuentaWebId: string): Promise<unknown> {
  return apiPost<unknown>(`/api/v1/clientes/${encodeURIComponent(clienteId)}/cuenta-web`, token, { cuentaWebId });
}

/** Separa la ficha de su cuenta web. */
export function desvincularCuentaWeb(token: string, clienteId: string): Promise<void> {
  return apiDelete(`/api/v1/clientes/${encodeURIComponent(clienteId)}/cuenta-web`, token);
}

/** Nombre para mostrar de una cuenta web: nombre y apellido si los cargó, si no el email. */
export function nombreDeCuentaWeb(cuenta: Pick<CuentaWeb, "nombre" | "apellido" | "email">): string {
  const nombre = [cuenta.nombre, cuenta.apellido].filter((p) => p && p.trim()).join(" ");
  return nombre || cuenta.email;
}
