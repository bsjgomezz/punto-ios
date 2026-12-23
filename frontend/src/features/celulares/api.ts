import type { Pagina, RegistroHistorial } from "@/features/clientes/api";
import { apiDelete, apiGet, apiGetBlob, apiPost, apiPostForm, apiPut } from "@/lib/api/client";
import type { ConOperacion } from "@/lib/envio-unico";
import type { PedidoDelCelular, Reserva, Venta } from "./reservas-api";

/** Estados de un celular en venta (mismos códigos que el backend, `EstadosDeCelular`). */
export const ESTADOS_DE_CELULAR = [
  { codigo: "borrador", nombre: "Borrador" },
  { codigo: "disponible", nombre: "Disponible" },
  { codigo: "reservado", nombre: "Reservado" },
  { codigo: "vendido", nombre: "Vendido" },
  { codigo: "oculto", nombre: "Oculto" },
  { codigo: "archivado", nombre: "Archivado" },
] as const;

/** Escala fija del estado físico (backend: `EstadosFisicos`). */
export const ESTADOS_FISICOS = [
  { codigo: "sellado", nombre: "Sellado" },
  { codigo: "excelente", nombre: "Excelente" },
  { codigo: "muy_bueno", nombre: "Muy bueno" },
  { codigo: "bueno", nombre: "Bueno" },
  { codigo: "con_detalles", nombre: "Con detalles" },
] as const;

/** Accesorios del catálogo fijo (backend: `AccesoriosDeCelular`); lo demás va en "otros accesorios". */
export const ACCESORIOS = [
  { codigo: "caja", nombre: "Caja" },
  { codigo: "cargador", nombre: "Cargador" },
  { codigo: "cable", nombre: "Cable" },
  { codigo: "funda", nombre: "Funda" },
  { codigo: "vidrio_templado", nombre: "Vidrio templado" },
  { codigo: "auriculares", nombre: "Auriculares" },
] as const;

/** Fotos por celular como máximo (backend: `CelularEnVenta.MaximoFotos`). La primera es la foto principal (la portada). */
export const MAXIMO_FOTOS = 6;

export const TAMANO_PAGINA = 20;

const nombreEn = (lista: readonly { codigo: string; nombre: string }[], codigo: string) =>
  lista.find((e) => e.codigo === codigo)?.nombre ?? codigo;

export const nombreDeEstadoCelular = (codigo: string) => nombreEn(ESTADOS_DE_CELULAR, codigo);
export const nombreDeEstadoFisico = (codigo: string) => nombreEn(ESTADOS_FISICOS, codigo);
export const nombreDeAccesorio = (codigo: string) => nombreEn(ACCESORIOS, codigo);

export type FotoCelular = { id: string; creadoEn: string };

/** Tope del precio, del costo y de cada gasto (backend: `CelularEnVenta.MontoMaximo`, igual que los montos del presupuesto). */
export const MONTO_MAXIMO = 99_999_999.99;

/** Largo máximo del concepto de un gasto (backend: `GastoReacondicionamiento.LargoMaximoConcepto`). */
export const LARGO_MAXIMO_CONCEPTO = 120;

export type FormaDePagoDelCosto = "efectivo" | "transferencia" | "pendiente" | "sin_plata";

/** Cómo se pagó un equipo o un arreglo (backend: `FormasDePagoDelCosto`). */
export const FORMAS_DE_PAGO_DEL_COSTO: readonly { codigo: FormaDePagoDelCosto; nombre: string }[] = [
  { codigo: "efectivo", nombre: "Efectivo" },
  { codigo: "transferencia", nombre: "Transferencia" },
  { codigo: "pendiente", nombre: "Todavía no" },
  { codigo: "sin_plata", nombre: "No puse plata (canje)" },
];

export const nombreDeFormaDePagoDelCosto = (codigo: string) => nombreEn(FORMAS_DE_PAGO_DEL_COSTO, codigo);

export type PagoDelCosto = {
  formaDePago: FormaDePagoDelCosto;
  /** Cuánta plata se puso; con "pendiente", cuánta falta poner; con "sin_plata", 0. */
  montoPagado: number;
  /** Cuándo salió la plata; null si no salió. */
  pagadoEn: string | null;
};

/** Lo que se manda de un pago. Con efectivo o transferencia, sale del libro con la fecha de ese momento. */
export type DatosDePagoDelCosto = { formaDePago: FormaDePagoDelCosto; montoPagado: number };

export type GastoReacondicionamiento = {
  id: string;
  concepto: string;
  monto: number;
  creadoEn: string;
  /** null = sin dato (se cargó antes de que se preguntara); un servidor anterior no lo manda. */
  pago?: PagoDelCosto | null;
};

/**
 * Costos y rentabilidad estimada (en pesos). Solo llegan con el permiso `celulares.ver_costos`; los calcula el backend.
 * `gananciaEstimada` usa el precio de venta o, de un vendido, el precio final de su venta; es null si falta el precio o el
 * costo de compra. `margenSobreCosto` (en %, 1 decimal) también si el costo total es 0. `editables`: si se pueden cambiar el
 * costo y los gastos (todo menos archivado y vendido, salvo que su venta todavía no tenga costo).
 */
