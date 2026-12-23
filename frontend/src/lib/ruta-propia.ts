/** Base inventada: una dirección relativa queda en ella; si el resultado es de otro origen, la dirección salía del sitio. */
const BASE = "http://sitio.invalid";

const PROHIBIDOS = /[\u0000-\u001f\u007f\\]/;

/** ¿El camino saca del sitio? "//otro.com" va a otro servidor y el navegador toma `\` como `/` e ignora los saltos y tabs. */
const esSospechoso = (camino: string) => camino.startsWith("//") || PROHIBIDOS.test(camino);

/**
 * La dirección, solo si es de este sitio; si no, null. Es el único control para todo lo que llega de afuera y termina en una
 * navegación: el `volver` del ingreso y el enlace de una notificación. Se resuelve como lo haría el navegador y se devuelve ya
 * resuelta, porque comparar el texto a mano se esquiva ("/\t/otro.com", "/..//otro.com"). El camino se mira también
 * decodificado, por si algo más adelante lo decodifica; los parámetros no: ahí un salto de línea es solo texto.
 */
export function rutaPropia(valor: unknown): string | null {
  if (typeof valor !== "string" || !valor.startsWith("/") || esSospechoso(valor)) return null;
  try {
    const url = new URL(valor, BASE);
    if (url.origin !== BASE) return null;
    let camino = url.pathname;
    for (let anterior = ""; camino !== anterior; ) {
      if (esSospechoso(camino)) return null;
      anterior = camino;
      camino = decodeURIComponent(camino);
    }
    return `${url.pathname}${url.search}${url.hash}`;
  } catch {
    // Mal escrita ("/%zz"): no vale la pena adivinar.
    return null;
  }
}
