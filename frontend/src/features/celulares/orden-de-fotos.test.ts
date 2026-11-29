import { describe, expect, it } from "vitest";
import { casilleroMasCercano, moverElemento, superaUmbral, UMBRAL_DE_ARRASTRE } from "./orden-de-fotos";

describe("moverElemento", () => {
  it("mueve el elemento a la posición pedida y corre los demás", () => {
    expect(moverElemento(["a", "b", "c", "d"], 0, 2)).toEqual(["b", "c", "a", "d"]);
    expect(moverElemento(["a", "b", "c", "d"], 3, 0)).toEqual(["d", "a", "b", "c"]);
    expect(moverElemento(["a", "b", "c"], 1, 1)).toEqual(["a", "b", "c"]);
  });

  it("no toca la lista original y con posiciones fuera de rango devuelve una copia igual", () => {
    const original = ["a", "b", "c"];
    const movida = moverElemento(original, 2, 0);
    expect(original).toEqual(["a", "b", "c"]);
    expect(movida).not.toBe(original);
    expect(moverElemento(original, -1, 0)).toEqual(original);
    expect(moverElemento(original, 0, 3)).toEqual(original);
  });
});

describe("casilleroMasCercano", () => {
  // Dos filas de dos casilleros de 90 px, cada 100 px.
  const grilla = [
    { left: 0, top: 0, width: 90, height: 90 },
    { left: 100, top: 0, width: 90, height: 90 },
    { left: 0, top: 100, width: 90, height: 90 },
    { left: 100, top: 100, width: 90, height: 90 },
  ];

  it("elige el casillero cuyo centro está más cerca del puntero, también fuera de la galería", () => {
    expect(casilleroMasCercano(40, 40, grilla)).toBe(0);
    expect(casilleroMasCercano(150, 30, grilla)).toBe(1);
    expect(casilleroMasCercano(20, 160, grilla)).toBe(2);
    expect(casilleroMasCercano(400, 400, grilla)).toBe(3);
  });

  it("sin casilleros medidos devuelve -1 e ignora los que faltan", () => {
    expect(casilleroMasCercano(0, 0, [])).toBe(-1);
    expect(casilleroMasCercano(0, 0, [null, grilla[3]])).toBe(1);
  });
});

describe("superaUmbral", () => {
  it("un movimiento chico es un toque y uno mayor al umbral es un arrastre", () => {
    expect(superaUmbral(10, 10, 12, 12)).toBe(false);
    expect(superaUmbral(10, 10, 10 + UMBRAL_DE_ARRASTRE, 10)).toBe(true);
  });
});