export type CostosCelular = {
  costoCompra: number | null;
  gastos: GastoReacondicionamiento[];
  totalGastos: number;
  costoTotal: number;
  gananciaEstimada: number | null;
  margenSobreCosto: number | null;
  editables: boolean;
  /** Cómo se pagó el equipo. null = sin dato, o sin costo; un servidor anterior no lo manda y no pregunta cómo se pagó. */
  pagoCompra?: PagoDelCosto | null;
};

/** Ficha completa. El IMEI viene siempre enmascarado; el completo se pide aparte (queda registrado). */
export type Celular = {
  id: string;
  marca: string;
  modelo: string;
  almacenamiento: string;
  color: string | null;
  estadoFisico: string;
  saludBateria: number | null;
  imeiEnmascarado: string;
  defectos: string | null;
  accesorios: string[];
  otrosAccesorios: string | null;
  /** Precio de venta en pesos (null = sin precio). Hace falta para publicar. */
  precioVenta: number | null;
  estado: string;
  /** Estados a los que se puede pasar a mano desde el actual. */
  estadosDisponibles: string[];
  /** Si se pueden cambiar los datos y las fotos (borrador, disponible u oculto). */
  editable: boolean;
  fotos: FotoCelular[];
  creadoEn: string;
  /** Solo con `celulares.ver_costos`; si no, null. */
  costos: CostosCelular | null;
  /** Reserva vigente (estado reservado), o null. Opcional: fichas anteriores a la Fase 9 no la traen. */
  reservaActiva?: Reserva | null;
  /** Venta (estado vendido), o null. */
  venta?: Venta | null;
  /** Últimas reservas del equipo (historial corto, hasta 5), incluidas las de seña por decidir. */
  reservas?: Reserva[];
  /** Oculto porque se canceló o venció su reserva: espera que lo vuelvan a publicar (no lo ocultó el local). */
  ventaCaida?: boolean;
  /** Pedido de la tienda que lo tiene reservado, o null. Con una reserva a mano (con seña) viene `reservaActiva`. */
  reservadoPorPedido?: PedidoDelCelular | null;
  /** El equipo ya se había vendido con otra ficha (mismo IMEI) y volvió al local; null si no. */
  ventaAnterior?: { celularId: string; vendidoEn: string } | null;
};

export type CelularResumen = {
  id: string;
  marca: string;
  modelo: string;
  almacenamiento: string;
  color: string | null;
  estadoFisico: string;
  imeiEnmascarado: string;
  estado: string;
  precioVenta: number | null;
  portadaFotoId: string | null;
  cantidadFotos: number;
  creadoEn: string;
  /** Igual que en la ficha (`Celular`). */
  ventaCaida?: boolean;
};

/** Celular que ya tiene el IMEI (viene en el 409 `imei_duplicado`). */
export type CelularDuplicado = { id: string; marca: string; modelo: string; almacenamiento: string; estado: string };

export type DatosCelular = {
  marca: string;
  modelo: string;
  almacenamiento: string;
  color?: string;
  estadoFisico: string;
  saludBateria?: number;
  defectos?: string;
  accesorios: string[];
  otrosAccesorios?: string;
  /** En pesos; sin él queda sin precio. Al editar se manda siempre (la edición reemplaza todos los datos). */
  precioVenta?: number;
};

export type NuevoCelular = DatosCelular & { imei: string };

/** Si `actualizarImei` es falso el IMEI queda como está (la pantalla no lo conoce completo). */
export type EdicionCelular = DatosCelular & { actualizarImei: boolean; imei?: string };

const ruta = (id: string) => `/api/v1/celulares/${encodeURIComponent(id)}`;

export type FiltrosCelulares = {
  q: string;
  estado: string;
  /** `publicar`: ocultos porque se cayó la venta. `costo`: vendidos sin costo (403 sin `celulares.ver_costos`). */
  pendiente?: string;
  page: number;
};

export function listarCelulares(
  token: string,
  { q, estado, pendiente, page }: FiltrosCelulares,
  signal?: AbortSignal,
): Promise<Pagina<CelularResumen>> {
  const params = new URLSearchParams({ page: String(page), pageSize: String(TAMANO_PAGINA) });
  if (q.trim()) params.set("q", q.trim());
  if (estado) params.set("estado", estado);
  if (pendiente) params.set("pendiente", pendiente);
  return apiGet<Pagina<CelularResumen>>(`/api/v1/celulares?${params}`, token, signal);
}

export function obtenerCelular(token: string, id: string, signal?: AbortSignal): Promise<Celular> {
  return apiGet<Celular>(ruta(id), token, signal);
}

export function crearCelular(token: string, datos: NuevoCelular): Promise<Celular> {
  return apiPost<Celular>("/api/v1/celulares", token, datos);
}

export function actualizarCelular(token: string, id: string, datos: EdicionCelular): Promise<Celular> {
  return apiPut<Celular>(ruta(id), token, datos);
}

