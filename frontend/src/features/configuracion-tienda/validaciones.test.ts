import { describe, expect, it } from "vitest";
import { aliasEsValido, cbuEsValido, cuitEsValido, erroresDeDatos, normalizarDigitos } from "./validaciones";

const VALIDOS = { alias: "punto.ios", cbu: "2850590940090418135201", titular: "Punto iOS SRL", banco: "Macro", cuit: "" };

describe("validaciones de los datos para transferir", () => {
  it("normaliza a dígitos", () => {
    expect(normalizarDigitos(" 20-12345678-6 ")).toBe("20123456786");
    expect(normalizarDigitos("sin números")).toBe("");
  });

  it("valida el CBU con los verificadores de sus dos bloques", () => {
    expect(cbuEsValido("2850590940090418135201")).toBe(true);
    expect(cbuEsValido("285 0590 9400 9041 8135 201")).toBe(true);
    // Verificador del segundo bloque, del primero y largo.
    expect(cbuEsValido("2850590940090418135202")).toBe(false);
    expect(cbuEsValido("2850590840090418135201")).toBe(false);
    expect(cbuEsValido("285059094009041813520")).toBe(false);
    expect(cbuEsValido("")).toBe(false);
  });

  it("valida el CUIT con su verificador", () => {
    expect(cuitEsValido("20-12345678-6")).toBe(true);
    expect(cuitEsValido("20123456780")).toBe(false);
    expect(cuitEsValido("2012345678")).toBe(false);
    expect(cuitEsValido("")).toBe(false);
  });

  it("valida el alias: 6 a 20 letras, números, puntos o guiones", () => {
    expect(aliasEsValido("punto.ios")).toBe(true);
    expect(aliasEsValido("  punto-ios  ")).toBe(true);
    expect(aliasEsValido("abc12")).toBe(false);
    expect(aliasEsValido("a".repeat(21))).toBe(false);
    expect(aliasEsValido("punto ios")).toBe(false);
    expect(aliasEsValido("ñandú.ios")).toBe(false);
  });

  it("no marca nada con los datos bien y el CUIT vacío", () => {
    expect(erroresDeDatos(VALIDOS)).toEqual({});
    expect(erroresDeDatos({ ...VALIDOS, cuit: "20-12345678-6" })).toEqual({});
  });

  it("devuelve el texto de cada campo que no vale", () => {
    expect(erroresDeDatos({ alias: "abc12", cbu: "1", titular: "  ab  ", banco: " X ", cuit: "abc" })).toEqual({
      alias: "El alias tiene de 6 a 20 letras, números, puntos o guiones.",
      cbu: "El CBU no es válido. Revisá que estén bien los 22 números.",
      titular: "Escribí el titular (3 a 100 caracteres).",
      banco: "Escribí el banco.",
      cuit: "El CUIT tiene 11 números y no coincide con su dígito verificador.",
    });
  });
});
