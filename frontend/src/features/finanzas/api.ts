import type { Pagina } from "@/features/clientes/api";
import { ApiError, apiGet, apiPost, type ProblemDetails } from "@/lib/api/client";
import { API_BASE_URL } from "@/lib/api/config";

/** Cuenta de dinero del local (Efectivo, Banco, Mercado Pago…) con su saldo. Backend: `CuentaDeDineroDto`. */
export type CuentaDeDinero = {
  id: string;
  nombre: string;
  /** Código estable: efectivo, banco, mercado_pago u otro. */
  codigo: string;
  esEfectivo: boolean;
  activa: boolean;
  saldo: number;
};

/** Efectivo primero, después por nombre. Exige `finanzas.ver` (403 sin él). */
export function listarCuentasDeDinero(token: string, signal?: AbortSignal): Promise<CuentaDeDinero[]> {
  return apiGet<CuentaDeDinero[]>("/api/v1/finanzas/cuentas", token, signal);
}

/** Permisos de F11 (backend: `Permisos`). La UI los usa solo para mostrar u ocultar; decide el backend. */
export const PERMISOS_FINANZAS = {
  ver: "finanzas.ver",
  gastos: "finanzas.gastos",
  retiros: "finanzas.retiros",
  caja: "caja.operar",
} as const;

/** Límites del dominio (backend: `CajaDiaria`, `CategoriasDeGasto`, handlers de S32). */
export const LIMITES_FINANZAS = {
  montoMax: 99_999_999.99,
  notaMin: 3,
  notaMax: 300,
  motivoMin: 3,
  motivoMax: 300,
} as const;

export const TAMANO_PAGINA_FINANZAS = 20;

// ---------- Libro de movimientos ----------

/** Movimiento del libro (backend: `MovimientoDeDineroDto`). `monto` > 0; el signo lo da `efectoSobreSaldo`. */
export type MovimientoDeDinero = {
  id: string;
  fecha: string;
  cuentaId: string;
  cuentaNombre: string;
  /** `ingreso` | `egreso` | `transferencia` | `ajuste_cierre`. */
  tipo: string;
  categoria: string;
  monto: number;
  /** +monto en un ingreso, −monto en un egreso. */
  efectoSobreSaldo: number;
  origen: string;
  origenId: string;
  descripcion: string | null;
  usuarioId: string | null;
  cajaId?: string | null;
};

const NOMBRES_DE_ORIGEN: Record<string, string> = {
  reparacion: "Reparación",
  sena: "Seña",
  venta_celular: "Venta de celular",
  mostrador: "Mostrador",
  pedido_web: "Pedido web",
  compra: "Compra",
  gasto: "Gasto",
  retiro: "Retiro",
  transferencia: "Transferencia",
  cierre: "Cierre de caja",
};

/** Nombre legible del origen del movimiento; uno desconocido se muestra tal cual. */
export const nombreDeOrigen = (origen: string) => NOMBRES_DE_ORIGEN[origen] ?? origen;

/** Un movimiento suma si es ingreso (o su efecto es positivo). */
export const esIngreso = (m: Pick<MovimientoDeDinero, "tipo" | "efectoSobreSaldo">) =>
  m.efectoSobreSaldo > 0 || (m.efectoSobreSaldo === 0 && m.tipo === "ingreso");

// ---------- Caja diaria ----------

/** Caja (backend: `CajaDiariaDto`). Con la caja abierta, `esperado` es en vivo; al cerrar queda fijo. */
export type CajaDiaria = {
  id: string;
  /** `abierta` | `cerrada`. */
  estado: string;
  cuentaId: string;
  abiertaEn: string;
  abiertaPorUsuarioId: string | null;
  efectivoInicial: number;
  ingresos: number;
  egresos: number;
  esperado: number;
  cerradaEn: string | null;
  cerradaPorUsuarioId: string | null;
  efectivoContado: number | null;
  /** contado − esperado: positivo = sobrante, negativo = faltante. */
  diferencia: number | null;
  notaCierre: string | null;
};

/** `GET /finanzas/caja` (backend: `CajaActualDto`). */
export type CajaActual = {
  abierta: boolean;
  caja: CajaDiaria | null;
  /** Hasta 200, el más nuevo primero; el total está en `cantidadDeMovimientos`. */
  movimientos: MovimientoDeDinero[];
  cantidadDeMovimientos: number;
  /** Lo contado en el último cierre (null si nunca se cerró una caja). */
  sugerenciaEfectivoInicial: number | null;
};

