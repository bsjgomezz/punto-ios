import type { Pagina } from "@/features/clientes/api";
import { nombreDeGarantia } from "@/features/reparaciones/api";
import { ApiError, apiGet, apiPost } from "@/lib/api/client";

/** Métodos de pago (backend: `MetodosDePago`), en el orden de los botones. */
export const METODOS_DE_PAGO = [
  { codigo: "efectivo", nombre: "Efectivo", corto: "Efectivo" },
  { codigo: "transferencia_bancaria", nombre: "Transferencia bancaria", corto: "Transferencia" },
  { codigo: "tarjeta_debito", nombre: "Tarjeta de débito", corto: "Débito" },
  { codigo: "tarjeta_credito", nombre: "Tarjeta de crédito", corto: "Crédito" },
  { codigo: "mercado_pago", nombre: "Mercado Pago", corto: "Mercado Pago" },
] as const;

export type MetodoDePago = (typeof METODOS_DE_PAGO)[number]["codigo"];

export const nombreDeMetodo = (codigo: string) => METODOS_DE_PAGO.find((m) => m.codigo === codigo)?.nombre ?? codigo;

/** Límites del dominio (backend: `VentaDeMostrador`). */
export const LIMITES_VENTA = {
  itemsMax: 50,
  cantidadMin: 1,
  cantidadMax: 999,
  notaMax: 300,
  motivoMin: 3,
  motivoMax: 300,
  busquedaMax: 60,
} as const;

export const PERMISOS_MOSTRADOR = {
  registrar: "ventas_mostrador.registrar",
  descuento: "ventas_mostrador.descuento",
  anular: "ventas_mostrador.anular",
} as const;

export const TAMANO_PAGINA_VENTAS = 50;

/** Vender un celular pide además este permiso (lo revisa el backend). */
export const PERMISO_VENDER_CELULARES = "celulares.vender";

/** Variante que se puede vender: precio de lista y unidades disponibles (sin lo reservado). */
export type VarianteParaVender = {
  varianteId: string;
  productoId: string;
  productoNombre: string;
  varianteNombre: string;
  sku: string;
  tipoProducto: string;
  precio: number;
  disponible: number;
  /** Un servidor anterior no la manda. */
  portadaFotoId?: string | null;
};

/** Celular disponible y con precio, listo para vender. Sin IMEI ni costos. */
export type CelularParaVender = {
  celularId: string;
  nombre: string;
  almacenamiento: string;
  color: string | null;
  estadoFisico: string;
  saludBateria: number | null;
  precio: number;
  portadaFotoId: string | null;
};

export type ItemDeVenta = {
  varianteId: string;
  productoId: string;
  productoNombre: string;
  varianteNombre: string;
  sku: string;
  tipoProducto: string;
  cantidad: number;
  precioLista: number;
  precioUnitario: number;
  subtotal: number;
};

export type CelularDeVenta = {
  celularId: string;
  nombre: string;
  precio: number;
  /** Código de la garantía. */
  garantia: string;
  garantiaVenceEn: string | null;
};

export type VentaDeMostrador = {
  id: string;
  /** `V-000045`. */
  numero: string;
  estado: "registrada" | "anulada" | string;
  /** Solo los accesorios; los celulares van aparte. */
  items: ItemDeVenta[];
  /** Un servidor anterior no lo manda. */
  celulares?: CelularDeVenta[];
  unidades: number;
  total: number;
  tieneDescuento: boolean;
  metodoPago: string;
  clienteId: string | null;
  cliente: string | null;
  nota: string | null;
  usuario: string | null;
  registradaEn: string;
  anuladaEn: string | null;
  anuladaPor: string | null;
  motivoAnulacion: string | null;
};

export type TotalPorMetodo = { metodo: string; nombre: string; ventas: number; total: number };

export type ListadoDeVentas = {
  ventas: Pagina<VentaDeMostrador>;
  resumen: { ventas: number; total: number; anuladas: number; porMetodo: TotalPorMetodo[] };
};

export type NuevaVenta = {
  items?: { varianteId: string; cantidad: number; precioUnitario?: number }[];
  celulares?: { celularId: string; precio?: number; garantia: string }[];
  metodoPago: MetodoDePago;
  clienteId?: string;
  nota?: string;
  /** Id del envío (`EnvioUnico`): repetirlo no registra dos veces. Con otro contenido, 409 `operacion_repetida`. */
  operacionId?: string;
};

