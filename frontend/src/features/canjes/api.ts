import type { Pagina } from "@/features/clientes/api";
import { ApiError, apiGet, apiGetBlob, apiGetPublico, apiPost, apiPostForm } from "@/lib/api/client";
import { normalizarImei } from "./validaciones";

export type ModeloDeIphone = { codigo: string; nombre: string; capacidades: string[] };

export type EstadoDeCanje = "nueva" | "cotizada" | "aceptada" | "rechazada" | "cerrada" | "cancelada";

export type MotivoDeCierre = "concretada" | "sin_acuerdo";

/** `plazoHasta` es un día de Argentina (`yyyy-MM-dd`), inclusive. */
export type OfertaDeCanje = {
  numero: number;
  monto: number;
  nota: string | null;
  plazoHasta: string;
  creadaEn: string;
  respuesta: "aceptada" | "rechazada" | null;
  respondidaEn: string | null;
};

export type ImagenDeCanje = { id: string; tipo: "historial" | "foto" };

export type CanjeResumen = {
  id: string;
  numero: string;
  estado: EstadoDeCanje;
  modelo: string;
  modeloNombre: string;
  almacenamiento: string;
  creadaEn: string;
  ofertaVigente: OfertaDeCanje | null;
  plazoFinalizado: boolean;
};

export type Canje = CanjeResumen & {
  porcentajeBateria: number;
  imei: string;
  sinHistorialDePiezas: boolean;
  comentario: string | null;
  celularInteresId: string | null;
  celularInteresNombre: string | null;
  imagenes: ImagenDeCanje[];
  ofertas: OfertaDeCanje[];
  motivoCierre: MotivoDeCierre | null;
  cerradaEn: string | null;
  canceladaEn: string | null;
};

export type ClienteDelCanje = { cuentaClienteId: string; clienteId: string | null; nombre: string; telefono: string };

export type CanjePanelResumen = Omit<CanjeResumen, "modelo"> & {
  porcentajeBateria: number;
  actualizadaEn: string;
  cliente: ClienteDelCanje;
};

export type CanjePanel = Canje & { actualizadaEn: string; notaCierre: string | null; cliente: ClienteDelCanje };

export type DatosDeSolicitud = {
  celularInteresId: string | null;
  modelo: string;
  almacenamiento: string;
  porcentajeBateria: number;
  imei: string;
  sinHistorialDePiezas: boolean;
  comentario: string | null;
  captura: File | null;
  fotos: File[];
};

export type FiltrosCanjes = { estado: string; q: string; page: number };

const MI_CUENTA = "/api/v1/mi-cuenta/canjes";
const PANEL = "/api/v1/canjes";
const enMiCuenta = (id: string) => `${MI_CUENTA}/${encodeURIComponent(id)}`;
const enPanel = (id: string) => `${PANEL}/${encodeURIComponent(id)}`;

export function obtenerModelos(signal?: AbortSignal): Promise<ModeloDeIphone[]> {
  return apiGetPublico<ModeloDeIphone[]>("/api/v1/publico/canjes/modelos", signal);
}

/**
 * 400 con `codigo` (y `campo` para `captura`/`fotos`), 409 `perfil_incompleto` (`campos`) o `demasiadas_solicitudes` (abiertas),
 * 429 `demasiadas_solicitudes_hoy` (6 en 24 horas, contando las canceladas).
 * Los opcionales vacíos no viajan.
 */
export function crearSolicitudDeCanje(token: string, datos: DatosDeSolicitud): Promise<Canje> {
  const form = new FormData();
  if (datos.celularInteresId) form.append("celularInteresId", datos.celularInteresId);
  form.append("modelo", datos.modelo);
  form.append("almacenamiento", datos.almacenamiento);
  form.append("porcentajeBateria", String(datos.porcentajeBateria));
  form.append("imei", normalizarImei(datos.imei));
  form.append("sinHistorialDePiezas", datos.sinHistorialDePiezas ? "true" : "false");
  const comentario = datos.comentario?.trim();
  if (comentario) form.append("comentario", comentario);
  if (datos.captura) form.append("captura", datos.captura);
  for (const foto of datos.fotos) form.append("fotos", foto);
  return apiPostForm<Canje>(MI_CUENTA, token, form);
}

