/**
 * Armado de links de WhatsApp. Es el único lugar que lee el número del local y codifica el mensaje:
 * el catálogo y el portal del cliente comparten esta lógica (S23.3).
 */

/** Número de WhatsApp del local (NEXT_PUBLIC_WHATSAPP_NUMERO, solo dígitos), o null si no está configurado. */
export function numeroDeWhatsAppDelLocal(): string | null {
  const digitos = (process.env.NEXT_PUBLIC_WHATSAPP_NUMERO ?? "").replace(/\D/g, "");
  return digitos.length >= 8 ? digitos : null;
}

/** Link a un número con un mensaje ya armado, o null si no hay número configurado (no se muestra el botón). */
export function linkDeWhatsApp(mensaje: string, numero: string | null = numeroDeWhatsAppDelLocal()): string | null {
  if (!numero) return null;
  return `https://wa.me/${numero}?text=${encodeURIComponent(mensaje)}`;
}
