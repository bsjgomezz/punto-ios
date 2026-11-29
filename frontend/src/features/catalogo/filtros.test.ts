import { describe, expect, it } from "vitest";
import { filtrarEquipos, hayFiltros, opcionesDeFiltro, SIN_FILTROS } from "./filtros";

const equipo = (id: string, modelo: string, almacenamiento: string, color: string | null, marca = "Apple") => ({
  id,
  marca,
  modelo,
  almacenamiento,
  color,
});

const lista = [
  equipo("a", "iPhone 13", "128 GB", "Azul"),
  equipo("b", "iPhone 11", "64 GB", "Negro"),
  equipo("c", "iPhone 13", "256 GB", "Negro"),
  equipo("d", "iPhone 15 Pro", "1 TB", null),
  equipo("e", "iPhone 13", "128 GB", "azul"),
];

describe("filtrarEquipos", () => {
  it("sin filtros devuelve todo, en el mismo orden", () => {
    expect(filtrarEquipos(lista, SIN_FILTROS).map((e) => e.id)).toEqual(["a", "b", "c", "d", "e"]);
    expect(hayFiltros(SIN_FILTROS)).toBe(false);
  });

  it("filtra por modelo, almacenamiento y color (sin distinguir mayúsculas)", () => {
    expect(filtrarEquipos(lista, { ...SIN_FILTROS, modelo: "iPhone 13" }).map((e) => e.id)).toEqual(["a", "c", "e"]);
    expect(filtrarEquipos(lista, { ...SIN_FILTROS, almacenamiento: "128 GB" }).map((e) => e.id)).toEqual(["a", "e"]);
    expect(filtrarEquipos(lista, { ...SIN_FILTROS, color: "Azul" }).map((e) => e.id)).toEqual(["a", "e"]);
  });

  it("combina los filtros", () => {
    const filtros = { modelo: "iPhone 13", almacenamiento: null, color: "Negro" };
    expect(filtrarEquipos(lista, filtros).map((e) => e.id)).toEqual(["c"]);
    expect(hayFiltros(filtros)).toBe(true);
    expect(filtrarEquipos(lista, { modelo: "iPhone 11", almacenamiento: "1 TB", color: null })).toEqual([]);
  });
});

describe("opcionesDeFiltro", () => {
  it("lista los modelos presentes con su cantidad, en orden natural", () => {
    expect(opcionesDeFiltro(lista).modelos).toEqual([
      { modelo: "iPhone 11", cantidad: 1 },
      { modelo: "iPhone 13", cantidad: 3 },
      { modelo: "iPhone 15 Pro", cantidad: 1 },
    ]);
  });

  it("ordena los almacenamientos por capacidad y los colores sin repetir", () => {
    const opciones = opcionesDeFiltro(lista);
    expect(opciones.almacenamientos).toEqual(["64 GB", "128 GB", "256 GB", "1 TB"]);
    expect(opciones.colores).toEqual(["Azul", "Negro"]);
  });

  it("usa el nombre comercial para otras marcas", () => {
    expect(opcionesDeFiltro([equipo("x", "Galaxy S23", "256 GB", "Negro", "Samsung")]).modelos).toEqual([
      { modelo: "Samsung Galaxy S23", cantidad: 1 },
    ]);
  });
});
