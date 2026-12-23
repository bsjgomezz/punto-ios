import { sendEmailVerification, type User } from "firebase/auth";
import { rutaPropia } from "@/lib/ruta-propia";

/** Entre un correo y el siguiente: Firebase corta si se piden varios seguidos. */
export const ESPERA_ENTRE_CORREOS_S = 60;

const codigoDe = (error: unknown): string =>
  typeof error === "object" && error !== null && "code" in error ? String((error as { code: unknown }).code) : "";

/**
 * Manda el correo para confirmar el email. `volver`: la pantalla a la que lleva el enlace después de confirmar (solo si es de
 * este sitio).
 */
export async function mandarCorreoDeConfirmacion(user: User, volver: string | null = null): Promise<void> {
  const ruta = rutaPropia(volver);
  if (ruta === null) return sendEmailVerification(user);
  try {
    await sendEmailVerification(user, { url: `${window.location.origin}${ruta}` });
  } catch (error) {
    // Un dominio sin autorizar en Firebase (p. ej. una vista previa): el correo sale igual, sin el enlace de vuelta.
    if (codigoDe(error) !== "auth/unauthorized-continue-uri") throw error;
    await sendEmailVerification(user);
  }
}

/**
 * ¿Ya confirmó el email? Lo pregunta a Firebase y, si es así, renueva el token: el servidor mira lo que dice el token, y uno de
 * antes de confirmarlo sigue diciendo que no.
 */
export async function renovarSiConfirmo(user: User): Promise<boolean> {
  await user.reload();
  if (!user.emailVerified) return false;
  await user.getIdToken(true);
  return true;
}

/** `porDefecto`: el texto de un error desconocido. */
export function describirErrorDelCorreo(
  error: unknown,
  porDefecto = "No se pudo enviar el email de verificación. Probá de nuevo en unos minutos.",
): string {
  const codigo = codigoDe(error);
  if (codigo === "auth/too-many-requests") return "Probaste varias veces seguidas. Esperá unos minutos y probá de nuevo.";
  if (codigo === "auth/network-request-failed") return "No hay conexión con el servicio de acceso. Revisá tu internet.";
  if (codigo === "auth/user-token-expired") return "Tu sesión venció. Cerrá sesión y volvé a ingresar.";
  return porDefecto;
}
