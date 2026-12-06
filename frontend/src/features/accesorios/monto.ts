/**
 * Montos escritos como se escriben en Argentina: el punto separa miles y la coma los decimales.
 * "40.000" → 40000 · "40000" → 40000 · "20.220,50" → 20220.5 · "1500,5" → 1500.5 · "$ 9.999" → 9999.
 * Un punto seguido de 1 o 2 dígitos (sin coma) se toma como decimal: "19.99" → 19.99.
 */
export function parsearMonto(texto: string): number | undefined {
  const limpio = texto.replace(/\$/g, "").replace(/\s/g, "");
  if (limpio === "") return undefined;

  if (limpio.includes(",")) {
    const conMiles = /^\d{1,3}(\.\d{3})+,\d{1,2}$/;
    const sinMiles = /^\d+,\d{1,2}$/;
    if (!conMiles.test(limpio) && !sinMiles.test(limpio)) return Number.NaN;
    return Number(limpio.replace(/\./g, "").replace(",", "."));
  }
  if (/^\d{1,3}(\.\d{3})+$/.test(limpio)) return Number(limpio.replace(/\./g, ""));
  if (/^\d+(\.\d{1,2})?$/.test(limpio)) return Number(limpio);
  return Number.NaN;
}

const formatoCampo = new Intl.NumberFormat("es-AR", { minimumFractionDigits: 0, maximumFractionDigits: 2 });

/** Valor inicial de un campo de monto, en el mismo formato que se escribe: 40000 → "40.000", 20.5 → "20,5". */
export function montoParaCampo(monto: number | null | undefined): string {
  return monto === null || monto === undefined ? "" : formatoCampo.format(monto);
}
