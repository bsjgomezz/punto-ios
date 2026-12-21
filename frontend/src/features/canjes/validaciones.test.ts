import { describe, expect, it } from "vitest";
import { TAMANO_MAXIMO_IMAGEN, imeiEsValido, normalizarImei, validarImagen } from "./validaciones";

const archivoDe = (tamano: number, tipo: string) => new File([new Uint8Array(tamano)], "foto", { type: tipo });

describe("IMEI", () => {
  it("normaliza a dígitos", () => {
    expect(normalizarImei("35 693803-5643809")).toBe("356938035643809");
  });

  it("valida 15 dígitos con Luhn", () => {
    expect(imeiEsValido("35 693803-5643809")).toBe(true);
    expect(imeiEsValido("356938035643808")).toBe(false);
    expect(imeiEsValido("35693803564380")).toBe(false);
    expect(imeiEsValido("3569380356438090")).toBe(false);
    expect(imeiEsValido("")).toBe(false);
  });
});

describe("validarImagen", () => {
  it("rechaza formatos que no son JPG, PNG o WebP", () => {
    expect(validarImagen(new File(["x"], "foto.heic", { type: "image/heic" }))).toBe("Las imágenes tienen que ser JPG, PNG o WebP.");
  });

  it("rechaza más de 10 MB", () => {
    expect(validarImagen(archivoDe(TAMANO_MAXIMO_IMAGEN + 1, "image/jpeg"))).toBe("Cada imagen puede pesar hasta 10 MB.");
  });

  it("acepta una imagen válida", () => {
    expect(validarImagen(archivoDe(1024, "image/jpeg"))).toBeNull();
    expect(validarImagen(archivoDe(TAMANO_MAXIMO_IMAGEN, "image/webp"))).toBeNull();
  });
});