const CAJA = "/api/v1/finanzas/caja";

/** La caja del día. Exige `caja.operar`. */
export function obtenerCajaActual(token: string, signal?: AbortSignal): Promise<CajaActual> {
  return apiGet<CajaActual>(CAJA, token, signal);
}

/** Abre la caja. 400 `efectivo_inicial_invalido`; 409 `caja_ya_abierta` o `cuenta_efectivo_inexistente`. */
export function abrirCaja(token: string, efectivoInicial: number): Promise<CajaDiaria> {
  return apiPost<CajaDiaria>(`${CAJA}/abrir`, token, { efectivoInicial });
}

/**
 * Cierra la caja que se está viendo. 400 `efectivo_contado_invalido`, `nota_obligatoria` (con `esperado` y `diferencia`
 * en el problema) o `nota_invalida`; 409 `caja_no_abierta` o `caja_ya_cerrada`.
 */
export function cerrarCaja(
  token: string,
  datos: { cajaId: string; efectivoContado: number; nota: string | null },
): Promise<CajaDiaria> {
  return apiPost<CajaDiaria>(`${CAJA}/cerrar`, token, datos);
}

/** Cajas anteriores (y la abierta), la más nueva primero. */
export function listarCajas(token: string, page: number, signal?: AbortSignal): Promise<Pagina<CajaDiaria>> {
  const params = new URLSearchParams({ page: String(page), pageSize: String(TAMANO_PAGINA_FINANZAS) });
  return apiGet<Pagina<CajaDiaria>>(`${CAJA}/historial?${params}`, token, signal);
}

/** Cómo se lee una diferencia de caja: sobrante, faltante o coincide. */
export type SignoDiferencia = "sobrante" | "faltante" | "coincide";

/** Diferencia redondeada a centavos para no mostrar "faltante de $ 0,00" por flotantes. */
export function signoDiferencia(diferencia: number): SignoDiferencia {
  const centavos = Math.round(diferencia * 100);
  if (centavos > 0) return "sobrante";
  if (centavos < 0) return "faltante";
  return "coincide";
}

/** contado − esperado, en centavos exactos. */
export function calcularDiferencia(contado: number, esperado: number): number {
  return (Math.round(contado * 100) - Math.round(esperado * 100)) / 100;
}

// ---------- Gastos, retiros y transferencias (S32) ----------

/** Gasto o retiro (backend: `EgresoManualDto`). `id` es el id del origen: el que se usa para anular. */
export type EgresoManual = {
  id: string;
  fecha: string;
  cuentaId: string;
  cuentaNombre: string;
  categoria: string;
  monto: number;
  nota: string | null;
  usuarioId: string | null;
  registradoEn: string;
  cajaId: string | null;
  anulado: boolean;
  anuladoEn: string | null;
  anuladoPorUsuarioId: string | null;
  motivoAnulacion: string | null;
};

export type TipoEgreso = "gastos" | "retiros";

export type FiltrosEgresos = {
  desde: string;
  hasta: string;
  cuentaId: string;
  /** Solo gastos. */
  categoria: string;
  page: number;
};

const FINANZAS = "/api/v1/finanzas";

/** Gastos o retiros, paginados, el más nuevo primero. Exige `finanzas.ver`. 400 `rango_invalido` / `categoria_invalida`. */
export function listarEgresos(
  token: string,
  tipo: TipoEgreso,
  filtros: FiltrosEgresos,
  signal?: AbortSignal,
): Promise<Pagina<EgresoManual>> {
  const params = new URLSearchParams({ page: String(filtros.page), pageSize: String(TAMANO_PAGINA_FINANZAS) });
  if (filtros.desde) params.set("desde", filtros.desde);
  if (filtros.hasta) params.set("hasta", filtros.hasta);
  if (filtros.cuentaId) params.set("cuentaId", filtros.cuentaId);
  if (tipo === "gastos" && filtros.categoria) params.set("categoria", filtros.categoria);
  return apiGet<Pagina<EgresoManual>>(`${FINANZAS}/${tipo}?${params}`, token, signal);
}

/** Catálogo de categorías de gasto. Exige `finanzas.gastos`. */
export function listarCategoriasDeGasto(token: string, signal?: AbortSignal): Promise<string[]> {
  return apiGet<string[]>(`${FINANZAS}/gastos/categorias`, token, signal);
}

