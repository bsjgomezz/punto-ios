import { describe, expect, it } from "vitest";
import { nombreDeEstadoPedido, textoDeVencimiento, transicionesDePedido } from "./api";

const AHORA = new Date("2026-12-06T12:00:00Z").getTime();
const en = (h: number) => new Date(AHORA + h * 3_600_000).toISOString();

describe("textoDeVencimiento", () => {
  it("redondea las horas hacia abajo", () => {
    expect(textoDeVencimiento(en(47.9), AHORA)).toBe("vence en 47 h");
    expect(textoDeVencimiento(en(1), AHORA)).toBe("vence en 1 h");
  });

  it("con menos de una hora lo aclara", () => {
    expect(textoDeVencimiento(en(0.5), AHORA)).toBe("vence en menos de 1 h");
  });

  it("vencido dice venció", () => {
    expect(textoDeVencimiento(en(0), AHORA)).toBe("venció");
    expect(textoDeVencimiento(en(-3), AHORA)).toBe("venció");
  });

  it("con una fecha inválida no dice nada", () => {
    expect(textoDeVencimiento("no-es-fecha", AHORA)).toBeNull();
  });
});

describe("transicionesDePedido", () => {
  it("sigue las reglas del backend", () => {
    expect(transicionesDePedido("pendiente")).toEqual(["preparado", "entregado", "cancelado"]);
    expect(transicionesDePedido("preparado")).toEqual(["entregado", "cancelado"]);
    expect(transicionesDePedido("entregado")).toEqual([]);
    expect(transicionesDePedido("cancelado")).toEqual([]);
  });
});

describe("nombreDeEstadoPedido", () => {
  it("traduce los estados y deja tal cual uno desconocido", () => {
    expect(nombreDeEstadoPedido("preparado")).toBe("Preparado");
    expect(nombreDeEstadoPedido("otro")).toBe("otro");
  });
});
