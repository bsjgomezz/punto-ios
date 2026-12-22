import type { OpcionesDePago, PedidoDto, PedidoResumenDto } from "./api";

/** Si no se pueden leer las opciones de pago: solo WhatsApp y la reserva por defecto del servidor. */
export const OPCIONES_POR_DEFECTO: OpcionesDePago = { transferenciaDisponible: false, horasDeReserva: 12 };

/** Mismo límite que el backend (`PedidoDeTienda.TamanoMaximoComprobanteBytes`). */
export const TAMANO_MAXIMO_COMPROBANTE = 10 * 1024 * 1024;
export const TIPOS_DE_COMPROBANTE = ["image/jpeg", "image/png", "image/webp", "application/pdf"] as const;

const formatoFechaHora = new Intl.DateTimeFormat("es-AR", {
  dateStyle: "medium",
  timeStyle: "short",
  hourCycle: "h23",
  timeZone: "America/Argentina/Buenos_Aires",
});

/** "20 de dic de 2026, 15:30", siempre con la hora de Argentina. */
export function fechaHoraDeArgentina(iso: string): string {
  return formatoFechaHora.format(new Date(iso));
}

export function textoDelPlazoDePago(venceEn: string): string {
  return `Subí el comprobante antes del ${fechaHoraDeArgentina(venceEn)}, si no el pedido se cancela y los productos se liberan.`;
}

/** El monto como se pega en un banco: "25000" o "25000,50". */
export function montoParaCopiar(monto: number): string {
  return Number.isInteger(monto) ? String(monto) : monto.toFixed(2).replace(".", ",");
}

const MS_POR_HORA = 60 * 60 * 1000;

/** Horas que se reservó el stock de ese pedido (el plazo puede cambiar: cada pedido conserva el suyo). */
export function horasDeReserva(pedido: Pick<PedidoResumenDto, "creadoEn" | "venceEn">): number {
  return Math.round((Date.parse(pedido.venceEn) - Date.parse(pedido.creadoEn)) / MS_POR_HORA);
}

export function textoDeHoras(horas: number): string {
  return `${horas} ${horas === 1 ? "hora" : "horas"}`;
}

/** Copia al portapapeles. `false` si el navegador no tiene portapapeles o no dio permiso. */
export async function copiarTexto(texto: string): Promise<boolean> {
  try {
    if (!navigator.clipboard) return false;
    await navigator.clipboard.writeText(texto);
    return true;
  } catch {
    return false;
  }
}

/** Mensaje para mostrar en el campo, o `null` si el comprobante se puede subir. El backend revisa el contenido. */
export function validarComprobante(archivo: File): string | null {
  const admitido = archivo.type
    ? (TIPOS_DE_COMPROBANTE as readonly string[]).includes(archivo.type)
    : /\.(jpe?g|png|webp|pdf)$/i.test(archivo.name);
  if (!admitido || archivo.size === 0) return "El comprobante tiene que ser una imagen (JPG, PNG o WebP) o un PDF.";
  if (archivo.size > TAMANO_MAXIMO_COMPROBANTE) return "El comprobante puede pesar hasta 10 MB.";
  return null;
}

type PagoDelPedido = Pick<PedidoDto, "estado" | "canceladoPor" | "estadoDePago" | "datosParaTransferir" | "venceEn">;

/** El cliente todavía tiene que pagar (o volver a mandar el comprobante). */
export function faltaPagar(pedido: Pick<PedidoDto, "estadoDePago">): boolean {
  return pedido.estadoDePago === "sin_pagar" || pedido.estadoDePago === "rechazado";
}

/**
 * Pasó el plazo sin un pago informado. Con datos para transferir no venció: los manda el servidor, que tiene la hora
 * buena. Entre el vencimiento y la cancelación automática el pedido sigue `pendiente`, pero ya sin esos datos.
 */
export function reservaVencida(pedido: PagoDelPedido, ahora: number = Date.now()): boolean {
  if (!faltaPagar(pedido)) return false;
  if (pedido.estado === "cancelado") return pedido.canceladoPor === "vencimiento";
  return pedido.estado === "pendiente" && !pedido.datosParaTransferir && ahora >= Date.parse(pedido.venceEn);
}

/** Falta pagar y no hay cuenta a la que transferir (venció o el local quitó sus datos): se ofrece WhatsApp. */
export function necesitaWhatsApp(pedido: PagoDelPedido): boolean {
  if (!faltaPagar(pedido) || pedido.datosParaTransferir) return false;
  return pedido.estado !== "cancelado" || pedido.canceladoPor === "vencimiento";
}

/** Por qué se rechazó el último comprobante, sin punto final (va en medio de una frase). */
export function motivoDelRechazo(pedido: Pick<PedidoDto, "comprobantes">): string | null {
  const rechazado = pedido.comprobantes.findLast((comprobante) => comprobante.estado === "rechazado");
  return rechazado?.motivoRechazo?.trim().replace(/\.+$/, "") || null;
}