export type NuevoGasto = {
  /** `yyyy-MM-dd` (día de Argentina), no futuro. */
  fecha: string;
  cuentaId: string;
  categoria: string;
  monto: number;
  nota: string | null;
};

export type NuevoRetiro = Omit<NuevoGasto, "categoria">;

/** 400 `cuenta_obligatoria`, `categoria_invalida`, `monto_invalido`, `nota_invalida`, `fecha_invalida`, `cuenta_inexistente`; 409 `cuenta_inactiva`. */
export function registrarGasto(token: string, datos: NuevoGasto): Promise<EgresoManual> {
  return apiPost<EgresoManual>(`${FINANZAS}/gastos`, token, datos);
}

/** Mismos errores que el gasto, sin categoría. Exige `finanzas.retiros`. */
export function registrarRetiro(token: string, datos: NuevoRetiro): Promise<EgresoManual> {
  return apiPost<EgresoManual>(`${FINANZAS}/retiros`, token, datos);
}

/** Anula con motivo (3–300): queda el movimiento contrario. 404 `*_inexistente`; 409 `*_ya_anulado`. */
export function anularEgreso(token: string, tipo: TipoEgreso, id: string, motivo: string): Promise<EgresoManual> {
  return apiPost<EgresoManual>(`${FINANZAS}/${tipo}/${encodeURIComponent(id)}/anular`, token, { motivo });
}

/** Transferencia entre cuentas (backend: `TransferenciaDto`). */
export type Transferencia = {
  id: string;
  fecha: string;
  cuentaOrigenId: string;
  cuentaOrigenNombre: string;
  cuentaDestinoId: string;
  cuentaDestinoNombre: string;
  monto: number;
  nota: string | null;
};

/** 400 `cuenta_obligatoria`, `cuentas_iguales`, `monto_invalido`, `nota_invalida`, `cuenta_inexistente`; 409 `cuenta_inactiva`. */
export function registrarTransferencia(
  token: string,
  datos: { cuentaOrigenId: string; cuentaDestinoId: string; monto: number; nota: string | null },
): Promise<Transferencia> {
  return apiPost<Transferencia>(`${FINANZAS}/transferencias`, token, datos);
}

// ---------- Resumen y exportación (S33/S34) ----------

/** Montos por fuente de venta (backend: `MontosPorFuenteDto`). */
export type MontosPorFuente = {
  reparaciones: number;
  celulares: number;
  mostrador: number;
  pedidosWeb: number;
  total: number;
};

/** Advertencia del resumen (backend: `AdvertenciaDelResumenDto`). Hoy solo `costo_faltante`. */
export type AdvertenciaDelResumen = {
  codigo: string;
  /** `reparacion` | `venta_celular` | `mostrador` | `pedido_web`. */
  fuente: string;
  /** Ítems vendidos sin costo registrado. */
  cantidad: number;
  mensaje: string;
};

/** Flujo de una cuenta en el período y su saldo de todo el historial (backend: `FlujoDeCuentaDto`). */
export type FlujoDeCuenta = {
  cuentaId: string;
  nombre: string;
  codigo: string;
  ingresos: number;
  egresos: number;
  saldoActual: number;
};

/** Un día de la serie (backend: `DiaDelResumenDto`). `fecha` es `yyyy-MM-dd` de Argentina. */
export type DiaDelResumen = { fecha: string; ventas: number; gastos: number; gananciaNeta: number };

/** `GET /finanzas/resumen` (backend: `ResumenFinancieroDto`; reglas en ADR-0002). */
export type ResumenFinanciero = {
  desde: string;
  hasta: string;
  ventas: MontosPorFuente;
  ventasAnuladas: { cantidad: number; monto: number };
  costoDeLoVendido: MontosPorFuente;
  gananciaBruta: number;
  gastosOperativos: { total: number; porCategoria: { categoria: string; monto: number }[] };
  gananciaNeta: number;
  retiros: number;
  /** Neto de los ajustes del cierre de caja: positivo = sobró, negativo = faltó. */
  ajustesDeCaja: number;
  cuentas: FlujoDeCuenta[];
  serieDiaria: DiaDelResumen[];
  advertencias: AdvertenciaDelResumen[];
  /**
   * Renglones vendidos sin costo cargado y cuánta plata son: quedan aparte, ni suman ni restan. Siempre
   * ventas − sinCosto − costo = gananciaBruta. Opcionales: un servidor anterior no los manda.
   */
  sinCosto?: { cantidad: number; monto: number };
  sinCostoPorFuente?: MontosPorFuente;
};

