import { ApiError, apiPostPublico } from "@/lib/api/client";
import { nombreDeEstado } from "@/features/reparaciones/api";

/** Equipo tal como lo ve el cliente: del IMEI/serie solo los últimos dígitos. */
export type EquipoPortal = {
  marca: string;
  modelo: string;
  almacenamiento: string | null;
  color: string | null;
  imeiUltimosDigitos: string | null;
};

export type ItemPresupuestoPortal = { descripcion: string; tipo: string; monto: number };

export type EstadoPresupuestoPortal = "pendiente" | "aprobado" | "rechazado";

export type PresupuestoPortal = {
  numero: number;
  items: ItemPresupuestoPortal[];
  total: number;
  estado: EstadoPresupuestoPortal;
  respondidoEn: string | null;
};

export type ReparacionPortal = {
  numero: number;
  estado: string;
  activa: boolean;
  equipo: EquipoPortal;
  problemaInformado: string;
  tiposReparacion: string[];
  otroTipoDescripcion: string | null;
  /** "YYYY-MM-DD" */
  fechaEstimadaEntrega: string | null;
  /** ISO */
  ingresoEn: string;
  /** ISO */
  entregadoEn: string | null;
  presupuesto: PresupuestoPortal | null;
};

/** Lo que devuelve el portal: solo el nombre del cliente, sus equipos y sus reparaciones (activas primero). */
export type PortalData = {
  nombre: string;
  equipos: EquipoPortal[];
  reparaciones: ReparacionPortal[];
};

const RUTA_CONSULTA = "/api/v1/portal/consulta";

/**
 * Consultas en vuelo por código. El servidor limita muy estricto (5 consultas por minuto por IP) y en
 * desarrollo StrictMode ejecuta el efecto dos veces: si ya hay una consulta pendiente para el mismo
 * código se reutiliza. No es un caché: al terminar se borra y la próxima vuelve a ir al servidor.
 */
const consultasEnVuelo = new Map<string, Promise<PortalData>>();

/**
 * Consulta anónima del portal. El `signal` corta solo la espera de este consumidor: la consulta
 * compartida sigue hasta el final para los demás que la estén esperando.
 */
export function consultarPortal(codigo: string, signal?: AbortSignal): Promise<PortalData> {
  const clave = codigo.trim();
  let consulta = consultasEnVuelo.get(clave);
  if (!consulta) {
    const nueva: Promise<PortalData> = apiPostPublico<PortalData>(RUTA_CONSULTA, { codigo: clave }).finally(() => {
      if (consultasEnVuelo.get(clave) === nueva) consultasEnVuelo.delete(clave);
    });
    consultasEnVuelo.set(clave, nueva);
    consulta = nueva;
  }
  return signal ? esperarConCorte(consulta, signal) : consulta;
}

function errorDeCorte(): DOMException {
  return new DOMException("La consulta se canceló.", "AbortError");
}

function esperarConCorte<T>(promesa: Promise<T>, signal: AbortSignal): Promise<T> {
  if (signal.aborted) {
    // Igual se observa la compartida para que su rechazo no quede sin manejar en este consumidor.
    promesa.catch(() => undefined);
    return Promise.reject(errorDeCorte());
  }
  return new Promise<T>((resolve, reject) => {
    const alCortar = () => reject(errorDeCorte());
    signal.addEventListener("abort", alCortar, { once: true });
    promesa.then(
      (valor) => {
        signal.removeEventListener("abort", alCortar);
        resolve(valor);
      },
      (error: unknown) => {
        signal.removeEventListener("abort", alCortar);
        reject(error);
      },
    );
  });
}

export const MENSAJE_CODIGO_INVALIDO =
  "El código no es válido o ya no está vigente. Revisá el link que te enviamos o pedinos uno nuevo por WhatsApp.";

/**
 * true si el error indica un código inválido: reintentar no sirve (y gasta consultas). Un 404
 * `orden_inexistente` (al responder un presupuesto) NO es un código inválido: el código anda, la orden no.
 */
export function esCodigoInvalido(error: unknown): boolean {
  if (!(error instanceof ApiError)) return false;
  if (error.status === 400) return true;
  return error.status === 404 && error.problem?.codigo !== "orden_inexistente";
}

/** Texto para un 429 con los minutos a esperar si el servidor los informa. */
function mensajeDeLimite(error: ApiError): string {
  const segundos = error.problem?.reintentarEnSegundos;
  if (typeof segundos === "number" && Number.isFinite(segundos) && segundos > 0) {
    const minutos = Math.max(1, Math.ceil(segundos / 60));
    return `Hiciste demasiadas consultas. Probá de nuevo en ${minutos} ${minutos === 1 ? "minuto" : "minutos"}.`;
  }
  return "Hiciste demasiadas consultas. Esperá un momento y volvé a intentar.";
}

