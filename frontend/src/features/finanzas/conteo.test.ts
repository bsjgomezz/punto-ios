import { describe, expect, it } from "vitest";
import { formatearMonto } from "@/features/reparaciones/api";
import { cuandoFue, diaEnPalabras, diferenciaDe, fraseDe, mismoMonto } from "./conteo";

describe("diferenciaDe", () => {
  it.each([
    [50000, 50000, 0],
    [49500, 50000, -500],
    [50200, 50000, 200],
    // Con comas flotantes daría 0,010000000000001563 y −0,09999999999999964.
    [0.3, 0.1 + 0.2, 0],
    [19.99, 19.98, 0.01],
    [1.1, 1.2, -0.1],
    [0, 0, 0],
    [0, 1500.5, -1500.5],
    [0, -3000, 3000],
    [99999999.99, 0.01, 99999999.98],
  ])("contó %d y tenía que haber %d: %d", (contado, tieneQueHaber, diferencia) => {
    expect(diferenciaDe(contado, tieneQueHaber)).toBe(diferencia);
  });

  it("nunca da menos cero", () => {
    expect(Object.is(diferenciaDe(10, 10), 0)).toBe(true);
    expect(Object.is(diferenciaDe(0, 0.001), 0)).toBe(true);
  });

  it("mismoMonto compara al centavo", () => {
    expect(mismoMonto(0.1 + 0.2, 0.3)).toBe(true);
    expect(mismoMonto(10, 10.01)).toBe(false);
  });
});

describe("fraseDe", () => {
  it("dice si está justo, sobra o falta, sin signos", () => {
    expect(fraseDe(0)).toBe("Está justo");
    expect(fraseDe(200)).toBe(`Sobran ${formatearMonto(200)}`);
    expect(fraseDe(-0.5)).toBe(`Faltan ${formatearMonto(0.5)}`);
  });

  it("de una cuenta anterior habla en pasado", () => {
    expect([0, 200, -500].map((d) => fraseDe(d, "antes"))).toEqual([
      "Estuvo justo",
      `Sobraron ${formatearMonto(200)}`,
      `Faltaron ${formatearMonto(500)}`,
    ]);
  });
});

describe("cuándo fue, en días de Argentina", () => {
  // 2026-12-22 fue martes.
  const hoy = "2026-12-22";
  it.each([
    ["2026-12-22T23:10:00Z", "hoy a las 20:10"],
    // Ya es 23 en UTC, pero en Argentina sigue siendo 22.
    ["2026-12-23T01:30:00Z", "hoy a las 22:30"],
    ["2026-12-22T02:59:00Z", "ayer a las 23:59"],
    ["2026-12-22T04:05:00Z", "hoy a la 01:05"],
    ["2026-12-20T15:00:00Z", "el domingo a las 12:00"],
    ["2026-12-16T15:00:00Z", "el miércoles a las 12:00"],
    // Hace una semana justa "el martes" se confundiría con hoy.
    ["2026-12-15T15:00:00Z", "el 15 de dic a las 12:00"],
    ["2025-12-22T15:00:00Z", "el 22 de dic de 2025 a las 12:00"],
  ])("%s", (iso, texto) => expect(cuandoFue(iso, hoy)).toBe(texto));

  it("si el reloj del equipo atrasa, un día por venir va con su fecha", () => {
    expect(diaEnPalabras("2026-12-24T15:00:00Z", hoy)).toBe("el 24 de dic");
  });
});