/**
 * Resumen del período (días `yyyy-MM-dd` de Argentina, inclusive, hasta 366). Exige `finanzas.ver`.
 * 400 `rango_obligatorio`, `rango_invalido` o `rango_demasiado_largo`.
 */
export function obtenerResumenFinanciero(
  token: string,
  desde: string,
  hasta: string,
  signal?: AbortSignal,
): Promise<ResumenFinanciero> {
  const params = new URLSearchParams({ desde, hasta });
  return apiGet<ResumenFinanciero>(`${FINANZAS}/resumen?${params}`, token, signal);
}

/**
 * Nombre de archivo de un `Content-Disposition` (`filename*=UTF-8''…` primero, después `filename=`), sin carpetas.
 * null si no hay o no se entiende.
 */
export function nombreDeArchivoDe(contentDisposition: string | null): string | null {
  if (!contentDisposition) return null;
  let nombre: string | null = null;
  const extendido = /filename\*\s*=\s*(?:UTF-8|utf-8)?''([^;]+)/.exec(contentDisposition);
  if (extendido) {
    try {
      nombre = decodeURIComponent(extendido[1].trim().replace(/^"|"$/g, ""));
    } catch {
      nombre = null;
    }
  }
  if (!nombre) {
    const simple = /filename\s*=\s*("([^"]*)"|[^;]+)/.exec(contentDisposition);
    if (simple) nombre = (simple[2] ?? simple[1]).trim();
  }
  const limpio = nombre?.split(/[\\/]/).pop()?.trim();
  return limpio ? limpio : null;
}

/**
 * Baja el CSV de movimientos del período con el token (`GET /finanzas/movimientos/exportar`). El nombre sale del
 * `Content-Disposition` si el navegador lo deja leer; si no, `movimientos-desde_hasta.csv` (el mismo que arma el backend).
 */
export async function descargarMovimientosCsv(
  token: string,
  desde: string,
  hasta: string,
): Promise<{ archivo: Blob; nombre: string }> {
  const params = new URLSearchParams({ desde, hasta });
  const response = await fetch(`${API_BASE_URL}${FINANZAS}/movimientos/exportar?${params}`, {
    headers: { Authorization: `Bearer ${token}` },
    cache: "no-store",
  });
  if (!response.ok) {
    const problem = (await response.json().catch(() => undefined)) as ProblemDetails | undefined;
    throw new ApiError(response.status, problem);
  }
  const nombre =
    nombreDeArchivoDe(response.headers.get("content-disposition")) ?? `movimientos-${desde}_${hasta}.csv`;
  return { archivo: await response.blob(), nombre };
}

// ---------- Formatos ----------

const formatoDiaHora = new Intl.DateTimeFormat("es-AR", {
  timeZone: "America/Argentina/Buenos_Aires",
  dateStyle: "medium",
  timeStyle: "short",
});
const formatoDia = new Intl.DateTimeFormat("es-AR", { timeZone: "America/Argentina/Buenos_Aires", dateStyle: "medium" });
const formatoHora = new Intl.DateTimeFormat("es-AR", { timeZone: "America/Argentina/Buenos_Aires", timeStyle: "short" });

/** "19 dic 2026, 08:05" en hora de Argentina. */
export const formatearDiaHora = (iso: string) => formatoDiaHora.format(new Date(iso));
/** "19 dic 2026" (día de Argentina). */
export const formatearDiaAr = (iso: string) => formatoDia.format(new Date(iso));
/** "08:05" en hora de Argentina. */
export const formatearHora = (iso: string) => formatoHora.format(new Date(iso));

/**
 * Mensaje para mostrar de un error de la API: el título del ProblemDetails (ya en castellano) para 400/404/409; uno
 * genérico si no hay respuesta o es otro error.
 */
export function mensajeDeError(e: unknown, generico: string): string {
  if (e instanceof ApiError) {
    if (e.status === 403) return "Tu rol no permite hacer esto.";
    if ((e.status === 400 || e.status === 404 || e.status === 409) && e.problem?.title) return e.problem.title;
  }
  return generico;
}

/** Código de negocio del error (`codigo` del ProblemDetails), si lo hay. */
export function codigoDeError(e: unknown): string | undefined {
  return e instanceof ApiError && typeof e.problem?.codigo === "string" ? e.problem.codigo : undefined;
}