/** Cada variante sin unidades suficientes (409 `sin_stock_suficiente`, en `items` del ProblemDetails). */
export type ItemSinStock = {
  varianteId: string;
  productoNombre: string;
  varianteNombre: string;
  cantidad: number;
  disponible: number;
};

/** Los primeros productos de una lista y cuántos hay en total. */
export type Listado<T> = { items: T[]; total: number };

const BASE = "/api/v1/mostrador";

/** Tamaño de página máximo del backend. */
const PAGINA_MAXIMA = 100;

/** Junta los primeros `cantidad` resultados: un solo pedido hasta 100 y de a 100 si son más. */
async function leerPrimeros<T>(
  cantidad: number,
  leer: (page: number, pageSize: number) => Promise<Pagina<T>>,
): Promise<Listado<T>> {
  const paginas = Math.max(1, Math.ceil(cantidad / PAGINA_MAXIMA));
  const pageSize = paginas === 1 ? cantidad : PAGINA_MAXIMA;
  const leidas = await Promise.all(Array.from({ length: paginas }, (_, i) => leer(i + 1, pageSize)));
  return { items: leidas.flatMap((p) => p.items), total: leidas[0].totalCount };
}

const consulta = (texto: string, page: number, pageSize: number) =>
  new URLSearchParams({ q: texto, page: String(page), pageSize: String(pageSize) });

/** Los repuestos nunca se venden; un servidor anterior todavía los devuelve. */
const sinRepuestos = (variantes: VarianteParaVender[]) => variantes.filter((v) => v.tipoProducto !== "repuesto");

/**
 * Los primeros `cantidad` accesorios en venta que coinciden con el texto (vacío = todos), con stock primero. Un servidor
 * anterior ignora la página: responde la lista entera, hasta 20, y con el texto vacío un 400 `texto_invalido`.
 */
export async function listarAccesoriosParaVender(
  token: string,
  texto: string,
  cantidad: number,
  signal?: AbortSignal,
): Promise<Listado<VarianteParaVender>> {
  return leerPrimeros(cantidad, async (page, pageSize) => {
    const respuesta = await apiGet<Pagina<VarianteParaVender> | VarianteParaVender[]>(
      `${BASE}/productos?${consulta(texto, page, pageSize)}`,
      token,
      signal,
    );
    if (!Array.isArray(respuesta)) return { ...respuesta, items: sinRepuestos(respuesta.items) };
    const items = page === 1 ? sinRepuestos(respuesta) : [];
    return { items, page, pageSize, totalCount: items.length, totalPages: 1 };
  });
}

/** Los primeros `cantidad` celulares disponibles con precio, el más nuevo primero. Pide `celulares.vender`. */
export function listarCelularesParaVender(
  token: string,
  texto: string,
  cantidad: number,
  signal?: AbortSignal,
): Promise<Listado<CelularParaVender>> {
  return leerPrimeros(cantidad, (page, pageSize) =>
    apiGet<Pagina<CelularParaVender>>(`${BASE}/celulares?${consulta(texto, page, pageSize)}`, token, signal),
  );
}

/** Un celular por su id si se puede vender ahora; null si está reservado, vendido, oculto o sin precio. */
export async function obtenerCelularParaVender(
  token: string,
  id: string,
  signal?: AbortSignal,
): Promise<CelularParaVender | null> {
  const pagina = await apiGet<Pagina<CelularParaVender>>(`${BASE}/celulares?${new URLSearchParams({ id })}`, token, signal);
  return pagina.items.find((c) => c.celularId === id) ?? null;
}

/** El servidor es anterior y todavía no vende celulares acá: un 404 sin código, porque la dirección no existe. */
export const esServidorAnterior = (error: unknown) =>
  error instanceof ApiError && error.status === 404 && !error.problem?.codigo;

/**
 * Las primeras `paginas` páginas de las ventas de hoy (Argentina), en una sola lista, con el resumen por método de pago de
 * todo el día. Se piden juntas: si entra una venta nueva todas corren un lugar, y así no falta ni se repite ninguna.
 */
