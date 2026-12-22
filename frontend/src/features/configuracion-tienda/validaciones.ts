/** Mismos límites y algoritmos que el backend (`DatosParaTransferir`). */
export const LIMITES_DATOS = { titularMin: 3, titularMax: 100, bancoMin: 2, bancoMax: 60 } as const;

const LARGO_CBU = 22;
const LARGO_PRIMER_BLOQUE_CBU = 8;
const LARGO_CUIT = 11;
const PESOS_PRIMER_BLOQUE_CBU = [7, 1, 3, 9, 7, 1, 3];
const PESOS_SEGUNDO_BLOQUE_CBU = [3, 9, 7, 1, 3, 9, 7, 1, 3, 9, 7, 1, 3];
const PESOS_CUIT = [5, 4, 3, 2, 7, 6, 5, 4, 3, 2];

/** En el orden en que se muestran (y en el que el backend los devuelve en `campos`). */
export const CAMPOS = ["alias", "cbu", "titular", "banco", "cuit"] as const;
export type Campo = (typeof CAMPOS)[number];
export type ValoresDeDatos = Record<Campo, string>;
export type ErroresDeDatos = Partial<Record<Campo, string>>;

export const MENSAJES_DE_CAMPO: Record<Campo, string> = {
  alias: "El alias tiene de 6 a 20 letras, números, puntos o guiones.",
  cbu: "El CBU no es válido. Revisá que estén bien los 22 números.",
  titular: "Escribí el titular (3 a 100 caracteres).",
  banco: "Escribí el banco.",
  cuit: "El CUIT tiene 11 números y no coincide con su dígito verificador.",
};

/** Deja solo los dígitos: el CBU y el CUIT se pueden pegar con espacios o guiones. */
export function normalizarDigitos(texto: string): string {
  return texto.replace(/\D/g, "");
}

/** Sin espacios en las puntas y los de adentro reducidos a uno solo. */
export function limpiarTexto(texto: string): string {
  return texto.trim().replace(/\s+/g, " ");
}

const sumaPonderada = (digitos: string, pesos: readonly number[]) =>
  pesos.reduce((suma, peso, i) => suma + Number(digitos[i]) * peso, 0);

/** El último dígito del bloque verifica a los anteriores. */
const bloqueValido = (bloque: string, pesos: readonly number[]) =>
  (10 - (sumaPonderada(bloque, pesos) % 10)) % 10 === Number(bloque[pesos.length]);

export function aliasEsValido(texto: string): boolean {
  return /^[A-Za-z0-9.-]{6,20}$/.test(texto.trim());
}

/** 22 dígitos y los verificadores de sus dos bloques. */
export function cbuEsValido(texto: string): boolean {
  const digitos = normalizarDigitos(texto);
  return (
    digitos.length === LARGO_CBU &&
    bloqueValido(digitos.slice(0, LARGO_PRIMER_BLOQUE_CBU), PESOS_PRIMER_BLOQUE_CBU) &&
    bloqueValido(digitos.slice(LARGO_PRIMER_BLOQUE_CBU), PESOS_SEGUNDO_BLOQUE_CBU)
  );
}

/** 11 dígitos y el verificador (un verificador 10 no existe: nunca coincide). El vacío no es un CUIT válido. */
export function cuitEsValido(texto: string): boolean {
  const digitos = normalizarDigitos(texto);
  if (digitos.length !== LARGO_CUIT) return false;
  return (11 - (sumaPonderada(digitos, PESOS_CUIT) % 11)) % 11 === Number(digitos[LARGO_CUIT - 1]);
}

const largoEntre = (texto: string, min: number, max: number) => {
  const { length } = limpiarTexto(texto);
  return length >= min && length <= max;
};

/** El mensaje de cada campo que marca `campos`. */
export function mensajesDe(campos: readonly Campo[]): ErroresDeDatos {
  return Object.fromEntries(campos.map((campo) => [campo, MENSAJES_DE_CAMPO[campo]]));
}

/** Mensaje de cada campo que no vale (vacío si está todo bien). El CUIT es opcional. */
export function erroresDeDatos(datos: ValoresDeDatos): ErroresDeDatos {
  const valido: Record<Campo, boolean> = {
    alias: aliasEsValido(datos.alias),
    cbu: cbuEsValido(datos.cbu),
    titular: largoEntre(datos.titular, LIMITES_DATOS.titularMin, LIMITES_DATOS.titularMax),
    banco: largoEntre(datos.banco, LIMITES_DATOS.bancoMin, LIMITES_DATOS.bancoMax),
    cuit: datos.cuit.trim() === "" || cuitEsValido(datos.cuit),
  };
  return mensajesDe(CAMPOS.filter((campo) => !valido[campo]));
}
