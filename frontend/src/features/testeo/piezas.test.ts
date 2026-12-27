import { describe, expect, it } from "vitest";
import { crearGrilla, cuadrosEntre } from "./grilla";
import { resumenDeResultados } from "./pruebas";
import { crearSonidoDePrueba } from "./sonido";

describe("grilla de la prueba táctil", () => {
  const grilla = crearGrilla(390, 660);

  it("tiene cuadros del tamaño de un dedo", () => {
    expect(grilla).toEqual({ ancho: 390, alto: 660, columnas: 9, filas: 15 });
  });

  it("un movimiento rápido pinta también los cuadros del medio", () => {
    expect(cuadrosEntre(grilla, { x: 1, y: 1 }, { x: 389, y: 1 })).toEqual([0, 1, 2, 3, 4, 5, 6, 7, 8]);
  });

  it("los bordes y lo que se pasa de la pantalla caen en un cuadro que existe", () => {
    expect(cuadrosEntre(grilla, { x: 390, y: 660 }, { x: 400, y: 700 })).toEqual([134]);
    expect(cuadrosEntre(grilla, { x: -5, y: -5 }, { x: 0, y: 0 })).toEqual([0]);
  });
});

it("el sonido es un WAV con volumen de verdad", async () => {
  const datos = new DataView(await crearSonidoDePrueba().arrayBuffer());
  const texto = (desde: number) => String.fromCharCode(...[0, 1, 2, 3].map((i) => datos.getUint8(desde + i)));
  expect([texto(0), texto(8), texto(36)]).toEqual(["RIFF", "WAVE", "data"]);
  expect(datos.getUint32(40, true)).toBe(datos.byteLength - 44);
  let pico = 0;
  for (let i = 44; i < datos.byteLength; i += 2) pico = Math.max(pico, datos.getInt16(i, true));
  expect(pico).toBeGreaterThan(20000);
});

it("el resumen dice siempre lo que quedó sin probar", () => {
  expect(resumenDeResultados(["anda", "falla", "falla", "sin_probar"])).toBe("2 fallan · 1 anda · 1 sin probar");
  expect(resumenDeResultados(["anda", "anda"])).toBe("2 andan");
});
