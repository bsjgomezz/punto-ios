import type { Pagina } from "@/features/clientes/api";
import { ApiError, apiGet, apiPost, rechazoDelEnvio, type ProblemDetails } from "@/lib/api/client";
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

/** Límites del dominio (backend: conteos de efectivo, `CategoriasDeGasto`, handlers de S32). */
export const LIMITES_FINANZAS = {
  montoMax: 99_999_999.99,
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
};

const NOMBRES_DE_ORIGEN: Record<string, string> = {
  reparacion: "Reparación",
  sena: "Seña",
  venta_celular: "Venta de celular",
  compra_celular: "Compra de celular",
  arreglo_celular: "Arreglo de celular",
  mostrador: "Mostrador",
  pedido_web: "Pedido web",
  compra: "Compra",
  gasto: "Gasto",
  retiro: "Retiro",
  transferencia: "Transferencia",
  cierre: "Al contar la plata",
  efectivo_inicial: "Efectivo inicial",
};

/** Nombre legible del origen del movimiento; uno desconocido se muestra tal cual. */
export const nombreDeOrigen = (origen: string) => NOMBRES_DE_ORIGEN[origen] ?? origen;

/** Un movimiento suma si es ingreso (o su efecto es positivo). */
export const esIngreso = (m: Pick<MovimientoDeDinero, "tipo" | "efectoSobreSaldo">) =>
  m.efectoSobreSaldo > 0 || (m.efectoSobreSaldo === 0 && m.tipo === "ingreso");

// ---------- Efectivo: contar la plata ----------

/** Una vez que se contó la plata (backend: `ConteoDto`). No se edita ni se borra. */
export type Conteo = {
  id: string;
  fecha: string;
  /** Lo que tenía que haber. En la primera cuenta no dice nada: la app todavía no sabía cuánta plata había. */
  esperado: number;
  contado: number;
  /** contado − esperado: positivo si sobró, negativo si faltó. */
  diferencia: number;
  /** La primera cuenta del local: es el punto de partida, no sobra ni falta. */
  esInicial: boolean;
  nota: string | null;
  usuarioId: string | null;
  usuarioNombre: string | null;
};

/** Lo que se dice de lo que no se puede ver: una sola línea por pantalla, sin monto ni cantidad. */
export const HAY_MOVIMIENTOS_OCULTOS = "Hay movimientos que no podés ver.";

/**
 * `GET /finanzas/efectivo` (backend: `EfectivoDto`). ultimoConteo.contado + entro − salio = tieneQueHaber, salvo con
 * `hayMovimientosOcultos`: el saldo es el verdadero, pero lo oculto (retiros personales, lo pagado por equipos) no está en
 * `entro` ni en `salio`, y esa resta no se muestra.
 */
export type EfectivoDelLocal = {
  /** El saldo de la cuenta de efectivo. Negativo si hay anotado que salió más de lo que entró. */
  tieneQueHaber: number;
  ultimoConteo: Conteo | null;
  /** Desde la última cuenta; si nunca se contó, desde siempre. */
  entro: number;
  salio: number;
  /** Hasta 200, el más nuevo primero; el total está en `cantidadDeMovimientos`. */
  movimientos: MovimientoDeDinero[];
  cantidadDeMovimientos: number;
  /** Un servidor anterior no lo manda. */
  hayMovimientosOcultos?: boolean;
};

const EFECTIVO = "/api/v1/finanzas/efectivo";

/** El efectivo del local. Exige `caja.operar`. */
export function obtenerEfectivo(token: string, signal?: AbortSignal): Promise<EfectivoDelLocal> {
  return apiGet<EfectivoDelLocal>(EFECTIVO, token, signal);
}

/**
 * Guarda cuánta plata se contó. `esperado` es lo que la pantalla decía que tenía que haber: si cambió, 409
 * `cambio_el_efectivo` con el nuevo `tieneQueHaber` en el problema y no se guarda. 400 `efectivo_contado_invalido` o
 * `nota_invalida`; 409 `cuenta_efectivo_inexistente`.
 */
export function guardarConteo(
  token: string,
  datos: { contado: number; esperado: number; nota: string | null },
): Promise<Conteo> {
  return apiPost<Conteo>(`${EFECTIVO}/conteos`, token, datos);
}

