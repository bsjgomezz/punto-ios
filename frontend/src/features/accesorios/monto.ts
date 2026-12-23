/**
 * Montos escritos como se escriben en Argentina: el punto separa miles y la coma los decimales.
 * "40.000" → 40000 · "40000" → 40000 · "20.220,50" → 20220.5 · "1500,5" → 1500.5 · "$ 9.999" → 9999.
 * Lo dudoso no se adivina, es NaN: "45.00" puede ser 45 pesos o 45.000 mal escrito. Solo con cuatro cifras o más antes,
 * un punto con 1 o 2 dígitos no puede ser de miles y vale como decimal: "45000.50" → 45000.5.
 */
export function parsearMonto(texto: string): number | undefined {
  const limpio = texto.replace(/\$/g, "").replace(/\s/g, "");
  if (limpio === "") return undefined;

  if (limpio.includes(",")) {
    const conMiles = /^[1-9]\d{0,2}(\.\d{3})+,\d{1,2}$/;
    const sinMiles = /^\d+,\d{1,2}$/;
    if (!conMiles.test(limpio) && !sinMiles.test(limpio)) return Number.NaN;
    return Number(limpio.replace(/\./g, "").replace(",", "."));
  }
  if (/^[1-9]\d{0,2}(\.\d{3})+$/.test(limpio)) return Number(limpio.replace(/\./g, ""));
  if (/^\d+$/.test(limpio) || /^\d{4,}\.\d{1,2}$/.test(limpio)) return Number(limpio);
  return Number.NaN;
}

/** El campo tiene algo escrito que no se puede leer como monto. */
export const esMontoDudoso = (texto: string) => Number.isNaN(parsearMonto(texto));

/**
 * Entero escrito a mano (cantidades, batería, porcentajes, horas), con el mismo criterio: "1.000" son mil, no uno. NaN si está
 * vacío o no es un entero.
 */
export function parsearEntero(texto: string): number {
  const limpio = texto.trim();
  if (/^\d+$/.test(limpio)) return Number(limpio);
  return /^[1-9]\d{0,2}(\.\d{3})+$/.test(limpio) ? Number(limpio.replace(/\./g, "")) : Number.NaN;
}

const formatoCampo = new Intl.NumberFormat("es-AR", { minimumFractionDigits: 0, maximumFractionDigits: 2 });

/** Valor inicial de un campo de monto, en el mismo formato que se escribe: 40000 → "40.000", 20.5 → "20,5". */
export function montoParaCampo(monto: number | null | undefined): string {
  return monto === null || monto === undefined ? "" : formatoCampo.format(monto);
}
