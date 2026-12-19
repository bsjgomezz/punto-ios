import { describe, expect, it } from "vitest";
import { describirRango, diasDelRango, rangoDePeriodo, validarRango } from "./periodo";

describe("rangoDePeriodo", () => {
  it("calcula cada período desde el día de hoy", () => {
    const hoy = "2026-12-19";
    expect(rangoDePeriodo("este_mes", hoy)).toEqual({ desde: "2026-12-01", hasta: "2026-12-19" });
    expect(rangoDePeriodo("mes_pasado", hoy)).toEqual({ desde: "2026-11-01", hasta: "2026-11-30" });
    expect(rangoDePeriodo("ultimos_7", hoy)).toEqual({ desde: "2026-12-13", hasta: "2026-12-19" });
    expect(rangoDePeriodo("ultimos_30", hoy)).toEqual({ desde: "2026-11-20", hasta: "2026-12-19" });
    expect(rangoDePeriodo("este_anio", hoy)).toEqual({ desde: "2026-01-01", hasta: "2026-12-19" });
  });

  it("el mes pasado cruza el año y respeta febrero bisiesto", () => {
    expect(rangoDePeriodo("mes_pasado", "2027-01-10")).toEqual({ desde: "2026-12-01", hasta: "2026-12-31" });
    expect(rangoDePeriodo("mes_pasado", "2028-03-01")).toEqual({ desde: "2028-02-01", hasta: "2028-02-29" });
    expect(rangoDePeriodo("ultimos_7", "2027-01-03")).toEqual({ desde: "2026-12-28", hasta: "2027-01-03" });
  });
});

describe("validarRango", () => {
  it("acepta hasta 366 días y rechaza vacío, invertido o más largo", () => {
    expect(validarRango("2024-01-01", "2024-12-31")).toBeNull();
    expect(diasDelRango("2024-01-01", "2024-12-31")).toBe(366);
    expect(validarRango("2026-12-19", "2026-12-19")).toBeNull();
    expect(validarRango("2025-01-01", "2026-01-02")).toBe("El rango puede tener hasta 366 días.");
    expect(validarRango("2026-03-10", "2026-03-01")).toBe("La fecha “desde” no puede ser posterior a “hasta”.");
    expect(validarRango("", "2026-03-01")).toBe("Elegí las dos fechas: desde y hasta.");
  });
});

describe("describirRango", () => {
  it("dice un día o un rango", () => {
    expect(describirRango({ desde: "2026-12-19", hasta: "2026-12-19" })).toBe("El 19 dic 2026");
    expect(describirRango({ desde: "2026-12-01", hasta: "2026-12-19" })).toBe("Del 1 dic 2026 al 19 dic 2026");
  });
});