/** Las veces que se contó, la más nueva primero. */
export function listarConteos(token: string, page: number, signal?: AbortSignal): Promise<Pagina<Conteo>> {
  const params = new URLSearchParams({ page: String(page), pageSize: String(TAMANO_PAGINA_FINANZAS) });
  return apiGet<Pagina<Conteo>>(`${EFECTIVO}/conteos?${params}`, token, signal);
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

/** Gastos (`finanzas.ver`) o retiros (`finanzas.retiros`), paginados, el más nuevo primero. 400 `rango_invalido` / `categoria_invalida`. */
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
  /** Id del envío (`EnvioUnico`): repetirlo no registra dos veces. Con otro contenido, 409 `operacion_repetida`. */
  operacionId?: string;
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
  datos: { cuentaOrigenId: string; cuentaDestinoId: string; monto: number; nota: string | null; operacionId?: string },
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
  /** null = no lo puede ver (falta `finanzas.retiros`): no se dibuja el renglón. */
  retiros: number | null;
  /** Lo que salió por equipos y arreglos: no es un gasto. null = no lo puede ver; un servidor anterior no lo manda. */
  pusisteEnEquipos?: number | null;
  /** Hay movimientos del período que no puede ver: `ingresos` y `egresos` de las cuentas no los suman. */
  hayMovimientosOcultos?: boolean;
  /** Neto de lo que sobró o faltó al contar la plata: positivo = sobró, negativo = faltó. La primera cuenta no entra. */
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
  const extendido = /filename\*\s*=\s*(?:UTF-8)?'[^']*'([^;]+)/i.exec(contentDisposition);
  if (extendido) {
    try {
      nombre = decodeURIComponent(extendido[1].trim().replace(/^"|"$/g, ""));
    } catch {
      nombre = null;
    }
  }
  if (!nombre) {
    const simple = /filename\s*=\s*("([^"]*)"|[^;]+)/i.exec(contentDisposition);
    if (simple) nombre = (simple[2] ?? simple[1]).trim();
  }
  const limpio = nombre?.split(/[\\/]/).pop()?.trim();
  return limpio ? limpio : null;
}

/** "Punto iOS - plata del 01-12-2026 al 23-12-2026.csv"; con un solo día, sin "al". Igual que el backend. */
function nombreDeLaPlanilla(desde: string, hasta: string): string {
  const dia = (iso: string) => iso.split("-").reverse().join("-");
  return `Punto iOS - plata del ${dia(desde)}${desde === hasta ? "" : ` al ${dia(hasta)}`}.csv`;
}

/**
 * Baja el CSV de movimientos del período con el token (`GET /finanzas/movimientos/exportar`). El nombre sale del
 * `Content-Disposition` si el navegador lo deja leer; si no, se arma acá el mismo.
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
    nombreDeArchivoDe(response.headers.get("content-disposition")) ?? nombreDeLaPlanilla(desde, hasta);
  return { archivo: await response.blob(), nombre };
}

// ---------- Formatos ----------

const formatoDia = new Intl.DateTimeFormat("es-AR", { timeZone: "America/Argentina/Buenos_Aires", dateStyle: "medium" });

/** "19 dic 2026" (día de Argentina). */
export const formatearDiaAr = (iso: string) => formatoDia.format(new Date(iso));

/**
 * Mensaje para mostrar de un error de la API: el título del ProblemDetails (ya en castellano) para 400/404/409; uno
 * genérico si no hay respuesta o es otro error.
 */
export function mensajeDeError(e: unknown, generico: string): string {
  if (e instanceof ApiError) {
    if (e.status === 403) return "Tu rol no permite hacer esto.";
    if ((e.status === 400 || e.status === 404 || e.status === 409) && e.problem?.title) return e.problem.title;
  }
  return rechazoDelEnvio(e) ?? generico;
}

/** Código de negocio del error (`codigo` del ProblemDetails), si lo hay. */
export function codigoDeError(e: unknown): string | undefined {
  return e instanceof ApiError && typeof e.problem?.codigo === "string" ? e.problem.codigo : undefined;
}
