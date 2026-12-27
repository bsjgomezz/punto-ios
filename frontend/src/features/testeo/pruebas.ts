/** Mismos códigos y orden que `PruebasDeTesteo` en el backend. */
export const PRUEBAS = [
  { codigo: "tactil", nombre: "Táctil" },
  { codigo: "pantalla", nombre: "Pantalla" },
  { codigo: "camara_trasera", nombre: "Cámara trasera" },
  { codigo: "camara_frontal", nombre: "Cámara frontal" },
  { codigo: "parlante", nombre: "Parlante" },
  { codigo: "microfono", nombre: "Micrófono" },
  { codigo: "movimiento", nombre: "Sensor de movimiento" },
  { codigo: "wifi", nombre: "Wi-Fi" },
  { codigo: "auricular", nombre: "Auricular (llamadas)" },
  { codigo: "face_id", nombre: "Face ID / Touch ID" },
  { codigo: "botones", nombre: "Botones" },
  { codigo: "vibracion", nombre: "Vibración" },
  { codigo: "senal", nombre: "Señal" },
  { codigo: "carga", nombre: "Carga" },
] as const;

export type CodigoDePrueba = (typeof PRUEBAS)[number]["codigo"];

export type Resultado = "anda" | "falla" | "sin_probar";

export type Resultados = Partial<Record<CodigoDePrueba, Resultado>>;

export const NOMBRE_DE_RESULTADO: Record<Resultado, string> = {
  anda: "Anda",
  falla: "Falla",
  sin_probar: "Sin probar",
};

const plural = (n: number, uno: string, varios: string) => `${n} ${n === 1 ? uno : varios}`;

/** "1 falla · 11 andan · 2 sin probar": las fallas adelante, y lo que no se probó siempre dicho. */
export function resumenDeResultados(resultados: Resultado[]): string {
  const cuantos = (r: Resultado) => resultados.filter((x) => x === r).length;
  const [falla, anda, sinProbar] = [cuantos("falla"), cuantos("anda"), cuantos("sin_probar")];
  return [
    falla > 0 && plural(falla, "falla", "fallan"),
    anda > 0 && plural(anda, "anda", "andan"),
    sinProbar > 0 && `${sinProbar} sin probar`,
  ]
    .filter(Boolean)
    .join(" · ");
}