export function cambiarEstadoDeCelular(token: string, id: string, nuevoEstado: string): Promise<Celular> {
  return apiPost<Celular>(`${ruta(id)}/estado`, token, { nuevoEstado });
}

/** Devuelve el IMEI completo. El backend deja registrado quién lo consultó. */
export function revelarImeiDeCelular(token: string, id: string): Promise<{ imei: string }> {
  return apiPost<{ imei: string }>(`${ruta(id)}/imei`, token, {});
}

export function historialDeCelular(token: string, id: string, signal?: AbortSignal): Promise<Pagina<RegistroHistorial>> {
  return apiGet<Pagina<RegistroHistorial>>(`${ruta(id)}/historial?pageSize=50`, token, signal);
}

export function subirFotoDeCelular(token: string, id: string, archivo: File): Promise<FotoCelular> {
  const datos = new FormData();
  datos.append("foto", archivo);
  return apiPostForm<FotoCelular>(`${ruta(id)}/fotos`, token, datos);
}

export function quitarFotoDeCelular(token: string, id: string, fotoId: string): Promise<void> {
  return apiDelete(`${ruta(id)}/fotos/${encodeURIComponent(fotoId)}`, token);
}

/**
 * Guarda el orden de las fotos: `fotoIds` lleva todas las fotos del celular, una vez cada una, en el orden nuevo (la
 * primera es la foto principal). Devuelve las fotos ya ordenadas. Si no coinciden con las del celular el backend
 * responde 400 `orden_de_fotos_invalido`.
 */
export function ordenarFotosDeCelular(token: string, id: string, fotoIds: string[]): Promise<FotoCelular[]> {
  return apiPut<FotoCelular[]>(`${ruta(id)}/fotos/orden`, token, { fotoIds });
}

/**
 * Cambia el costo de compra (null = sin cargar, sin pago: lo que se había pagado vuelve). Pide `celulares.gestionar` y
 * `celulares.ver_costos`, igual que lo demás de los costos. 400 `forma_de_pago_requerida`, `forma_de_pago_invalida` o
 * `monto_pagado_invalido`; 409 `costos_no_editables`, `cuenta_no_configurada` u `operacion_repetida`.
 */
export function cambiarCostoDeCompra(
  token: string,
  id: string,
  datos: { costoCompra: number | null } & Partial<DatosDePagoDelCosto> & ConOperacion,
): Promise<CostosCelular> {
  return apiPut<CostosCelular>(`${ruta(id)}/costo`, token, datos);
}

export function agregarGastoDeCelular(
  token: string,
  id: string,
  gasto: { concepto: string; monto: number } & Partial<DatosDePagoDelCosto> & ConOperacion,
): Promise<CostosCelular> {
  return apiPost<CostosCelular>(`${ruta(id)}/gastos`, token, gasto);
}

/**
 * Marca pagado lo que se debía o corrige el medio o el monto, sin tocar el costo; vale también vendido o archivado. `gastoId`: el
 * arreglo, o null para el equipo. 404 `gasto_inexistente`; 409 `costo_sin_cargar`.
 */
export function cambiarPagoDelCosto(
  token: string,
  id: string,
  gastoId: string | null,
  datos: DatosDePagoDelCosto & ConOperacion,
): Promise<CostosCelular> {
  const cual = gastoId === null ? "costo" : `gastos/${encodeURIComponent(gastoId)}`;
  return apiPut<CostosCelular>(`${ruta(id)}/${cual}/pago`, token, datos);
}

/** Si había salido plata, vuelve. */
export function quitarGastoDeCelular(token: string, id: string, gastoId: string): Promise<void> {
  return apiDelete(`${ruta(id)}/gastos/${encodeURIComponent(gastoId)}`, token);
}

/**
 * Copia el costo cargado después de vender en la venta que quedó sin costo, una sola vez. `costoTotal`: el que vio la persona.
 * Pide `celulares.gestionar` y `celulares.ver_costos`. 409 `sin_venta`, `ganancia_ya_calculada`, `costo_sin_cargar` o
 * `costo_cambio` (el costo ya es otro: no cambia nada).
 */
export function recalcularGanancia(token: string, id: string, costoTotal: number): Promise<Celular> {
  return apiPost<Celular>(`${ruta(id)}/venta/recalcular-ganancia`, token, { costoTotal });
}

/** Monto válido para el backend: hasta 2 decimales y sin superar el tope (el signo lo controla quien llama). */
export function montoEnRango(monto: number): boolean {
  return Number.isFinite(monto) && monto <= MONTO_MAXIMO && Math.round(monto * 100) / 100 === monto;
}

/** Descarga la foto y devuelve una URL de objeto local para mostrarla (hay que revocarla al dejar de usarla). */
export async function obtenerFotoDeCelularUrl(token: string, id: string, fotoId: string, signal?: AbortSignal): Promise<string> {
  const blob = await apiGetBlob(`${ruta(id)}/fotos/${encodeURIComponent(fotoId)}`, token, signal);
  return URL.createObjectURL(blob);
}
