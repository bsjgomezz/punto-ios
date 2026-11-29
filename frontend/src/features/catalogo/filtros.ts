import type { EquipoPublico } from "./api";
import { nombreDelEquipo } from "./equipo";

/** Filtros del catálogo; null = "Todos". `modelo` compara contra el nombre comercial ("iPhone 13"). */
export type Filtros = {
  modelo: string | null;
  almacenamiento: string | null;
  color: string | null;
};

export const SIN_FILTROS: Filtros = { modelo: null, almacenamiento: null, color: null };

export function hayFiltros(filtros: Filtros): boolean {
  return filtros.modelo !== null || filtros.almacenamiento !== null || filtros.color !== null;
}

const normalizar = (texto: string | null | undefined) => (texto ?? "").trim().toLocaleLowerCase("es");

/** Aplica los filtros sin cambiar el orden que mandó el backend. Sin filtros devuelve todo. */
export function filtrarEquipos<T extends Pick<EquipoPublico, "marca" | "modelo" | "almacenamiento" | "color">>(
  equipos: T[],
  filtros: Filtros,
): T[] {
  return equipos.filter(
    (e) =>
      (filtros.modelo === null || normalizar(nombreDelEquipo(e)) === normalizar(filtros.modelo)) &&
      (filtros.almacenamiento === null || normalizar(e.almacenamiento) === normalizar(filtros.almacenamiento)) &&
      (filtros.color === null || normalizar(e.color) === normalizar(filtros.color)),
  );
}

export type OpcionDeModelo = { modelo: string; cantidad: number };

export type OpcionesDeFiltro = {
  modelos: OpcionDeModelo[];
  almacenamientos: string[];
  colores: string[];
};

/** "128 GB" → 128, "1 TB" → 1024; sin número, al final. */
function capacidadEnGb(texto: string): number {
  const coincidencia = /(\d+(?:[.,]\d+)?)\s*(tb|gb)?/i.exec(texto);
  if (!coincidencia) return Number.POSITIVE_INFINITY;
  const valor = Number(coincidencia[1].replace(",", "."));
  return coincidencia[2]?.toLowerCase() === "tb" ? valor * 1024 : valor;
}

const compararTexto = (a: string, b: string) => a.localeCompare(b, "es", { numeric: true, sensitivity: "base" });

/** Agrega sin repetir (sin distinguir mayúsculas), conservando la primera forma escrita. */
function unicos(valores: (string | null)[]): string[] {
  const vistos = new Map<string, string>();
  for (const valor of valores) {
    const limpio = valor?.trim();
    if (limpio && !vistos.has(normalizar(limpio))) vistos.set(normalizar(limpio), limpio);
  }
  return [...vistos.values()];
}

/**
 * Opciones presentes en la lista: modelos con su cantidad (orden natural: "iPhone 11" antes que "iPhone 13"),
 * almacenamientos de menor a mayor capacidad y colores en orden alfabético.
 */
export function opcionesDeFiltro(
  equipos: Pick<EquipoPublico, "marca" | "modelo" | "almacenamiento" | "color">[],
): OpcionesDeFiltro {
  const cantidades = new Map<string, OpcionDeModelo>();
  for (const e of equipos) {
    const modelo = nombreDelEquipo(e);
    const clave = normalizar(modelo);
    const actual = cantidades.get(clave);
    if (actual) actual.cantidad += 1;
    else cantidades.set(clave, { modelo, cantidad: 1 });
  }

  return {
    modelos: [...cantidades.values()].sort((a, b) => compararTexto(a.modelo, b.modelo)),
    almacenamientos: unicos(equipos.map((e) => e.almacenamiento)).sort(
      (a, b) => capacidadEnGb(a) - capacidadEnGb(b) || compararTexto(a, b),
    ),
    colores: unicos(equipos.map((e) => e.color)).sort(compararTexto),
  };
}
