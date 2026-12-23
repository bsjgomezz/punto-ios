import { describe, expect, it } from "vitest";
import { esMontoDudoso, montoParaCampo, parsearEntero, parsearMonto } from "./monto";

describe("parsearMonto", () => {
  it.each([
    ["40000", 40000],
    ["40.000", 40000],
    ["1.250.000", 1250000],
    ["20.220,50", 20220.5],
    ["1500,5", 1500.5],
    ["$ 9.999", 9999],
    ["45000,50", 45000.5],
    ["45.000,50", 45000.5],
    ["45000.50", 45000.5],
    ["19,99", 19.99],
    ["0", 0],
    ["0,5", 0.5],
  ])("%s → %d", (texto, esperado) => {
    expect(parsearMonto(texto)).toBe(esperado);
  });

  it("vacío es sin cargar", () => {
    expect(parsearMonto("  ")).toBeUndefined();
  });

  it.each(["40.00.0", "1,2,3", "abc", "1.000,555", "-5", "19.99", "45.00", "45.5", "45,000", "0.500", "1.2500", "45 mil"])("%s no es un monto", (texto) => {
    expect(parsearMonto(texto)).toBeNaN();
  });
});

describe("esMontoDudoso", () => {
  it("vacío y bien escrito no; lo que no se entiende, sí", () => {
    expect(["", "45.000", "45.00", "abc"].map(esMontoDudoso)).toEqual([false, false, true, true]);
  });
});

describe("parsearEntero", () => {
  it.each([
    ["12", 12],
    ["1.000", 1000],
    [" 7 ", 7],
    ["0", 0],
  ])("%s → %d", (texto, esperado) => {
    expect(parsearEntero(texto)).toBe(esperado);
  });

  it.each(["", "1.5", "1,5", "1.00", "1e3", "-2", "abc"])("«%s» no es un entero", (texto) => {
    expect(parsearEntero(texto)).toBeNaN();
  });
});

describe("montoParaCampo", () => {
  it("escribe el monto como se tipea y vuelve a leerse igual", () => {
    expect(montoParaCampo(40000)).toBe("40.000");
    expect(montoParaCampo(20.5)).toBe("20,5");
    expect(montoParaCampo(null)).toBe("");
    for (const n of [40000, 20220.5, 19.99, 1250000]) expect(parsearMonto(montoParaCampo(n))).toBe(n);
  });
});