export function mensajeDeErrorDelPortal(error: unknown): string {
  if (esCodigoInvalido(error)) return MENSAJE_CODIGO_INVALIDO;
  if (error instanceof ApiError && error.status === 429) return mensajeDeLimite(error);
  return "No pudimos cargar la información. Verificá tu conexión e intentá de nuevo.";
}

const RUTA_RESPUESTA_PRESUPUESTO = "/api/v1/portal/presupuesto/respuesta";

/**
 * El cliente aprueba o rechaza desde el portal la versión `versionPresupuesto` del presupuesto de la
 * orden. Devuelve el portal completo con la respuesta ya aplicada (también si era una repetición).
 * Sin deduplicación: es una mutación y el backend es idempotente; la UI evita el doble envío.
 */
export function responderPresupuestoPortal(
  codigo: string,
  numeroOrden: number,
  versionPresupuesto: number,
  aprobado: boolean,
): Promise<PortalData> {
  return apiPostPublico<PortalData>(RUTA_RESPUESTA_PRESUPUESTO, {
    codigo: codigo.trim(),
    numeroOrden,
    versionPresupuesto,
    aprobado,
  });
}

/** Errores de respuesta que significan "lo que estás viendo quedó viejo": conviene volver a consultar. */
const CODIGOS_PARA_ACTUALIZAR = new Set([
  "presupuesto_desactualizado",
  "presupuesto_ya_respondido",
  "fuera_de_esperando_aprobacion",
  "sin_presupuesto_vigente",
  "orden_inexistente",
]);

/**
 * true si al responder el servidor dijo que el código no es válido (404 que no es `orden_inexistente`).
 * A diferencia de `esCodigoInvalido`, un 400 acá es un pedido mal armado, no un código inválido.
 */
export function esCodigoInvalidoAlResponder(error: unknown): boolean {
  return error instanceof ApiError && error.status === 404 && error.problem?.codigo !== "orden_inexistente";
}

/** true si tras este error al responder conviene ofrecer "Actualizar información" (y no reintentar la respuesta). */
export function convieneActualizarTrasResponder(error: unknown): boolean {
  return error instanceof ApiError && typeof error.problem?.codigo === "string" && CODIGOS_PARA_ACTUALIZAR.has(error.problem.codigo);
}

export function mensajeDeErrorDeRespuesta(error: unknown): string {
  if (error instanceof ApiError) {
    if (error.status === 429) return mensajeDeLimite(error);
    switch (error.problem?.codigo) {
      case "presupuesto_desactualizado":
        return "El presupuesto cambió mientras lo mirabas. Actualizá la información para ver el nuevo antes de responder.";
      case "presupuesto_ya_respondido":
        return "Este presupuesto ya tiene una respuesta distinta registrada. Si fue un error, escribinos por WhatsApp.";
      case "fuera_de_esperando_aprobacion":
      case "sin_presupuesto_vigente":
        return "Este presupuesto ya no se puede responder desde acá. Escribinos por WhatsApp si necesitás ayuda.";
      case "orden_inexistente":
        return "No encontramos esa reparación. Actualizá la información e intentá de nuevo.";
    }
    if (esCodigoInvalidoAlResponder(error)) return MENSAJE_CODIGO_INVALIDO;
  }
  return "No pudimos registrar tu respuesta. Verificá tu conexión e intentá de nuevo.";
}

/** Frases para el cliente; para los estados técnicos son neutras y no prometen plazos. */
const TEXTOS_POR_ESTADO = new Map<string, string>(Object.entries({
  recibido: "Recibimos tu equipo",
  en_pruebas: "Estamos revisando tu equipo",
  en_diagnostico: "Estamos revisando tu equipo para encontrar la falla",
  esperando_presupuesto: "Estamos preparando el presupuesto",
  presupuesto_enviado: "Te enviamos el presupuesto",
  esperando_aprobacion: "Te enviamos el presupuesto: esperamos tu respuesta",
  presupuesto_rechazado: "No aprobaste el presupuesto. Escribinos para coordinar el retiro del equipo",
  aprobado: "Recibimos tu aprobación del presupuesto",
  en_reparacion: "Estamos reparando tu equipo",
  esperando_repuesto: "Estamos esperando un repuesto para tu equipo",
  reparacion_completada: "Terminamos la reparación. Te avisamos cuando esté listo para retirar",
  listo_para_retirar: "¡Tu equipo está listo para retirar!",
  entregado: "Entregado",
  cancelado: "Cancelada",
  irreparable: "No pudimos reparar tu equipo. Escribinos para coordinar el retiro",
}));

export function textoDeEstadoParaCliente(estado: string): string {
  return TEXTOS_POR_ESTADO.get(estado) ?? nombreDeEstado(estado);
}