export async function listarVentasDeHoy(token: string, paginas: number, signal?: AbortSignal): Promise<ListadoDeVentas> {
  const listados = await Promise.all(
    Array.from({ length: paginas }, (_, i) =>
      apiGet<ListadoDeVentas>(`${BASE}/ventas?page=${i + 1}&pageSize=${TAMANO_PAGINA_VENTAS}`, token, signal),
    ),
  );
  const { resumen, ventas } = listados[0];
  const porId = new Map(listados.flatMap((l) => l.ventas.items).map((v) => [v.id, v]));
  return { resumen, ventas: { ...ventas, items: [...porId.values()] } };
}

/** Una venta por su id, sea del día que sea. 404 si no existe. */
export function obtenerVenta(token: string, id: string, signal?: AbortSignal): Promise<VentaDeMostrador> {
  return apiGet<VentaDeMostrador>(`${BASE}/ventas/${encodeURIComponent(id)}`, token, signal);
}

/** Registra la venta entera o nada (resta el stock y pasa los celulares a vendidos) y devuelve el comprobante. */
export function registrarVenta(token: string, datos: NuevaVenta): Promise<VentaDeMostrador> {
  return apiPost<VentaDeMostrador>(`${BASE}/ventas`, token, datos);
}

/** Anula la venta: devuelve el stock y deja cada celular para volver a publicar. 409 `venta_ya_anulada`, `celular_no_vendido`. */
export function anularVenta(token: string, id: string, motivo: string): Promise<VentaDeMostrador> {
  return apiPost<VentaDeMostrador>(`${BASE}/ventas/${encodeURIComponent(id)}/anular`, token, { motivo });
}

const formatoHora = new Intl.DateTimeFormat("es-AR", {
  timeZone: "America/Argentina/Buenos_Aires",
  hour: "2-digit",
  minute: "2-digit",
});

const formatoFechaHora = new Intl.DateTimeFormat("es-AR", {
  timeZone: "America/Argentina/Buenos_Aires",
  dateStyle: "short",
  timeStyle: "short",
});

export const horaDe = (instante: string) => formatoHora.format(new Date(instante));

export const fechaYHoraDe = (instante: string) => formatoFechaHora.format(new Date(instante));

const formatoDia = (timeZone: string) =>
  new Intl.DateTimeFormat("es-AR", { timeZone, day: "numeric", month: "numeric", year: "numeric" });
const diaSuelto = formatoDia("UTC");
const diaDeInstante = formatoDia("America/Argentina/Buenos_Aires");

/** "Garantía: 30 días, hasta el 21/1/2027" o "Sin garantía". Un vencimiento sin hora ("2027-01-21") ya es un día de Argentina. */
export function textoDeGarantia({ garantia, garantiaVenceEn }: Pick<CelularDeVenta, "garantia" | "garantiaVenceEn">): string {
  if (garantia === "sin_garantia") return nombreDeGarantia(garantia);
  const plazo = `Garantía: ${nombreDeGarantia(garantia)}`;
  if (!garantiaVenceEn) return plazo;
  const formato = garantiaVenceEn.length === 10 ? diaSuelto : diaDeInstante;
  return `${plazo}, hasta el ${formato.format(new Date(garantiaVenceEn))}`;
}

/**
 * Texto del comprobante para compartir por WhatsApp: número, fecha, celulares con su garantía, accesorios con cantidad y
 * subtotal, total y método. `formatear` es el formato de montos de la app.
 */
export function textoDelComprobante(venta: VentaDeMostrador, formatear: (monto: number) => string): string {
  const lineas = [
    `Punto iOS — Comprobante ${venta.numero}`,
    fechaYHoraDe(venta.registradaEn),
    "",
    ...(venta.celulares ?? []).flatMap((c) => [
      `${c.nombre} — ${formatear(c.precio)}`,
      // Una venta anulada no tiene garantía vigente.
      ...(venta.estado === "anulada" ? [] : [textoDeGarantia(c)]),
    ]),
    ...venta.items.map(
      (i) => `${i.cantidad} × ${i.productoNombre} (${i.varianteNombre}) — ${formatear(i.subtotal)}`,
    ),
    "",
    `Total: ${formatear(venta.total)}`,
    `Pago: ${nombreDeMetodo(venta.metodoPago)}`,
    ...(venta.cliente ? [`Cliente: ${venta.cliente}`] : []),
  ];
  if (venta.estado === "anulada") lineas.push("ANULADA");
  return lineas.join("\n");
}

/** Enlace de WhatsApp para compartir el comprobante (el vendedor elige el contacto). */
export const enlaceWhatsApp = (texto: string) => `https://wa.me/?text=${encodeURIComponent(texto)}`;
