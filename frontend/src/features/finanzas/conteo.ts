import { hoyEnArgentina } from "@/features/compras/api";
import { formatearMonto } from "@/features/reparaciones/api";
import { horaDeVenta, rangoEnPalabras } from "@/features/ventas/api";

const centavos = (monto: number) => Math.round(monto * 100);

/** Lo contado menos lo que tenía que haber, al centavo: positivo si sobra, negativo si falta. */
export const diferenciaDe = (contado: number, tieneQueHaber: number): number =>
  (centavos(contado) - centavos(tieneQueHaber) || 0) / 100;

export const mismoMonto = (a: number, b: number): boolean => centavos(a) === centavos(b);

export type Resultado = "justo" | "sobra" | "falta";

export const resultadoDe = (diferencia: number): Resultado => (diferencia > 0 ? "sobra" : diferencia < 0 ? "falta" : "justo");

const FRASES = {
  ahora: { justo: "Está justo", sobra: "Sobran", falta: "Faltan" },
  antes: { justo: "Estuvo justo", sobra: "Sobraron", falta: "Faltaron" },
};

/** "Está justo", "Sobran $ 200,00" o "Faltan $ 500,00"; en pasado para una cuenta anterior. */
export function fraseDe(diferencia: number, cuando: keyof typeof FRASES = "ahora"): string {
  const resultado = resultadoDe(diferencia);
  const frase = FRASES[cuando][resultado];
  return resultado === "justo" ? frase : `${frase} ${formatearMonto(Math.abs(diferencia))}`;
}

const UN_DIA = 86_400_000;
const formatoSemana = new Intl.DateTimeFormat("es-AR", { weekday: "long", timeZone: "UTC" });

/** "hoy", "ayer", "el lunes" (en la última semana) o "el 12 de dic". `hoy` es un `yyyy-MM-dd` de Argentina. */
export function diaEnPalabras(iso: string, hoy: string): string {
  const dia = hoyEnArgentina(new Date(iso));
  const medianoche = Date.parse(`${dia}T00:00:00Z`);
  const hace = (Date.parse(`${hoy}T00:00:00Z`) - medianoche) / UN_DIA;
  if (hace === 0) return "hoy";
  if (hace === 1) return "ayer";
  if (hace > 1 && hace < 7) return `el ${formatoSemana.format(medianoche)}`;
  return rangoEnPalabras({ desde: dia, hasta: dia }, hoy).replace("El", "el");
}

/** "el lunes a las 20:10". */
export function cuandoFue(iso: string, hoy: string): string {
  const hora = horaDeVenta(iso);
  return `${diaEnPalabras(iso, hoy)} ${hora.startsWith("01") ? "a la" : "a las"} ${hora}`;
}

/** Para empezar un renglón: "Ayer a las 20:10". */
export const conMayuscula = (texto: string) => texto.charAt(0).toUpperCase() + texto.slice(1);
