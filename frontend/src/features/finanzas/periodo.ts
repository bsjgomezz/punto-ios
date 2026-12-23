/** Períodos de Cuánto quedó. Todos en días de Argentina (los calcula el caller con `hoyEnArgentina()`). */
export type Periodo = "hoy" | "ultimos_7" | "este_mes" | "mes_pasado" | "personalizado";

export const PERIODOS: { id: Periodo; label: string }[] = [
  { id: "hoy", label: "Hoy" },
  { id: "ultimos_7", label: "7 días" },
  { id: "este_mes", label: "Este mes" },
  { id: "mes_pasado", label: "Mes pasado" },
  { id: "personalizado", label: "Elegir fechas" },
];

/** Igual que el backend (`RangoDelReporte.MaximoDeDias`). */
export const MAXIMO_DE_DIAS = 366;

export type Rango = { desde: string; hasta: string };

const DIA = /^\d{4}-\d{2}-\d{2}$/;
const MS_POR_DIA = 86_400_000;

/** `yyyy-MM-dd` → milisegundos del comienzo de ese día en UTC (solo para contar días, sin zonas). */
function aMs(dia: string): number {
  const [a, m, d] = dia.split("-").map(Number);
  return Date.UTC(a, m - 1, d);
}

const aDia = (ms: number) => new Date(ms).toISOString().slice(0, 10);

/** Suma (o resta) días a un `yyyy-MM-dd`. */
export const sumarDias = (dia: string, dias: number) => aDia(aMs(dia) + dias * MS_POR_DIA);

/** Cantidad de días del rango, ambos incluidos. */
export const diasDelRango = (desde: string, hasta: string) => Math.round((aMs(hasta) - aMs(desde)) / MS_POR_DIA) + 1;

/** Rango de un período predefinido, con `hoy` como día de Argentina (`yyyy-MM-dd`). */
export function rangoDePeriodo(periodo: Exclude<Periodo, "personalizado">, hoy: string): Rango {
  const [a, m] = hoy.split("-").map(Number);
  switch (periodo) {
    case "hoy":
      return { desde: hoy, hasta: hoy };
    case "este_mes":
      return { desde: `${hoy.slice(0, 7)}-01`, hasta: hoy };
    case "mes_pasado":
      // Día 0 del mes actual = último día del mes anterior.
      return { desde: aDia(Date.UTC(a, m - 2, 1)), hasta: aDia(Date.UTC(a, m - 1, 0)) };
    case "ultimos_7":
      return { desde: sumarDias(hoy, -6), hasta: hoy };
  }
}

/** Mismas reglas que el backend (400 `rango_obligatorio`, `rango_invalido`, `rango_demasiado_largo`); null si sirve. */
export function validarRango(desde: string, hasta: string): string | null {
  if (!desde || !hasta) return "Elegí las dos fechas: desde y hasta.";
  if (!DIA.test(desde) || !DIA.test(hasta) || Number.isNaN(aMs(desde)) || Number.isNaN(aMs(hasta))) {
    return "Alguna de las fechas no es válida.";
  }
  if (desde > hasta) return "La fecha “desde” no puede ser posterior a “hasta”.";
  if (diasDelRango(desde, hasta) > MAXIMO_DE_DIAS) return `El rango puede tener hasta ${MAXIMO_DE_DIAS} días.`;
  return null;
}
