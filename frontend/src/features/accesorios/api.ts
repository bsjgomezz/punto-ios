import type { Pagina } from "@/features/clientes/api";
import { apiDelete, apiGet, apiGetBlob, apiPost, apiPostForm, apiPut } from "@/lib/api/client";

/** Tipos de accesorio (catálogo fijo del backend, `TiposDeAccesorio`; también lo sirve `GET /accesorios/tipos`). */
export const TIPOS_DE_ACCESORIO = [
  { codigo: "cargador", nombre: "Cargador" },
  { codigo: "cable", nombre: "Cable" },
  { codigo: "bateria", nombre: "Batería" },
  { codigo: "funda", nombre: "Funda" },
  { codigo: "vidrio", nombre: "Vidrio templado" },
  { codigo: "auricular", nombre: "Auriculares" },
  { codigo: "soporte", nombre: "Soporte" },
  { codigo: "otro", nombre: "Otro" },
  { codigo: "repuesto", nombre: "Repuesto" },
] as const;

/** Tipos de la sección Accesorios: los repuestos tienen su propia sección (S29b). */
export const TIPOS_SIN_REPUESTO = TIPOS_DE_ACCESORIO.filter((t) => t.codigo !== "repuesto");

/** Estados de un producto: borrador → publicado ↔ oculto; cualquiera → archivado (definitivo). */
export const ESTADOS_DE_ACCESORIO = [
  { codigo: "borrador", nombre: "Borrador" },
  { codigo: "publicado", nombre: "Publicado" },
  { codigo: "oculto", nombre: "Oculto" },
  { codigo: "archivado", nombre: "Archivado" },
] as const;

/** Tipos de movimiento de stock. `venta` lo registra el sistema (todavía no tiene endpoint). */
export const TIPOS_DE_MOVIMIENTO = [
  { codigo: "ingreso", nombre: "Ingreso", signo: 1 },
  { codigo: "ajuste_positivo", nombre: "Ajuste positivo", signo: 1 },
  { codigo: "ajuste_negativo", nombre: "Ajuste negativo", signo: -1 },
  { codigo: "devolucion", nombre: "Devolución", signo: 1 },
  { codigo: "venta", nombre: "Venta", signo: -1 },
] as const;

/** Los que se pueden registrar a mano desde el panel. */
export type TipoDeMovimientoManual = "ingreso" | "ajuste_positivo" | "ajuste_negativo" | "devolucion";

/** Fotos por producto como máximo (igual que celulares). La primera es la portada. */
export const MAXIMO_FOTOS = 6;

export const TAMANO_PAGINA = 20;

/** Límites del dominio (backend: `Producto`, `VarianteDeProducto`, `MovimientoDeStock`). */
export const LIMITES = {
  nombreMin: 2,
  nombreMax: 80,
  marcaMax: 40,
  descripcionMax: 1000,
  modelosMax: 30,
  modeloMin: 2,
  modeloMax: 40,
  varianteNombreMax: 60,
  skuMax: 40,
  stockMinimoMax: 9999,
  motivoMin: 3,
  motivoMax: 200,
} as const;

const nombreEn = (lista: readonly { codigo: string; nombre: string }[], codigo: string) =>
  lista.find((e) => e.codigo === codigo)?.nombre ?? codigo;

export const nombreDeTipoDeAccesorio = (codigo: string) => nombreEn(TIPOS_DE_ACCESORIO, codigo);
export const nombreDeEstadoAccesorio = (codigo: string) => nombreEn(ESTADOS_DE_ACCESORIO, codigo);
export const nombreDeTipoDeMovimiento = (codigo: string) => nombreEn(TIPOS_DE_MOVIMIENTO, codigo);

/** +1 si el movimiento suma stock, -1 si lo resta. */
export const signoDeMovimiento = (codigo: string): number => TIPOS_DE_MOVIMIENTO.find((t) => t.codigo === codigo)?.signo ?? 1;

/** Un ajuste (positivo o negativo) exige motivo. */
export const exigeMotivo = (tipo: string) => tipo === "ajuste_positivo" || tipo === "ajuste_negativo";

/**
 * Estados a los que se puede pasar a mano desde el actual (mismas reglas que el backend; si no coincide, el backend
 * responde 409 `transicion_invalida`).
 */
