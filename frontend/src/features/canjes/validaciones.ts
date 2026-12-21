/** Mismos límites que el backend (`LectorDeImagenesDeCanje`, `SolicitudDeCanje`). */
export const TAMANO_MAXIMO_IMAGEN = 10 * 1024 * 1024;
export const MAXIMO_FOTOS = 6;
export const COMENTARIO_MAX = 500;
export const TIPOS_DE_IMAGEN = ["image/jpeg", "image/png", "image/webp"] as const;

/** Deja solo los dígitos: el IMEI se puede pegar con espacios o guiones. */
export function normalizarImei(texto: string): string {
  return texto.replace(/\D/g, "");
}

/** 15 dígitos y dígito verificador de Luhn (igual que `Dispositivo.CumpleLuhn` del backend). */
export function imeiEsValido(texto: string): boolean {
  const digitos = normalizarImei(texto);
  if (digitos.length !== 15) return false;
  let suma = 0;
  for (let i = 0; i < digitos.length; i++) {
    let d = Number(digitos[digitos.length - 1 - i]);
    if (i % 2 === 1) {
      d *= 2;
      if (d > 9) d -= 9;
    }
    suma += d;
  }
  return suma % 10 === 0;
}

/** Mensaje para mostrar en el campo, o `null` si la imagen se puede subir. */
export function validarImagen(archivo: File): string | null {
  if (!(TIPOS_DE_IMAGEN as readonly string[]).includes(archivo.type)) return "Las imágenes tienen que ser JPG, PNG o WebP.";
  if (archivo.size > TAMANO_MAXIMO_IMAGEN) return "Cada imagen puede pesar hasta 10 MB.";
  return null;
}