export function listarMisCanjes(token: string, page: number, signal?: AbortSignal): Promise<Pagina<CanjeResumen>> {
  return apiGet<Pagina<CanjeResumen>>(`${MI_CUENTA}?page=${page}`, token, signal);
}

export function obtenerMiCanje(token: string, id: string, signal?: AbortSignal): Promise<Canje> {
  return apiGet<Canje>(enMiCuenta(id), token, signal);
}

/** 409 `transicion_invalida`, `oferta_desactualizada` o `plazo_finalizado`. */
export function aceptarOferta(token: string, id: string, ofertaNumero: number): Promise<Canje> {
  return apiPost<Canje>(`${enMiCuenta(id)}/aceptar`, token, { ofertaNumero });
}

/** 409 `transicion_invalida` u `oferta_desactualizada`. */
export function rechazarOferta(token: string, id: string, ofertaNumero: number): Promise<Canje> {
  return apiPost<Canje>(`${enMiCuenta(id)}/rechazar`, token, { ofertaNumero });
}

/** Solo `nueva` o `cotizada`; si no, 409 `transicion_invalida`. */
export function cancelarMiCanje(token: string, id: string): Promise<Canje> {
  return apiPost<Canje>(`${enMiCuenta(id)}/cancelar`, token, {});
}

export function obtenerImagenDeMiCanje(token: string, id: string, imagenId: string, signal?: AbortSignal): Promise<Blob> {
  return apiGetBlob(`${enMiCuenta(id)}/imagenes/${encodeURIComponent(imagenId)}`, token, signal);
}

/** `estado` vacío = todas (no viaja); `activas`, `plazo_finalizado` o un estado. */
export function listarCanjes(token: string, filtros: FiltrosCanjes, signal?: AbortSignal): Promise<Pagina<CanjePanelResumen>> {
  const params = new URLSearchParams();
  if (filtros.estado) params.set("estado", filtros.estado);
  if (filtros.q.trim()) params.set("q", filtros.q.trim());
  params.set("page", String(filtros.page));
  return apiGet<Pagina<CanjePanelResumen>>(`${PANEL}?${params}`, token, signal);
}

export function obtenerCanje(token: string, id: string, signal?: AbortSignal): Promise<CanjePanel> {
  return apiGet<CanjePanel>(enPanel(id), token, signal);
}

/** 400 `monto_invalido`, `nota_invalida` o `plazo_invalido`; 409 `transicion_invalida`. */
export function enviarOferta(
  token: string,
  id: string,
  oferta: { monto: number; nota: string | null; plazoHasta: string },
): Promise<CanjePanel> {
  return apiPost<CanjePanel>(`${enPanel(id)}/ofertas`, token, oferta);
}

/** 400 `motivo_invalido` o `nota_invalida`; 409 `transicion_invalida`. */
export function cerrarCanje(
  token: string,
  id: string,
  cierre: { motivo: MotivoDeCierre; nota: string | null },
): Promise<CanjePanel> {
  return apiPost<CanjePanel>(`${enPanel(id)}/cerrar`, token, cierre);
}

export function obtenerImagenDeCanje(token: string, id: string, imagenId: string, signal?: AbortSignal): Promise<Blob> {
  return apiGetBlob(`${enPanel(id)}/imagenes/${encodeURIComponent(imagenId)}`, token, signal);
}

export function codigoDeError(error: unknown): string | null {
  if (!(error instanceof ApiError)) return null;
  const codigo = error.problem?.codigo;
  return typeof codigo === "string" ? codigo : null;
}

/** Campo del formulario al que apunta el error (`captura` o `fotos`), si el backend lo indica. */
export function campoDelError(error: unknown): string | null {
  if (!(error instanceof ApiError)) return null;
  const campo = error.problem?.campo;
  return typeof campo === "string" ? campo : null;
}