export function transicionesDesde(estado: string): string[] {
  if (estado === "borrador") return ["publicado", "archivado"];
  if (estado === "publicado") return ["oculto", "archivado"];
  if (estado === "oculto") return ["publicado", "archivado"];
  return [];
}

export type TipoDeAccesorio = { codigo: string; nombre: string };

export type FotoProducto = { id: string; orden: number };

export type ProductoResumen = {
  id: string;
  tipo: string;
  tipoNombre: string;
  nombre: string;
  marca: string | null;
  estado: string;
  portadaFotoId: string | null;
  cantidadVariantes: number;
  stockTotal: number;
  precioDesde: number | null;
  precioHasta: number | null;
  /** Alguna variante activa con stock ≤ mínimo. */
  stockBajo: boolean;
};

export type Variante = {
  id: string;
  nombre: string;
  sku: string;
  precio: number;
  /** Solo con `accesorios.ver_costos`; si no, null. */
  costo: number | null;
  stockActual: number;
  /** Unidades reservadas en pedidos de la tienda (S23.10). Puede faltar en respuestas viejas: vale 0. */
  stockReservado?: number;
  /** `stockActual - stockReservado` (S23.10). Puede faltar en respuestas viejas. */
  disponible?: number;
  /** Solo con `accesorios.stock_minimo`; si no, null (se ve solo `stockBajo`). */
  stockMinimo: number | null;
  activa: boolean;
  stockBajo: boolean;
};

/** Unidades reservadas en pedidos (0 si el backend no lo manda). */
export const reservadasDe = (v: Pick<Variante, "stockReservado">): number => v.stockReservado ?? 0;

export type Producto = {
  id: string;
  tipo: string;
  tipoNombre: string;
  nombre: string;
  marca: string | null;
  descripcion: string | null;
  /** Vacía = universal. */
  modelosCompatibles: string[];
  estado: string;
  fotos: FotoProducto[];
  variantes: Variante[];
  creadoEn: string;
};

export type Movimiento = {
  id: string;
  tipo: string;
  cantidad: number;
  stockResultante: number;
  motivo: string | null;
  /** Solo con `accesorios.ver_costos`; si no, null. */
  costoUnitario: number | null;
  usuario: string | null;
  fecha: string;
};

export type DatosProducto = {
  tipo: string;
  nombre: string;
  marca?: string;
  descripcion?: string;
  modelosCompatibles: string[];
};

/** Ver y cambiar el stock mínimo de las variantes (Administrador, Admin2 y Gestión). */
export const PERMISO_STOCK_MINIMO = "accesorios.stock_minimo";

export type NuevaVariante = {
  nombre: string;
  /** Sin él el backend genera `ACC-######`. */
  sku?: string;
  precio: number;
  /** Solo con `accesorios.ver_costos`. */
  costo?: number;
  /** Solo con `accesorios.stock_minimo`. */
  stockMinimo?: number;
  /** > 0 crea un movimiento `ingreso` con motivo "Stock inicial". */
  stockInicial?: number;
};

export type EdicionVariante = {
  nombre: string;
  sku: string;
  /** Sin él queda el que está (sin `precios.definir`, otro que el actual da 403 `precio_no_permitido`). */
  precio?: number;
  /** Solo con `accesorios.ver_costos` (null = sin costo); sin el permiso no se manda. */
  costo?: number | null;
  /** false: no se tocó el costo y queda el que haya en ese momento (una compra lo pudo cambiar con la pantalla abierta). */
  actualizarCosto?: boolean;
  /** Solo con `accesorios.stock_minimo`; sin el permiso no se manda (queda el actual). */
  stockMinimo?: number;
  activa: boolean;
};

export type NuevoMovimiento = {
  tipo: TipoDeMovimientoManual;
  cantidad: number;
  motivo?: string;
  /** Solo en `ingreso` y con `accesorios.ver_costos`. */
  costoUnitario?: number;
};

export type FiltrosAccesorios = { buscar: string; tipo: string; estado: string; stockBajo: boolean; page: number };

const BASE = "/api/v1/accesorios";
const ruta = (id: string) => `${BASE}/${encodeURIComponent(id)}`;
const rutaVariante = (id: string, varianteId: string) => `${ruta(id)}/variantes/${encodeURIComponent(varianteId)}`;

