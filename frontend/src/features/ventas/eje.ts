/** Fechas y escala del gráfico de ventas por día. */

const formatoDiaCorto = new Intl.DateTimeFormat("es-AR", { day: "numeric", month: "short", timeZone: "UTC" });
const formatoDiaLargo = new Intl.DateTimeFormat("es-AR", {
  weekday: "short",
  day: "numeric",
  month: "short",
  year: "numeric",
  timeZone: "UTC",
});

const aFecha = (dia: string) => new Date(`${dia}T00:00:00Z`);
/** "5 dic" (el día del backend ya es de Argentina: se formatea sin correrlo). */
export const diaCorto = (dia: string) => formatoDiaCorto.format(aFecha(dia)).replace(".", "");
/** "vie, 5 dic 2026". */
export const diaLargo = (dia: string) => formatoDiaLargo.format(aFecha(dia)).replace(/\./g, "");

/** Tope redondo del eje y su paso: 1, 2 o 5 × 10ⁿ, con unas 4 marcas. */
export function escalaDelEje(maximo: number): { tope: number; paso: number } {
  if (!(maximo > 0)) return { tope: 1000, paso: 250 };
  const crudo = maximo / 4;
  const potencia = 10 ** Math.floor(Math.log10(crudo));
  const paso = [1, 2, 2.5, 5, 10].map((f) => f * potencia).find((p) => p >= crudo) ?? 10 * potencia;
  return { tope: Math.ceil(maximo / paso) * paso, paso };
}