/** `base`: `/api/v1/accesorios` o `/api/v1/repuestos` (la sección Repuestos lee por su propio endpoint). */
export function listarAccesorios(
  token: string,
  filtros: FiltrosAccesorios,
  signal?: AbortSignal,
  base: string = BASE,
  pageSize: number = TAMANO_PAGINA,
): Promise<Pagina<ProductoResumen>> {
  const params = new URLSearchParams({ page: String(filtros.page), pageSize: String(pageSize) });
  if (filtros.buscar.trim()) params.set("buscar", filtros.buscar.trim());
  if (filtros.tipo) params.set("tipo", filtros.tipo);
  if (filtros.estado) params.set("estado", filtros.estado);
  if (filtros.stockBajo) params.set("stockBajo", "true");
  return apiGet<Pagina<ProductoResumen>>(`${base}?${params}`, token, signal);
}

export function listarTiposDeAccesorio(token: string, signal?: AbortSignal): Promise<TipoDeAccesorio[]> {
  return apiGet<TipoDeAccesorio[]>(`${BASE}/tipos`, token, signal);
}

export function obtenerAccesorio(token: string, id: string, signal?: AbortSignal, base: string = BASE): Promise<Producto> {
  return apiGet<Producto>(`${base}/${encodeURIComponent(id)}`, token, signal);
}

/** Crea el producto en borrador. */
export function crearAccesorio(token: string, datos: DatosProducto): Promise<Producto> {
  return apiPost<Producto>(BASE, token, datos);
}

export function actualizarAccesorio(token: string, id: string, datos: DatosProducto): Promise<Producto> {
  return apiPut<Producto>(ruta(id), token, datos);
}

/** 409 `transicion_invalida`, `faltan_fotos` o `faltan_variantes`. */
export function cambiarEstadoDeAccesorio(token: string, id: string, estado: string): Promise<Producto> {
  return apiPost<Producto>(`${ruta(id)}/estado`, token, { estado });
}

/** Pide `precios.definir`: una variante no puede quedar sin precio. */
export function agregarVariante(token: string, id: string, datos: NuevaVariante): Promise<Producto> {
  return apiPost<Producto>(`${ruta(id)}/variantes`, token, datos);
}

export function actualizarVariante(token: string, id: string, varianteId: string, datos: EdicionVariante): Promise<Producto> {
  return apiPut<Producto>(rutaVariante(id, varianteId), token, datos);
}

/** Movimientos de una variante, el más nuevo primero. */
export function listarMovimientos(
  token: string,
  id: string,
  varianteId: string,
  page: number,
  signal?: AbortSignal,
  base: string = BASE,
): Promise<Pagina<Movimiento>> {
  const variante = `${base}/${encodeURIComponent(id)}/variantes/${encodeURIComponent(varianteId)}`;
  return apiGet<Pagina<Movimiento>>(`${variante}/movimientos?page=${page}`, token, signal);
}

/** Registra un movimiento de stock. 409 `stock_insuficiente` si dejaría el stock negativo. */
export function registrarMovimiento(token: string, id: string, varianteId: string, datos: NuevoMovimiento): Promise<Producto> {
  return apiPost<Producto>(`${rutaVariante(id, varianteId)}/movimientos`, token, datos);
}

export function subirFotoDeAccesorio(token: string, id: string, archivo: File): Promise<FotoProducto> {
  const datos = new FormData();
  datos.append("foto", archivo);
  return apiPostForm<FotoProducto>(`${ruta(id)}/fotos`, token, datos);
}

export function quitarFotoDeAccesorio(token: string, id: string, fotoId: string): Promise<void> {
  return apiDelete(`${ruta(id)}/fotos/${encodeURIComponent(fotoId)}`, token);
}

/** Guarda el orden: `fotoIds` lleva todas las fotos, una vez cada una (la primera es la portada). */
export function ordenarFotosDeAccesorio(token: string, id: string, fotoIds: string[]): Promise<FotoProducto[]> {
  return apiPut<FotoProducto[]>(`${ruta(id)}/fotos/orden`, token, { fotoIds });
}

/** Descarga la foto y devuelve una URL de objeto local (hay que revocarla al dejar de usarla). */
export async function obtenerFotoDeAccesorioUrl(token: string, id: string, fotoId: string, signal?: AbortSignal): Promise<string> {
  const blob = await apiGetBlob(`${ruta(id)}/fotos/${encodeURIComponent(fotoId)}`, token, signal);
  return URL.createObjectURL(blob);
}
